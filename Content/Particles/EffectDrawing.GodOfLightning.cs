#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Mechanics;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle StormNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(18, 56, 132),
        MainColor = new Color(86, 206, 255),
        CoreColor = new Color(255, 255, 255),
        Lifetime = 20,
        Drag = 0.93f,
        StretchBySpeed = 5.2f
    };

    public static readonly ParticleSystemStyle StormStarParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(18, 58, 138),
        MainColor = new Color(96, 216, 255),
        CoreColor = new Color(255, 255, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.16f,
        BloomHalo = true,
        Lifetime = 24,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle StormOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(22, 66, 152),
        MainColor = new Color(76, 198, 255),
        CoreColor = Color.White,
        AlignToVelocity = false,
        Lifetime = 26,
        Drag = 0.94f
    };

    public static readonly ParticleSystemStyle StormRingParticle = new()
    {
        Shape = ParticleShape.ShockRing,
        DarkColor = new Color(18, 54, 136),
        MainColor = new Color(96, 218, 255),
        CoreColor = Color.White,
        AlignToVelocity = false,
        Lifetime = 18,
        Drag = 1.0f
    };

    private static readonly BurningShockwaveProfile GodOfLightningBlastWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = new Color(255, 255, 255),
        MidColor = new Color(92, 210, 255),
        TrailColor = new Color(36, 118, 255),
        StartRadiusPx = 24f,
        MaxRadiusPx = 640f,
        EdgeThicknessPx = 30f,
        TrailLengthPx = 225f,
        EdgeJaggednessPx = 32f,
        NoiseFrequency = 9.4f,
        TrailTurbulence = 0.78f,
        FlowSpeed = 4.6f,
        ExpandEasePower = 2.40f
    };

    /// <summary>
    /// Чистая люминесцентная БЕЛАЯ+ГОЛУБАЯ молния без каких-либо чёрных теней и тёмных обводок.
    /// </summary>
    public static void DrawPureWhiteStormLightning(
        SpriteBatch sb,
        Vector2 startScreen,
        Vector2 endScreen,
        int segments,
        float jagAmplitude,
        float thickness,
        Color outerGlowColor,
        float seed,
        bool withFork = true,
        float opacity = 1f)
    {
        Vector2 delta = endScreen - startScreen;
        float len = delta.Length();
        if (len < 3f || opacity <= 0.01f)
            return;

        Vector2 dir = delta / len;
        Vector2 perp = new(-dir.Y, dir.X);
        int segCount = Math.Clamp(segments, 2, 20);

        Color wideHalo = Emission(outerGlowColor, 0.62f * opacity);
        Color midCyan = Emission(new Color(165, 238, 255), 0.90f * opacity);
        Color pureCore = Emission(Color.White, 1.0f * opacity);

        Vector2 prev = startScreen;
        Vector2 forkOriginA = Vector2.Zero;
        Vector2 forkOriginB = Vector2.Zero;
        bool hasA = false, hasB = false;

        for (int i = 1; i <= segCount; i++)
        {
            float t = i / (float)segCount;
            float env = MathF.Sin(t * MathHelper.Pi);
            float jitter = (Hash01(seed + i * 21.3f) * 2f - 1f) * jagAmplitude * env;
            Vector2 next = i == segCount
                ? endScreen
                : Vector2.Lerp(startScreen, endScreen, t) + perp * jitter;

            float w = thickness * MathHelper.Lerp(1.12f, 0.42f, t);
            DrawBeamSegment(sb, prev, next, w * 3.1f + 3.2f, wideHalo);
            DrawBeamSegment(sb, prev, next, w * 1.75f + 1.4f, midCyan);
            DrawBeamSegment(sb, prev, next, w, pureCore);

            if (withFork && !hasA && i == Math.Max(1, segCount / 3))
            {
                forkOriginA = next;
                hasA = true;
            }
            if (withFork && !hasB && i == Math.Max(2, (segCount * 2) / 3))
            {
                forkOriginB = next;
                hasB = true;
            }

            prev = next;
        }

        if (withFork && hasA)
        {
            float sign = Hash01(seed + 71.3f) >= 0.5f ? 1f : -1f;
            float ang = dir.ToRotation() + sign * MathHelper.Lerp(0.36f, 0.95f, Hash01(seed + 83.1f));
            DrawPureWhiteStormLightning(sb, forkOriginA, forkOriginA + ang.ToRotationVector2() * (len * 0.48f),
                Math.Max(3, segCount / 2), jagAmplitude * 0.58f, thickness * 0.64f, outerGlowColor, seed + 149.2f, false, opacity * 0.88f);
        }

        if (withFork && hasB)
        {
            float sign = Hash01(seed + 91.7f) >= 0.5f ? -1f : 1f;
            float ang = dir.ToRotation() + sign * MathHelper.Lerp(0.30f, 0.88f, Hash01(seed + 109.5f));
            DrawPureWhiteStormLightning(sb, forkOriginB, forkOriginB + ang.ToRotationVector2() * (len * 0.36f),
                Math.Max(2, segCount / 2), jagAmplitude * 0.48f, thickness * 0.52f, outerGlowColor, seed + 211.7f, false, opacity * 0.78f);
        }
    }

    // =========================================================================
    // 0. ЖИВЫЕ АТМОСФЕРНЫЕ ЭФФЕКТЫ НА САМОМ ЛУКЕ (IDLE + HELD)
    // =========================================================================

    private static readonly uint[] _lastAmbientNeedleTick = new uint[Main.maxPlayers];

    public static void DrawBowAmbientOnWeapon(
        SpriteBatch sb,
        BowAmbientVfxKind kind,
        Vector2 bowWorldCenter,
        float bowRotation,
        float halfSpanPx,
        int playerDir,
        int playerIndex)
    {
        if (Main.dedServ || kind == BowAmbientVfxKind.None)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 centerScreen = bowWorldCenter - Main.screenPosition;
        // Ось вдоль дуги лука (перпендикулярна направлению выстрела!)
        Vector2 limbAxis = (bowRotation + MathHelper.PiOver2).ToRotationVector2();
        Vector2 aimAxis = bowRotation.ToRotationVector2();

        switch (kind)
        {
            case BowAmbientVfxKind.GodOfLightningSparks:
            {
                float snap = MathF.Floor(time * 18f);
                Color electricBlue = new(66, 192, 255);

                // 3 маленьких живых побега белой молнии, бегающих по плечам и тетиве лука
                for (int i = 0; i < 3; i++)
                {
                    float s = snap * 11.7f + i * 31.3f + playerIndex * 7f;
                    float u0 = Hash01(s + 1.3f) * 2f - 1f;
                    float u1 = Math.Clamp(u0 + (Hash01(s + 4.9f) * 2f - 1f) * 0.65f, -1f, 1f);
                    float arch0 = (1f - u0 * u0) * 10f * playerDir;
                    float arch1 = (1f - u1 * u1) * 10f * playerDir;

                    Vector2 a = centerScreen + limbAxis * (u0 * halfSpanPx) + aimAxis * arch0;
                    Vector2 b = centerScreen + limbAxis * (u1 * halfSpanPx) + aimAxis * arch1;
                    DrawPureWhiteStormLightning(sb, a, b, 4, 7.5f, 1.55f, electricBlue, s, withFork: i == 0, opacity: 0.90f);
                }

                // Небольшой искровой блик в кристалле-ядре
                float pulse = 0.72f + 0.28f * MathF.Sin(time * 14f);
                DrawSymmetricStar(sb, centerScreen + aimAxis * 5f, 22f * pulse, 3.2f * pulse, electricBlue, 0.82f);
                break;
            }

            case BowAmbientVfxKind.AbyssalNadirCrossFlares:
            {
                Color voidBlack = new(4, 0, 7);
                Color crimson = new(235, 18, 48);
                Color softCore = new(255, 196, 210);

                // 3 бегущих маленьких красных CrossFlare вдоль дуги и тетивы лука!
                for (int i = 0; i < 3; i++)
                {
                    float phase = (time * (1.35f + i * 0.35f) + i * 0.37f) % 1f;
                    float u = MathF.Sin(phase * MathHelper.TwoPi);
                    float arch = (1f - u * u) * 7f * playerDir;
                    Vector2 glintPos = centerScreen + limbAxis * (u * halfSpanPx * 0.92f) + aimAxis * arch;
                    float flashP = (phase * 2.1f) % 1f;
                    float alpha = MathF.Sin(flashP * MathHelper.Pi) * 0.92f;

                    if (alpha > 0.06f)
                    {
                        DrawSharpCrossFlare(
                            screenPos: glintPos,
                            forwardRotation: bowRotation + i * 0.45f,
                            progress: flashP * 0.65f,
                            maxLengthPx: 30f + i * 6f,
                            maxThicknessPx: 3.6f,
                            darkColor: voidBlack,
                            glowColor: crimson,
                            coreColor: softCore,
                            opacity: alpha,
                            crossRatio: 0.72f
                        );
                    }
                }

                // Периодические вылеты маленьких ЧЁРНЫХ ParallaxNeedle прямо с лука!
                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 9
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.85f, 0.85f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);

                    SpawnParallaxNeedleWave(
                        epicenterWorld: spawnWorld,
                        count: 2,
                        minSpeed: 5.5f,
                        maxSpeed: 13.5f,
                        glowColor: new Color(10, 0, 5),
                        coreColor: new Color(228, 16, 46),
                        drag: 0.88f,
                        minLife: 7,
                        maxLife: 13,
                        lengthScale: 0.56f
                    );
                }
                break;
            }

            case BowAmbientVfxKind.CaelumSanctumGrace:
            {
                Texture2D bloom = SoftBloomCircle;
                Color silver = new(198, 206, 222);
                float pulse = 0.82f + 0.18f * MathF.Sin(time * 4.5f);

                // Нежное мягкое рассеянное свечение без резких шипов
                sb.Draw(bloom, centerScreen, null, Emission(Color.White, 0.22f * pulse),
                    0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 9
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.88f, 0.88f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        SanctumMoteParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.7f, 0.7f), Main.rand.NextFloat(-1.8f, -0.4f)),
                        scaleMult: Main.rand.NextFloat(0.60f, 1.05f),
                        lifetimeOverride: Main.rand.Next(18, 30)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.UmbralEclipseDarkness:
            {
                Texture2D bloom = SoftBloomCircle;
                Color indigo = new(18, 30, 88);
                Color crimson = new(226, 20, 52);
                float pulse = 0.78f + 0.22f * MathF.Sin(time * 5.2f);

                sb.Draw(bloom, centerScreen, null, Surface(new Color(4, 2, 10), 0.52f * pulse),
                    0f, bloom.Size() * 0.5f, 52f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, centerScreen + aimAxis * 4f, null, Emission(crimson, 0.36f * pulse),
                    0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, centerScreen, null, Emission(indigo, 0.32f * pulse),
                    0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 10
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.85f, 0.85f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(3) ? ParticlePresets.CrimsonNeedle : UmbralDarkWispParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-1.4f, 0.4f)),
                        scaleMult: Main.rand.NextFloat(0.60f, 1.10f),
                        lifetimeOverride: Main.rand.Next(14, 24)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.TenebrisHarpoonAbyss:
            {
                Texture2D bloom = SoftBloomCircle;
                Color abyssCyan = new(78, 178, 255);
                float pulse = 0.78f + 0.22f * MathF.Sin(time * 5.8f);

                sb.Draw(bloom, centerScreen, null, Surface(new Color(4, 6, 16), 0.45f * pulse),
                    0f, bloom.Size() * 0.5f, 46f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, centerScreen + aimAxis * 4f, null, Emission(abyssCyan, 0.34f * pulse),
                    0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 11
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.85f, 0.85f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(2) ? TenebrisVoidWispParticle : StormNeedleParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-1.2f, 0.8f)),
                        scaleMult: Main.rand.NextFloat(0.55f, 0.95f),
                        lifetimeOverride: Main.rand.Next(12, 22)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.TartarusPyreEmbers:
            {
                Texture2D bloom = SoftBloomCircle;
                Color crimson = new(232, 24, 46);
                float pulse = 0.78f + 0.22f * MathF.Sin(time * 6.4f);

                sb.Draw(bloom, centerScreen, null, Surface(new Color(6, 1, 4), 0.45f * pulse),
                    0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, centerScreen + aimAxis * 4f, null, Emission(crimson, 0.36f * pulse),
                    0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 10
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.85f, 0.85f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(2) ? TartarusEmberParticle : UmbralDarkWispParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-2.6f, -0.8f)),
                        scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                        lifetimeOverride: Main.rand.Next(14, 24)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.EschatonSingularity:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D swirl = SoftVortexSwirl;
                Texture2D shock = SoftShockwaveRing;
                Color pitchBlack = new(4, 0, 5);
                Color crimson = new(245, 24, 54);
                Color solarGold = new(255, 206, 102);
                float pulse = 0.85f + 0.15f * MathF.Sin(time * 8.5f);

                // Миниатюрная живая сингулярность прямо в сердце арбалета Eschaton
                Vector2 corePos = centerScreen + aimAxis * 4f;
                sb.Draw(bloom, corePos, null, Surface(pitchBlack, 0.72f),
                    0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, corePos, null, Emission(crimson, 0.42f * pulse),
                    0f, bloom.Size() * 0.5f, 48f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(swirl, corePos, null, Emission(solarGold, 0.52f * pulse),
                    -time * 3.8f, swirl.Size() * 0.5f, 34f / swirl.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, corePos, null, Emission(solarGold, 0.68f * pulse),
                    bowRotation - 0.25f, shock.Size() * 0.5f, new Vector2(36f / shock.Width, 12f / shock.Height), SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 8
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.75f, 0.85f);
                    Vector2 spawnWorld = bowWorldCenter + aimAxis * (ru * 26f) + Main.rand.NextVector2Circular(12f, 12f);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(2) ? TartarusEmberParticle : UmbralDarkWispParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-2.2f, -0.4f)),
                        scaleMult: Main.rand.NextFloat(0.60f, 1.12f),
                        lifetimeOverride: Main.rand.Next(12, 22)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.StigmataBloodHeart:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D star = PointedStarRay;
                Color inkBlack = new(7, 1, 4);
                Color arterial = new(235, 20, 54);
                Color ivory = new(255, 238, 224);

                bool choirActive = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].TryGetModPlayer(out StigmataPlayer sp)
                    && sp.IsBloodChoirActive;

                // Живое сердцебиение реликвия-кристалла в клетке арбалета!
                float beat = EvaluateHeartbeatPulse(time, choirActive ? 2.5f : 1.55f);
                Vector2 heartPos = centerScreen + aimAxis * 4f;
                float haloD = (32f + 16f * beat) * (choirActive ? 1.25f : 1.0f);

                sb.Draw(bloom, heartPos, null, Surface(inkBlack, 0.58f),
                    0f, bloom.Size() * 0.5f, (haloD * 1.25f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, heartPos, null, Emission(arterial, 0.38f + 0.36f * beat),
                    0f, bloom.Size() * 0.5f, haloD / bloom.Width, SpriteEffects.None, 0f);

                if (beat > 0.25f)
                {
                    float g = (beat - 0.25f) / 1.0f;
                    sb.Draw(star, heartPos, null, Emission(ivory, 0.72f * g),
                        bowRotation, star.Size() * 0.5f, new Vector2((28f * g) / star.Width, 2.8f / star.Height), SpriteEffects.None, 0f);
                }

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= (choirActive ? 6u : 11u)
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    Vector2 spawnWorld = bowWorldCenter + aimAxis * Main.rand.NextFloat(-12f, 22f) + Main.rand.NextVector2Circular(10f, 10f);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(3) ? UmbralDarkWispParticle : StigmataBloodParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(0.4f, 1.9f)),
                        scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                        lifetimeOverride: Main.rand.Next(12, 22)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.NethermawEldritchEye:
            {
                Texture2D bloom = SoftBloomCircle;
                Color pitchBlack = new(5, 1, 5);
                Color fleshCrimson = new(215, 16, 42);
                float beat = EvaluateHeartbeatPulse(time, 1.35f);
                Vector2 eyePos = centerScreen + aimAxis * 4f;
                float haloD = 28f + 14f * beat;

                sb.Draw(bloom, eyePos, null, Surface(pitchBlack, 0.65f),
                    0f, bloom.Size() * 0.5f, (haloD * 1.35f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, eyePos, null, Emission(fleshCrimson, 0.34f + 0.34f * beat),
                    0f, bloom.Size() * 0.5f, haloD / bloom.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 12
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    Vector2 spawnWorld = bowWorldCenter + aimAxis * Main.rand.NextFloat(-6f, 26f) + Main.rand.NextVector2Circular(10f, 10f);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(2) ? NethermawIchorParticle : UmbralDarkWispParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(0.8f, 2.4f)),
                        scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                        lifetimeOverride: Main.rand.Next(14, 24)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.NullweaverVoidRift:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D swirl = SoftVortexSwirl;
                Color voidBlack = new(5, 0, 10);
                Color violet = new(168, 46, 245);
                Color crimson = new(235, 24, 68);

                bool tenthReady = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].TryGetModPlayer(out NullweaverPlayer nwp)
                    && nwp.NextShotIsCritDetonation;

                float pulse = 0.80f + 0.20f * MathF.Sin(time * (tenthReady ? 14f : 6.5f));
                Vector2 corePos = centerScreen + aimAxis * 8f;
                float d = (tenthReady ? 44f : 32f) * pulse;

                sb.Draw(bloom, corePos, null, Surface(voidBlack, 0.76f), 0f, bloom.Size() * 0.5f, (d * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(swirl, corePos, null, Emission(tenthReady ? crimson : violet, 0.72f * pulse), -time * (tenthReady ? 5.8f : 3.2f), swirl.Size() * 0.5f, d / swirl.Width, SpriteEffects.None, 0f);

                if (tenthReady)
                    DrawSymmetricStar(sb, corePos, 32f * pulse, 4.0f * pulse, crimson, 0.92f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 10
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.82f, 0.82f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        NullweaverVoidNeedleParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-1.6f, 0.6f)),
                        scaleMult: Main.rand.NextFloat(0.55f, 1.0f),
                        lifetimeOverride: Main.rand.Next(12, 20)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.PyroclastMagmaCore:
            {
                Texture2D bloom = SoftBloomCircle;
                Color magmaOrange = new(255, 118, 22);
                Color moltenGold = new(255, 224, 116);
                float pulse = 0.82f + 0.18f * MathF.Sin(time * 7.5f);
                Vector2 corePos = centerScreen + aimAxis * 6f;

                sb.Draw(bloom, corePos, null, Emission(magmaOrange, 0.44f * pulse), 0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, corePos, null, Emission(moltenGold, 0.32f * pulse), 0f, bloom.Size() * 0.5f, 22f / bloom.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 9
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    Vector2 spawnWorld = bowWorldCenter + aimAxis * Main.rand.NextFloat(-10f, 24f) + Main.rand.NextVector2Circular(10f, 10f);
                    ParticleSystem.Spawn(
                        TartarusEmberParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-2.6f, -0.8f)),
                        scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                        lifetimeOverride: Main.rand.Next(14, 24)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.GelspireGelVials:
            {
                Texture2D bloom = SoftBloomCircle;
                Color rubyGel = new(245, 42, 108);
                Color violetGel = new(176, 56, 255);
                float pulse = 0.80f + 0.20f * MathF.Sin(time * 5.8f);
                Vector2 vialCenter = centerScreen + aimAxis * 4f;

                sb.Draw(bloom, vialCenter + limbAxis * 5f, null, Emission(rubyGel, 0.34f * pulse), 0f, bloom.Size() * 0.5f, 26f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, vialCenter - limbAxis * 5f, null, Emission(violetGel, 0.34f * pulse), 0f, bloom.Size() * 0.5f, 26f / bloom.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 12
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    Vector2 spawnWorld = bowWorldCenter + aimAxis * Main.rand.NextFloat(-6f, 24f) + Main.rand.NextVector2Circular(9f, 9f);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool() ? GelspireRubyGelParticle : GelspireVioletGelParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-1.2f, 0.8f)),
                        scaleMult: Main.rand.NextFloat(0.50f, 0.92f),
                        lifetimeOverride: Main.rand.Next(14, 24)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.MainspringClockwork:
            {
                Texture2D bloom = SoftBloomCircle;
                Color electricCyan = new(72, 224, 255);
                Color brassGold = new(255, 206, 98);

                int stacks = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].TryGetModPlayer(out MainspringPlayer mp)
                    ? mp.SpringStacks
                    : 0;

                float pulse = 0.78f + 0.22f * MathF.Sin(time * (6.5f + stacks * 2.2f));
                Vector2 coilPos = centerScreen + aimAxis * 2f;
                float haloD = (28f + stacks * 5f) * pulse;

                sb.Draw(bloom, coilPos, null, Emission(electricCyan, (0.30f + stacks * 0.08f) * pulse), 0f, bloom.Size() * 0.5f, haloD / bloom.Width, SpriteEffects.None, 0f);
                if (stacks >= 3)
                    DrawSymmetricStar(sb, coilPos, (18f + stacks * 4f) * pulse, 2.8f, stacks >= 5 ? brassGold : electricCyan, 0.82f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= (stacks >= 3 ? 7u : 13u)
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    Vector2 spawnWorld = bowWorldCenter + aimAxis * Main.rand.NextFloat(-6f, 20f) + Main.rand.NextVector2Circular(8f, 8f);
                    ParticleSystem.Spawn(
                        StormNeedleParticle,
                        spawnWorld,
                        Main.rand.NextVector2Circular(2.2f, 2.2f),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.85f),
                        lifetimeOverride: Main.rand.Next(8, 15)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.DuskfangShadowMist:
            {
                Texture2D bloom = SoftBloomCircle;
                Color shadowIndigo = new(14, 18, 42);
                Color fangCyan = new(78, 212, 224);
                float pulse = 0.78f + 0.22f * MathF.Sin(time * 5.2f);
                Vector2 corePos = centerScreen + aimAxis * 4f;

                sb.Draw(bloom, corePos, null, Surface(shadowIndigo, 0.44f * pulse), 0f, bloom.Size() * 0.5f, 38f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, corePos, null, Emission(fangCyan, 0.30f * pulse), 0f, bloom.Size() * 0.5f, 26f / bloom.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 12
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.82f, 0.82f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        TenebrisVoidWispParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(-1.4f, 0.4f)),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.85f),
                        lifetimeOverride: Main.rand.Next(12, 20)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.SightbreakerOpticLens:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D star = PointedStarRay;
                Color amber = new(255, 162, 42);
                Color crimson = new(242, 48, 36);
                float pulse = 0.80f + 0.20f * MathF.Sin(time * 7.2f);
                Vector2 lensPos = centerScreen + aimAxis * 6f;

                sb.Draw(bloom, lensPos, null, Emission(amber, 0.36f * pulse), 0f, bloom.Size() * 0.5f, 30f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(star, lensPos, null, Emission(crimson, 0.55f * pulse), bowRotation, star.Size() * 0.5f, new Vector2(22f / star.Width, 2.2f / star.Height), SpriteEffects.None, 0f);
                sb.Draw(star, lensPos, null, Emission(amber, 0.55f * pulse), bowRotation + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(16f / star.Width, 2.0f / star.Height), SpriteEffects.None, 0f);
                break;
            }

            case BowAmbientVfxKind.SchismDualCross:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D star = PointedStarRay;
                bool isRed = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].TryGetModPlayer(out SchismStancePlayer ssp)
                    && ssp.IsRedStance;

                Color mainCol = isRed ? new Color(242, 24, 54) : new Color(215, 224, 242);
                Color coreCol = isRed ? new Color(255, 224, 176) : Color.White;
                float pulse = 0.78f + 0.22f * MathF.Sin(time * (isRed ? 10.5f : 5.5f));
                Vector2 corePos = centerScreen + aimAxis * 4f;

                sb.Draw(bloom, corePos, null, Surface(new Color(6, 2, 8), 0.64f), 0f, bloom.Size() * 0.5f, 38f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, corePos, null, Emission(mainCol, (isRed ? 0.44f : 0.30f) * pulse), 0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(star, corePos, null, Emission(coreCol, 0.72f * pulse), bowRotation, star.Size() * 0.5f, new Vector2(24f / star.Width, 2.6f / star.Height), SpriteEffects.None, 0f);
                sb.Draw(star, corePos, null, Emission(mainCol, 0.72f * pulse), bowRotation + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(18f / star.Width, 2.2f / star.Height), SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= (isRed ? 8u : 11u)
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    Vector2 spawnWorld = bowWorldCenter + aimAxis * Main.rand.NextFloat(-6f, 24f) + Main.rand.NextVector2Circular(10f, 10f);
                    ParticleSystem.Spawn(
                        isRed ? SchismCrimsonParticle : SchismObsidianParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(-2.0f, -0.4f)),
                        scaleMult: Main.rand.NextFloat(0.55f, 1.0f),
                        lifetimeOverride: Main.rand.Next(12, 22)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.VesperaMoonlightGlass:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D star = PointedStarRay;
                Color sapphire = new(74, 152, 255);
                Color moonIce = new(214, 240, 255);
                float pulse = 0.82f + 0.18f * MathF.Sin(time * 5.2f);
                Vector2 archPos = centerScreen + aimAxis * 2f;

                sb.Draw(bloom, archPos, null, Emission(sapphire, 0.36f * pulse), 0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(star, archPos, null, Emission(moonIce, 0.58f * pulse), bowRotation, star.Size() * 0.5f, new Vector2(22f / star.Width, 2.2f / star.Height), SpriteEffects.None, 0f);
                sb.Draw(star, archPos, null, Emission(sapphire, 0.58f * pulse), bowRotation + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(16f / star.Width, 2.0f / star.Height), SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 12
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    Vector2 spawnWorld = bowWorldCenter + aimAxis * Main.rand.NextFloat(-8f, 22f) + Main.rand.NextVector2Circular(10f, 10f);
                    ParticleSystem.Spawn(
                        VesperaMoonMoteParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(-1.6f, -0.3f)),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.88f),
                        lifetimeOverride: Main.rand.Next(14, 24)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.ChronoclaveTimeHourglass:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D shock = SoftShockwaveRing;
                bool stasisOn = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].TryGetModPlayer(out ChronoclavePlayer cpAmb)
                    && cpAmb.IsStasisMode;
                Color emerald = new(62, 238, 168);
                Color brassGold = new(255, 214, 118);
                Color activeCol = stasisOn ? brassGold : emerald;
                float pulse = 0.80f + 0.20f * MathF.Sin(time * (stasisOn ? 10.5f : 6.2f));
                Vector2 corePos = centerScreen + aimAxis * 3f;

                sb.Draw(bloom, corePos, null, Emission(activeCol, (stasisOn ? 0.52f : 0.34f) * pulse), 0f, bloom.Size() * 0.5f, (stasisOn ? 44f : 36f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, corePos, null, Emission(stasisOn ? emerald : brassGold, (stasisOn ? 0.72f : 0.42f) * pulse), time * (stasisOn ? -4.2f : 2.4f), shock.Size() * 0.5f, (stasisOn ? 30f : 24f) / shock.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 11
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    Vector2 spawnWorld = bowWorldCenter + aimAxis * Main.rand.NextFloat(-8f, 20f) + Main.rand.NextVector2Circular(10f, 10f);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(3) ? ChronoclaveGoldGearParticle : ChronoclaveEmeraldParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.7f, 0.7f), Main.rand.NextFloat(-1.4f, 0.4f)),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.85f),
                        lifetimeOverride: Main.rand.Next(14, 24)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.AphelionPulsarCore:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D shock = SoftShockwaveRing;
                Texture2D star = PointedStarRay;

                float spin01 = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].TryGetModPlayer(out AphelionPulsarPlayer app)
                    ? app.Spin01
                    : 0f;

                Color cyan = new(82, 234, 255);
                Color magenta = new(226, 78, 255);
                Color starGold = new(255, 226, 138);
                float rotSpeed = 4.5f + 14f * spin01;
                float pulse = 0.82f + 0.18f * MathF.Sin(time * rotSpeed);
                Vector2 corePos = centerScreen + aimAxis * 4f;

                sb.Draw(bloom, corePos, null, Emission(magenta, (0.28f + 0.24f * spin01) * pulse), 0f, bloom.Size() * 0.5f, (34f + 14f * spin01) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, corePos, null, Emission(cyan, (0.36f + 0.28f * spin01) * pulse), 0f, bloom.Size() * 0.5f, (26f + 10f * spin01) / bloom.Width, SpriteEffects.None, 0f);
                // Две наклонные вращающиеся орбиты Сатурна + полюсные мини-джеты пульсара!
                sb.Draw(shock, corePos, null, Emission(starGold, 0.55f + 0.35f * spin01), bowRotation + 0.42f, shock.Size() * 0.5f, new Vector2((28f + 10f * spin01) / shock.Width, 9f / shock.Height), SpriteEffects.None, 0f);
                sb.Draw(star, corePos, null, Emission(Color.White, 0.72f + 0.26f * spin01), time * rotSpeed * 0.5f, star.Size() * 0.5f, new Vector2((22f + 18f * spin01) / star.Width, 2.6f / star.Height), SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= (spin01 > 0.5f ? 7u : 11u)
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    Vector2 spawnWorld = bowWorldCenter + aimAxis * Main.rand.NextFloat(-6f, 26f) + Main.rand.NextVector2Circular(11f, 11f);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool() ? AphelionCyanStarParticle : AphelionMagentaParticle,
                        spawnWorld,
                        Main.rand.NextVector2Circular(2.0f, 2.0f),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.92f),
                        lifetimeOverride: Main.rand.Next(10, 18)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.EpitaphBloodClone:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D star = PointedStarRay;
                Color pitchBlack = new(6, 0, 5);
                Color arterial = new(238, 16, 48);
                Color boneCore = new(255, 214, 220);
                float beat = EvaluateHeartbeatPulse(time, 1.85f);
                Vector2 eyePos = centerScreen + aimAxis * 4f;

                sb.Draw(bloom, eyePos, null, Surface(pitchBlack, 0.72f), 0f, bloom.Size() * 0.5f, (38f + 10f * beat) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, eyePos, null, Emission(arterial, 0.44f + 0.34f * beat), 0f, bloom.Size() * 0.5f, (36f + 12f * beat) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(star, eyePos, null, Emission(boneCore, 0.78f), bowRotation, star.Size() * 0.5f, new Vector2((24f + 8f * beat) / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);
                sb.Draw(star, eyePos, null, Emission(arterial, 0.78f), bowRotation + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((18f + 6f * beat) / star.Width, 2.0f / star.Height), SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 9
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.85f, 0.85f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(2) ? EpitaphBloodAshParticle : UmbralDarkWispParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(-1.8f, -0.3f)),
                        scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                        lifetimeOverride: Main.rand.Next(12, 22)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.VerdantspireNatureGlow:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D star = PointedStarRay;
                bool loaded = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].HeldItem.ModItem is Items.Weapons.Verdantspire vsItem
                    && vsItem.IsPowershotStored;
                Color emerald = new(56, 232, 118);
                Color sunGold = new(245, 224, 96);
                float pulse = 0.80f + 0.20f * MathF.Sin(time * (loaded ? 11f : 5.2f));
                Vector2 corePos = centerScreen + aimAxis * 4f;

                sb.Draw(bloom, corePos, null, Emission(emerald, (loaded ? 0.56f : 0.34f) * pulse), 0f, bloom.Size() * 0.5f, (loaded ? 44f : 30f) / bloom.Width, SpriteEffects.None, 0f);
                if (loaded)
                {
                    sb.Draw(star, corePos, null, Emission(sunGold, 0.90f * pulse), bowRotation, star.Size() * 0.5f, new Vector2(34f / star.Width, 3.2f / star.Height), SpriteEffects.None, 0f);
                    sb.Draw(star, corePos, null, Emission(Color.White, 0.88f * pulse), bowRotation + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(24f / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);
                }

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= (loaded ? 7u : 13u)
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.85f, 0.85f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        loaded && Main.rand.NextBool(3) ? VerdantGoldPollenParticle : VerdantLeafParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(-1.6f, 0.4f)),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.92f),
                        lifetimeOverride: Main.rand.Next(14, 24)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.HarrowquillBloodHeart:
            {
                Texture2D bloom = SoftBloomCircle;
                Color pitchBlack = new(6, 0, 5);
                Color crimson = new(245, 22, 68);
                float beat = EvaluateHeartbeatPulse(time, 1.8f);
                Vector2 heartPos = centerScreen + aimAxis * 4f;

                sb.Draw(bloom, heartPos, null, Surface(pitchBlack, 0.65f), 0f, bloom.Size() * 0.5f, (34f + 10f * beat) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, heartPos, null, Emission(crimson, 0.42f + 0.34f * beat), 0f, bloom.Size() * 0.5f, (36f + 12f * beat) / bloom.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 11
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.82f, 0.82f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        HarrowquillBloodSparkParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(-1.5f, 0.5f)),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.88f),
                        lifetimeOverride: Main.rand.Next(12, 20)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.DreadwireShadowSpool:
            {
                Texture2D bloom = SoftBloomCircle;
                Color darkVoid = new(8, 2, 12);
                Color crimson = new(215, 22, 54);
                float pulse = 0.78f + 0.22f * MathF.Sin(time * 5.8f);
                Vector2 spoolPos = centerScreen + aimAxis * 2f;

                sb.Draw(bloom, spoolPos, null, Surface(darkVoid, 0.60f), 0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, spoolPos, null, Emission(crimson, 0.34f * pulse), 0f, bloom.Size() * 0.5f, 28f / bloom.Width, SpriteEffects.None, 0f);
                break;
            }

            case BowAmbientVfxKind.BlightcoilIchorVials:
            {
                Texture2D bloom = SoftBloomCircle;
                bool injected = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].TryGetModPlayer(out BlightcoilPlayer bp)
                    && bp.IsInjectionActive;
                Color darkClot = new(14, 1, 5);
                Color burgundy = new(215, 16, 44);
                float pulse = 0.76f + 0.24f * MathF.Sin(time * (injected ? 14f : 5.5f));
                Vector2 vialPos = centerScreen + aimAxis * 4f;

                sb.Draw(bloom, vialPos, null, Surface(darkClot, injected ? 0.78f : 0.48f), 0f, bloom.Size() * 0.5f, (injected ? 48f : 32f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, vialPos, null, Emission(burgundy, (injected ? 0.68f : 0.34f) * pulse), 0f, bloom.Size() * 0.5f, (injected ? 54f : 34f) / bloom.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= (injected ? 5u : 13u)
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    ParticleSystem.Spawn(
                        BlightcoilBloodDropParticle,
                        bowWorldCenter + Main.rand.NextVector2Circular(14f, 10f),
                        new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), Main.rand.NextFloat(0.4f, 2.2f)),
                        scaleMult: Main.rand.NextFloat(0.50f, injected ? 1.15f : 0.80f),
                        lifetimeOverride: Main.rand.Next(12, 20)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.VerdictHolyHalo:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D star = PointedStarRay;
                bool full5 = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].TryGetModPlayer(out VerdictPlayer vp)
                    && vp.HolyBoltCount >= 5;
                Color holyGold = new(255, 224, 118);
                float pulse = 0.82f + 0.18f * MathF.Sin(time * (full5 ? 9.5f : 4.8f));
                Vector2 haloPos = centerScreen + aimAxis * 2f;

                sb.Draw(bloom, haloPos, null, Emission(holyGold, (full5 ? 0.56f : 0.30f) * pulse), 0f, bloom.Size() * 0.5f, (full5 ? 44f : 30f) / bloom.Width, SpriteEffects.None, 0f);
                if (full5)
                {
                    sb.Draw(star, haloPos, null, Emission(Color.White, 0.90f * pulse), bowRotation, star.Size() * 0.5f, new Vector2(32f / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
                    sb.Draw(star, haloPos, null, Emission(holyGold, 0.85f * pulse), bowRotation + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(22f / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);
                }
                break;
            }

            case BowAmbientVfxKind.VoltstrideDynamoArcs:
            {
                Texture2D bloom = SoftBloomCircle;
                Color electricCyan = new(68, 218, 255);
                float pulse = 0.80f + 0.20f * MathF.Sin(time * 12f);
                Vector2 corePos = centerScreen + aimAxis * 2f;

                sb.Draw(bloom, corePos, null, Emission(electricCyan, 0.42f * pulse), 0f, bloom.Size() * 0.5f, 36f / bloom.Width, SpriteEffects.None, 0f);

                float snap = MathF.Floor(time * 20f);
                Vector2 pA = centerScreen + limbAxis * (halfSpanPx * 0.65f);
                Vector2 pB = centerScreen - limbAxis * (halfSpanPx * 0.65f);
                DrawPureWhiteStormLightning(sb, pA, pB, 4, 6.5f, 1.35f, electricCyan, snap * 7.3f + playerIndex * 11f, withFork: false, opacity: 0.72f);
                break;
            }

            case BowAmbientVfxKind.NocturneFireflyLantern:
            {
                Texture2D bloom = SoftBloomCircle;
                Color pitchDark = new(8, 0, 5);
                Color burgundy = new(196, 16, 46);
                float pulse = 0.78f + 0.22f * MathF.Sin(time * 5.6f);
                Vector2 lanternPos = centerScreen + aimAxis * 2f;

                sb.Draw(bloom, lanternPos, null, Surface(pitchDark, 0.72f), 0f, bloom.Size() * 0.5f, 40f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, lanternPos, null, Emission(burgundy, 0.46f * pulse), 0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 12
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    ParticleSystem.Spawn(
                        NocturneFireflyAshParticle,
                        bowWorldCenter + Main.rand.NextVector2Circular(12f, 12f),
                        new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-1.8f, -0.4f)),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.88f),
                        lifetimeOverride: Main.rand.Next(14, 24)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.OssiarchSoulRibcage:
            {
                Texture2D bloom = SoftBloomCircle;
                bool tethered = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].TryGetModPlayer(out OssiarchChainPlayer ocp)
                    && ocp.IsTethered;
                Color pitchBlack = new(6, 0, 5);
                Color crimson = new(235, 18, 52);
                Color ectoViolet = new(168, 42, 232);
                float pulse = 0.78f + 0.22f * MathF.Sin(time * (tethered ? 12f : 5.8f));
                Vector2 corePos = centerScreen + aimAxis * 2f;

                sb.Draw(bloom, corePos, null, Surface(pitchBlack, 0.72f), 0f, bloom.Size() * 0.5f, (tethered ? 46f : 34f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, corePos, null, Emission(crimson, (tethered ? 0.62f : 0.36f) * pulse), 0f, bloom.Size() * 0.5f, (tethered ? 50f : 36f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, corePos + aimAxis * 6f, null, Emission(ectoViolet, 0.34f * pulse), 0f, bloom.Size() * 0.5f, 26f / bloom.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= (tethered ? 6u : 12u)
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(3) ? OssiarchEctoSparkParticle : OssiarchBloodSparkParticle,
                        bowWorldCenter + Main.rand.NextVector2Circular(12f, 10f),
                        new Vector2(Main.rand.NextFloat(-1.0f, 1.0f), Main.rand.NextFloat(-2.0f, -0.4f)),
                        scaleMult: Main.rand.NextFloat(0.50f, 1.05f),
                        lifetimeOverride: Main.rand.Next(12, 22)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.BenedictionChoirSunburst:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D star = PointedStarRay;
                bool choirTriple = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].TryGetModPlayer(out BenedictionPlayer bp)
                    && (bp.IsFreezeActive || bp.HasAnyHymnActive);
                Color holyGold = new(255, 226, 122);
                Color stainedAzure = new(118, 214, 255);
                float pulse = 0.80f + 0.20f * MathF.Sin(time * (choirTriple ? 11f : 5.2f));
                Vector2 corePos = centerScreen + aimAxis * 4f;

                sb.Draw(bloom, corePos, null, Emission(holyGold, (choirTriple ? 0.62f : 0.38f) * pulse), 0f, bloom.Size() * 0.5f, (choirTriple ? 48f : 34f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(star, corePos, null, Emission(Color.White, (choirTriple ? 0.96f : 0.72f) * pulse), bowRotation, star.Size() * 0.5f, new Vector2((choirTriple ? 38f : 24f) / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
                sb.Draw(star, corePos, null, Emission(choirTriple ? stainedAzure : holyGold, 0.85f * pulse), bowRotation + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((choirTriple ? 28f : 18f) / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= (choirTriple ? 6u : 12u)
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.85f, 0.85f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(3) ? BenedictionAzureMoteParticle : BenedictionGoldMoteParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-1.8f, -0.3f)),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.95f),
                        lifetimeOverride: Main.rand.Next(14, 24)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.ArgentveilSilverFiligree:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D star = PointedStarRay;
                bool dashReady = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].TryGetModPlayer(out ArgentveilDashPlayer adp)
                    && adp.IsDashUnlocked;
                Color silver = new(216, 234, 255);
                Color iceBlue = new(138, 186, 248);
                float pulse = 0.80f + 0.20f * MathF.Sin(time * (dashReady ? 9.5f : 4.5f));
                Vector2 corePos = centerScreen + aimAxis * 4f;

                sb.Draw(bloom, corePos, null, Emission(iceBlue, (dashReady ? 0.52f : 0.26f) * pulse), 0f, bloom.Size() * 0.5f, (dashReady ? 42f : 28f) / bloom.Width, SpriteEffects.None, 0f);
                if (dashReady)
                {
                    sb.Draw(star, corePos, null, Emission(Color.White, 0.92f * pulse), bowRotation, star.Size() * 0.5f, new Vector2(34f / star.Width, 2.8f / star.Height), SpriteEffects.None, 0f);
                    sb.Draw(star, corePos, null, Emission(silver, 0.85f * pulse), bowRotation + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(22f / star.Width, 2.2f / star.Height), SpriteEffects.None, 0f);
                }

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= (dashReady ? 7u : 14u)
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.86f, 0.86f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        ArgentveilSilverSparkParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(-1.6f, 0.4f)),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.90f),
                        lifetimeOverride: Main.rand.Next(12, 22)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.MatinsMothLantern:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D star = PointedStarRay;
                Color silverPearl = new(236, 246, 255);
                Color lunarCyan = new(168, 228, 255);
                float pulse = 0.82f + 0.18f * MathF.Sin(time * 5.2f);
                Vector2 corePos = centerScreen + aimAxis * 2f;

                sb.Draw(bloom, corePos, null, Emission(lunarCyan, 0.44f * pulse), 0f, bloom.Size() * 0.5f, 36f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(star, corePos, null, Emission(silverPearl, 0.78f * pulse), bowRotation, star.Size() * 0.5f, new Vector2(24f / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 12
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    ParticleSystem.Spawn(
                        MatinsMothDustParticle,
                        bowWorldCenter + Main.rand.NextVector2Circular(12f, 10f),
                        new Vector2(Main.rand.NextFloat(-0.7f, 0.7f), Main.rand.NextFloat(-1.8f, -0.3f)),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.90f),
                        lifetimeOverride: Main.rand.Next(14, 24)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.MournstarSingularityCore:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D swirl = SoftVortexSwirl;
                Color pitchBlack = new(5, 0, 8);
                Color crimson = new(242, 22, 68);
                Color violet = new(168, 36, 248);
                float pulse = 0.82f + 0.18f * MathF.Sin(time * 7.5f);
                Vector2 corePos = centerScreen + aimAxis * 8f;

                sb.Draw(bloom, corePos, null, Surface(pitchBlack, 0.84f), 0f, bloom.Size() * 0.5f, 36f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(swirl, corePos, null, Emission(crimson, 0.72f * pulse), -time * 4.5f, swirl.Size() * 0.5f, 40f / swirl.Width, SpriteEffects.None, 0f);
                sb.Draw(swirl, corePos, null, Emission(violet, 0.58f * pulse), time * 3.8f, swirl.Size() * 0.5f, 32f / swirl.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 9
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.85f, 0.85f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(2) ? MournstarCrimsonSparkParticle : MournstarVioletShardParticle,
                        spawnWorld,
                        Main.rand.NextVector2Circular(1.8f, 1.8f),
                        scaleMult: Main.rand.NextFloat(0.50f, 1.0f),
                        lifetimeOverride: Main.rand.Next(12, 20)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.HyperionVortexCore:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D swirl = SoftVortexSwirl;
                Color teal = new(42, 232, 218);
                Color cyan = new(126, 248, 255);
                float pulse = 0.82f + 0.18f * MathF.Sin(time * 9.2f);
                Vector2 corePos = centerScreen + aimAxis * 4f;

                sb.Draw(bloom, corePos, null, Emission(teal, 0.48f * pulse), 0f, bloom.Size() * 0.5f, 38f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(swirl, corePos, null, Emission(cyan, 0.72f * pulse), time * 5.2f, swirl.Size() * 0.5f, 28f / swirl.Width, SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= 10
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    float ru = Main.rand.NextFloat(-0.85f, 0.85f);
                    Vector2 spawnWorld = bowWorldCenter + limbAxis * (ru * halfSpanPx);
                    ParticleSystem.Spawn(
                        HyperionVortexSparkParticle,
                        spawnWorld,
                        new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), Main.rand.NextFloat(-1.8f, 0.6f)),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.90f),
                        lifetimeOverride: Main.rand.Next(10, 18)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.CovenantSolarAstrolabe:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D star = PointedStarRay;
                bool conj = (uint)playerIndex < Main.maxPlayers
                    && Main.player[playerIndex].TryGetModPlayer(out CovenantAstrolabePlayer cap)
                    && cap.UnlockedCircles >= 3;
                Color solarGold = new(255, 224, 108);
                float pulse = 0.84f + 0.16f * MathF.Sin(time * (conj ? 12f : 5.5f));
                Vector2 corePos = centerScreen + aimAxis * 2f;

                sb.Draw(bloom, corePos, null, Emission(solarGold, (conj ? 0.68f : 0.40f) * pulse), 0f, bloom.Size() * 0.5f, (conj ? 52f : 36f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(star, corePos, null, Emission(Color.White, (conj ? 0.98f : 0.76f) * pulse), bowRotation, star.Size() * 0.5f, new Vector2((conj ? 40f : 26f) / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
                sb.Draw(star, corePos, null, Emission(solarGold, 0.88f * pulse), bowRotation + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((conj ? 30f : 18f) / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);

                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= (conj ? 6u : 11u)
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    ParticleSystem.Spawn(
                        CovenantSolarSparkParticle,
                        bowWorldCenter + Main.rand.NextVector2Circular(12f, 12f),
                        new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-2.0f, -0.4f)),
                        scaleMult: Main.rand.NextFloat(0.50f, 1.0f),
                        lifetimeOverride: Main.rand.Next(14, 24)
                    );
                }
                break;
            }

            case BowAmbientVfxKind.ExsanguineBloodGauge:
            {
                Texture2D bloom = SoftBloomCircle;
                Texture2D star = PointedStarRay;
                float missing01 = (uint)playerIndex < Main.maxPlayers
                    ? ExsanguinePlayer.GetMissingHpFactor(Main.player[playerIndex])
                    : 0f;

                Color pitchBlack = new(6, 0, 4);
                Color arterial = new(245, 16, 46);
                Color brightCore = missing01 > 0.85f ? Color.White : new Color(255, 178, 188);
                float beatRate = MathHelper.Lerp(1.3f, 4.2f, missing01);
                float beat = EvaluateHeartbeatPulse(time, beatRate);
                Vector2 heartPos = centerScreen + aimAxis * 4f;
                float haloD = MathHelper.Lerp(26f, 64f, missing01) + 18f * beat;

                sb.Draw(bloom, heartPos, null, Surface(pitchBlack, 0.72f), 0f, bloom.Size() * 0.5f, (haloD * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, heartPos, null, Emission(arterial, (0.36f + 0.54f * missing01) * (0.75f + 0.25f * beat)), 0f, bloom.Size() * 0.5f, haloD / bloom.Width, SpriteEffects.None, 0f);

                if (missing01 > 0.65f)
                {
                    float g = (missing01 - 0.65f) / 0.35f;
                    sb.Draw(star, heartPos, null, Emission(brightCore, 0.92f * g), bowRotation, star.Size() * 0.5f, new Vector2((32f + 16f * beat) / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
                }

                uint interval = missing01 > 0.75f ? 5u : (missing01 > 0.35f ? 9u : 14u);
                if ((uint)playerIndex < Main.maxPlayers
                    && Main.GameUpdateCount - _lastAmbientNeedleTick[playerIndex] >= interval
                    && !Main.gamePaused)
                {
                    _lastAmbientNeedleTick[playerIndex] = Main.GameUpdateCount;
                    ParticleSystem.Spawn(
                        ExsanguineBloodSparkParticle,
                        bowWorldCenter + Main.rand.NextVector2Circular(14f, 12f),
                        new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), Main.rand.NextFloat(0.4f, 2.4f)),
                        scaleMult: Main.rand.NextFloat(0.55f, 0.95f + 0.45f * missing01),
                        lifetimeOverride: Main.rand.Next(12, 22)
                    );
                }
                break;
            }
        }
    }

    // =========================================================================
    // 1. ВИЗУАЛ 2-СЕКУНДНОГО НАТЯЖЕНИЯ ЛУКА GOD OF LIGHTNING (чисто белые молнии!)
    // =========================================================================

    public static void DrawGodOfLightningCharge(
        SpriteBatch sb,
        Vector2 bowCenterWorld,
        float aimAngle,
        float charge01,
        bool fullReady,
        float seed,
        int ageTicks,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 forward = aimAngle.ToRotationVector2();
        Vector2 perp = new(-forward.Y, forward.X);
        Vector2 centerScreen = bowCenterWorld - Main.screenPosition;

        Color electricBlue = new(62, 186, 255);
        Color iceCyan = new(165, 238, 255);
        Color pureWhite = new(255, 255, 255);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        float pull = MathHelper.Lerp(6f, 24f, MathF.Pow(charge01, 0.85f));
        Vector2 tipPos = centerScreen + forward * 16f;
        Vector2 nockPos = centerScreen - forward * pull;
        Vector2 topLimb = centerScreen - forward * 4f + perp * 34f;
        Vector2 botLimb = centerScreen - forward * 4f - perp * 34f;

        DrawBeamSegment(sb, topLimb, nockPos, 4.4f, Emission(electricBlue, 0.80f));
        DrawBeamSegment(sb, topLimb, nockPos, 1.8f, Emission(pureWhite, 0.96f));
        DrawBeamSegment(sb, botLimb, nockPos, 4.4f, Emission(electricBlue, 0.80f));
        DrawBeamSegment(sb, botLimb, nockPos, 1.8f, Emission(pureWhite, 0.96f));

        float arrowLen = MathHelper.Lerp(32f, 96f, charge01);
        float arrowThick = MathHelper.Lerp(4.5f, 13f, charge01);
        Vector2 arrowMid = Vector2.Lerp(nockPos, tipPos + forward * (arrowLen * 0.48f), 0.5f);

        sb.Draw(diamond, arrowMid, null, Emission(electricBlue, 0.95f),
            aimAngle, diamond.Size() * 0.5f, new Vector2(arrowLen / diamond.Width, (arrowThick * 1.25f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, arrowMid + forward * 6f, null, Emission(pureWhite, 0.98f),
            aimAngle, star.Size() * 0.5f, new Vector2((arrowLen * 0.90f) / star.Width, (arrowThick * 0.46f) / star.Height), SpriteEffects.None, 0f);

        float haloD = MathHelper.Lerp(26f, fullReady ? 108f : 74f, charge01);
        sb.Draw(bloom, tipPos, null, Emission(electricBlue, 0.48f + 0.35f * charge01),
            0f, bloom.Size() * 0.5f, haloD / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, tipPos, null, Emission(pureWhite, 0.42f + 0.48f * charge01),
            0f, bloom.Size() * 0.5f, (haloD * 0.45f) / bloom.Width, SpriteEffects.None, 0f);

        if (charge01 > 0.25f)
        {
            float ringT = (charge01 - 0.25f) / 0.75f;
            float rDiam = MathHelper.Lerp(24f, fullReady ? 80f : 58f, ringT) * (1f + 0.08f * MathF.Sin(time * 18f));
            Vector2 s25 = new((rDiam * 0.34f) / shock.Width, rDiam / shock.Height);
            sb.Draw(shock, tipPos, null, Emission(electricBlue, 0.88f * ringT), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
            sb.Draw(shock, tipPos, null, Emission(pureWhite, 0.78f * ringT), aimAngle, shock.Size() * 0.5f, s25 * 0.88f, SpriteEffects.None, 0f);
        }

        int arcs = fullReady ? 5 : (charge01 > 0.5f ? 3 : 2);
        float snap = MathF.Floor(time * 24f) + ageTicks / 3;
        for (int i = 0; i < arcs; i++)
        {
            float s = snap * 13.7f + seed + i * 29.3f;
            float a = aimAngle + (Hash01(s + 2.1f) - 0.5f) * 2.4f;
            float len = MathHelper.Lerp(28f, fullReady ? 86f : 58f, Hash01(s + 5.7f)) * (0.4f + 0.6f * charge01);
            DrawPureWhiteStormLightning(
                sb, tipPos, tipPos + a.ToRotationVector2() * len,
                segments: 5, jagAmplitude: 14f,
                thickness: MathHelper.Lerp(1.6f, 3.2f, charge01),
                outerGlowColor: i % 2 == 0 ? electricBlue : iceCyan,
                seed: s, withFork: fullReady, opacity: 0.82f + 0.18f * charge01
            );
        }

        if (fullReady)
        {
            float pulse = 0.85f + 0.15f * MathF.Sin(time * 20f);
            DrawSymmetricStar(sb, tipPos, 90f * pulse, 10.5f * pulse, electricBlue, 0.96f);
        }
    }

    // =========================================================================
    // 2. ААА ОБЪЁМНАЯ ПАРАЛЛАКСНАЯ БЕЛО-СИНЯЯ МОЛНИЯ + УСИЛЕННЫЕ РАСКАТЫ ВЗРЫВА + ЦЕПЬ 800PX
    // =========================================================================

    public static void DrawGodOfLightningStrike(
        SpriteBatch sb,
        Vector2 muzzleWorld,
        Vector2 impactWorld,
        IReadOnlyList<Vector2> chainTargetsWorld,
        Vector2 parallaxAnchorWorld,
        float lifeProgress,
        bool isFullCharge,
        float seed,
        int ageTicks,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || lifeProgress >= 1f)
            return;

        float fade = MathF.Pow(1f - Math.Clamp(lifeProgress, 0f, 1f), isFullCharge ? 1.22f : 1.45f);
        if (fade <= 0.01f)
            return;

        float ease = 1f - MathF.Pow(1f - lifeProgress, 2.45f);
        float time = Main.GlobalTimeWrappedHourly;
        float boltStep = MathF.Floor(time * 32f) + ageTicks / 2;
        Matrix activeTransform = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color deepSapphire = new(14, 52, 148);
        Color royalBlue = new(34, 134, 255);
        Color electricCyan = new(96, 222, 255);
        Color pureWhite = Color.White;

        Vector2 muzzleScreen = muzzleWorld - Main.screenPosition;
        Vector2 impactScreen = impactWorld - Main.screenPosition;
        float mainAngle = (impactWorld - muzzleWorld).ToRotation();

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D star = PointedStarRay;

        // A. 6 ПАРАЛЛАКСНЫХ ГЛУБИННЫХ БЕЛО-СИНИХ СТОЛБОВ МОЛНИИ (3D Z-слои сходятся в точку удара!)
        if (isFullCharge)
        {
            const int parallaxLayers = 6;
            for (int l = 0; l < parallaxLayers; l++)
            {
                float zDepth = 1.45f + l * 0.78f;
                float layerAlpha = fade * MathHelper.Lerp(0.92f, 0.34f, l / (float)parallaxLayers);
                float hAng = (Hash01(seed + l * 17.3f) - 0.5f) * 1.35f;
                Vector2 skyOriginWorld = impactWorld + new Vector2(MathF.Sin(hAng) * (420f + l * 150f), -(680f + l * 210f));
                Vector2 skyOriginScreen = ProjectAbyssDepthPoint(skyOriginWorld, zDepth, parallaxAnchorWorld, 0.58f);

                DrawPureWhiteStormLightning(
                    sb, skyOriginScreen, impactScreen,
                    segments: 10,
                    jagAmplitude: 56f / MathF.Sqrt(zDepth),
                    thickness: MathHelper.Lerp(6.0f, 2.4f, l / (float)parallaxLayers) * (0.45f + 0.55f * fade),
                    outerGlowColor: l % 2 == 0 ? electricCyan : royalBlue,
                    seed: boltStep * 7.1f + seed + l * 41.7f,
                    withFork: true,
                    opacity: layerAlpha
                );
            }
        }

        // B. ГЛАВНЫЙ ОБЪЁМНЫЙ ЛАЗЕР + ЧИСТО БЕЛЫЕ МОЛНИИ (БЕЗ ЧЁРНОГО ЦВЕТА!)
        Vector2 mainDelta = impactScreen - muzzleScreen;
        float mainLen = mainDelta.Length();
        if (mainLen > 4f)
        {
            Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
            float beamW = (isFullCharge ? 52f : 26f) * fade;

            sb.Draw(ribbon, muzzleScreen, null, Emission(royalBlue, 0.68f * fade),
                mainAngle, ribOrig, new Vector2(mainLen / ribbon.Width, (beamW * 1.70f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, muzzleScreen, null, Emission(electricCyan, 0.90f * fade),
                mainAngle, ribOrig, new Vector2(mainLen / ribbon.Width, (beamW * 0.86f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, muzzleScreen, null, Emission(pureWhite, 0.98f * fade),
                mainAngle, ribOrig, new Vector2(mainLen / ribbon.Width, (beamW * 0.30f) / ribbon.Height), SpriteEffects.None, 0f);

            // 5 переплетающихся чисто БЕЛЫХ люминесцентных молний вдоль всего луча (никаких чёрных теней!)
            int strands = isFullCharge ? 5 : 2;
            for (int s = 0; s < strands; s++)
            {
                DrawPureWhiteStormLightning(
                    sb, muzzleScreen, impactScreen,
                    segments: isFullCharge ? 14 : 9,
                    jagAmplitude: s == 0 ? 28f : (42f + s * 9f),
                    thickness: (s == 0 ? (isFullCharge ? 8.5f : 4.6f) : (isFullCharge ? 4.2f : 2.5f)) * (0.45f + 0.55f * fade),
                    outerGlowColor: s % 2 == 0 ? electricCyan : royalBlue,
                    seed: boltStep * 8.3f + seed + s * 33.7f,
                    withFork: isFullCharge && s < 3,
                    opacity: (s == 0 ? 1.0f : 0.86f) * fade
                );
            }

            if (isFullCharge)
            {
                Vector2 shockOrig = shock.Size() * 0.5f;
                for (int r = 0; r < 5; r++)
                {
                    float frac = 0.14f + r * 0.18f;
                    Vector2 rPos = Vector2.Lerp(muzzleScreen, impactScreen, frac);
                    float d = MathHelper.Lerp(44f, 178f, ease) * (1.1f - r * 0.08f);
                    Vector2 s25 = new((d * 0.30f) / shock.Width, d / shock.Height);
                    sb.Draw(shock, rPos, null, Emission(r % 2 == 0 ? electricCyan : royalBlue, 0.85f * fade),
                        mainAngle, shockOrig, s25, SpriteEffects.None, 0f);
                    sb.Draw(shock, rPos, null, Emission(pureWhite, 0.82f * fade),
                        mainAngle, shockOrig, s25 * 0.90f, SpriteEffects.None, 0f);
                }
            }
        }

        // C. УСИЛЕННЫЙ AAA-ВЗРЫВ МОЛНИИ С ДАЛЬНИМИ РАСКАТАМИ (16 МОЛНИЙ ДО 740PX!)
        float blastRadius = isFullCharge ? 460f : 165f;

        sb.Draw(bloom, impactScreen, null, Emission(royalBlue, (isFullCharge ? 0.86f : 0.55f) * fade),
            0f, bloom.Size() * 0.5f, (blastRadius * 1.55f * (0.45f + 0.55f * ease)) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, impactScreen, null, Emission(electricCyan, (isFullCharge ? 0.94f : 0.65f) * fade),
            0f, bloom.Size() * 0.5f, (blastRadius * 1.02f * (0.45f + 0.55f * ease)) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, impactScreen, null, Emission(pureWhite, (isFullCharge ? 1.0f : 0.78f) * fade),
            0f, bloom.Size() * 0.5f, (blastRadius * 0.48f * (0.5f + 0.5f * ease)) / bloom.Width, SpriteEffects.None, 0f);

        if (isFullCharge)
        {
            BurningShockwaveProfile wave = GodOfLightningBlastWave with
            {
                MaxRadiusPx = 640f,
                Seed = seed
            };
            DrawBurningShockwave(sb, impactWorld, lifeProgress, in wave, opacity: 1.30f, transformMatrix: activeTransform);

            DrawSapphireRays(
                sb, impactScreen,
                diameterPx: MathHelper.Lerp(210f, 920f, ease),
                rotation: time * 2.4f + seed,
                outerColor: deepSapphire,
                innerColor: electricCyan,
                coreColor: pureWhite,
                intensity: 1.72f * fade,
                rayDensity: 1.95f,
                coreRadius: 0.16f,
                transformMatrix: activeTransform
            );

            Draw3DGyroscopeQuad(
                sb, SeraphicRuneRing, impactWorld,
                radiusPx: MathHelper.Lerp(70f, 330f, ease),
                spinZ: time * 4.8f + seed,
                pitchX: 0.92f, yawY: 0.45f, rollAfterZ: mainAngle,
                tint: electricCyan * (0.90f * fade),
                additive: true, transformMatrix: activeTransform, passes: 2
            );
            Draw3DGyroscopeQuad(
                sb, SeraphicRuneRing, impactWorld,
                radiusPx: MathHelper.Lerp(54f, 260f, ease),
                spinZ: -time * 5.6f - seed,
                pitchX: -0.78f, yawY: 0.62f, rollAfterZ: -mainAngle,
                tint: pureWhite * (0.82f * fade),
                additive: true, transformMatrix: activeTransform, passes: 1
            );

            // 16 ДАЛЬНИХ МОЩНЫХ БЕЛО-ГОЛУБЫХ РАСКАТОВ МОЛНИИ (до 520..740px!)
            if (lifeProgress < 0.86f)
            {
                float bAlpha = MathF.Pow(1f - lifeProgress / 0.86f, 1.12f);
                const int radialBolts = 16;
                for (int b = 0; b < radialBolts; b++)
                {
                    float a = (MathHelper.TwoPi * b / radialBolts) + (Hash01(seed + b * 11.7f) - 0.5f) * 0.34f;
                    float len = MathHelper.Lerp(240f, 680f, ease) * (0.76f + 0.36f * Hash01(seed + b * 23.1f));
                    DrawPureWhiteStormLightning(
                        sb, impactScreen, impactScreen + a.ToRotationVector2() * len,
                        segments: 9,
                        jagAmplitude: 42f,
                        thickness: (b % 2 == 0 ? 5.2f : 3.6f) * bAlpha,
                        outerGlowColor: b % 2 == 0 ? electricCyan : royalBlue,
                        seed: boltStep * 6.3f + seed + b * 37.9f,
                        withFork: true,
                        opacity: 0.98f * bAlpha
                    );
                }
            }
        }

        DrawSharpCrossFlare(
            screenPos: impactScreen,
            forwardRotation: mainAngle,
            progress: lifeProgress,
            maxLengthPx: isFullCharge ? 620f : 220f,
            maxThicknessPx: isFullCharge ? 36f : 14f,
            darkColor: royalBlue,
            glowColor: electricCyan,
            coreColor: pureWhite,
            opacity: fade,
            crossRatio: 0.88f
        );

        sb.Draw(star, impactScreen, null, Emission(pureWhite, 0.98f * fade),
            MathHelper.PiOver2, star.Size() * 0.5f,
            new Vector2((isFullCharge ? 700f : 220f) / star.Width, ((isFullCharge ? 24f : 8f) * fade) / star.Height), SpriteEffects.None, 0f);

        // D. БЕЛО-ГОЛУБАЯ ЦЕПНАЯ МОЛНИЯ ПО ВСЕМ ЦЕЛЯМ В РАДИУСЕ 800PX
        for (int i = 0; i < chainTargetsWorld.Count; i++)
        {
            Vector2 targetWorld = chainTargetsWorld[i];
            Vector2 targetScreen = targetWorld - Main.screenPosition;
            float cSeed = boltStep * 9.7f + seed + i * 53.3f;

            DrawPureWhiteStormLightning(
                sb, impactScreen, targetScreen,
                segments: 10,
                jagAmplitude: 42f,
                thickness: (isFullCharge ? 5.6f : 3.2f) * (0.45f + 0.55f * fade),
                outerGlowColor: i % 2 == 0 ? electricCyan : royalBlue,
                seed: cSeed,
                withFork: true,
                opacity: 0.98f * fade
            );

            sb.Draw(bloom, targetScreen, null, Emission(electricCyan, 0.68f * fade),
                0f, bloom.Size() * 0.5f, 102f / bloom.Width, SpriteEffects.None, 0f);
            DrawSymmetricStar(sb, targetScreen, 125f * fade, 12f * fade, electricCyan, 0.94f * fade);
        }
    }

    // =========================================================================
    // 3. 3D КОЛЬЦО ЦЕПНОЙ МОЛНИИ ВОКРУГ ИГРОКА (ПКМ GOD OF LIGHTNING)
    // =========================================================================

    public static void DrawGodOfLightningStormRing(
        SpriteBatch sb,
        Vector2 playerWorldCenter,
        float remainingRatio,
        bool frontHalf,
        IReadOnlyList<GodOfLightningStormPlayer.ActiveZapVisual>? activeZaps,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 centerScreen = playerWorldCenter - Main.screenPosition;
        Color royalBlue = new(34, 130, 255);
        Color electricCyan = new(96, 218, 255);
        Color pureWhite = Color.White;

        if (remainingRatio > 0.005f)
        {
            float alpha = Math.Clamp(remainingRatio * 4.5f, 0.25f, 1f);
            float radiusX = 78f;
            float radiusY = 26f;
            float tilt = MathF.Sin(time * 2.2f) * 0.14f;

            DrawSphericalLightningCage(
                sb, centerScreen, 64f, time * 2.1f, 7.3f,
                frontHalf: frontHalf,
                darkColor: royalBlue,
                glowColor: electricCyan,
                coreColor: pureWhite,
                arcCount: 4,
                opacity: 0.78f * alpha,
                thicknessPx: 2.5f
            );

            const int nodes = 8;
            float rotBase = time * 3.4f;
            float snap = MathF.Floor(time * 22f);
            Texture2D bloom = SoftBloomCircle;
            Texture2D star = PointedStarRay;

            for (int i = 0; i < nodes; i++)
            {
                float a0 = rotBase + i * (MathHelper.TwoPi / nodes);
                float a1 = rotBase + (i + 1) * (MathHelper.TwoPi / nodes);
                bool segIsFront = MathF.Sin((a0 + a1) * 0.5f) >= 0f;
                if (segIsFront != frontHalf)
                    continue;

                Vector2 p0 = centerScreen + new Vector2(MathF.Cos(a0) * radiusX, MathF.Sin(a0) * radiusY).RotatedBy(tilt);
                Vector2 p1 = centerScreen + new Vector2(MathF.Cos(a1) * radiusX, MathF.Sin(a1) * radiusY).RotatedBy(tilt);
                float depthMul = frontHalf ? 1.0f : 0.62f;

                DrawPureWhiteStormLightning(
                    sb, p0, p1,
                    segments: 5, jagAmplitude: frontHalf ? 12f : 8f,
                    thickness: frontHalf ? 3.0f : 2.0f,
                    outerGlowColor: i % 2 == 0 ? electricCyan : royalBlue,
                    seed: snap * 5.7f + i * 19.3f,
                    withFork: false,
                    opacity: 0.94f * alpha * depthMul
                );

                sb.Draw(bloom, p0, null, Emission(electricCyan, 0.54f * alpha * depthMul),
                    0f, bloom.Size() * 0.5f, (frontHalf ? 22f : 14f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(star, p0, null, Emission(pureWhite, 0.90f * alpha * depthMul),
                    time * 3f + i, star.Size() * 0.5f, new Vector2((frontHalf ? 18f : 12f) / star.Width, 3.2f / star.Height), SpriteEffects.None, 0f);
            }
        }

        if (frontHalf && activeZaps is { Count: > 0 })
        {
            float snap = MathF.Floor(time * 30f);
            Texture2D bloom = SoftBloomCircle;

            for (int i = 0; i < activeZaps.Count; i++)
            {
                var z = activeZaps[i];
                float zp = Math.Clamp(z.Age / (float)Math.Max(1, z.MaxAge), 0f, 1f);
                float zFade = MathF.Pow(1f - zp, 1.35f);
                if (zFade <= 0.02f)
                    continue;

                Vector2 aScreen = z.StartWorld - Main.screenPosition;
                Vector2 bScreen = z.EndWorld - Main.screenPosition;

                DrawPureWhiteStormLightning(
                    sb, aScreen, bScreen,
                    segments: 7, jagAmplitude: 26f,
                    thickness: 4.8f * zFade,
                    outerGlowColor: electricCyan,
                    seed: snap * 7.3f + z.Seed,
                    withFork: true,
                    opacity: 0.98f * zFade
                );

                sb.Draw(bloom, bScreen, null, Emission(electricCyan, 0.68f * zFade),
                    0f, bloom.Size() * 0.5f, 80f / bloom.Width, SpriteEffects.None, 0f);
                DrawSymmetricStar(sb, bScreen, 100f * zFade, 9.5f * zFade, electricCyan, 0.94f * zFade);
            }
        }
    }
}
