using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using helluvia01.Content.Particles;
using helluvia01.Content.Mechanics.TinkerWands.Systems;
using static helluvia01.Content.NPCs.Town.MinaVisualProfile;

namespace helluvia01.Content.NPCs.Town;

public sealed partial class MinaTheWitch
{
    private static void DrawEmbers(SpriteBatch sb, Vector2 foot, float t, float near)
    {
        for (int i = 0; i < 3; i++)
        {
            float wave = MathF.Sin(t * 2 + i * 2);
            Bloom(sb, foot + new Vector2(wave * 4, -2 - i * 1.7f), i == 0 ? Ruby : Gold,
                34 + 6 * wave, 5 + i, 0.11f + near * 0.07f);
        }
        for (int i = 0; i < 7; i++)
        {
            float f = (t * 0.43f + i * 0.618f) % 1f;
            float fade = MathF.Sin(f * MathHelper.Pi) * (0.54f + near * 0.26f);
            Vector2 p = foot + new Vector2(MathF.Sin(i * 19f + f * 2) * (9 + 7 * f), -3 - f * (15 + i * 3));
            Bloom(sb, p, Gold, 5, 6, fade * 0.55f);
            ThreadLine(sb, p, p - Vector2.UnitY * 1.4f, Gold, fade);
        }
    }
}
