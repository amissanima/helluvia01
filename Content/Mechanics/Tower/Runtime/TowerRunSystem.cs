#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Loot;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Rendering;
using helluvia01.Content.Mechanics.Tower.Sanctum;
using helluvia01.Content.Mechanics.Tower.Subworlds;
using helluvia01.Content.Particles;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SubworldLibrary;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

public sealed class TowerRunSystem : ModSystem
{
    public const int HubHeightTiles = 28;

    public static string ActiveDifficultyId { get; set; } = "Standard";
    public static int CurrentFloorIndex { get; private set; } = 1;
    public static int PendingSubworldFloor { get; private set; } = 1;
    public static int RemainingFloorTicks { get; private set; }
    public static int MaxFloorTicks { get; private set; }
    public static int CurrentWave { get; private set; }
    public static int TotalWavesOnFloor { get; private set; }
    public static int AliveEnemiesCount { get; private set; }
    public static bool IsFloorCleared { get; private set; }
    public static bool IsRunActive { get; private set; }

    public static Rectangle TowerMonumentBounds { get; private set; }
    public static Point SpireSummitTile { get; private set; }
    public static Point[] CrystalAnchorTiles { get; private set; } = Array.Empty<Point>();

    public static void RegisterGeneratedTower(Rectangle monumentBounds, Point entrance, Point summitTile, Point[] crystalAnchors)
    {
        TowerMonumentBounds = monumentBounds;
        OutsideEntranceTile = entrance;
        SpireSummitTile = summitTile;
        CrystalAnchorTiles = crystalAnchors;
    }
    public static Point OutsideEntranceTile { get; private set; }

    private static TowerFloorLayoutData? _activeFloorLayout;
    private static readonly List<string> _activeSanctumModifiers = new();
    private static readonly HashSet<Point> _openedChests = new();
    private static readonly HashSet<Point> _usedSanctums = new();
    private static readonly List<int> _trackedNpcIndices = new(96);
    private static readonly HashSet<int> _trackedNpcSet = new();
    private static readonly Dictionary<int, float> _enemyHomeWorldY = new();
    public static bool TryGetEnemyHomeY(int npcWhoAmI, out float homeWorldY) =>
        _enemyHomeWorldY.TryGetValue(npcWhoAmI, out homeWorldY);

    private static int _elapsedFloorTicks;
    private static bool _initialWaveSpawned;
    private static bool _pendingOverdueExecution;
    private static bool _wasInTowerSubworld;

    public static IReadOnlyList<string> ActiveSanctumModifiers => _activeSanctumModifiers;
    public static TowerDifficultyProfile CurrentDifficulty => TowerDifficultyRegistry.GetOrDefault(ActiveDifficultyId);
    public static TowerFloorLayoutData? ActiveFloorLayout => _activeFloorLayout;

    public static bool IsInTowerSubworld =>
        SubworldSystem.IsActive<CrimsonSpireSubworld>() &&
        Main.maxTilesX == CrimsonSpireSubworld.SpireWidth &&
        Main.maxTilesY == CrimsonSpireSubworld.SpireHeight;

    public static bool IsInsideTowerBounds(int tileX, int tileY) =>
        IsInTowerSubworld || (!TowerMonumentBounds.IsEmpty && TowerMonumentBounds.Contains(tileX, tileY));

    public static bool IsTrackedTowerEnemy(int npcWhoAmI) => _trackedNpcSet.Contains(npcWhoAmI);

    public static Vector2 GetPlayerStandPosition(Point standTile, Player player) =>
        new(standTile.X * 16f + 8f - player.width * 0.5f, (standTile.Y + 1) * 16f - player.height);

    public static void RegisterGeneratedTower(Rectangle monumentBounds, Point entrance)
    {
        TowerMonumentBounds = monumentBounds;
        OutsideEntranceTile = entrance;
    }

    public static void AddBonusFloorTicks(int ticks)
    {
        if (!IsRunActive || IsFloorCleared)
            return;

        RemainingFloorTicks = Math.Clamp(RemainingFloorTicks + ticks, 0, MaxFloorTicks + 30 * 60);
    }

    public static void EnterTowerFromEntrance(Player player)
    {
        _activeSanctumModifiers.Clear();
        _openedChests.Clear();
        _usedSanctums.Clear();
        _pendingOverdueExecution = false;

        PendingSubworldFloor = 1;
        CurrentFloorIndex = 1;

        if (IsInTowerSubworld)
            StartOrEnterFloor(1, rebuildGeometry: true);
        else
            SubworldSystem.Enter<CrimsonSpireSubworld>();
    }

    public static void AdvanceToNextFloor(Player player)
    {
        int nextFloor = CurrentFloorIndex + 1;
        if (nextFloor > TowerFloorRegistry.FloorCount)
        {
            EvacuatePlayerToEntrance(player);
            return;
        }

        PendingSubworldFloor = nextFloor;
        if (IsInTowerSubworld)
        {
            StartOrEnterFloor(nextFloor, rebuildGeometry: true);
            if (_activeFloorLayout != null)
                TeleportGroupOrPlayer(player, GetPlayerStandPosition(_activeFloorLayout.EntryTile, player));
        }
        else
        {
            SubworldSystem.Enter<CrimsonSpireSubworld>();
        }
    }

    public static void EvacuatePlayerToEntrance(Player player)
    {
        IsRunActive = false;
        ClearActiveFloorEntities();

        if (SubworldSystem.IsActive<CrimsonSpireSubworld>())
            SubworldSystem.Exit();
        else if (OutsideEntranceTile != Point.Zero)
            TeleportGroupOrPlayer(player, GetPlayerStandPosition(OutsideEntranceTile, player));
    }

    internal static void BuildSubworldFloorOnLoad(int width, int height)
    {
        int floorIdx = Math.Clamp(PendingSubworldFloor, 1, Math.Max(1, TowerFloorRegistry.FloorCount));
        TowerFloorProfile profile = TowerFloorRegistry.TryGet(floorIdx, out var p) && p != null
            ? p
            : TowerFloorRegistry.All[0];

        _activeFloorLayout = BuildFloorGeometryCore(width, height, floorIdx, profile);
        Main.spawnTileX = _activeFloorLayout.EntryTile.X;
        Main.spawnTileY = _activeFloorLayout.EntryTile.Y;
    }

