#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;
namespace helluvia01.Content.Particles.Accessories;

public sealed class GlassHeartDrawLayer : PlayerDrawLayer
{
    private const string Root = "helluvia01/Content/Particles/Accessories/";
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);
    public override bool GetDefaultVisibility(PlayerDrawSet info) => !Main.dedServ && !info.headOnlyRender && info.shadow == 0f &&
        !info.drawPlayer.dead && !info.drawPlayer.invis &&
        info.drawPlayer.GetModPlayer<AccessoryPlayer>().GetVisual<GlassHeartProfile>() != null;

    protected override void Draw(ref PlayerDrawSet info)
    {
        Player p = info.drawPlayer;
        var cfg = p.GetModPlayer<AccessoryPlayer>().GetVisual<GlassHeartProfile>();
        if (cfg == null) return;
        var state = p.GetModPlayer<GlassHeartPlayer>();
        var v = cfg.Visual;
        float t = Main.GlobalTimeWrappedHourly;
        float pulse = Math.Clamp(state.ShardTicks / (float)Math.Max(1, v.ShardLifetime), 0f, 1f);
        float debt = Math.Clamp(state.Pending / (float)Math.Max(1, state.Capacity), 0f, 1f);
        bool warning = debt >= 0.8f || (state.Pending >= p.statLife && state.Pending > 0);
        float rotation = MathF.Sin(t * 1.8f) * 0.075f;
        float size = v.HeartSize * (1f + 0.09f * pulse);
        Vector2 pos = p.MountedCenter + info.Position - p.position - Main.screenPosition +
            new Vector2(-p.direction * v.HeartOffsetX, (v.HeartOffsetY + MathF.Sin(t * 2.4f) * v.BobAmplitude) * p.gravDir);
        Texture2D heart = EffectDrawing.Texture(Root + "GlassHeart_Crystal").Value;
        Texture2D cracks = EffectDrawing.Texture(Root + "GlassHeart_Cracks").Value;
        Texture2D shard = EffectDrawing.Texture(Root + "GlassHeart_Shard").Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D glint = EffectDrawing.SoftSharpDiamond;
        Color icy = warning ? new Color(236, 144, 163) : new Color(177, 220, 239);
        var light = Color.Lerp(Lighting.GetColor((p.Center / 16f).ToPoint()), new Color(238, 248, 255), 0.68f);
        if (state.Broken && state.Equipped)
        {
            // No hovering intact heart after shatter; fast shards have their own projectile renderer.
            if (pulse > 0f)
                info.DrawDataCache.Add(new DrawData(bloom, pos, null, EffectDrawing.Emission(icy, pulse * .32f),
                    0f, bloom.Size() * .5f, size * (2f - pulse) / bloom.Width, SpriteEffects.None, 0));
            return;
        }
        info.DrawDataCache.Add(new DrawData(bloom, pos, null,
            EffectDrawing.Emission(icy, v.BloomIntensity * (0.65f + 0.5f * pulse)), 0f,
            bloom.Size() * 0.5f, size * 1.65f / bloom.Width, SpriteEffects.None, 0));
        info.DrawDataCache.Add(new DrawData(heart, pos, null, light, rotation, heart.Size() * 0.5f,
            size / heart.Width, SpriteEffects.None, 0));
        if (state.Pending > 0)
        {
            int frame = Math.Clamp((int)(debt * 4f), 0, 3);
            int h = cracks.Height / 4;
            var rect = new Rectangle(0, frame * h, cracks.Width, h);
            info.DrawDataCache.Add(new DrawData(cracks, pos, rect, EffectDrawing.Surface(Color.White, 0.88f),
                rotation, new Vector2(rect.Width, rect.Height) * 0.5f, size / cracks.Width, SpriteEffects.None, 0));
            if (pulse > 0f)
            {
                float age = 1f - pulse;
                for (int i = 0; i < 3; i++)
                {
                    float angle = -0.5f + i * 2.15f + MathF.Sin(t * 0.3f);
                    Vector2 offset = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (size * (0.40f + age * 0.55f));
                    offset.Y += age * age * 8f * p.gravDir;
                    info.DrawDataCache.Add(new DrawData(shard, pos + offset, null,
                        EffectDrawing.Surface(light, pulse * pulse), angle + age * 1.4f, shard.Size() * 0.5f,
                        (3.5f + i * 0.5f) / shard.Width, SpriteEffects.None, 0));
                }
            }
        }
        float shine = MathF.Pow(MathF.Max(0f, MathF.Sin(t * 1.65f)), 12f);
        if (shine > 0.02f)
            info.DrawDataCache.Add(new DrawData(glint, pos + new Vector2(-size * 0.17f, -size * 0.24f), null,
                EffectDrawing.Emission(Color.White, 0.48f * shine), 0f, glint.Size() * 0.5f,
                new Vector2(8f / glint.Width, 2.2f / glint.Height), SpriteEffects.None, 0));
    }
}
