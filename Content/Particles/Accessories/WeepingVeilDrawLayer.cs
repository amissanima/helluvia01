#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Particles.Accessories;

public sealed class WeepingVeilDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Wings);
    public override bool GetDefaultVisibility(PlayerDrawSet info) => !Main.dedServ && !info.headOnlyRender &&
        info.shadow == 0f && !info.drawPlayer.dead && !info.drawPlayer.invis &&
        info.drawPlayer.GetModPlayer<AccessoryPlayer>().GetVisual<WeepingVeilProfile>() != null;

    protected override void Draw(ref PlayerDrawSet info)
    {
        Player p = info.drawPlayer;
        var cfg = p.GetModPlayer<AccessoryPlayer>().GetVisual<WeepingVeilProfile>()?.Visual;
        var cloth = p.GetModPlayer<WeepingVeilPlayer>().Cloth;
        if (cfg == null || cloth == null || cloth.Points.Length < 2) return;
        Texture2D tex = EffectDrawing.Texture("helluvia01/Content/Particles/Accessories/WeepingVeil_Lace").Value;
        Vector2 offset = info.Position - p.position - Main.screenPosition;
        int n = cloth.Points.Length - 1;
        Color ambient = Lighting.GetColor((p.Center / 16f).ToPoint());
        Color tint = Color.Lerp(ambient, new Color(226, 237, 247), 0.42f);
        // Bottom-to-top overlap; local strip rotations follow the simulated spine.
        // DrawData only: no End/Begin, shader capture or render-target changes in the player draw pipeline.
        for (int i = n - 1; i >= 0; i--)
        {
            Vector2 a = cloth.Points[i], b = cloth.Points[i + 1];
            Vector2 delta = b - a;
            float dist = delta.Length();
            if (dist < 0.01f) continue;
            int y0 = i * tex.Height / n;
            int y1 = (i + 1) * tex.Height / n;
            if (y1 <= y0) continue;
            Rectangle slice = new(0, y0, tex.Width, y1 - y0);
            float fold = 0.92f + 0.08f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f - i * 0.31f);
            float angle = delta.ToRotation() - MathHelper.PiOver2;
            info.DrawDataCache.Add(new DrawData(tex, (a + b) * 0.5f + offset, slice,
                EffectDrawing.Surface(tint, cfg.Opacity), angle, new Vector2(slice.Width, slice.Height) * 0.5f,
                new Vector2(cfg.ClothWidth * fold / slice.Width, (dist + 0.28f) / slice.Height),
                SpriteEffects.None, 0));
        }
        // Tiny embroidered glints, at most three. No HUD or fullscreen glow.
        Texture2D glint = EffectDrawing.SoftSharpDiamond;
        float t = Main.GlobalTimeWrappedHourly;
        for (int i = 0; i < 3; i++)
        {
            int k = Math.Clamp((int)(n * (0.40f + i * 0.22f)), 1, n);
            float wave = MathF.Pow(MathF.Max(0f, MathF.Sin(t * 1.9f + i * 2.3f)), 9f);
            if (wave < 0.025f) continue;
            Vector2 normal = (cloth.Points[k] - cloth.Points[k - 1]).SafeNormalize(Vector2.UnitY).RotatedBy(MathHelper.PiOver2);
            Vector2 pos = cloth.Points[k] + offset + normal * ((i % 2 == 0 ? -1f : 1f) * cfg.ClothWidth * 0.25f);
            info.DrawDataCache.Add(new DrawData(glint, pos, null,
                EffectDrawing.Emission(new Color(240, 248, 255), wave * 0.38f), 0f,
                glint.Size() * 0.5f, new Vector2(3.2f / glint.Width, 6f / glint.Height), SpriteEffects.None, 0));
        }
    }
}
