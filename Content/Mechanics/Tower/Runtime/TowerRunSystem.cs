#nullable enable
using System.Collections.Generic;
using System.IO;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Rendering;
using helluvia01.Content.Mechanics.Tower.Subworlds;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

public sealed class TowerRunSystem : ModSystem
{
    public const int HubHeightTiles = 28;

    private static bool _serverHadPlayers;
    private static TowerWorldData _world = TowerWorldData.Empty;
    internal static TowerRunState Run { get; } = new();
    private static TowerFloorState Floor => Run.Floor;

    public static string ActiveDifficultyId
    {
        get => Run.DifficultyId;
        set => Run.DifficultyId = value;
    }

    public static TowerDifficultyProfile CurrentDifficulty => Run.Difficulty;
    public static IReadOnlyList<string> ActiveSanctumModifiers => Run.Modifiers;
    public static int PendingSubworldFloor => Run.PendingFloor;
    public static int CurrentFloorIndex => Floor.Index;
    public static int RemainingFloorTicks => Floor.RemainingTicks;
    public static int MaxFloorTicks => Floor.MaxTicks;
    public static int CurrentWave => Floor.Wave;
    public static int TotalWavesOnFloor => Floor.SyncedTotalWaves ?? Floor.TotalWaves;
    public static int AliveEnemiesCount => Main.netMode == NetmodeID.MultiplayerClient
        ? Floor.SyncedEnemyCount : Floor.Enemies.Count;
    public static bool IsFloorCleared => Floor.Cleared;
    public static bool IsRunActive => Floor.Active;
    public static TowerFloorLayoutData? ActiveFloorLayout => Floor.Layout;

    public static Rectangle TowerMonumentBounds => _world.Bounds;
    public static Point OutsideEntranceTile => _world.Entrance;
    public static Point SpireSummitTile => _world.Summit;
    public static Point[] CrystalAnchorTiles => _world.CrystalAnchors;

    public static void RegisterGeneratedTower(Rectangle monumentBounds, Point entrance, Point summitTile, Point[] crystalAnchors) =>
        _world = new TowerWorldData(monumentBounds, entrance, summitTile, crystalAnchors);

    public static void RegisterGeneratedTower(Rectangle monumentBounds, Point entrance) =>
        RegisterGeneratedTower(monumentBounds, entrance, Point.Zero, System.Array.Empty<Point>());

    public static bool IsInTowerSubworld =>
        SubworldSystem.IsActive<CrimsonSpireSubworld>() &&
        Main.maxTilesX == CrimsonSpireSubworld.SpireWidth &&
        Main.maxTilesY == CrimsonSpireSubworld.SpireHeight;

    public static bool IsInsideTowerBounds(int tileX, int tileY) =>
        IsInTowerSubworld || (!TowerMonumentBounds.IsEmpty && TowerMonumentBounds.Contains(tileX, tileY));

    public static bool IsTrackedTowerEnemy(int npcWhoAmI) => Floor.Enemies.Contains(npcWhoAmI);

    public static Vector2 GetPlayerStandPosition(Point standTile, Player player) =>
        new(standTile.X * 16f + 8f - player.width * 0.5f, (standTile.Y + 1) * 16f - player.height);

    public static bool TryGetEnemyHomeY(int npcWhoAmI, out float homeWorldY) =>
        Floor.Enemies.TryGetHomeY(npcWhoAmI, out homeWorldY);

    public static void AddBonusFloorTicks(int ticks) => Floor.AddBonusTicks(ticks);
    public static void GrantSanctumModifier(string modifierName) => Run.GrantModifier(modifierName);

    public static void EnterTowerFromEntrance(Player player) => TowerTransitionController.Enter(player);
    public static void AdvanceToNextFloor(Player player) => TowerTransitionController.Advance(player);
    public static void EvacuatePlayerToEntrance(Player player) => TowerTransitionController.Evacuate(player);

    public static void TryOpenChestServer(int tileX, int tileY, int playerWhoAmI) =>
        TowerInteractionSystem.TryOpenChest(Run, new Point(tileX, tileY), playerWhoAmI);

    public static void TryTriggerSanctumServer(int tileX, int tileY, int whoAmI) =>
        TowerInteractionSystem.TryTriggerSanctum(Run, new Point(tileX, tileY), whoAmI);

    internal static void BuildSubworldFloorOnLoad(int width, int height) =>
        TowerFloorController.BuildOnLoad(Run, width, height);

    public static void StartOrEnterFloor(int floorIndex, bool rebuildGeometry = true) =>
        TowerFloorController.Start(Run, floorIndex, rebuildGeometry);

    internal static void OnSubworldEntered(Player localPlayer) =>
        TowerTransitionController.EnterPendingFloor(localPlayer);

    internal static void OnSubworldExited()
    {
        TowerFloorController.ClearEntities(Floor);
        ResetFloor();
    }

    public override void OnWorldUnload()
    {
        _serverHadPlayers = false;
        ResetFloor();
    }

    private static void ResetFloor()
    {
        Run.Floor = new TowerFloorState(CurrentFloorIndex);
        UpdateGate();
    }

    internal static void UpdateGate() =>
        Main.tileSolid[ModContent.TileType<TowerGateSealTile>()] = !IsFloorCleared;

    public override void PostUpdateWorld()
    {
        UpdateGate();
        if (!IsInTowerSubworld)
            return;

        Main.dayTime = false;
        Main.time = 16200.0;

        if (Main.netMode == NetmodeID.Server && !HasServerParticipants())
            return;

        if (Floor.Phase == TowerFloorPhase.Inactive && Main.netMode != NetmodeID.MultiplayerClient)
            TowerTransitionController.EnterPendingFloor(Main.LocalPlayer);

        TowerFloorController.Update(Run);
    }

    private static bool HasServerParticipants()
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            if (Main.player[i].active)
            {
                _serverHadPlayers = true;
                return true;
            }
        }

        // A subserver may stay alive after the last participant returns or disconnects.
        // Leave the initial, already-generated floor intact until the first player arrives.
        if (_serverHadPlayers)
        {
            _serverHadPlayers = false;
            TowerFloorController.ClearEntities(Floor);
            Run.Modifiers.Clear();
            Run.PendingFloor = 1;
            Run.Floor = new TowerFloorState(1);
            UpdateGate();
        }
        return false;
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || !IsInTowerSubworld || !Floor.Active || Floor.Cleared)
            return;

        // Only the server can expire the timer, advance waves and roll hazards.
        if (Floor.RemainingTicks > 0)
            Floor.RemainingTicks--;
        TowerHazardEngine.UpdateClientVisuals(Floor.Hazards);
    }

    public override void PostDrawTiles() => TowerRunRenderer.Draw();

    public override void SaveWorldData(TagCompound tag)
    {
        if (!IsInTowerSubworld)
            _world.Save(tag);
    }

    public override void LoadWorldData(TagCompound tag)
    {
        if (IsInTowerSubworld)
            return;

        Run.Floor = new TowerFloorState(CurrentFloorIndex);
        Run.Modifiers.Clear();
        _world = TowerWorldData.Load(tag);
    }

    public override void NetSend(BinaryWriter writer)
    {
        _world.Write(writer);
        TowerStateSnapshot.Write(writer, Run, includeLayout: true);
    }

    public override void NetReceive(BinaryReader reader)
    {
        _world = TowerWorldData.Read(reader);
        TowerStateSnapshot.Read(reader, Run);
        UpdateGate();
    }

    public static bool DebugSpawnAtEntranceOnEnter { get; set; }
}
