#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.Tower.Rendering;

internal static class TowerHazardRenderer
{
    internal static void Draw(SpriteBatch sb, TowerHazardState state)
    {
        if (state.Profiles.Count == 0)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D beam = EffectDrawing.SoftBeamRibbon;
        Vector2 playerScreen = Main.LocalPlayer.Center - Main.screenPosition;
        DrawFog(sb, state, time, bloom, playerScreen);
        DrawSeals(sb, state, time, bloom);
        DrawBlades(sb, state, bloom, beam);
        DrawRays(sb, state, time, beam);
        DrawWells(sb, state, time, bloom, beam);
    }

    private static void DrawFog(SpriteBatch sb, TowerHazardState state, float time, Texture2D bloom, Vector2 playerScreen)
    {
        // 1. Багровый объёмный туман (Weak / Medium / Strong)
        if (state.FogIntensity > 0.01f)
        {
            for (int layer = 0; layer < 5; layer++)
            {
                float ang = time * (0.18f + layer * 0.05f) + layer * 1.25f;
                Vector2 drift = new(MathF.Cos(ang) * 260f, MathF.Sin(ang * 0.8f) * 180f);
                Vector2 fogPos = playerScreen + drift;
                float scalePx = (780f + layer * 160f) * (0.75f + state.FogIntensity * 0.55f);

                sb.Draw(
                    bloom,
                    fogPos,
                    null,
                    new Color(14, 2, 6, (byte)(155 * state.FogIntensity)),
                    ang,
                    bloom.Size() * 0.5f,
                    scalePx / bloom.Width,
                    SpriteEffects.None,
                    0f
                );

                sb.Draw(
                    bloom,
                    fogPos - drift * 0.5f,
                    null,
                    EffectDrawing.Emission(state.FogPrimaryColor, 0.24f * state.FogIntensity),
                    -ang,
                    bloom.Size() * 0.5f,
                    (scalePx * 0.75f) / bloom.Width,
                    SpriteEffects.None,
                    0f
                );
            }

            var fogDistortion = new ScreenDistortionProfile(
                Desaturate: 0.14f * state.FogIntensity,
                EdgeDepth: 0.35f * state.FogIntensity,
                BlindspotIntensity: 0.42f * state.FogIntensity
            );
            fogDistortion.SubmitTo(Main.LocalPlayer.MountedCenter);
        }
    }

    private static void DrawSeals(SpriteBatch sb, TowerHazardState state, float time, Texture2D bloom)
    {
        // 2. Детонирующие через 3 секунды пентаграммы
        for (int i = 0; i < state.Seals.Count; i++)
        {
            DetonatingSealHazard seal = state.Seals[i];
            float progress = 1f - (seal.RemainingTicks / (float)Math.Max(1, seal.MaxTicks));
            Vector2 screenPos = seal.WorldCenter - Main.screenPosition;

            sb.Draw(
                bloom,
                screenPos,
                null,
                EffectDrawing.Emission(seal.PrimaryColor, 0.35f + 0.55f * progress),
                0f,
                bloom.Size() * 0.5f,
                (seal.RadiusPx * 2.2f) / bloom.Width,
                SpriteEffects.None,
                0f
            );

            // Внешнее кольцо опасной зоны + сжимающееся внутреннее кольцо таймера
            EffectDrawing.DrawDemonicHexSeal(
                sb,
                screenPos,
                radiusPx: seal.RadiusPx,
                rotation: time * 0.45f,
                intensity: 0.72f + 0.28f * progress,
                primaryColor: seal.PrimaryColor,
                accentColor: seal.AccentColor,
                blackOuterRing: false,
                includePentagram: false,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );

            EffectDrawing.DrawDemonicHexSeal(
                sb,
                screenPos,
                radiusPx: Math.Max(12f, seal.RadiusPx * (1f - progress)),
                rotation: -time * 0.75f,
                intensity: 0.95f,
                primaryColor: seal.AccentColor,
                accentColor: seal.CoreColor,
                blackOuterRing: false,
                includePentagram: false,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );
        }
    }

    private static void DrawBlades(SpriteBatch sb, TowerHazardState state, Texture2D bloom, Texture2D beam)
    {
        // 3. Вращающиеся призрачные мечи
        for (int i = 0; i < state.Blades.Count; i++)
        {
            PhantomBladeHazard blade = state.Blades[i];
            Vector2 screenPos = blade.WorldPos - Main.screenPosition;

            if (blade.State == BladePhase.Aim)
            {
                // Линия прицеливания перед рывком в игрока
                float aimRot = blade.DashDir.ToRotation();
                sb.Draw(
                    beam,
                    screenPos,
                    null,
                    EffectDrawing.Emission(blade.PrimaryColor, 0.55f),
                    aimRot,
                    new Vector2(0f, beam.Height * 0.5f),
                    new Vector2(720f / beam.Width, 6f / beam.Height),
                    SpriteEffects.None,
                    0f
                );
            }

            // Клинок + гарда + багровое свечение
            sb.Draw(
                bloom,
                screenPos,
                null,
                EffectDrawing.Emission(blade.PrimaryColor, 0.45f),
                0f,
                bloom.Size() * 0.5f,
                76f / bloom.Width,
                SpriteEffects.None,
                0f
            );

            sb.Draw(
                beam,
                screenPos,
                null,
                EffectDrawing.Emission(blade.PrimaryColor, 0.92f),
                blade.BladeRotation,
                beam.Size() * 0.5f,
                new Vector2(68f / beam.Width, 14f / beam.Height),
                SpriteEffects.None,
                0f
            );

            sb.Draw(
                beam,
                screenPos,
                null,
                EffectDrawing.Emission(blade.CoreColor, 0.98f),
                blade.BladeRotation,
                beam.Size() * 0.5f,
                new Vector2(56f / beam.Width, 5f / beam.Height),
                SpriteEffects.None,
                0f
            );

            // Гарда меча
            Vector2 hiltPos = screenPos - blade.BladeRotation.ToRotationVector2() * 18f;
            sb.Draw(
                beam,
                hiltPos,
                null,
                EffectDrawing.Emission(blade.AccentColor, 0.95f),
                blade.BladeRotation + MathHelper.PiOver2,
                beam.Size() * 0.5f,
                new Vector2(26f / beam.Width, 6f / beam.Height),
                SpriteEffects.None,
                0f
            );
        }
    }

