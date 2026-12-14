#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Particles.Accessories;

internal static class MoonveilClothRenderer
{
    private const string Root = "helluvia01/Content/Particles/Accessories/";
    // Substitute the actual Back-slot draw entry, so vanilla controls visibility, dye and depth.
    internal static bool TryReplace(ref PlayerDrawSet info, DrawData original, int index)
    {
        if (Main.gameMenu || info.headOnlyRender) return false;
        Player p = info.drawPlayer;
        var profile = p.GetModPlayer<AccessoryPlayer>().GetVisual<MoonveilCloakProfile>();
        var cloth = p.GetModPlayer<MoonveilClothPlayer>().Cloth;
        if (profile == null || cloth == null || cloth.Points.Length < 2) return false;
        var cfg = profile.Cloth;
        Texture2D tex = EffectDrawing.Texture(Root + "MoonveilCloth").Value;
        Texture2D mask = EffectDrawing.Texture(Root + "MoonveilCloth_Mask").Value;
        Vector2 offset = info.Position - p.position - Main.screenPosition;
        Vector2 poseOffset = p.bodyPosition + new Vector2(0f, info.torsoOffset);
        int n = cloth.Points.Length - 1;
        var strips = new List<DrawData>(n * 2);
        float t = Main.GlobalTimeWrappedHourly;
        float alpha = original.color.A / 255f;
        // Preserve the cape's silhouette: same texture, segmented only along its length.
        // Draw bottom first so the overlap follows the pinned shoulder and hides seams.
        for (int i = n - 1; i >= 0; i--)
        {
            float w0 = MathHelper.Clamp(1f - i / 5f, 0f, 1f);
            float w1 = MathHelper.Clamp(1f - (i + 1) / 5f, 0f, 1f);
            Vector2 a = cloth.Points[i] + poseOffset * w0, b = cloth.Points[i + 1] + poseOffset * w1;
            Vector2 delta = b - a;
            float dist = delta.Length();
            if (dist < .001f) continue;
            int y0 = i * tex.Height / n, y1 = (i + 1) * tex.Height / n;
            if (y1 <= y0) continue;
            Rectangle rect = new(0, y0, tex.Width, y1 - y0);
            Vector2 origin = new(rect.Width * .5f, rect.Height * .5f);
            // Horizontal mirroring follows the original cape asset. Inverted gravity follows the spine.
            SpriteEffects flip = (original.effect & SpriteEffects.FlipHorizontally);
            if (p.gravDir < 0f) flip ^= SpriteEffects.FlipHorizontally;
            float angle = delta.ToRotation() - MathHelper.PiOver2;
            float fold = (1f - .045f * MathF.Sin(t * 3f - i * .38f));
            Vector2 scale = new(cfg.ClothWidth * fold / rect.Width, (dist + .35f) / rect.Height);
            Vector2 pos = (a + b) * .5f + offset;
            var strip = new DrawData(tex, pos, rect, original.color, angle, origin, scale, flip, 0) { shader = original.shader };
            strips.Add(strip);
            if (info.shadow == 0f && profile.Material is { } mat)
            {
                Color light = EffectDrawing.Emission(mat.At(t - i * .12f, 1), alpha * profile.EmbroideryEmission);
                strips.Add(new DrawData(mask, pos, rect, light, angle, origin, scale, flip, 0));
            }
        }
        if (strips.Count == 0) return false;
        info.DrawDataCache.RemoveAt(index);
        info.DrawDataCache.InsertRange(index, strips);
        return true;
    }
}