    internal static void OnSubworldEntered(Player localPlayer)
    {
        _wasInTowerSubworld = true;
        StartOrEnterFloor(PendingSubworldFloor, rebuildGeometry: _activeFloorLayout == null);

        if (_activeFloorLayout != null && localPlayer is { active: true })
        {
            Vector2 standPos = GetPlayerStandPosition(_activeFloorLayout.EntryTile, localPlayer);
            localPlayer.position = standPos;
            localPlayer.velocity = Vector2.Zero;
            localPlayer.fallStart = (int)(standPos.Y / 16f);
        }
    }

    internal static void OnSubworldExited()
    {
        IsRunActive = false;
        IsFloorCleared = false;
        _activeFloorLayout = null;
        _initialWaveSpawned = false;
        AliveEnemiesCount = 0;
        TowerHazardEngine.Reset();
        ClearActiveFloorEntities();
    }

    public override void OnWorldUnload()
    {
        IsRunActive = false;
        IsFloorCleared = false;
        _activeFloorLayout = null;
        _trackedNpcIndices.Clear();
        _trackedNpcSet.Clear();
        _enemyHomeWorldY.Clear();
        _initialWaveSpawned = false;
        AliveEnemiesCount = 0;
        TowerHazardEngine.Reset();
        Main.tileSolid[ModContent.TileType<TowerGateSealTile>()] = true;
    }