    private static void DrawRays(SpriteBatch sb, TowerHazardState state, float time, Texture2D beam)
    {
        // 4. Полноэкранные объёмные лучи с прицеливанием
        for (int i = 0; i < state.Rays.Count; i++)
        {
            JudgementRayHazard ray = state.Rays[i];
            Vector2 startScreen = ray.OriginWorld - Main.screenPosition;
            Vector2 endScreen = ray.EndWorld - Main.screenPosition;
            Vector2 delta = endScreen - startScreen;
            float len = delta.Length();
            float rot = delta.ToRotation();
            Vector2 midScreen = (startScreen + endScreen) * 0.5f;

            if (ray.RemainingTicks > ray.FireTicks)
            {
                // Фаза телеграфа (прицеливание)
                float charge = 1f - ((ray.RemainingTicks - ray.FireTicks) / (float)Math.Max(1, ray.TelegraphTicks));
                sb.Draw(
                    beam,
                    midScreen,
                    null,
                    EffectDrawing.Emission(ray.PrimaryColor, 0.35f + 0.45f * charge),
                    rot,
                    beam.Size() * 0.5f,
                    new Vector2(len / beam.Width, (6f + 10f * charge) / beam.Height),
                    SpriteEffects.None,
                    0f
                );
            }
            else
            {
                // Фаза выстрела объёмного луча на весь экран
                float fade = ray.RemainingTicks / (float)Math.Max(1, ray.FireTicks);
                float width = ray.HalfWidthPx * 2.4f * (0.65f + 0.35f * fade);

                sb.Draw(
                    beam,
                    midScreen,
                    null,
                    EffectDrawing.Emission(ray.PrimaryColor, 0.85f * fade),
                    rot,
                    beam.Size() * 0.5f,
                    new Vector2(len / beam.Width, width / beam.Height),
                    SpriteEffects.None,
                    0f
                );

                sb.Draw(
                    beam,
                    midScreen,
                    null,
                    EffectDrawing.Emission(ray.CoreColor, 0.98f * fade),
                    rot,
                    beam.Size() * 0.5f,
                    new Vector2(len / beam.Width, (width * 0.32f) / beam.Height),
                    SpriteEffects.None,
                    0f
                );

                EffectDrawing.DrawUltraHDLightning(
                    sb,
                    startScreen,
                    endScreen,
                    seed: MathF.Floor(time * 24f) + i * 19f,
                    thicknessPx: 3.4f,
                    maxDisplacementPx: 24f,
                    opacity: 0.90f * fade,
                    darkShadowColor: new Color(16, 2, 6),
                    primaryGlowColor: ray.PrimaryColor,
                    coreColor: ray.CoreColor,
                    spawnBranches: true
                );
            }
        }
    }

    private static void DrawWells(SpriteBatch sb, TowerHazardState state, float time, Texture2D bloom, Texture2D beam)
    {
        // 5. Гравитационные разломы Бездны (glow + radialRays + warp)
        for (int i = 0; i < state.Wells.Count; i++)
        {
            GravityWellHazard well = state.Wells[i];
            Vector2 wellScreen = well.WorldCenter - Main.screenPosition;
            float pulse = 0.85f + 0.15f * MathF.Sin(time * 3.4f + i);

            sb.Draw(
                bloom,
                wellScreen,
                null,
                EffectDrawing.Emission(well.PrimaryColor, 0.58f * pulse),
                0f,
                bloom.Size() * 0.5f,
                240f / bloom.Width,
                SpriteEffects.None,
                0f
            );

            const int wellRays = 10;
            for (int r = 0; r < wellRays; r++)
            {
                float ang = -time * 0.85f + r * (MathHelper.TwoPi / wellRays);
                float len = 105f + 35f * MathF.Sin(time * 4.0f + r + i);
                sb.Draw(
                    beam,
                    wellScreen,
                    null,
                    EffectDrawing.Emission(well.AccentColor, 0.48f * pulse),
                    ang,
                    new Vector2(0f, beam.Height * 0.5f),
                    new Vector2(len / beam.Width, 14f / beam.Height),
                    SpriteEffects.None,
                    0f
                );
            }

            EffectDrawing.DrawDimensionalTear(
                worldCenter: well.WorldCenter,
                rotation: MathHelper.PiOver2 + MathF.Sin(time * 1.4f + i) * 0.1f,
                lengthPx: 112f,
                widthPx: 54f,
                openProgress: 0.95f,
                seed: 5.1f + i,
                abyssColor: new Color(6, 1, 10),
                nebulaColor: well.PrimaryColor,
                rimColor: well.AccentColor,
                intensity: 1.25f
            );

            float distSq = Vector2.DistanceSquared(well.WorldCenter, Main.LocalPlayer.Center);
            if (distSq < 520f * 520f)
            {
                float prox = 1f - MathF.Sqrt(distSq) / 520f;
                var wellWarp = new ScreenDistortionProfile(
                    EdgeDepth: 0.28f * prox,
                    BlindspotIntensity: 0.18f * prox
                );
                wellWarp.SubmitTo(well.WorldCenter);
            }
        }
    }
}
