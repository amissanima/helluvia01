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
    private static void ThreadLine(SpriteBatch sb, Vector2 a, Vector2 b, Color color, float strength)
    {
        Vector2 d = b - a;
        if (d.LengthSquared() < 0.01f) return;
        sb.Draw(TextureAssets.MagicPixel.Value, a, new Rectangle(0,0,1,1),
            EffectDrawing.Emission(color, strength), d.ToRotation(), new Vector2(0,0.5f),
            new Vector2(d.Length(),1f), SpriteEffects.None, 0f);
    }

    private static void Ring(SpriteBatch sb, Vector2 center, float radius, float theta, int count, Color color, float alpha)
    {
        Vector2 prev = center + theta.ToRotationVector2() * radius;
        for (int i = 1; i <= count; i++)
        {
            Vector2 next = center + (theta + MathHelper.TwoPi * i / count).ToRotationVector2() * radius;
            ThreadLine(sb, prev, next, color, alpha);
            prev = next;
        }
    }

    private static void Glyph(SpriteBatch sb, Vector2 p, float angle, float size, float alpha, int kind)
    {
        Vector2 up = angle.ToRotationVector2() * size, side = new(-up.Y * 0.68f, up.X * 0.68f);
        ThreadLine(sb, p + up, p - side, Gold, alpha);
        ThreadLine(sb, p + up, p + side, Gold, alpha);
        if (kind % 3 == 0)
        {
            ThreadLine(sb, p - up, p - side, Ivory, alpha);
            ThreadLine(sb, p - up, p + side, Ivory, alpha);
        }
        else
        {
            ThreadLine(sb, p - side, p + side, Gold, alpha);
            ThreadLine(sb, p, p - up, Ivory, alpha);
            if (kind % 3 == 1)
                ThreadLine(sb, p - up * 0.6f - side * 0.55f, p - up * 0.6f + side * 0.55f, Gold, alpha);
        }
    }

    private static void DrawSeal(SpriteBatch sb, Vector2 center, Vector2 gem, float t, float near, float reveal)
    {
        float a = t * Spin, r = MathHelper.Lerp(SpriteHeight * 0.5f + 5f, Radius, reveal);
        Ring(sb, center, r, a, 64, Gold, 0.28f * near + 0.4f * reveal);
        for (int i = 0; i < 6; i++)
        {
            float angle = a + i * (MathHelper.Pi / 3f);
            Vector2 rune = center + angle.ToRotationVector2() * (r - 5);
            Glyph(sb, rune, angle, 3 + reveal, near * 0.68f, i);
            Bloom(sb, rune, Gold, 10, 10, near * 0.2f);
        }
        if (reveal < 0.01f) return;
        Ring(sb, center, r - 10, -a, 48, Ivory, reveal * 0.5f);
        Bloom(sb, center, Ruby, 100, 100, 0.15f * reveal);
        Vector2 hub = Vector2.Lerp(gem, center, reveal);
        for (int i = 0; i < Icons.Length; i++)
        {
            float angle = i * MathHelper.TwoPi / Icons.Length - a * 0.77f;
            Vector2 ray = angle.ToRotationVector2();
            Vector2 pos = hub + ray * (Orbit + 2 * MathF.Sin(t * 2 + i)) * reveal;
            Vector2 next = hub + (angle + (MathHelper.Pi / 3f)).ToRotationVector2()
                * (Orbit + 2 * MathF.Sin(t * 2 + (i+1)%Icons.Length)) * reveal;
            ThreadLine(sb, pos, next, Gold, reveal * 0.32f);
            ThreadLine(sb, center + ray * (r-10), center + (angle + 2 * (MathHelper.Pi / 3f)).ToRotationVector2() * (r-10), Gold, reveal * 0.35f);
            Bloom(sb, pos, Gold, 23, 23, reveal * 0.52f);
            int type = TinkerWandContentSystem.GetSpellItemType(Icons[i]);
            if (type <= 0) continue;
            Main.instance.LoadItem(type);
            Texture2D tex = TextureAssets.Item[type].Value;
            sb.Draw(tex, pos, null, Color.White * reveal, 0f, tex.Size() * 0.5f,
                0.5f * reveal, SpriteEffects.None, 0f);
        }
    }
}