    public static void StartOrEnterFloor(int floorIndex, bool rebuildGeometry = true)
    {
        if (!IsInTowerSubworld || TowerFloorRegistry.FloorCount == 0)
            return;

        _wasInTowerSubworld = true;
        int clamped = Math.Clamp(floorIndex, 1, TowerFloorRegistry.FloorCount);
        TowerFloorProfile profile = TowerFloorRegistry.TryGet(clamped, out var p) && p != null
            ? p
            : TowerFloorRegistry.All[0];

        CurrentFloorIndex = clamped;
        PendingSubworldFloor = clamped;
        IsRunActive = true;
        IsFloorCleared = false;
        CurrentWave = 1;
        TotalWavesOnFloor = profile.WaveCount + (profile.FloorBossNpcType.HasValue ? 1 : 0);
        AliveEnemiesCount = 0;
        _elapsedFloorTicks = 0;
        _initialWaveSpawned = false;

        Main.tileSolid[ModContent.TileType<TowerGateSealTile>()] = true;

        int maxTicks = (int)(profile.TimeLimitTicks * CurrentDifficulty.TimerMultiplier);
        for (int i = 0; i < _activeSanctumModifiers.Count; i++)
        {
            if (SanctumRegistry.TryGet(_activeSanctumModifiers[i], out var mod) && mod != null)
                mod.ModifyFloorTimer(ref maxTicks);
        }

        MaxFloorTicks = Math.Max(15 * 60, maxTicks);
        RemainingFloorTicks = MaxFloorTicks;

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            TowerHazardEngine.InitializeForFloor(profile, Main.rand);
            ClearActiveFloorEntities();
            if (rebuildGeometry || _activeFloorLayout == null)
            {
                _activeFloorLayout = BuildFloorGeometryCore(Main.maxTilesX, Main.maxTilesY, clamped, profile);
                SyncSubworldTilesToClients();
            }

            TowerFloorArchetype archetype = TowerArchetypeRegistry.GetOrDefault(profile.ArchetypeId);
            archetype.OnFloorEntered(_activeFloorLayout, profile);
            TowerNetHandler.SyncTowerState();
        }
    }

    private static TowerFloorLayoutData BuildFloorGeometryCore(int width, int height, int floorIndex, TowerFloorProfile profile)
    {
        int brickTile = ModContent.TileType<TowerMonolithTile>();
        int brickWall = ModContent.WallType<TowerMonolithWall>();

        // Опускаем верх башни до Y = 50 (ниже границы мира Y ~ 42), чтобы в хабе игрок никогда не упирался головой в потолок мира
        int left = 12;
        int right = width - 13;
        int top = 50;
        int bottom = Math.Max(top + 160, height - 48);

        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                if (!WorldGen.InWorld(x, y, 4))
                    continue;

                Tile t = Main.tile[x, y];
                t.ClearEverything();
                t.TileType = (ushort)brickTile;
                t.HasTile = true;
                t.WallType = (ushort)brickWall;
            }
        }

        // Хаб расположен на Y = 56..82, а боевой этаж начинается на 6 тайлов ниже (Y = 88)
        int hubTop = top + 6;
        int hubBottom = hubTop + 26;
        int combatTop = hubBottom + 6;
        Rectangle combatBounds = new(left, combatTop, right - left + 1, bottom - combatTop + 1);

        var layout = new TowerFloorLayoutData
        {
            FloorIndex = floorIndex,
            TileBounds = combatBounds
        };

        TowerFloorArchetype archetype = TowerArchetypeRegistry.GetOrDefault(profile.ArchetypeId);
        archetype.CarveFloorGeometry(layout, profile, Main.rand);

        if (!layout.HasCustomHub)
        {
            // Пробиваем 15-тайловую шахту подъёма из боевого зала сквозь перекрытие до пола верхнего хаба
            for (int y = hubBottom; y <= combatTop + 2; y++)
            {
                for (int gx = layout.ExitGateTile.X - 7; gx <= layout.ExitGateTile.X + 7; gx++)
                {
                    if (!WorldGen.InWorld(gx, y, 4))
                        continue;

                    Tile t = Main.tile[gx, y];
                    if (t.HasTile && t.TileType == ModContent.TileType<TowerGateSealTile>())
                        continue;

                    t.ClearTile();
                    t.WallType = (ushort)brickWall;
                }
            }

            CarveHubChamber(left, hubTop, right - left + 1, 26, brickWall, layout.ExitGateTile.X, layout);

            TowerInteriorProfile hubInterior = TowerInteriorRegistry.GetOrDefault(profile.InteriorProfileId);
            TowerMasonryTransformer.ApplyGothicMasonry(layout, hubInterior, Main.rand);
        }

        return layout;
    }

    private static void CarveHubChamber(
        int leftX,
        int topY,
        int width,
        int height,
        int wallType,
        int gateCenterX,
        TowerFloorLayoutData layout)
    {
        int innerLeft = Math.Max(leftX + 12, gateCenterX - 66);
        int innerRight = Math.Min(leftX + width - 12, gateCenterX + 66);
        int innerTop = topY;
        int innerBottom = topY + height; // Y = 82 — сам этот ряд остаётся твёрдым полом хаба!

        // Вырезаем полость хаба СТРОГО до innerBottom - 1, оставляя Y = innerBottom твёрдым полом
        for (int y = innerTop; y <= innerBottom - 1; y++)
        {
            for (int x = innerLeft; x <= innerRight; x++)
            {
                if (!WorldGen.InWorld(x, y, 4))
                    continue;

                Tile t = Main.tile[x, y];
                t.ClearTile();
                t.WallType = (ushort)wallType;
            }
        }

        // Украшаем хаб витражами, фресками и люстрами
        int midHubY = innerTop + height / 2;
        for (int wx = innerLeft + 24; wx <= innerRight - 24; wx += 18)
        {
            if (Math.Abs(wx - gateCenterX) <= 10)
                continue;

            for (int wy = midHubY - 5; wy <= midHubY + 3; wy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (WorldGen.InWorld(wx + dx, wy, 4))
                        Main.tile[wx + dx, wy].WallType = WallID.RedStainedGlass;
                }
            }
            WorldGen.PlaceObject(wx, innerTop, TileID.Chandeliers, mute: true, style: 29);
        }

        layout.HubSpawnTile = new Point(gateCenterX, innerBottom - 2);

        // Подиум и портал эвакуации слева (innerLeft + 14)
        int leftPortalX = innerLeft + 14;
        for (int px = leftPortalX - 3; px <= leftPortalX + 3; px++)
        {
            Tile pTile = Main.tile[px, innerBottom - 1];
            pTile.HasTile = true;
            pTile.TileType = (ushort)ModContent.TileType<TowerSolidCrackedTile>();
        }
        WorldGen.PlaceObject(leftPortalX, innerBottom - 2, ModContent.TileType<TowerEvacuatePortalTile>(), mute: true);
        layout.HubEvacuatePortalTile = new Point(leftPortalX, innerBottom - 3);

        // Подиум и портал подъёма на следующий этаж справа (innerRight - 14)
        int rightPortalX = innerRight - 14;
        for (int px = rightPortalX - 3; px <= rightPortalX + 3; px++)
        {
            Tile pTile = Main.tile[px, innerBottom - 1];
            pTile.HasTile = true;
            pTile.TileType = (ushort)ModContent.TileType<TowerSolidCrackedTile>();
        }
        WorldGen.PlaceObject(rightPortalX, innerBottom - 2, ModContent.TileType<TowerAscendPortalTile>(), mute: true);
        layout.HubAscendPortalTile = new Point(rightPortalX, innerBottom - 3);
    }

    private static void ClearActiveFloorEntities()
    {
        for (int i = 0; i < _trackedNpcIndices.Count; i++)
        {
            int idx = _trackedNpcIndices[i];
            if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active)
                Main.npc[idx].active = false;
        }
        _trackedNpcIndices.Clear();
        _trackedNpcSet.Clear();
        _enemyHomeWorldY.Clear();
        AliveEnemiesCount = 0;

        for (int i = 0; i < Main.maxItems; i++)
        {
            if (Main.item[i].active)
                Main.item[i].TurnToAir();
        }
    }

    private static void SyncSubworldTilesToClients()
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        const int chunk = 32;
        for (int y = 10; y < Main.maxTilesY - 10; y += chunk)
        {
            for (int x = 10; x < Main.maxTilesX - 10; x += chunk)
            {
                int w = Math.Min(chunk, Main.maxTilesX - 10 - x);
                int h = Math.Min(chunk, Main.maxTilesY - 10 - y);
                NetMessage.SendTileSquare(-1, x, y, w, h);
            }
        }
    }

    public static void TryTriggerSanctumServer(int tileX, int tileY, int whoAmI)
    {
        Point key = new(tileX, tileY);
        if (_usedSanctums.Contains(key))
            return;

        _usedSanctums.Add(key);

        if (SanctumRegistry.Blessings.Count > 0)
        {
            var b = SanctumRegistry.Blessings[Main.rand.Next(SanctumRegistry.Blessings.Count)];
            GrantSanctumModifier(b.Name);
        }
        if (SanctumRegistry.Curses.Count > 0)
        {
            var c = SanctumRegistry.Curses[Main.rand.Next(SanctumRegistry.Curses.Count)];
            GrantSanctumModifier(c.Name);
        }

        if (Main.netMode == NetmodeID.Server)
            TowerNetHandler.SyncTowerState();
    }

    internal static void ApplyClientSyncState(
        bool active,
        int floorIdx,
        int remTicks,
        int maxTicks,
        int wave,
        bool cleared,
        List<string> syncedMods)
    {
        IsRunActive = active;
        CurrentFloorIndex = floorIdx;
        RemainingFloorTicks = remTicks;
        MaxFloorTicks = maxTicks;
        CurrentWave = wave;
        IsFloorCleared = cleared;

        Main.tileSolid[ModContent.TileType<TowerGateSealTile>()] = !IsFloorCleared;

        _activeSanctumModifiers.Clear();
        _activeSanctumModifiers.AddRange(syncedMods);
    }

    private static void TeleportGroupOrPlayer(Player initiator, Vector2 targetTopLeft)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            initiator.Teleport(targetTopLeft, TeleportationStyleID.DemonConch);
            initiator.velocity = Vector2.Zero;
            return;
        }

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player plr = Main.player[i];
            if (!plr.active || plr.dead)
                continue;

            plr.Teleport(targetTopLeft, TeleportationStyleID.DemonConch);
            plr.velocity = Vector2.Zero;
            RemoteClient.CheckSection(plr.whoAmI, targetTopLeft);
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, plr.whoAmI, targetTopLeft.X, targetTopLeft.Y, TeleportationStyleID.DemonConch);
        }
    }

    public override void PostUpdateWorld()
    {
        Main.tileSolid[ModContent.TileType<TowerGateSealTile>()] = !IsFloorCleared;

        if (!IsInTowerSubworld)
            return;

        Main.dayTime = false;
        Main.time = 16200.0;

        if (!IsRunActive && !IsFloorCleared && Main.netMode != NetmodeID.MultiplayerClient)
        {
            StartOrEnterFloor(PendingSubworldFloor, rebuildGeometry: _activeFloorLayout == null);
            if (_activeFloorLayout != null && Main.LocalPlayer is { active: true } lp)
            {
                Vector2 standPos = GetPlayerStandPosition(_activeFloorLayout.EntryTile, lp);
                lp.position = standPos;
                lp.velocity = Vector2.Zero;
            }
        }

        if (!IsRunActive || _activeFloorLayout == null)
            return;

        TowerFloorLayoutData layout = _activeFloorLayout;
        TowerFloorProfile profile = TowerFloorRegistry.TryGet(CurrentFloorIndex, out var p) && p != null
            ? p
            : TowerFloorRegistry.All[0];

        Player? activeCombatPlayer = null;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player plr = Main.player[i];
            if (!plr.active || plr.dead)
                continue;

            activeCombatPlayer = plr;
            break;
        }

        if (activeCombatPlayer == null)
            return;

        if (!_initialWaveSpawned && Main.netMode != NetmodeID.MultiplayerClient)
        {
            _initialWaveSpawned = true;
            SpawnFloorWave(layout, profile, CurrentWave, activeCombatPlayer);
            TowerNetHandler.SyncTowerState();
        }

        TowerFloorArchetype archetype = TowerArchetypeRegistry.GetOrDefault(profile.ArchetypeId);
        archetype.UpdateFloor(layout, profile, _elapsedFloorTicks);

        if (!IsFloorCleared)
        {
            _elapsedFloorTicks++;
            RemainingFloorTicks--;

            if (RemainingFloorTicks <= 0)
            {
                ExecuteTimerExpiration();
                return;
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
                UpdateWaveProgression(layout, profile, activeCombatPlayer);
            if (!Main.dedServ)
                TowerHazardEngine.UpdateHazards(layout, activeCombatPlayer);
        }
    }

    private static void UpdateWaveProgression(TowerFloorLayoutData layout, TowerFloorProfile profile, Player focusPlayer)
    {
        _trackedNpcSet.Clear();
        for (int i = _trackedNpcIndices.Count - 1; i >= 0; i--)
        {
            int idx = _trackedNpcIndices[i];
            if (idx < 0 || idx >= Main.maxNPCs || !Main.npc[idx].active)
            {
                _trackedNpcIndices.RemoveAt(i);
            }
            else
            {
                Main.npc[idx].timeLeft = 36000;
                _trackedNpcSet.Add(idx);
            }
        }

        AliveEnemiesCount = _trackedNpcIndices.Count;

        if (_trackedNpcIndices.Count > 0)
            return;

        if (CurrentWave < profile.WaveCount)
        {
            CurrentWave++;
            SpawnFloorWave(layout, profile, CurrentWave, focusPlayer);
            TowerNetHandler.SyncTowerState();
        }
        else if (profile.FloorBossNpcType is int bossType && CurrentWave == profile.WaveCount)
        {
            CurrentWave++;
            SpawnFloorBoss(layout, profile, bossType, focusPlayer);
            TowerNetHandler.SyncTowerState();
        }
        else
        {
            IsFloorCleared = true;
            Main.tileSolid[ModContent.TileType<TowerGateSealTile>()] = false;
            TowerHazardEngine.Reset();

            if (!Main.dedServ)
            {
                Vector2 gateWorld = layout.ExitGateTile.ToWorldCoordinates();
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.25f }, gateWorld);
                EffectDrawing.SpawnParallaxNeedleWave(gateWorld, 32, 10f, 22f, new Color(115, 235, 255), Color.White);
            }

            TowerNetHandler.SyncTowerState();
        }
        
    }

    private static void SpawnFloorWave(TowerFloorLayoutData layout, TowerFloorProfile profile, int wave, Player focusPlayer)
    {
        if (profile.EnemyPool.Count == 0)
            return;

        TowerDifficultyProfile diff = CurrentDifficulty;
        float worldScale = TowerWorldDifficultyScaler.GetWorldMobCountMultiplier();
        float totalMult = profile.MobDensityMultiplier * diff.MobDensityMultiplier * worldScale;

        int rawCount = (int)MathF.Round(profile.BaseMobsPerWave * totalMult);
        int effectiveCap = (int)MathF.Ceiling(profile.MaxConcurrentMobs * Math.Max(1f, worldScale));
        int totalToSpawn = Math.Clamp(rawCount, 30, Math.Clamp(effectiveCap, 30, 120));

        // Собираем все допустимые якоря по всей высоте этажа (строго выше MaxSpawnTileY)
        var validAnchors = new List<Point>(layout.SpawnAnchors.Count);
        for (int i = 0; i < layout.SpawnAnchors.Count; i++)
        {
            Point a = layout.SpawnAnchors[i];
            if (a.Y >= layout.MinSpawnTileY && a.Y <= layout.MaxSpawnTileY)
                validAnchors.Add(a);
        }

        // Сортируем якоря по высоте (сверху вниз), чтобы равномерно размазать мобов по всем ярусам башни
        validAnchors.Sort((a, b) => a.Y.CompareTo(b.Y));

        const int strataCount = 12;
        int minY = layout.MinSpawnTileY;
        int maxY = Math.Max(minY + 12, layout.MaxSpawnTileY);
        float stratumHeightTiles = (maxY - minY) / (float)strataCount;
        bool isHorizontalGallery = (maxY - minY) < 42 && validAnchors.Count > 0;

        if (isHorizontalGallery)
            validAnchors.Sort((a, b) => a.X.CompareTo(b.X));

        for (int i = 0; i < totalToSpawn; i++)
        {
            Vector2 spawnWorld;
            if (isHorizontalGallery)
            {
                // Равномерное распределение врагов вдоль всей горизонтальной галереи (в обход стартовой зоны игрока)
                int anchorIdx = (int)((i / (float)Math.Max(1, totalToSpawn)) * validAnchors.Count);
                anchorIdx = Math.Clamp(anchorIdx, 0, validAnchors.Count - 1);
                Point anchor = validAnchors[anchorIdx];
                float jitterX = Main.rand.NextFloat(-48f, 48f);
                spawnWorld = new Vector2(anchor.X * 16f + 8f + jitterX, anchor.Y * 16f);
            }
            else
            {
                int stratumIdx = i % strataCount;
                int bandTopTileY = minY + (int)(stratumIdx * stratumHeightTiles);
                int bandBottomTileY = Math.Min(maxY, minY + (int)((stratumIdx + 1) * stratumHeightTiles));
                spawnWorld = PickStratumSpawnPosition(validAnchors, bandTopTileY, bandBottomTileY, layout);
            }

            int npcType = PickEnemyFromPool(profile.EnemyPool, wave);

            int idx = NPC.NewNPC(new EntitySource_WorldEvent(), (int)spawnWorld.X, (int)spawnWorld.Y, npcType);
            if (idx < 0 || idx >= Main.maxNPCs)
                continue;

            NPC npc = Main.npc[idx];

            // Ставим наземных врагов ровно на ближайшую платформу или пол в пределах своей страты
            if (!npc.noGravity && !npc.noTileCollide)
            {
                Point startTile = npc.Bottom.ToTileCoordinates();
                for (int dy = 0; dy <= 10; dy++)
                {
                    int checkY = startTile.Y + dy;
                    if (checkY > layout.WalkableFloorY + 1 || !WorldGen.InWorld(startTile.X, checkY, 4))
                        break;

                    Tile t = Main.tile[startTile.X, checkY];
                    if (t.HasUnactuatedTile && (Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType]))
                    {
                        npc.Bottom = new Vector2(npc.Center.X, checkY * 16f);
                        break;
                    }
                }
            }

            npc.velocity = Vector2.Zero;
            npc.lifeMax = (int)(npc.lifeMax * profile.MobHealthMultiplier * diff.MobHealthMultiplier);
            npc.life = npc.lifeMax;
            npc.damage = (int)(npc.damage * profile.MobDamageMultiplier * diff.MobDamageMultiplier);
            npc.timeLeft = 36000;
            npc.target = focusPlayer.whoAmI;
            npc.FaceTarget();

            for (int m = 0; m < _activeSanctumModifiers.Count; m++)
            {
                if (SanctumRegistry.TryGet(_activeSanctumModifiers[m], out var mod) && mod != null)
                    mod.ModifySpawnedEnemy(npc);
            }

            npc.netUpdate = true;
            _trackedNpcIndices.Add(idx);
            _trackedNpcSet.Add(idx);
            _enemyHomeWorldY[idx] = npc.Center.Y;
        }
        

        AliveEnemiesCount = _trackedNpcIndices.Count;
    }

    private static Vector2 PickStratumSpawnPosition(
        IReadOnlyList<Point> sortedAnchors,
        int bandTopTileY,
        int bandBottomTileY,
        TowerFloorLayoutData layout)
    {
        int firstIdx = -1;
        int countInBand = 0;
        for (int i = 0; i < sortedAnchors.Count; i++)
        {
            int ay = sortedAnchors[i].Y;
            if (ay >= bandTopTileY && ay <= bandBottomTileY)
            {
                if (firstIdx < 0)
                    firstIdx = i;
                countInBand++;
            }
        }

        if (firstIdx >= 0 && countInBand > 0)
        {
            Point chosen = sortedAnchors[firstIdx + Main.rand.Next(countInBand)];
            float jitterX = Main.rand.NextFloat(-64f, 64f);
            Vector2 candidate = new(chosen.X * 16f + 8f + jitterX, chosen.Y * 16f);
            if (!Collision.SolidCollision(candidate - new Vector2(20f, 44f), 40, 44))
                return candidate;
        }

        int centerTileX = layout.TileBounds.Center.X;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            int tx = centerTileX + Main.rand.Next(-42, 43);
            int ty = Main.rand.Next(bandTopTileY, Math.Max(bandTopTileY + 1, bandBottomTileY + 1));
            Vector2 candidate = new(tx * 16f + 8f, ty * 16f);
            if (!Collision.SolidCollision(candidate - new Vector2(20f, 44f), 40, 44))
                return candidate;
        }

        return new Vector2(centerTileX * 16f + 8f, ((bandTopTileY + bandBottomTileY) / 2) * 16f);
    }
    private static Vector2 FindElevatedWaveSpawnPos(IReadOnlyList<Point> anchors, Vector2 playerCenter, TowerFloorLayoutData layout)
    {
        float maxAllowedWorldY = layout.MaxSpawnTileY * 16f;
        float minAllowedWorldY = layout.MinSpawnTileY * 16f;

        if (anchors.Count > 0)
        {
            Point a = anchors[Main.rand.Next(anchors.Count)];
            Vector2 candidate = new(a.X * 16f + 8f, Math.Clamp(a.Y * 16f, minAllowedWorldY, maxAllowedWorldY));
            if (!Collision.SolidCollision(candidate - new Vector2(20f, 44f), 40, 44))
                return candidate;
        }

        for (int attempt = 0; attempt < 28; attempt++)
        {
            float offsetX = Main.rand.NextFloat(-520f, 520f);
            float offsetY = Main.rand.NextFloat(-680f, -190f);
            Vector2 candidate = new(
                playerCenter.X + offsetX,
                Math.Clamp(playerCenter.Y + offsetY, minAllowedWorldY, maxAllowedWorldY)
            );

            Point tile = candidate.ToTileCoordinates();
            if (!layout.TileBounds.Contains(tile))
                continue;

            if (!Collision.SolidCollision(candidate - new Vector2(20f, 44f), 40, 44))
                return candidate;
        }

        return new Vector2(playerCenter.X, Math.Clamp(playerCenter.Y - 240f, minAllowedWorldY, maxAllowedWorldY));
    }

    private static void SpawnFloorBoss(TowerFloorLayoutData layout, TowerFloorProfile profile, int bossType, Player focusPlayer)
    {
        Vector2 spawnWorld = FindElevatedWaveSpawnPos(layout.SpawnAnchors, focusPlayer.Center, layout);
        int idx = NPC.NewNPC(new EntitySource_WorldEvent(), (int)spawnWorld.X, (int)spawnWorld.Y, bossType);
        if (idx < 0 || idx >= Main.maxNPCs)
            return;

        NPC boss = Main.npc[idx];
        TowerDifficultyProfile diff = CurrentDifficulty;
        boss.lifeMax = (int)(boss.lifeMax * profile.BossHealthMultiplier * diff.MobHealthMultiplier);
        boss.life = boss.lifeMax;
        boss.damage = (int)(boss.damage * profile.BossDamageMultiplier * diff.MobDamageMultiplier);
        boss.timeLeft = 36000;
        boss.target = focusPlayer.whoAmI;
        boss.netUpdate = true;
        _trackedNpcIndices.Add(idx);
        _trackedNpcSet.Add(idx);
        AliveEnemiesCount = _trackedNpcIndices.Count;
    }

    private static int PickEnemyFromPool(IReadOnlyList<TowerEnemyEntry> pool, int wave)
    {
        float total = 0f;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].MinWave <= wave)
                total += Math.Max(0.01f, pool[i].Weight);
        }

        float roll = Main.rand.NextFloat(0f, Math.Max(0.01f, total));
        float acc = 0f;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].MinWave > wave)
                continue;

            acc += Math.Max(0.01f, pool[i].Weight);
            if (roll <= acc)
                return pool[i].NpcType;
        }

        return pool[0].NpcType;
    }

    private static void ExecuteTimerExpiration()
    {
        IsRunActive = false;
        _pendingOverdueExecution = true;
        ClearActiveFloorEntities();

        if (SubworldSystem.IsActive<CrimsonSpireSubworld>())
            SubworldSystem.Exit();
    }

    internal static void HandleReturnToMainWorld(Player player)
    {
        if (IsInTowerSubworld)
            return;

        if (SubworldSystem.AnyActive<global::helluvia01.helluvia01>())
        {
            SubworldSystem.Exit();
            return;
        }

        if (_wasInTowerSubworld && OutsideEntranceTile != Point.Zero)
        {
            _wasInTowerSubworld = false;
            Vector2 standPos = GetPlayerStandPosition(OutsideEntranceTile, player);
            player.Teleport(standPos, TeleportationStyleID.DemonConch);
            player.velocity = Vector2.Zero;
        }

        if (_pendingOverdueExecution)
        {
            _pendingOverdueExecution = false;

            if (!Main.dedServ && Main.myPlayer == player.whoAmI)
            {
                ScreenPostProcessSystem.TriggerNuclearBw(player.Center, strength: 1.0f, contrast: 4.5f, flashBoost: 0.6f);
                ScreenPostProcessSystem.TriggerPixelSort(player.Center, strength: 0.9f);
                EffectDrawing.SpawnParallaxNeedleWave(player.Center, 36, 12f, 24f, new Color(240, 22, 54), Color.White);
            }

            var reason = PlayerDeathReason.ByCustomReason($"{player.name} was consumed by the Spire's overdue tithe.");
            player.KillMe(reason, player.statLifeMax2 * 10, 0);
        }
        else if (DebugSpawnAtEntranceOnEnter && !TowerMonumentBounds.IsEmpty && OutsideEntranceTile != Point.Zero)
        {
            Vector2 pos = GetPlayerStandPosition(OutsideEntranceTile, player);
            player.Teleport(pos, TeleportationStyleID.DemonConch);
        }
    }

    public static void GrantSanctumModifier(string modifierName)
    {
        if (!_activeSanctumModifiers.Contains(modifierName))
            _activeSanctumModifiers.Add(modifierName);
    }

    public static void TryOpenChestServer(int tileX, int tileY, int playerWhoAmI)
    {
        Point key = new(tileX, tileY);
        if (_openedChests.Contains(key))
            return;

        _openedChests.Add(key);
        TowerFloorProfile profile = TowerFloorRegistry.TryGet(CurrentFloorIndex, out var p) && p != null
            ? p
            : TowerFloorRegistry.All[0];

        var drops = TowerLootRegistry.RollChestLoot(profile.ChestLootTier, CurrentDifficulty.LootQuantityMultiplier, Main.rand);
        Vector2 worldPos = new(tileX * 16f + 8f, tileY * 16f);

        for (int i = 0; i < drops.Count; i++)
        {
            Item.NewItem(new EntitySource_TileInteraction(Main.player[playerWhoAmI], tileX, tileY), worldPos, drops[i].itemType, drops[i].stack);
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        Main.spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        // 1. Внешний монумент башни: грозовой вихрь, 5 парящих кристаллов на цепях, молнии и разлом входа
        if (!IsInTowerSubworld && OutsideEntranceTile != Point.Zero)
        {
            Point summit = SpireSummitTile != Point.Zero
                ? SpireSummitTile
                : new Point(OutsideEntranceTile.X, TowerMonumentBounds.Top + 10);

            TowerMonumentRenderer.DrawMonumentEffects(
                Main.spriteBatch,
                summit,
                OutsideEntranceTile,
                CrystalAnchorTiles
            );
        }

        // 2. Оверлей активного боевого этажа внутри subworld
        if (IsInTowerSubworld && IsRunActive && _activeFloorLayout != null)
    {
        TowerFloorProfile profile = TowerFloorRegistry.TryGet(CurrentFloorIndex, out var p) && p != null
            ? p
            : TowerFloorRegistry.All[0];

        TowerFloorVfxRenderer.DrawFloorVfx(Main.spriteBatch, _activeFloorLayout, profile);
        TowerArchetypeRegistry.GetOrDefault(profile.ArchetypeId).DrawFloorOverlay(Main.spriteBatch, _activeFloorLayout, profile);
        TowerFloorVfxRenderer.DrawHubPortals(Main.spriteBatch, _activeFloorLayout);
        TowerHazardEngine.DrawHazards(Main.spriteBatch);
    }

        Main.spriteBatch.End();
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (IsInTowerSubworld)
            return;

        tag["HasTower"] = !TowerMonumentBounds.IsEmpty;
        if (TowerMonumentBounds.IsEmpty)
            return;

        tag["Monument"] = new[] { TowerMonumentBounds.X, TowerMonumentBounds.Y, TowerMonumentBounds.Width, TowerMonumentBounds.Height };
        tag["Entrance"] = new[] { OutsideEntranceTile.X, OutsideEntranceTile.Y };
        tag["Summit"] = new[] { SpireSummitTile.X, SpireSummitTile.Y };

        int[] flatAnchors = new int[CrystalAnchorTiles.Length * 2];
        for (int i = 0; i < CrystalAnchorTiles.Length; i++)
        {
            flatAnchors[i * 2] = CrystalAnchorTiles[i].X;
            flatAnchors[i * 2 + 1] = CrystalAnchorTiles[i].Y;
        }
        tag["CrystalAnchors"] = flatAnchors;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        if (IsInTowerSubworld)
            return;

        _activeFloorLayout = null;
        _activeSanctumModifiers.Clear();
        _openedChests.Clear();
        _usedSanctums.Clear();
        IsRunActive = false;

        if (!tag.GetBool("HasTower"))
        {
            TowerMonumentBounds = Rectangle.Empty;
            CrystalAnchorTiles = Array.Empty<Point>();
            return;
        }

        int[] m = tag.GetIntArray("Monument");
        TowerMonumentBounds = new Rectangle(m[0], m[1], m[2], m[3]);

        int[] ent = tag.GetIntArray("Entrance");
        OutsideEntranceTile = new Point(ent[0], ent[1]);

        if (tag.ContainsKey("Summit"))
        {
            int[] sum = tag.GetIntArray("Summit");
            if (sum.Length >= 2)
                SpireSummitTile = new Point(sum[0], sum[1]);
        }

        if (tag.ContainsKey("CrystalAnchors"))
        {
            int[] flat = tag.GetIntArray("CrystalAnchors");
            Point[] parsed = new Point[flat.Length / 2];
            for (int i = 0; i < parsed.Length; i++)
                parsed[i] = new Point(flat[i * 2], flat[i * 2 + 1]);
            CrystalAnchorTiles = parsed;
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(!TowerMonumentBounds.IsEmpty);
        if (!TowerMonumentBounds.IsEmpty)
        {
            writer.Write(TowerMonumentBounds.X);
            writer.Write(TowerMonumentBounds.Y);
            writer.Write(TowerMonumentBounds.Width);
            writer.Write(TowerMonumentBounds.Height);
            writer.Write(OutsideEntranceTile.X);
            writer.Write(OutsideEntranceTile.Y);
            writer.Write(SpireSummitTile.X);
            writer.Write(SpireSummitTile.Y);
            writer.Write(CrystalAnchorTiles.Length);
            for (int i = 0; i < CrystalAnchorTiles.Length; i++)
            {
                writer.Write(CrystalAnchorTiles[i].X);
                writer.Write(CrystalAnchorTiles[i].Y);
            }
        }

        writer.Write(IsRunActive);
        writer.Write(CurrentFloorIndex);
        writer.Write(RemainingFloorTicks);
        writer.Write(MaxFloorTicks);
        writer.Write(CurrentWave);
        writer.Write(IsFloorCleared);
    }

    public override void NetReceive(BinaryReader reader)
    {
        bool hasTower = reader.ReadBoolean();
        if (hasTower)
        {
            TowerMonumentBounds = new Rectangle(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            OutsideEntranceTile = new Point(reader.ReadInt32(), reader.ReadInt32());
            SpireSummitTile = new Point(reader.ReadInt32(), reader.ReadInt32());
            int anchorCount = reader.ReadInt32();
            CrystalAnchorTiles = new Point[anchorCount];
            for (int i = 0; i < anchorCount; i++)
                CrystalAnchorTiles[i] = new Point(reader.ReadInt32(), reader.ReadInt32());
        }
        else
        {
            TowerMonumentBounds = Rectangle.Empty;
            CrystalAnchorTiles = Array.Empty<Point>();
        }

        IsRunActive = reader.ReadBoolean();
        CurrentFloorIndex = reader.ReadInt32();
        RemainingFloorTicks = reader.ReadInt32();
        MaxFloorTicks = reader.ReadInt32();
        CurrentWave = reader.ReadInt32();
        IsFloorCleared = reader.ReadBoolean();
    }

    #region Debug Helpers

    public static bool DebugSpawnAtEntranceOnEnter { get; set; } = false;

    internal static void DebugTeleportToEntrance(Player player)
    {
        if (SubworldSystem.IsActive<CrimsonSpireSubworld>())
        {
            SubworldSystem.Exit();
            return;
        }

        if (OutsideEntranceTile == Point.Zero)
            return;

        Vector2 standPos = GetPlayerStandPosition(OutsideEntranceTile, player);
        TeleportGroupOrPlayer(player, standPos);
    }

    internal static void DebugJumpToFloor(Player player, int floorIndex)
    {
        PendingSubworldFloor = floorIndex;
        if (IsInTowerSubworld)
        {
            StartOrEnterFloor(floorIndex, rebuildGeometry: true);
            if (_activeFloorLayout != null)
                TeleportGroupOrPlayer(player, GetPlayerStandPosition(_activeFloorLayout.EntryTile, player));
        }
        else
        {
            SubworldSystem.Enter<CrimsonSpireSubworld>();
        }
    }

    internal static void DebugForceClearFloor()
    {
        for (int i = 0; i < _trackedNpcIndices.Count; i++)
        {
            int idx = _trackedNpcIndices[i];
            if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active)
            {
                Main.npc[idx].life = 0;
                Main.npc[idx].active = false;
            }
        }
        _trackedNpcIndices.Clear();
        _trackedNpcSet.Clear();
        AliveEnemiesCount = 0;

        IsFloorCleared = true;
        Main.tileSolid[ModContent.TileType<TowerGateSealTile>()] = false;
        TowerHazardEngine.Reset();
        TowerNetHandler.SyncTowerState();
    }

    internal static void DebugSetRemainingSeconds(int seconds)
    {
        RemainingFloorTicks = Math.Max(1, seconds * 60);
        MaxFloorTicks = Math.Max(MaxFloorTicks, RemainingFloorTicks);
        TowerNetHandler.SyncTowerState();
    }

    internal static void DebugGrantRandomSanctum()
    {
        if (SanctumRegistry.Blessings.Count > 0)
        {
            var b = SanctumRegistry.Blessings[Main.rand.Next(SanctumRegistry.Blessings.Count)];
            GrantSanctumModifier(b.Name);
        }
        if (SanctumRegistry.Curses.Count > 0)
        {
            var c = SanctumRegistry.Curses[Main.rand.Next(SanctumRegistry.Curses.Count)];
            GrantSanctumModifier(c.Name);
        }
        TowerNetHandler.SyncTowerState();
    }

    #endregion
}

public sealed class TowerGlobalNPC : GlobalNPC
{
    public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        if (TowerRunSystem.IsInTowerSubworld)
            pool.Clear();
    }

    public override bool CheckActive(NPC npc)
    {
        if (TowerRunSystem.IsInTowerSubworld && TowerRunSystem.IsTrackedTowerEnemy(npc.whoAmI))
            return false;

        return base.CheckActive(npc);
    }

    public override void PostAI(NPC npc)
    {
        if (!TowerRunSystem.IsInTowerSubworld || !TowerRunSystem.IsTrackedTowerEnemy(npc.whoAmI))
            return;

        TowerFloorLayoutData? layout = TowerRunSystem.ActiveFloorLayout;
        if (layout != null)
        {
            float floorBottomWorldY = (layout.WalkableFloorY + 1) * 16f;
            if (npc.Bottom.Y > floorBottomWorldY)
            {
                npc.Bottom = new Vector2(npc.Center.X, floorBottomWorldY);
                if (npc.velocity.Y > 0f)
                    npc.velocity.Y = -1.5f;
            }
        }

        if (!npc.HasValidTarget)
            return;

        Player target = Main.player[npc.target];
        float verticalDist = Math.Abs(target.Center.Y - npc.Center.Y);
        bool isInjured = npc.life < npc.lifeMax;
        bool isFinalCleanup = TowerRunSystem.AliveEnemiesCount <= 6;

        // Если игрок ещё далеко снизу/сверху (больше 880 px), враг патрулирует свой ярус и не сваливается в одну кучу
        if (!isInjured && !isFinalCleanup && verticalDist > 880f && TowerRunSystem.TryGetEnemyHomeY(npc.whoAmI, out float homeY))
        {
            float dyHome = homeY - npc.Center.Y;
            if (npc.noGravity || npc.noTileCollide)
            {
                npc.velocity.Y = MathHelper.Clamp(dyHome * 0.03f, -2.5f, 2.5f);
                npc.velocity.X = MathF.Sin(Main.GlobalTimeWrappedHourly * 2f + npc.whoAmI) * 1.8f;
            }
            return;
        }

        // Когда игрок рядом — помогаем наземным мобам спускаться сквозь платформы за целью
        if (target.Bottom.Y > npc.Bottom.Y + 32f && npc.velocity.Y >= 0f)
        {
            Point bottomTile = npc.Bottom.ToTileCoordinates();
            if (WorldGen.InWorld(bottomTile.X, bottomTile.Y, 4) &&
                Main.tile[bottomTile.X, bottomTile.Y].HasTile &&
                Main.tileSolidTop[Main.tile[bottomTile.X, bottomTile.Y].TileType])
            {
                npc.position.Y += 4f;
            }
        }
    }
}

