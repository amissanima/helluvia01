using System.Collections.Generic;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.IO;
using Terraria.WorldBuilding;

namespace helluvia01.Content.Mechanics.HolyMountain;

public sealed class HolyMountainSubworld : Subworld
{
    public override int Width => HolyMountainLayout.Width;
    public override int Height => HolyMountainLayout.Height;
    public override bool ShouldSave => false;
    public override bool NoPlayerSaving => false;

    public override List<GenPass> Tasks => new()
    {
        new PassLegacy("Holy Mountain", Generate)
    };

    private static void Generate(GenerationProgress progress, GameConfiguration configuration)
    {
        progress.Message = "Raising the Holy Mountain...";
        Main.worldSurface = HeightForSurface;
        Main.rockLayer = HolyMountainLayout.Height - 5;
        HolyMountainWorldBuilder.Build();
    }

    private const int HeightForSurface = HolyMountainLayout.Height - 10;

    public override void OnEnter()
    {
        Player player = Main.LocalPlayer;
        if (player is { active: true })
        {
            player.position = new Microsoft.Xna.Framework.Vector2(
                HolyMountainLayout.Spawn.X * 16f + 8f - player.width / 2f,
                HolyMountainLayout.FloorY * 16f - player.height);
            player.velocity = Microsoft.Xna.Framework.Vector2.Zero;
            player.fallStart = (int)(player.position.Y / 16f);
        }
    }
}
