#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Loot;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Sanctum;
using helluvia01.Content.Mechanics.Tower.Subworlds;
using helluvia01.Content.Particles;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SubworldLibrary;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

public sealed class TowerRunSystem : ModSystem
{
    public const int HubHeightTiles = 22;

    // --- Основные настраиваемые параметры башни ---
    public static string ActiveDifficultyId { get; set; } = "Standard";
    public static int CurrentFloorIndex { get; private set; } = 1;
    public static int PendingSubworldFloor { get; private set; } = 1;
    public static int RemainingFloorTicks { get; private set; }
    public static int MaxFloorTicks { get; private set; }
    public static int CurrentWave { get; private set; }
    public static bool IsFloorCleared { get; private set; }
    public static bool IsRunActive { get; private set; }

    /// Прямоугольник монолитной башни в основном мире (100% сплошной блок без комнат).
    public static Rectangle TowerMonumentBounds { get; private set; }
    public static Point OutsideEntranceTile { get; private set; }

    private static TowerFloorLayoutData? _activeFloorLayout;
    private static readonly List<string> _activeSanctumModifiers = new();
    private static readonly HashSet<Point> _openedChests = new();
    private static readonly HashSet<Point> _usedSanctums = new();
    private static readonly List<int> _trackedNpcIndices = new(48);

    private static int _elapsedFloorTicks;
    private static bool _pendingOverdueExecution;

    public static IReadOnlyList<string> ActiveSanctumModifiers => _activeSanctumModifiers;
    public static TowerDifficultyProfile CurrentDifficulty => TowerDifficultyRegistry.GetOrDefault(ActiveDifficultyId);
    public static bool IsInTowerSubworld => SubworldSystem.IsActive<CrimsonSpireSubworld>();

    public static bool IsInsideTowerBounds(int tileX, int tileY) =>
        IsInTowerSubworld || (!TowerMonumentBounds.IsEmpty && TowerMonumentBounds.Contains(tileX, tileY));

    /// Вычисляет верхний левый угол хитбокса игрока так, чтобы его ноги стояли ровно на полу под standTile.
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
            StartOrEnterFloor(1);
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
            StartOrEnterFloor(nextFloor);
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