public sealed class TowerPlayer : ModPlayer
{
    public bool IsInTower => TowerRunSystem.IsInTowerSubworld;

    public override void OnEnterWorld()
    {
        TowerRunSystem.HandleReturnToMainWorld(Player);
    }

    public override void PostUpdateEquips()
    {
        if (!IsInTower)
            return;

        Player.chaosState = true;

        if (!Player.TryGetModPlayer(out PerkPlayer perkPlayer))
            return;

        IReadOnlyList<string> mods = TowerRunSystem.ActiveSanctumModifiers;
        for (int i = 0; i < mods.Count; i++)
        {
            if (SanctumRegistry.TryGet(mods[i], out var def) && def != null)
                def.ModifyPlayerStats(Player, perkPlayer);
        }
    }

    public override void PostUpdate()
    {
        if (!IsInTower && Main.myPlayer == Player.whoAmI && TowerRunSystem.OutsideEntranceTile != Point.Zero)
        {
            Vector2 portalCenter = TowerRunSystem.OutsideEntranceTile.ToWorldCoordinates() + new Vector2(8f, -12f);
            if (Vector2.DistanceSquared(portalCenter, Player.Center) <= 68f * 68f && Player.controlUp && Player.releaseUp)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.2f }, portalCenter);
                TowerNetHandler.RequestEnterTower(Player.whoAmI);
            }
            return;
        }
        // Внутри хаба после зачистки этажа — вход в порталы эвакуации или перехода на следующий этаж по клавише UP
        if (IsInTower && Main.myPlayer == Player.whoAmI && TowerRunSystem.IsFloorCleared &&
            TowerRunSystem.ActiveFloorLayout is { } activeLayout && Player.controlUp && Player.releaseUp)
        {
            if (activeLayout.HubEvacuatePortalTile != Point.Zero)
            {
                Vector2 exitCenter = activeLayout.HubEvacuatePortalTile.ToWorldCoordinates() + new Vector2(8f, -28f);
                if (Vector2.DistanceSquared(exitCenter, Player.Center) <= 78f * 78f)
                {
                    SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.25f }, exitCenter);
                    TowerRunSystem.EvacuatePlayerToEntrance(Player);
                    return;
                }
            }

            if (activeLayout.HubAscendPortalTile != Point.Zero)
            {
                Vector2 ascendCenter = activeLayout.HubAscendPortalTile.ToWorldCoordinates() + new Vector2(8f, -28f);
                if (Vector2.DistanceSquared(ascendCenter, Player.Center) <= 78f * 78f)
                {
                    SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.2f }, ascendCenter);
                    TowerRunSystem.AdvanceToNextFloor(Player);
                    return;
                }
            }
        }

        if (!IsInTower || Main.dedServ || Main.myPlayer != Player.whoAmI || !TowerRunSystem.IsRunActive)
            return;

        ScreenDistortionProfile distortion = TowerFloorRegistry.TryGet(TowerRunSystem.CurrentFloorIndex, out var profile) && profile != null
            ? profile.AmbientDistortion
            : ScreenDistortionProfile.None;

        IReadOnlyList<string> mods = TowerRunSystem.ActiveSanctumModifiers;
        for (int i = 0; i < mods.Count; i++)
        {
            if (SanctumRegistry.TryGet(mods[i], out var def) && def != null)
                def.ApplyDistortion(ref distortion);
        }

        if (!distortion.IsEmpty)
            distortion.SubmitTo(Player.MountedCenter);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!IsInTower || target.life > 0)
            return;

        IReadOnlyList<string> mods = TowerRunSystem.ActiveSanctumModifiers;
        for (int i = 0; i < mods.Count; i++)
        {
            if (SanctumRegistry.TryGet(mods[i], out var def) && def != null)
                def.OnEnemyKilled(target, Player);
        }
    }
}