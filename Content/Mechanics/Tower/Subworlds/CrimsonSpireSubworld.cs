#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Runtime;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.IO;
using Terraria.WorldBuilding;

namespace helluvia01.Content.Mechanics.Tower.Subworlds;

public sealed class CrimsonSpireSubworld : Subworld
{
    public const int SpireWidth = 200;   // ~3200 px (более чем в 2 раза шире)
    public const int SpireHeight = 240;  // ~3840 px (более чем в 2 раза выше)

    public override int Width => SpireWidth;
    public override int Height => SpireHeight;
    public override bool ShouldSave => false;
    public override bool NoPlayerSaving => false;

    public override List<GenPass> Tasks => new()
    {
        new PassLegacy("Crimson Spire Chamber", GenerateSpireFloorPass)
    };

    private void GenerateSpireFloorPass(GenerationProgress progress, GameConfiguration configuration)
    {
        progress.Message = $"Manifesting Floor {TowerRunSystem.PendingSubworldFloor}...";

        Main.worldSurface = SpireHeight - 10;
        Main.rockLayer = SpireHeight - 5;

        TowerRunSystem.BuildSubworldFloorOnLoad(SpireWidth, SpireHeight);
    }

    public override void OnEnter()
    {
        TowerRunSystem.OnSubworldEntered(Main.LocalPlayer);
    }

    public override void OnExit()
    {
        TowerRunSystem.OnSubworldExited();
    }
}