#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    internal readonly record struct LegacyPerkImpactPreset(uint Duration, Color Dark, Color Rim, Color Core, bool Nova);

    internal static readonly LegacyPerkImpactPreset GlassShatterImpact = new(22,
        new Color(15, 31, 44), new Color(80, 202, 225), new Color(250, 225, 177), Nova: false);
    internal static readonly LegacyPerkImpactPreset UnbindingNovaImpact = new(29,
        new Color(49, 13, 85), new Color(218, 68, 192), new Color(255, 215, 135), Nova: true);

    internal static void DrawLegacyPerkImpact(SpriteBatch sb, Vector2 center, float radius, float angle,
        float age, in LegacyPerkImpactPreset preset, bool shader)
    {
        float tail = MathF.Pow(1f - age, 1.55f);
        float expansion = 1f - MathF.Pow(1f - age, 2.4f);
        if (preset.Nova)
        {
            // Damage is instantaneous. Start the rim on the actual hit radius; the inner rays are aftermath.
            // SoftShockwaveRing peaks at 84% of its texture radius.
            Vector2 hitDiameter = new(radius * 2f / 0.84f);
            Stamp(SoftShockwaveRing, center, hitDiameter, 0f, Surface(preset.Dark, 0.72f * tail));
            Stamp(SoftShockwaveRing, center, hitDiameter, 0f, Emission(preset.Rim, 0.68f * tail));
            Stamp(SoftShockwaveRing, center, new Vector2(radius * (0.65f + 1.28f * expansion)), 0f,
                Emission(preset.Core, 0.34f * tail));
            float rayDiameter = radius * (0.34f + 0.55f * expansion);
            if (shader)
                DrawSapphireRays(sb, center, rayDiameter, age * 1.7f, preset.Dark, preset.Rim, preset.Core,
                    intensity: 0.76f * tail, rayDensity: 0.62f, coreRadius: 0.23f);
            else
                Stamp(SapphireRayBurst, center, new Vector2(rayDiameter), age * 1.7f, Emission(preset.Rim, 0.58f * tail));
            return;
        }

        // Gold fracture at the hit, then cold shards separating along the incoming impulse.
        Texture2D shard = SoftDiamondShard;
        for (int i = 0; i < 6; i++)
        {
            float ray = angle + (i - 2.5f) * 0.54f;
            Vector2 at = center + ray.ToRotationVector2() * (radius * (0.10f + expansion * (0.62f + 0.07f * (i % 3))));
            float tilt = ray + MathHelper.PiOver2 + age * (i % 2 == 0 ? 0.85f : -0.85f);
            Stamp(shard, at, new Vector2(12f, 32f - 9f * age), tilt, Surface(preset.Dark, 0.7f * tail));
            Stamp(shard, at, new Vector2(6f, 26f), tilt, Emission(i is 2 or 3 ? preset.Core : preset.Rim, tail));
        }

        Vector2 face = new(44f + 23f * expansion, 72f + 18f * expansion);
        if (shader)
            DrawErosionDissolve(shard, center, null, Surface(preset.Rim, 0.64f * tail), angle + MathHelper.PiOver2,
                shard.Size() * 0.5f, face / shard.Size(), MathHelper.Lerp(0.13f, 0.89f, age),
                edgeColor: preset.Rim, coreColor: preset.Core, noiseScale: 10f);
        else
            Stamp(shard, center, face, angle + MathHelper.PiOver2, Emission(preset.Rim, 0.40f * tail));

        void Stamp(Texture2D texture, Vector2 at, Vector2 dimensions, float rotation, Color tint) =>
            sb.Draw(texture, at, null, tint, rotation, texture.Size() * 0.5f, dimensions / texture.Size(), SpriteEffects.None, 0f);
    }
}
