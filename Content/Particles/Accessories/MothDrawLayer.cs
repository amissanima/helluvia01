#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Particles.Accessories;

public sealed class MothDrawLayer : PlayerDrawLayer
{
    private const string Root = "helluvia01/Content/Particles/Accessories/";
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);
    public override bool GetDefaultVisibility(PlayerDrawSet info) => !Main.dedServ && !info.headOnlyRender && info.shadow == 0f &&
        !info.drawPlayer.dead && !info.drawPlayer.invis &&
        info.drawPlayer.GetModPlayer<NocturnalSilkPlayer>().Moths != null;

    protected override void Draw(ref PlayerDrawSet info)
    {
        Player player = info.drawPlayer;
        var state = player.GetModPlayer<NocturnalSilkPlayer>();
        var profile = player.GetModPlayer<AccessoryPlayer>().GetVisual<NocturnalSilkProfile>();
        if (profile == null || state.Moths == null) return;
        Texture2D body = EffectDrawing.Texture(Root + "Moth_Body").Value;
        Texture2D fore = EffectDrawing.Texture(Root + "Moth_Forewing").Value;
        Texture2D hind = EffectDrawing.Texture(Root + "Moth_Hindwing").Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D dust = EffectDrawing.SoftSharpDiamond;
        var cfg = profile.Visual;
        float ready = state.VisualCooldown > 0 ? 0.32f : 1f;
        foreach (var moth in state.Moths)
        {
            Vector2 screen = moth.Position + info.Position - player.position - Main.screenPosition;
            Color light = Color.Lerp(Lighting.GetColor((moth.Position / 16f).ToPoint()), new Color(227, 236, 244), 0.50f);
            float night = Main.dayTime ? 0.55f : 1f;
            light = Color.Lerp(light, new Color(155, 162, 181), (1f - ready) * 0.20f);
            for (int j = moth.PollenFilled - 1; j >= 0; j--)
            {
                float fade = 1f - (j + 1f) / (moth.PollenFilled + 1f);
                Vector2 speck = moth.PollenAt(j) + info.Position - player.position - Main.screenPosition;
                // Widely spaced pearl dust, using existing cached procedural texture.
                info.DrawDataCache.Add(new DrawData(dust, speck, null,
                    EffectDrawing.Emission(new Color(210, 231, 242), cfg.DustIntensity * fade * fade * 0.52f),
                    0.45f + j * 0.17f, dust.Size() * 0.5f, 3f / dust.Width, SpriteEffects.None, 0));
            }
            float wingScale = cfg.WingSpan * 0.5f / fore.Width;
            float flutter = MathHelper.Lerp(0.5f + 0.5f * MathF.Cos(moth.Flap), 0.22f, moth.Rest);
            float glow = cfg.BloomIntensity * night * ready;
            info.DrawDataCache.Add(new DrawData(bloom, screen, null,
                EffectDrawing.Emission(new Color(179, 210, 230), glow), 0f, bloom.Size() * 0.5f,
                cfg.WingSpan * 1.30f / bloom.Width, SpriteEffects.None, 0));
            // Fixed roots on the body; wing X-scale is the projected width of a 3D flap.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 root = screen + new Vector2(side * 1.4f, 0.7f).RotatedBy(moth.Rotation);
                float backFlap = MathHelper.Lerp(0.5f + 0.5f * MathF.Cos(moth.Flap - 0.38f), 0.19f, moth.Rest);
                DrawWing(ref info, hind, root, side, moth.Rotation + side * (0.10f + 0.27f * (1f - backFlap)),
                    wingScale * 0.88f, backFlap, light, 0.90f, 0.20f);
                DrawWing(ref info, fore, root, side, moth.Rotation - side * (0.08f + 0.22f * (1f - flutter)),
                    wingScale, flutter, light, 1f, 0.62f);
            }
            info.DrawDataCache.Add(new DrawData(body, screen, null, light, moth.Rotation, body.Size() * 0.5f,
                cfg.WingSpan * 0.54f / body.Height, SpriteEffects.None, 0));
            // Tiny glints, not a persistent weapon trail; entirely cosmetic and no GPU state changes.
            if (moth.Diving)
            {
                float pulse = 0.55f + 0.45f * MathF.Abs(MathF.Sin(moth.Flap));
                info.DrawDataCache.Add(new DrawData(dust, screen, null,
                    EffectDrawing.Emission(new Color(231, 244, 255), cfg.DustIntensity * pulse), moth.Rotation,
                    dust.Size() * 0.5f, new Vector2(9f / dust.Width, 2.8f / dust.Height), SpriteEffects.None, 0));
            }
        }
    }

    private static void DrawWing(ref PlayerDrawSet info, Texture2D texture, Vector2 root, int side, float rotation,
        float scale, float flap, Color light, float opacity, float rootY)
    {
        float width = MathHelper.Lerp(0.13f, 1f, flap);
        float rootX = texture.Width * 0.06f;
        Vector2 origin = new(side == 1 ? rootX : texture.Width - rootX, texture.Height * rootY);
        info.DrawDataCache.Add(new DrawData(texture, root, null,
            EffectDrawing.Surface(light, opacity * MathHelper.Lerp(0.72f, 1f, flap)), rotation, origin,
            new Vector2(scale * width, scale), side == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0));
    }
}
