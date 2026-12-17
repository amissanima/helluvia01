#nullable enable
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Runtime;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using static helluvia01.Content.Mechanics.Tower.Runtime.TowerRunSystem;

namespace helluvia01.Content.Mechanics.Tower.Rendering;

internal static class TowerRunRenderer
{
    internal static void Draw()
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
        if (IsInTowerSubworld && IsRunActive && ActiveFloorLayout is { } layout)
        {
            var profile = Run.Floor.Profile;
            TowerFloorVfxRenderer.DrawFloorVfx(Main.spriteBatch, layout, profile);
            TowerArchetypeRegistry.GetOrDefault(profile.ArchetypeId).DrawFloorOverlay(Main.spriteBatch, layout, profile);
            TowerFloorVfxRenderer.DrawHubPortals(Main.spriteBatch, layout);
            TowerHazardEngine.DrawHazards(Main.spriteBatch);
        }

        Main.spriteBatch.End();
    }
}
