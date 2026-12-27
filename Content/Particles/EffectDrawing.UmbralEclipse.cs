#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle UmbralDarkWispParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(2, 0, 4),
        MainColor = new Color(12, 2, 10),
        CoreColor = new Color(224, 20, 48),
        AlignToVelocity = false,
        Lifetime = 24,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle UmbralIndigoNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(2, 0, 4),
        MainColor = new Color(18, 2, 10),
        CoreColor = new Color(242, 24, 54),
        Lifetime = 18,
        Drag = 0.91f,
        StretchBySpeed = 5.0f
    };

    private static readonly BurningShockwaveProfile UmbralCometWaveProfile = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(245, 36, 68),
        MidColor = new Color(175, 14, 42),
        TrailColor = new Color(4, 1, 8),
        StartRadiusPx = 14f,
        MaxRadiusPx = 160f,
        EdgeThicknessPx = 18f,
        TrailLengthPx = 74f,
        EdgeJaggednessPx = 18f,
        NoiseFrequency = 9.2f,
        TrailTurbulence = 0.85f,
        FlowSpeed = 4.4f,
        ExpandEasePower = 2.55f
    };

    // Кэш шейдеров Мины для 3D-кометы Umbral Eclipse (MinaCosmicPlanet.fxb + MinaStarTrailRibbon.fxb)
    private static bool _checkedUmbralPlanetFx, _checkedUmbralRibbonFx;
    private static Effect? _umbralPlanetFx, _umbralRibbonFx;
    private static readonly VertexPositionColorTexture[] _umbralRibbonVerts = new VertexPositionColorTexture[96];
    private static readonly short[] _umbralRibbonIndices = new short[288];

    private static Effect? GetUmbralCometPlanetEffect()
    {
        if (!_checkedUmbralPlanetFx)
        {
            _checkedUmbralPlanetFx = true;
            const string path = "helluvia01/Content/Effects/MinaCosmicPlanet";
            if (ModContent.FileExists(path + ".fxb"))
                _umbralPlanetFx = GetShader(path);
        }
        return _umbralPlanetFx is { IsDisposed: false } fx ? fx : null;
    }

    private static Effect? GetUmbralStarTrailRibbonEffect()
    {
        if (!_checkedUmbralRibbonFx)
        {
            _checkedUmbralRibbonFx = true;
            const string path = "helluvia01/Content/Effects/MinaStarTrailRibbon";
            if (ModContent.FileExists(path + ".fxb"))
                _umbralRibbonFx = GetShader(path);
        }
        return _umbralRibbonFx is { IsDisposed: false } fx ? fx : null;
    }

    private struct UmbralTransientVfx
    {
        public bool Active;
        public bool IsPlayerReleaseBurst;
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public float Intensity;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxUmbralVfx = 64;
    private static readonly UmbralTransientVfx[] _umbralVfxPool = new UmbralTransientVfx[MaxUmbralVfx];
    private static int _umbralVfxCursor;

    public static void SpawnUmbralCometExplosion(Vector2 worldCenter, float impactAngle, float radiusPx = 150f)
    {
        if (Main.dedServ)
            return;

        _umbralVfxPool[_umbralVfxCursor] = new UmbralTransientVfx
        {
            Active = true,
            IsPlayerReleaseBurst = false,
            WorldPos = worldCenter,
            Angle = impactAngle,
            RadiusPx = radiusPx,
            Intensity = 1.0f,
            Age = 0,
            MaxAge = 24,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _umbralVfxCursor = (_umbralVfxCursor + 1) % MaxUmbralVfx;
    }

    public static void SpawnUmbralReleaseBurst(Vector2 playerWorldCenter, float bladeAngle, float charge01)
    {
        if (Main.dedServ)
            return;

        _umbralVfxPool[_umbralVfxCursor] = new UmbralTransientVfx
        {
            Active = true,
            IsPlayerReleaseBurst = true,
            WorldPos = playerWorldCenter,
            Angle = bladeAngle,
            RadiusPx = MathHelper.Lerp(150f, 340f, charge01),
            Intensity = MathHelper.Lerp(0.65f, 1.35f, charge01),
            Age = 0,
            MaxAge = 30,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _umbralVfxCursor = (_umbralVfxCursor + 1) % MaxUmbralVfx;
    }

    internal static void ClearUmbralVfx() => Array.Clear(_umbralVfxPool, 0, _umbralVfxPool.Length);

    internal static void UpdateUmbralVfx()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxUmbralVfx; i++)
        {
            if (!_umbralVfxPool[i].Active)
                continue;
            _umbralVfxPool[i].Age++;
            if (_umbralVfxPool[i].Age >= _umbralVfxPool[i].MaxAge)
                _umbralVfxPool[i].Active = false;
        }
    }

    internal static void DrawAllUmbralVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;

        Color voidBlack = new(2, 0, 5);
        Color bloodCrimson = new(235, 18, 48);
        Color coreRose = new(255, 168, 188);

        for (int i = 0; i < MaxUmbralVfx; i++)
        {
            ref readonly UmbralTransientVfx v = ref _umbralVfxPool[i];
            if (!v.Active)
                continue;

            float p = Math.Clamp(v.Age / (float)v.MaxAge, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - p, 2.5f);
            float fade = MathF.Pow(1f - p, 1.25f) * v.Intensity;
            if (fade <= 0.01f)
                continue;

            Vector2 center = v.WorldPos - Main.screenPosition;

            BurningShockwaveProfile wave = UmbralCometWaveProfile with
            {
                MaxRadiusPx = v.RadiusPx * (v.IsPlayerReleaseBurst ? 1.15f : 1.05f),
                Seed = v.Seed
            };
            DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.15f * v.Intensity, transformMatrix: view);

            sb.Draw(bloom, center, null, Surface(voidBlack, 0.90f * MathF.Min(1f, fade)),
                0f, bloom.Size() * 0.5f, (v.RadiusPx * (0.85f + 0.45f * ease)) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, center, null, Emission(bloodCrimson, 0.45f * MathF.Min(1f, fade)),
                0f, bloom.Size() * 0.5f, (v.RadiusPx * (1.05f + 0.35f * ease)) / bloom.Width, SpriteEffects.None, 0f);

            DrawRadialBlackFlameTongues(
                sb, center,
                radiusPx: v.RadiusPx * 1.18f,
                progress: p,
                seed: v.Seed + 5.1f,
                tongueCount: v.IsPlayerReleaseBurst ? 18 : 12,
                darkColor: voidBlack,
                crimsonColor: bloodCrimson,
                coreColor: coreRose,
                opacity: MathF.Min(1f, fade)
            );

            if (v.IsPlayerReleaseBurst)
            {
                DrawDimensionalTear(
                    worldCenter: v.WorldPos,
                    rotation: v.Angle + MathHelper.PiOver2,
                    lengthPx: MathHelper.Lerp(110f, v.RadiusPx * 1.28f, ease),
                    widthPx: 54f * MathF.Min(1f, fade),
                    openProgress: MathF.Min(1f, fade),
                    seed: v.Seed,
                    abyssColor: voidBlack,
                    nebulaColor: bloodCrimson,
                    rimColor: coreRose,
                    intensity: 1.50f * MathF.Min(1f, fade),
                    transformMatrix: view
                );

                Draw3DGyroscopeQuad(
                    sb, DemonicRuneRing, v.WorldPos,
                    radiusPx: MathHelper.Lerp(42f, v.RadiusPx * 0.85f, ease),
                    spinZ: time * 5.2f + v.Seed,
                    pitchX: 0.88f, yawY: 0.46f, rollAfterZ: v.Angle,
                    tint: bloodCrimson * (0.82f * MathF.Min(1f, fade)),
                    additive: true, transformMatrix: view, passes: 2
                );
            }

            float exactDiam = (v.RadiusPx * 2f / 0.84f) * ease;
            sb.Draw(shock, center, null, Surface(voidBlack, 0.82f * MathF.Min(1f, fade)), 0f, shock.Size() * 0.5f, (exactDiam * 1.04f) / shock.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, center, null, Emission(bloodCrimson, 0.86f * MathF.Min(1f, fade)), 0f, shock.Size() * 0.5f, exactDiam / shock.Width, SpriteEffects.None, 0f);

            if (p < 0.75f)
            {
                float bAlpha = MathF.Pow(1f - p / 0.75f, 1.15f);
                int bolts = v.IsPlayerReleaseBurst ? 9 : 6;
                for (int b = 0; b < bolts; b++)
                {
                    float a = (MathHelper.TwoPi * b / bolts) + (Hash01(v.Seed + b * 13.7f) - 0.5f) * 0.35f;
                    DrawBlackLightningArc(sb, center, center + a.ToRotationVector2() * (v.RadiusPx * 1.12f * ease),
                        5, 20f, 3.6f, bloodCrimson, v.Seed + b * 27f, true, bAlpha);
                }
            }

            DrawSharpCrossFlare(
                screenPos: center,
                forwardRotation: v.Angle,
                progress: p,
                maxLengthPx: v.RadiusPx * (v.IsPlayerReleaseBurst ? 1.85f : 1.55f),
                maxThicknessPx: v.IsPlayerReleaseBurst ? 26f : 18f,
                darkColor: voidBlack,
                glowColor: bloodCrimson,
                coreColor: coreRose,
                opacity: MathF.Min(1f, fade),
                crossRatio: 0.84f
            );
        }
    }

    // =========================================================================
    // 1. ТЁМНАЯ 3D-КОМЕТА НА ШЕЙДЕРАХ МИНЫ (MinaStarTrailRibbon.fxb + MinaCosmicPlanet.fxb!)
    // =========================================================================

    private static bool TryDrawMinaStarTrailRibbon(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        float halfWidthPx,
        float speedRatio01,
        Matrix view,
        Vector3 outerCol,
        Vector3 midCol,
        Vector3 coreCol,
        bool darkSurfaceMode,
        float opacity)
    {
        Effect? fx = GetUmbralStarTrailRibbonEffect();
        if (fx == null || trailWorld.Length < 2)
            return false;

        int pts = Math.Min(trailWorld.Length, 24);
        int vertCount = (pts + 1) * 2;
        if (vertCount > _umbralRibbonVerts.Length)
            return false;

        Vector2 headDir = (trailWorld[0] - trailWorld[1]).SafeNormalize(Vector2.UnitX);
        Vector2 headPerp = new(-headDir.Y, headDir.X);
        Vector2 headScreen = trailWorld[0] - Main.screenPosition;

        // Полукруглый нос кометы (uv.x = -1.0 -> 0.0)
        Vector2 nosePos = headScreen + headDir * halfWidthPx;
        _umbralRibbonVerts[0] = new VertexPositionColorTexture(new Vector3(nosePos - headPerp * halfWidthPx, 0f), new Color(1f, 1f, 1f, 1f), new Vector2(-1f, 0f));
        _umbralRibbonVerts[1] = new VertexPositionColorTexture(new Vector3(nosePos + headPerp * halfWidthPx, 0f), new Color(1f, 1f, 1f, 1f), new Vector2(-1f, 1f));

        float arc = 0f;
        float invHalfW = 1f / MathF.Max(2f, halfWidthPx);
        for (int i = 0; i < pts; i++)
        {
            Vector2 pCur = trailWorld[i] - Main.screenPosition;
            Vector2 tangent;
            if (i == 0)
                tangent = headDir;
            else
            {
                Vector2 seg = (trailWorld[i - 1] - trailWorld[i]);
                float len = seg.Length();
                arc += len * invHalfW;
                tangent = len > 0.01f ? seg / len : headDir;
            }

            Vector2 perp = new(-tangent.Y, tangent.X);
            float tailFrac = 1f - i / (float)(pts - 1);
            float localHalfW = halfWidthPx * MathHelper.Lerp(0.18f, 1.0f, MathF.Pow(tailFrac, 0.72f));
            Color vc = new(tailFrac, 0.5f + 0.5f * tailFrac, 1f, 1f);

            int vIdx = (i + 1) * 2;
            _umbralRibbonVerts[vIdx] = new VertexPositionColorTexture(new Vector3(pCur - perp * localHalfW, 0f), vc, new Vector2(arc, 0f));
            _umbralRibbonVerts[vIdx + 1] = new VertexPositionColorTexture(new Vector3(pCur + perp * localHalfW, 0f), vc, new Vector2(arc, 1f));
        }

        int idxCount = 0;
        for (int i = 0; i < pts; i++)
        {
            short a = (short)(i * 2);
            short b = (short)(a + 1);
            short c = (short)(a + 2);
            short d = (short)(a + 3);
            _umbralRibbonIndices[idxCount++] = a;
            _umbralRibbonIndices[idxCount++] = c;
            _umbralRibbonIndices[idxCount++] = b;
            _umbralRibbonIndices[idxCount++] = b;
            _umbralRibbonIndices[idxCount++] = c;
            _umbralRibbonIndices[idxCount++] = d;
        }

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        Viewport vp = gd.Viewport;
        Matrix ortho = Matrix.CreateOrthographicOffCenter(0f, Math.Max(1, vp.Width), Math.Max(1, vp.Height), 0f, -1f, 1f);
        Matrix wvp = view * ortho;

        sb.End();
        fx.CurrentTechnique = fx.Techniques["StarTrailRibbon"];
        fx.Parameters["uWVP"]?.SetValue(wvp);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uOuterColor"]?.SetValue(outerCol);
        fx.Parameters["uMidColor"]?.SetValue(midCol);
        fx.Parameters["uCoreColor"]?.SetValue(coreCol);
        fx.Parameters["uFlare"]?.SetValue(speedRatio01 * 0.85f);
        fx.Parameters["uOpacity"]?.SetValue(opacity);
        fx.Parameters["uOnWhite"]?.SetValue(darkSurfaceMode ? 1f : 0f);

        gd.BlendState = BlendState.AlphaBlend;
        gd.DepthStencilState = DepthStencilState.None;
        gd.RasterizerState = RasterizerState.CullNone;

        foreach (EffectPass pass in fx.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _umbralRibbonVerts, 0, vertCount, _umbralRibbonIndices, 0, idxCount / 3);
        }

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, view);
        return true;
    }

    public static void DrawUmbral3DComet(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        float speedRatio01,
        float seed,
        int ageTicks,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 headScreen = headWorld - Main.screenPosition;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color voidBlack = new(2, 0, 5);
        Color bloodCrimson = new(236, 18, 48);
        Color hotCrimson = new(255, 118, 138);

        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D shock = SoftShockwaveRing;

        // 1. Бесшовный 3D-хвост кометы на шейдере Мины (MinaStarTrailRibbon.fxb):
        //    сначала плотная угольно-чёрная оболочка, поверх — пылающее алое ядро!
        float tailHalfW = MathHelper.Lerp(18f, 27f, speedRatio01);
        bool drewRibbon = TryDrawMinaStarTrailRibbon(
            sb, trailWorld, tailHalfW * 1.15f, speedRatio01, view,
            outerCol: new Vector3(0.02f, 0.00f, 0.03f),
            midCol: new Vector3(0.06f, 0.01f, 0.04f),
            coreCol: new Vector3(0.22f, 0.02f, 0.06f),
            darkSurfaceMode: true,
            opacity: 0.96f
        );

        if (drewRibbon)
        {
            TryDrawMinaStarTrailRibbon(
                sb, trailWorld, tailHalfW * 0.72f, speedRatio01, view,
                outerCol: new Vector3(0.18f, 0.01f, 0.04f),
                midCol: new Vector3(0.78f, 0.06f, 0.16f),
                coreCol: new Vector3(1.00f, 0.34f, 0.44f),
                darkSurfaceMode: false,
                opacity: 0.92f
            );
        }
        else if (trailWorld.Length >= 2)
        {
            // Фолбэк, если шейдер не найден
            int count = trailWorld.Length;
            float maxIdx = Math.Max(1f, count - 1);
            Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
            for (int i = count - 1; i >= 1; i--)
            {
                Vector2 a = trailWorld[i] - Main.screenPosition;
                Vector2 b = trailWorld[i - 1] - Main.screenPosition;
                Vector2 d = b - a;
                float len = d.Length();
                if (len < 0.25f) continue;

                float u = i / maxIdx;
                float taper = MathF.Pow(1f - u, 1.25f);
                float alpha = MathF.Pow(1f - u, 0.78f);
                float segAng = d.ToRotation();
                sb.Draw(ribbon, a, null, Surface(voidBlack, 0.96f * alpha), segAng, ribOrig, new Vector2((len + 3f) / ribbon.Width, (34f * taper) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, a, null, Emission(bloodCrimson, 0.94f * alpha * taper), segAng, ribOrig, new Vector2((len + 3f) / ribbon.Width, (10f * taper) / ribbon.Height), SpriteEffects.None, 0f);
            }
        }

        // 2. 3D-Ядро кометы на шейдере Мины (MinaCosmicPlanet.fxb — трещиноватая чёрно-багровая 3D-сфера с кольцом!)
        Effect? planetFx = GetUmbralCometPlanetEffect();
        float planetSize = MathHelper.Lerp(56f, 78f, speedRatio01);

        sb.Draw(bloom, headScreen, null, Emission(bloodCrimson, 0.56f), 0f, bloom.Size() * 0.5f, (planetSize * 1.45f) / bloom.Width, SpriteEffects.None, 0f);

        if (planetFx != null)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.End();
            planetFx.Parameters["uTime"]?.SetValue(time);
            planetFx.Parameters["uOpacity"]?.SetValue(0.99f);
            planetFx.Parameters["uColorDark"]?.SetValue(new Color(4, 1, 7).ToVector4());
            planetFx.Parameters["uColorMid"]?.SetValue(new Color(148, 10, 32).ToVector4());
            planetFx.Parameters["uColorHot"]?.SetValue(new Color(255, 76, 98).ToVector4());
            planetFx.Parameters["uAtmoColor"]?.SetValue(new Color(228, 16, 46).ToVector4());
            // x=bandWeight, y=crackWeight (трещины тьмы и лавы!), z=ringWeight (3D кольцо!), w=pulsarWeight
            planetFx.Parameters["uStyleA"]?.SetValue(new Vector4(0f, 1.0f, 0.55f, 0f));
            planetFx.Parameters["uStyleB"]?.SetValue(new Vector4(angle + 0.45f, seed, 0.55f, 2.8f + speedRatio01 * 2.2f));

            sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, planetFx, view);
            sb.Draw(pixel, headScreen, null, Color.White, 0f, pixel.Size() * 0.5f,
                new Vector2(planetSize, planetSize) / pixel.Size(), SpriteEffects.None, 0f);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, view);
        }
        else
        {
            sb.Draw(bloom, headScreen, null, Surface(voidBlack, 0.96f), 0f, bloom.Size() * 0.5f, (planetSize * 0.65f) / bloom.Width, SpriteEffects.None, 0f);
        }

        // 3. 2.5D-кольцо сжатия при разгоне кометы
        if (speedRatio01 > 0.22f)
        {
            float d = MathHelper.Lerp(28f, 58f, speedRatio01);
            Vector2 s25 = new((d * 0.30f) / shock.Width, d / shock.Height);
            sb.Draw(shock, headScreen - angle.ToRotationVector2() * 8f, null, Surface(voidBlack, 0.85f * speedRatio01),
                angle, shock.Size() * 0.5f, s25 * 1.15f, SpriteEffects.None, 0f);
            sb.Draw(shock, headScreen - angle.ToRotationVector2() * 8f, null, Emission(bloodCrimson, 0.90f * speedRatio01),
                angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // 2. МОЩНЫЙ ЧИСТО-ЧЁРНЫЙ ПОЛУПЛАЗМЕННЫЙ МЕЧ С АЛЫМ ЯДРОМ (ПКМ UMBRAL ECLIPSE, +20% ДЛИНЫ!)
    //    БЕЗ фиолетового/синего свечения — чистый чёрный свет-полуплазма + багровое ядро + чёрная отдача!
    // =========================================================================

    public static void DrawUmbralEclipseDarkBlade(
        SpriteBatch sb,
        Vector2 guardWorldOrigin,
        float bladeAngle,
        float bladeLengthPx,
        float charge01,
        bool isFullCharge,
        float seed,
        int ageTicks,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || bladeLengthPx <= 8f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        float instability = MathHelper.Lerp(0.35f, isFullCharge ? 1.45f : 1.05f, charge01);
        float trembleAngle = bladeAngle + (Hash01(ageTicks * 17.3f + seed) * 2f - 1f) * 0.016f * instability;
        Vector2 fwd = trembleAngle.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);

        Vector2 jitterScreen = new(
            (Hash01(ageTicks * 23.1f + seed) * 2f - 1f) * 2.8f * instability,
            (Hash01(ageTicks * 31.7f + seed + 9f) * 2f - 1f) * 2.8f * instability
        );
        Vector2 guardScreen = guardWorldOrigin - Main.screenPosition + jitterScreen;

        // Строго ЧИСТЫЙ ЧЁРНЫЙ + ЗЛОВЕЩИЙ АЛЫЙ (никакого синего/фиолетового смешения!)
        Color pureBlack = new(2, 0, 3);
        Color abyssSmoke = new(8, 1, 5);
        Color darkCrimson = new(142, 6, 22);
        Color sinisterCrimson = new(224, 14, 38);
        Color hotCoreCrimson = new(255, 52, 74);
        Color coreFlash = new(255, 200, 208);

        Texture2D bloom = SoftBloomCircle;
        Texture2D tapered = TaperedRay;
        Texture2D needle = ElongatedNeedleRay;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;

        float widthScale = MathHelper.Lerp(0.55f, isFullCharge ? 1.38f : 1.10f, MathF.Pow(charge01, 0.78f));
        float pulse = 0.90f + 0.14f * MathF.Sin(time * 16f + seed);

        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        // ---------------------------------------------------------------------
        // A. ОБРАТНАЯ ОТДАЧА ЗА СПИНУ ИГРОКА (чисто чёрные линии с тончайшей багровой каймой!)
        // ---------------------------------------------------------------------
        int backRayCount = isFullCharge ? 14 : (int)MathHelper.Lerp(5, 10, charge01);
        for (int r = 0; r < backRayCount; r++)
        {
            float side = (r % 2 == 0) ? 1f : -1f;
            float tier = (r / 2) / (float)Math.Max(1, backRayCount / 2);
            float h = Hash01(seed + r * 29.7f + (ageTicks / 2) * 3.1f);

            float spread = MathHelper.Lerp(0.26f, 1.22f, tier * 0.75f + h * 0.25f);
            float rayAng = trembleAngle + MathHelper.Pi + side * spread;
            float rayLen = MathHelper.Lerp(74f, isFullCharge ? 265f : 185f, charge01) * (0.65f + 0.50f * h);
            float rayThick = MathHelper.Lerp(4.5f, isFullCharge ? 15f : 10f, 1f - tier * 0.6f) * widthScale;

            Vector2 root = guardScreen + perp * (side * MathHelper.Lerp(8f, 38f, tier) * widthScale);

            sb.Draw(tapered, root, null, Emission(darkCrimson, 0.52f * (0.35f + 0.65f * charge01)),
                rayAng, tapOrig, new Vector2((rayLen * 1.05f) / tapered.Width, (rayThick * 1.50f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, root, null, Surface(pureBlack, 0.99f),
                rayAng, needleOrig, new Vector2(rayLen / needle.Width, rayThick / needle.Height), SpriteEffects.None, 0f);
        }

        // ---------------------------------------------------------------------
        // B. РАССЕЯННАЯ ПЛАВАЮЩАЯ ЧИСТО-ЧЁРНАЯ ТЬМА ВДОЛЬ ВСЕГО КЛИНКА!
        // ---------------------------------------------------------------------
        // 1) Мягкое зловещее багровое обрамление ЗА чёрной полуплазмой (даёт читаемость на тёмном фоне, БЕЗ фиолета!)
        int wispNodes = isFullCharge ? 15 : 10;
        for (int w = 0; w < wispNodes; w++)
        {
            float frac = (w + 0.30f) / wispNodes;
            float wave = MathF.Sin(time * 9.5f - frac * 11f + w * 1.7f + seed);
            float drift = MathF.Cos(time * 6.2f + frac * 7f + w) * 20f * widthScale * (1f - frac * 0.55f);
            Vector2 wPos = guardScreen + fwd * (bladeLengthPx * frac) + perp * (drift + wave * 10f);
            float wDiam = MathHelper.Lerp(122f, 38f, frac) * widthScale * (0.85f + 0.25f * MathF.Abs(wave));

            sb.Draw(bloom, wPos, null, Emission(darkCrimson, 0.36f * (0.4f + 0.6f * charge01)),
                0f, bloom.Size() * 0.5f, (wDiam * 1.32f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, wPos, null, Surface(abyssSmoke, 0.92f),
                0f, bloom.Size() * 0.5f, (wDiam * 1.06f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, wPos, null, Surface(pureBlack, 0.98f),
                0f, bloom.Size() * 0.5f, (wDiam * 0.72f) / bloom.Width, SpriteEffects.None, 0f);
        }

        // ---------------------------------------------------------------------
        // C. ОСНОВНОЕ ОСТРОЕ ЛЕЗВИЕ МЕЧА: ЧИСТЫЙ ЧЁРНЫЙ СВЕТ-ПОЛУПЛАЗМА + ПЫЛАЮЩЕЕ АЛОЕ ЯДРО!
        // ---------------------------------------------------------------------
        float outerBladeW = 72f * widthScale * pulse;
        float blackBladeW = 54f * widthScale * pulse;
        float crimsonCoreW = 16.5f * widthScale * pulse;
        float razorCoreW = 5.0f * widthScale * pulse;

        // 1) Тонкий зловещий багровый ореол по внешнему контуру
        sb.Draw(tapered, guardScreen, null, Emission(sinisterCrimson, 0.62f * (0.45f + 0.55f * charge01)),
            trembleAngle, tapOrig, new Vector2((bladeLengthPx * 1.06f) / tapered.Width, (outerBladeW * 1.24f) / tapered.Height), SpriteEffects.None, 0f);
        // 2) Плотная ЧИСТО ЧЁРНАЯ оболочка полуплазмы меча (главный визуал клинка!)
        sb.Draw(tapered, guardScreen, null, Surface(pureBlack, 0.98f),
            trembleAngle, tapOrig, new Vector2((bladeLengthPx * 1.03f) / tapered.Width, outerBladeW / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, guardScreen, null, Surface(pureBlack, 0.99f),
            trembleAngle, tapOrig, new Vector2((bladeLengthPx * 0.99f) / tapered.Width, blackBladeW / tapered.Height), SpriteEffects.None, 0f);
        // 3) ПЫЛАЮЩЕЕ АЛОЕ ЯДРО СТРОГО ПО ЦЕНТРУ МЕЧА!
        sb.Draw(tapered, guardScreen, null, Emission(sinisterCrimson, 0.98f),
            trembleAngle, tapOrig, new Vector2((bladeLengthPx * 0.97f) / tapered.Width, crimsonCoreW / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, guardScreen, null, Emission(isFullCharge ? coreFlash : hotCoreCrimson, 0.96f),
            trembleAngle, tapOrig, new Vector2((bladeLengthPx * 0.90f) / tapered.Width, razorCoreW / tapered.Height), SpriteEffects.None, 0f);

        // ---------------------------------------------------------------------
        // D. ВЫСОКАЯ ЧЁРНАЯ ГАРДА МЕЧА С БАГРОВЫМ РЕБРОМ
        // ---------------------------------------------------------------------
        float guardHalfH = MathHelper.Lerp(46f, isFullCharge ? 142f : 102f, MathF.Pow(charge01, 0.8f)) * pulse;
        float guardThick = 24f * widthScale;

        for (int dir = -1; dir <= 1; dir += 2)
        {
            float gAng = trembleAngle + dir * MathHelper.PiOver2;
            sb.Draw(tapered, guardScreen, null, Emission(sinisterCrimson, 0.82f), gAng, tapOrig, new Vector2((guardHalfH * 1.08f) / tapered.Width, (guardThick * 1.32f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, guardScreen, null, Surface(pureBlack, 0.99f), gAng, tapOrig, new Vector2(guardHalfH / tapered.Width, (guardThick * 0.92f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, guardScreen, null, Emission(hotCoreCrimson, 0.95f), gAng, tapOrig, new Vector2((guardHalfH * 0.88f) / tapered.Width, (guardThick * 0.24f) / tapered.Height), SpriteEffects.None, 0f);
        }

        // ---------------------------------------------------------------------
        // E. ЧЁРНЫЕ МОЛНИИ ВДОЛЬ ЛЕЗВИЯ + 2.5D КОЛЬЦО ГАРДЫ
        // ---------------------------------------------------------------------
        float snap = MathF.Floor(time * 28f) + ageTicks / 2;
        int boltCount = isFullCharge ? 5 : 2;
        for (int b = 0; b < boltCount; b++)
        {
            float bSeed = snap * 9.3f + seed + b * 37.1f;
            float sideOff = (b - (boltCount - 1) * 0.5f) * 14f * widthScale;
            Vector2 bStart = guardScreen + perp * sideOff;
            Vector2 bEnd = guardScreen + fwd * (bladeLengthPx * MathHelper.Lerp(0.75f, 0.98f, Hash01(bSeed + 3.7f)));

            DrawBlackLightningArc(
                sb, bStart, bEnd,
                segments: 10,
                jagAmplitude: (isFullCharge ? 24f : 15f) * widthScale,
                thickness: (isFullCharge ? 4.4f : 3.0f) * widthScale,
                edgeColor: sinisterCrimson,
                seed: bSeed,
                withFork: isFullCharge,
                opacity: 0.98f
            );
        }

        Vector2 shockOrig = shock.Size() * 0.5f;
        float hubDiam = MathHelper.Lerp(44f, isFullCharge ? 122f : 88f, charge01) * pulse;
        Vector2 s25 = new((hubDiam * 0.30f) / shock.Width, hubDiam / shock.Height);
        sb.Draw(shock, guardScreen + fwd * 8f, null, Surface(pureBlack, 0.92f), trembleAngle, shockOrig, s25 * 1.18f, SpriteEffects.None, 0f);
        sb.Draw(shock, guardScreen + fwd * 8f, null, Emission(sinisterCrimson, 0.94f), trembleAngle, shockOrig, s25, SpriteEffects.None, 0f);

        sb.Draw(diamond, guardScreen, null, Emission(sinisterCrimson, 0.95f), trembleAngle, diamond.Size() * 0.5f, new Vector2((32f * widthScale) / diamond.Width, (20f * widthScale) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, guardScreen, null, Surface(pureBlack, 0.99f), trembleAngle, diamond.Size() * 0.5f, new Vector2((20f * widthScale) / diamond.Width, (12f * widthScale) / diamond.Height), SpriteEffects.None, 0f);

        if (isFullCharge)
        {
            DrawSharpCrossFlare(
                screenPos: guardScreen,
                forwardRotation: trembleAngle,
                progress: 0.14f,
                maxLengthPx: 290f * pulse,
                maxThicknessPx: 20f * pulse,
                darkColor: pureBlack,
                glowColor: sinisterCrimson,
                coreColor: coreFlash,
                opacity: 0.96f,
                crossRatio: 0.78f
            );
        }
    }
}

public sealed class UmbralEclipseVfxSystem : ModSystem
{
    public override void Load()
    {
        On_Main.DrawProjectiles += DrawUmbralEffectsAfterProjectiles;
    }

    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawUmbralEffectsAfterProjectiles;
        EffectDrawing.ClearUmbralVfx();
    }

    public override void ClearWorld() => EffectDrawing.ClearUmbralVfx();

    public override void PostUpdateProjectiles() => EffectDrawing.UpdateUmbralVfx();

    private static void DrawUmbralEffectsAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (Main.dedServ)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        EffectDrawing.DrawAllUmbralVfx(sb);
        sb.End();
    }
}
