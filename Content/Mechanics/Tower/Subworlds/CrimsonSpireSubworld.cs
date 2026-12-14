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
    public const int SpireWidth = 360;   // ~5760 px (3 экрана в ширину)
    public const int SpireHeight = 440;  // ~7040 px (~6.5 экранов в высоту)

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