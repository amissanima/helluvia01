#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Particles.Equipment;

/// <summary>Separate rear cloth layer. No whole-player texture replacement or batch interruption.</summary>
public sealed class MensCoatDrawLayer : PlayerDrawLayer
{
    private const string Root = "helluvia01/Content/Particles/Equipment/MensCoats/";
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Wings);
    public override bool GetDefaultVisibility(PlayerDrawSet info) => !Main.dedServ && !Main.gameMenu &&
        !info.headOnlyRender && !info.drawPlayer.dead && !info.drawPlayer.invis && !info.drawPlayer.ghost &&
        MensCoatRegistry.Visible(info.drawPlayer) != null;

    protected override void Draw(ref PlayerDrawSet info)
    {
        Player p = info.drawPlayer;
        var state = p.GetModPlayer<MensCoatPlayer>();
        var profile = MensCoatRegistry.Visible(p);
        if (profile == null || !ReferenceEquals(profile, state.ActiveProfile) || state.Cloth is not { } cloth || cloth.Points.Length < 2) return;
        var cfg = profile.Cloth;
        Texture2D texture = EffectDrawing.Texture(Root + profile.Asset).Value;
        Vector2 offset = info.Position - p.position - Main.screenPosition;
        // Shoulder pin follows torso animation; distribute the correction only near the pin.
        Vector2 poseOffset = p.bodyPosition + new Vector2(0f, info.torsoOffset);
        float time = Main.GlobalTimeWrappedHourly;
        int n = cloth.Points.Length - 1;
        Color ambient = info.colorArmorBody;
        SpriteEffects flip = (info.playerEffect & SpriteEffects.FlipHorizontally);
        if (p.gravDir < 0f) flip ^= SpriteEffects.FlipHorizontally;
        for (int i = n - 1; i >= 0; i--)
        {
            float w0 = MathHelper.Clamp(1f - i / 5f, 0f, 1f);
            float w1 = MathHelper.Clamp(1f - (i + 1) / 5f, 0f, 1f);
            Vector2 a = cloth.Points[i] + poseOffset * w0, b = cloth.Points[i + 1] + poseOffset * w1, delta = b - a;
            float dist = delta.Length();
            if (dist < .001f) continue;
            int y0 = i * texture.Height / n, y1 = (i + 1) * texture.Height / n;
            if (y1 <= y0) continue;
            var rect = new Rectangle(0, y0, texture.Width, y1 - y0);
            Vector2 origin = new(rect.Width * .5f, rect.Height * .5f);
            float fold = (1f - .04f * MathF.Sin(time * 3f - i * .38f));
            Vector2 scale = new(cfg.ClothWidth * fold / texture.Width, (dist + .35f) / rect.Height);
            Vector2 center = (a + b) * .5f + offset;
            float rotation = delta.ToRotation() - MathHelper.PiOver2;
            float phase = profile.Pattern == ClothPattern.Aurora ? time - i * .17f : time - i * .09f;
            Vector3 tint = Vector3.Lerp(Vector3.One, profile.Material.At(phase, i % 3).ToVector3(), .14f);
            Vector4 rgba = ambient.ToVector4();
            Color fabric = new Color(new Vector4(rgba.X * tint.X, rgba.Y * tint.Y, rgba.Z * tint.Z, rgba.W));
            var clothDraw = new DrawData(texture, center, rect, fabric * cfg.Opacity, rotation, origin, scale, flip, 0) { shader = info.cBody };
            info.DrawDataCache.Add(clothDraw);
        }
    }
}