        if (IsInTowerSubworld)
            SubworldSystem.Exit();
        else if (OutsideEntranceTile != Point.Zero)
            TeleportGroupOrPlayer(player, GetPlayerStandPosition(OutsideEntranceTile, player));
    }

    /// Вызывается из CrimsonSpireSubworld.Tasks при генерации subworld.
    internal static void BuildSubworldFloorOnLoad(int width, int height)
    {
        int floorIdx = Math.Clamp(PendingSubworldFloor, 1, Math.Max(1, TowerFloorRegistry.FloorCount));
        TowerFloorProfile profile = TowerFloorRegistry.TryGet(floorIdx, out var p) && p != null
            ? p
            : TowerFloorRegistry.All[0];

        _activeFloorLayout = BuildFloorGeometryInSubworld(width, height, floorIdx, profile);
        Main.spawnTileX = _activeFloorLayout.EntryTile.X;
        Main.spawnTileY = _activeFloorLayout.EntryTile.Y;
    }

    /// Вызывается из CrimsonSpireSubworld.OnEnter() после загрузки subworld.
    internal static void OnSubworldEntered(Player localPlayer)
    {
        StartOrEnterFloor(PendingSubworldFloor);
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
        _activeFloorLayout = null;
        ClearActiveFloorEntities();
    }

    public static void StartOrEnterFloor(int floorIndex)
    {
        if (!IsInTowerSubworld || TowerFloorRegistry.FloorCount == 0)
            return;

        int clamped = Math.Clamp(floorIndex, 1, TowerFloorRegistry.FloorCount);
        TowerFloorProfile profile = TowerFloorRegistry.TryGet(clamped, out var p) && p != null
            ? p
            : TowerFloorRegistry.All[0];

        CurrentFloorIndex = clamped;
        PendingSubworldFloor = clamped;
        IsRunActive = true;
        IsFloorCleared = false;
        CurrentWave = 1;
        _elapsedFloorTicks = 0;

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
            ClearActiveFloorEntities();
            _activeFloorLayout = BuildFloorGeometryInSubworld(Main.maxTilesX, Main.maxTilesY, clamped, profile);
            SyncSubworldTilesToClients();

            TowerFloorArchetype archetype = TowerArchetypeRegistry.GetOrDefault(profile.ArchetypeId);
            archetype.OnFloorEntered(_activeFloorLayout, profile);

            SpawnFloorWave(_activeFloorLayout, profile, CurrentWave);
            TowerNetHandler.SyncTowerState();
        }
    }

    private static TowerFloorLayoutData BuildFloorGeometryInSubworld(int width, int height, int floorIndex, TowerFloorProfile profile)
    {
        int brickTile = ModContent.TileType<TowerMonolithTile>();
        int brickWall = ModContent.WallType<TowerMonolithWall>();

        int left = 12;
        int right = width - 13;
        int top = 12;
        int bottom = height - 13;

        // 1. Заливаем весь контур subworld неразрушимым монолитом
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

        // 2. Верхняя часть — просторный Хаб, нижняя — огромный Боевой Этаж
        int hubTop = top + 6;
        int hubBottom = hubTop + HubHeightTiles;
        Rectangle combatBounds = new(left, hubBottom, right - left + 1, bottom - hubBottom + 1);

        var layout = new TowerFloorLayoutData
        {
            FloorIndex = floorIndex,
            TileBounds = combatBounds
        };

        TowerFloorArchetype archetype = TowerArchetypeRegistry.GetOrDefault(profile.ArchetypeId);
        archetype.CarveFloorGeometry(layout, profile, Main.rand);

        CarveHubChamber(left, hubTop, right - left + 1, HubHeightTiles, brickWall, out Point hubCenter);
        layout.HubSpawnTile = hubCenter;

        return layout;
    }

    private static void CarveHubChamber(int leftX, int topY, int width, int height, int wallType, out Point hubCenter)
    {
        int innerLeft = leftX + 8;
        int innerRight = leftX + width - 8;
        int innerTop = topY;
        int innerBottom = topY + height;

        for (int y = innerTop; y <= innerBottom; y++)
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

        int centerX = (innerLeft + innerRight) / 2;
        hubCenter = new Point(centerX, innerBottom - 2);

        WorldGen.PlaceObject(innerLeft + 6, innerBottom, ModContent.TileType<TowerEvacuatePortalTile>(), mute: true);
        WorldGen.PlaceObject(innerRight - 6, innerBottom, ModContent.TileType<TowerAscendPortalTile>(), mute: true);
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

        if (!IsInTowerSubworld || !IsRunActive || _activeFloorLayout == null)
            return;

        TowerFloorLayoutData layout = _activeFloorLayout;
        TowerFloorProfile profile = TowerFloorRegistry.TryGet(CurrentFloorIndex, out var p) && p != null
            ? p
            : TowerFloorRegistry.All[0];

        bool anyPlayerOnCombatFloor = false;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player plr = Main.player[i];
            if (!plr.active || plr.dead)
                continue;

            Point pt = plr.Center.ToTileCoordinates();
            if (layout.TileBounds.Contains(pt))
            {
                anyPlayerOnCombatFloor = true;
                break;
            }
        }

        if (!anyPlayerOnCombatFloor)
            return;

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
                UpdateWaveProgression(layout, profile);
        }
    }

    private static void UpdateWaveProgression(TowerFloorLayoutData layout, TowerFloorProfile profile)
    {
        for (int i = _trackedNpcIndices.Count - 1; i >= 0; i--)
        {
            int idx = _trackedNpcIndices[i];
            if (idx < 0 || idx >= Main.maxNPCs || !Main.npc[idx].active)
                _trackedNpcIndices.RemoveAt(i);
        }

        if (_trackedNpcIndices.Count > 0)
            return;

        if (CurrentWave < profile.WaveCount)
        {
            CurrentWave++;
            SpawnFloorWave(layout, profile, CurrentWave);
            TowerNetHandler.SyncTowerState();
        }
        else if (profile.FloorBossNpcType is int bossType && CurrentWave == profile.WaveCount)
        {
            CurrentWave++;
            SpawnFloorBoss(layout, profile, bossType);
            TowerNetHandler.SyncTowerState();
        }
        else
        {
            IsFloorCleared = true;
            Main.tileSolid[ModContent.TileType<TowerGateSealTile>()] = false;
            TowerNetHandler.SyncTowerState();
        }
    }

    private static void SpawnFloorWave(TowerFloorLayoutData layout, TowerFloorProfile profile, int wave)
    {
        if (profile.EnemyPool.Count == 0 || layout.SpawnAnchors.Count == 0)
            return;

        TowerDifficultyProfile diff = CurrentDifficulty;
        int count = Math.Clamp(
            (int)MathF.Round(profile.BaseMobsPerWave * profile.MobDensityMultiplier * diff.MobDensityMultiplier),
            1,
            profile.MaxConcurrentMobs
        );

        for (int i = 0; i < count; i++)
        {
            Point anchor = layout.SpawnAnchors[Main.rand.Next(layout.SpawnAnchors.Count)];
            int npcType = PickEnemyFromPool(profile.EnemyPool, wave);
            int idx = NPC.NewNPC(new EntitySource_WorldEvent(), anchor.X * 16, anchor.Y * 16, npcType);
            if (idx < 0 || idx >= Main.maxNPCs)
                continue;

            NPC npc = Main.npc[idx];
            npc.lifeMax = (int)(npc.lifeMax * profile.MobHealthMultiplier * diff.MobHealthMultiplier);
            npc.life = npc.lifeMax;
            npc.damage = (int)(npc.damage * profile.MobDamageMultiplier * diff.MobDamageMultiplier);

            for (int m = 0; m < _activeSanctumModifiers.Count; m++)
            {
                if (SanctumRegistry.TryGet(_activeSanctumModifiers[m], out var mod) && mod != null)
                    mod.ModifySpawnedEnemy(npc);
            }

            npc.netUpdate = true;
            _trackedNpcIndices.Add(idx);
        }
    }

    private static void SpawnFloorBoss(TowerFloorLayoutData layout, TowerFloorProfile profile, int bossType)
    {
        Point anchor = layout.SpawnAnchors[layout.SpawnAnchors.Count / 2];
        int idx = NPC.NewNPC(new EntitySource_WorldEvent(), anchor.X * 16, anchor.Y * 16, bossType);
        if (idx < 0 || idx >= Main.maxNPCs)
            return;

        NPC boss = Main.npc[idx];
        TowerDifficultyProfile diff = CurrentDifficulty;
        boss.lifeMax = (int)(boss.lifeMax * profile.BossHealthMultiplier * diff.MobHealthMultiplier);
        boss.life = boss.lifeMax;
        boss.damage = (int)(boss.damage * profile.BossDamageMultiplier * diff.MobDamageMultiplier);
        boss.netUpdate = true;
        _trackedNpcIndices.Add(idx);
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

        if (IsInTowerSubworld)
            SubworldSystem.Exit();
    }

    internal static void HandleReturnToMainWorld(Player player)
    {
        if (IsInTowerSubworld)
            return;

        if (_pendingOverdueExecution)
        {
            _pendingOverdueExecution = false;
            Vector2 standPos = OutsideEntranceTile != Point.Zero
                ? GetPlayerStandPosition(OutsideEntranceTile, player)
                : player.position;

            player.Teleport(standPos, TeleportationStyleID.DemonConch);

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

        // 1. Входной разлом у подножия башни (только в основном мире)
        if (!IsInTowerSubworld && OutsideEntranceTile != Point.Zero)
        {
            Vector2 portalCenter = OutsideEntranceTile.ToWorldCoordinates() + new Vector2(8f, -12f);
            if (Vector2.DistanceSquared(portalCenter, Main.LocalPlayer.Center) < 1600f * 1600f)
            {
                float time = Main.GlobalTimeWrappedHourly;

                EffectDrawing.DrawGodRayPillar(
                    worldBasePos: portalCenter + new Vector2(0f, 28f),
                    heightPx: 150f,
                    baseWidthPx: 54f,
                    spreadAngle: 0.25f,
                    darkColor: new Color(14, 2, 6),
                    primaryColor: new Color(235, 22, 54),
                    coreColor: new Color(255, 210, 220),
                    intensity: 0.85f
                );

                EffectDrawing.DrawDimensionalTear(
                    worldCenter: portalCenter,
                    rotation: MathHelper.PiOver2,
                    lengthPx: 76f,
                    widthPx: 38f,
                    openProgress: 0.92f + 0.08f * MathF.Sin(time * 3f),
                    seed: 7.4f,
                    abyssColor: new Color(6, 1, 10),
                    nebulaColor: new Color(175, 16, 46),
                    rimColor: new Color(255, 55, 85),
                    intensity: 1.15f
                );

                EffectDrawing.DrawDemonicHexSeal(
                    Main.spriteBatch,
                    portalCenter - Main.screenPosition,
                    radiusPx: 42f,
                    rotation: time * 0.45f,
                    intensity: 0.78f,
                    primaryColor: new Color(235, 28, 58),
                    accentColor: new Color(255, 200, 80),
                    blackOuterRing: false,
                    includePentagram: true,
                    transformMatrix: Main.GameViewMatrix.TransformationMatrix
                );

                if (Vector2.DistanceSquared(portalCenter, Main.LocalPlayer.Center) <= 68f * 68f)
                {
                    Terraria.UI.Chat.ChatManager.DrawColorCodedStringWithShadow(
                        Main.spriteBatch,
                        Terraria.GameContent.FontAssets.MouseText.Value,
                        "ENTER CRIMSON SPIRE [UP / RMB]",
                        portalCenter - Main.screenPosition + new Vector2(-108f, -64f),
                        new Color(255, 225, 195),
                        0f,
                        Vector2.Zero,
                        new Vector2(0.82f)
                    );
                }
            }
        }

        // 2. Оверлей активного боевого этажа внутри subworld
        if (IsInTowerSubworld && IsRunActive && _activeFloorLayout != null)
        {
            TowerFloorProfile profile = TowerFloorRegistry.TryGet(CurrentFloorIndex, out var p) && p != null
                ? p
                : TowerFloorRegistry.All[0];

            TowerArchetypeRegistry.GetOrDefault(profile.ArchetypeId).DrawFloorOverlay(Main.spriteBatch, _activeFloorLayout, profile);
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
            return;
        }

        int[] m = tag.GetIntArray("Monument");
        TowerMonumentBounds = new Rectangle(m[0], m[1], m[2], m[3]);

        int[] ent = tag.GetIntArray("Entrance");
        OutsideEntranceTile = new Point(ent[0], ent[1]);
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
        }
        else
        {
            TowerMonumentBounds = Rectangle.Empty;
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
        if (IsInTowerSubworld)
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
            StartOrEnterFloor(floorIndex);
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

        IsFloorCleared = true;
        Main.tileSolid[ModContent.TileType<TowerGateSealTile>()] = false;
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
                Terraria.Audio.SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.2f }, portalCenter);
                TowerNetHandler.RequestEnterTower(Player.whoAmI);
            }
            return;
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