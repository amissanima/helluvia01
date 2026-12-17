#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Runtime;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

/// Отрисовывает непрерывные вертикальные колонны и балюстрады/перила платформ из GothicSet01/02
/// в слое задних стен (строго позади мебели, столов, ваз, ламп и игрока).
public sealed class TowerBackgroundColumnWallRenderer : GlobalWall
{
    public static readonly List<BackgroundColumnSpec> OverworldLobbyColumns = new();

    public override void PostDraw(int i, int j, int type, SpriteBatch spriteBatch)
    {
        if (TowerRunSystem.IsRunActive && TowerRunSystem.ActiveFloorLayout is { } layout)
        {
            if (layout.BackgroundColumns.Count > 0)
                DrawColumnSliceAt(i, j, spriteBatch, layout.BackgroundColumns);

            if (layout.BackgroundBalustrades.Count > 0)
                DrawBalustradeSliceAt(i, j, spriteBatch, layout.BackgroundBalustrades);

            return;
        }

        if (OverworldLobbyColumns.Count > 0)
        {
            DrawColumnSliceAt(i, j, spriteBatch, OverworldLobbyColumns);
        }
    }

    private static void DrawColumnSliceAt(int i, int j, SpriteBatch spriteBatch, List<BackgroundColumnSpec> columns)
    {
        for (int c = 0; c < columns.Count; c++)
        {
            BackgroundColumnSpec col = columns[c];
            int leftCol = col.CenterX - (col.Columns - 1) / 2;
            if (i < leftCol || i >= leftCol + col.Columns || j < col.TopTileY || j > col.BottomTileY)
                continue;

            if (!TextureAssets.Tile[col.TileType].IsLoaded)
                Main.instance.LoadTiles(col.TileType);

            int distFromBottom = col.BottomTileY - j;
            int rowInSegment = (col.Rows - 1) - (distFromBottom % col.Rows);
            int colInSegment = i - leftCol;

            Texture2D tex = TextureAssets.Tile[col.TileType].Value;
            Rectangle src = new(colInSegment * 18, rowInSegment * 18, 16, 16);

            Vector2 zero = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
            Vector2 drawPos = new Vector2(i * 16f, j * 16f) - Main.screenPosition + zero;
            Color light = Lighting.GetColor(i, j);

            spriteBatch.Draw(tex, drawPos, src, light, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
            return;
        }
    }

    private static void DrawBalustradeSliceAt(int i, int j, SpriteBatch spriteBatch, List<BackgroundBalustradeSpec> balustrades)
    {
        for (int b = 0; b < balustrades.Count; b++)
        {
            BackgroundBalustradeSpec rail = balustrades[b];
            if (i < rail.LeftTileX || i > rail.RightTileX || j < rail.TopTileY || j > rail.BottomTileY)
                continue;

            if (!TextureAssets.Tile[rail.TileType].IsLoaded)
                Main.instance.LoadTiles(rail.TileType);

            int rowInSegment = (rail.Rows - 1) - (rail.BottomTileY - j);

            int distFromLeft = i - rail.LeftTileX;
            int distFromRight = rail.RightTileX - i;
            int edgeDist = Math.Min(distFromLeft, distFromRight);
            int halfCols = (rail.Columns - 1) / 2;
            int colInSegment;

            if (edgeDist == 0)
            {
                colInSegment = distFromLeft == 0 ? 0 : rail.Columns - 1;
            }
            else if (rail.Columns <= 4)
            {
                colInSegment = 1 + ((edgeDist - 1) % Math.Max(1, rail.Columns - 2));
                if (distFromRight < distFromLeft)
                    colInSegment = (rail.Columns - 1) - colInSegment;
            }
            else
            {
                int innerSpan = Math.Max(1, halfCols);
                int innerIdx = 1 + ((edgeDist - 1) % innerSpan);
                colInSegment = distFromLeft <= distFromRight
                    ? Math.Min(innerIdx, rail.Columns - 2)
                    : Math.Max(1, (rail.Columns - 1) - innerIdx);
            }

            Texture2D tex = TextureAssets.Tile[rail.TileType].Value;
            Rectangle src = new(colInSegment * 18, rowInSegment * 18, 16, 16);

            Vector2 zero = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
            Vector2 drawPos = new Vector2(i * 16f, j * 16f) - Main.screenPosition + zero;
            Color light = Lighting.GetColor(i, j);

            spriteBatch.Draw(tex, drawPos, src, light, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
            return;
        }
    }
}
