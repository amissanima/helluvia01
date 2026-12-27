#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle MatinsMothDustParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(24, 42, 68),
        MainColor = new Color(188, 232, 255),
        CoreColor = Color.White,
        AlignToVelocity = false,
        BloomHalo = true,
        Lifetime = 24,
        Drag = 0.94f
    };

    public static readonly ParticleSystemStyle MatinsSilverPetalParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(34, 48, 72),
        MainColor = new Color(224, 240, 255),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.14f,
        BloomHalo = true,
        Lifetime = 26,
        Drag = 0.93f
    };

    private static readonly BurningShockwaveProfile MatinsHolySilverWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = Color.White,
        MidColor = new Color(214, 240, 255),
        TrailColor = new Color(128, 196, 248),
        StartRadiusPx = 16f,
        MaxRadiusPx = 210f,
        EdgeThicknessPx = 22f,
        TrailLengthPx = 98f,
        EdgeJaggednessPx = 12f,
        NoiseFrequency = 7.8f,
        TrailTurbulence = 0.44f,
        FlowSpeed = 4.2f,
        ExpandEasePower = 2.25f
    };

    private struct MatinsVfx
    {
        public bool Active;
        public byte Kind; // 1 = LmbMuzzle, 2 = MothBoostConsume, 3 = EmpoweredHolyBlast, 4 = MothSacrificeShield, 5 = MothSpawn
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxMatinsVfx = 56;
    private static readonly MatinsVfx[] _matinsVfx = new MatinsVfx[MaxMatinsVfx];
    private static int _matinsVfxCursor;

    public static void SpawnMatinsLmbMuzzle(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ) return;
        _matinsVfx[_matinsVfxCursor] = new MatinsVfx
        {
            Active = true, Kind = 1, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = 78f, Age = 0, MaxAge = 15, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _matinsVfxCursor = (_matinsVfxCursor + 1) % MaxMatinsVfx;

        SpawnParallaxNeedleWave(muzzleWorld, 16, 9f, 30f, new Color(216, 238, 255), Color.White, 0.89f, 7, 15, 1.15f, coneAngle: aimAngle, coneSpread: 0.78f);
        ParticleSystem.SpawnBurst(MatinsSilverPetalParticle, muzzleWorld, 10, 3f, 12f, 0.65f, 1.30f);
        ParticleSystem.SpawnBurst(MatinsMothDustParticle, muzzleWorld, 8, 2.5f, 10f, 0.60f, 1.15f);
    }

    public static void SpawnMatinsMothBoostConsume(Vector2 mothWorld, float crossAngle)
    {
        if (Main.dedServ) return;
        _matinsVfx[_matinsVfxCursor] = new MatinsVfx
        {
            Active = true, Kind = 2, WorldPos = mothWorld, Angle = crossAngle,
            RadiusPx = 135f, Age = 0, MaxAge = 20, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _matinsVfxCursor = (_matinsVfxCursor + 1) % MaxMatinsVfx;

        SpawnParallaxNeedleWave(mothWorld, 24, 12f, 44f, new Color(188, 234, 255), Color.White, 0.90f, 9, 19, 1.38f, coneAngle: crossAngle + MathHelper.Pi, coneSpread: 0.82f);
        ParticleSystem.SpawnBurst(MatinsSilverPetalParticle, mothWorld, 18, 3.5f, 15f, 0.80f, 1.55f);
        ParticleSystem.SpawnBurst(MatinsMothDustParticle, mothWorld, 14, 3f, 13f, 0.75f, 1.45f);
    }

    public static void SpawnMatinsEmpoweredHolyBlast(Vector2 epicenterWorld, float radiusPx = 195f)
    {
        if (Main.dedServ) return;
        _matinsVfx[_matinsVfxCursor] = new MatinsVfx
        {
            Active = true, Kind = 3, WorldPos = epicenterWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = 28, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _matinsVfxCursor = (_matinsVfxCursor + 1) % MaxMatinsVfx;

        SpawnParallaxNeedleWave(epicenterWorld, 28, 12f, 44f, new Color(216, 240, 255), Color.White, 0.90f, 10, 20, 1.45f);
        ParticleSystem.SpawnBurst(MatinsSilverPetalParticle, epicenterWorld, 20, 4f, 16f, 0.85f, 1.70f);
        ParticleSystem.SpawnBurst(MatinsMothDustParticle, epicenterWorld, 14, 3.5f, 14f, 0.80f, 1.50f);
    }

    public static void SpawnMatinsMothSacrifice(Vector2 mothWorld)
    {
        if (Main.dedServ) return;
        _matinsVfx[_matinsVfxCursor] = new MatinsVfx
        {
            Active = true, Kind = 4, WorldPos = mothWorld, Angle = 0f,
            RadiusPx = 96f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _matinsVfxCursor = (_matinsVfxCursor + 1) % MaxMatinsVfx;
        SpawnParallaxNeedleWave(mothWorld, 14, 8f, 26f, new Color(168, 228, 255), Color.White, 0.89f, 7, 15, 1.05f);
        ParticleSystem.SpawnBurst(MatinsSilverPetalParticle, mothWorld, 12, 3f, 12f, 0.65f, 1.30f);
    }

    public static void SpawnMatinsMothBorn(Vector2 posWorld)
    {
        if (Main.dedServ) return;
        _matinsVfx[_matinsVfxCursor] = new MatinsVfx
        {
            Active = true, Kind = 5, WorldPos = posWorld, Angle = 0f,
            RadiusPx = 76f, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _matinsVfxCursor = (_matinsVfxCursor + 1) % MaxMatinsVfx;
        ParticleSystem.SpawnBurst(MatinsMothDustParticle, posWorld, 10, 2.5f, 10f, 0.60f, 1.20f);
    }

    internal static void ClearMatinsVfx() => Array.Clear(_matinsVfx, 0, _matinsVfx.Length);

    internal static void UpdateMatinsVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxMatinsVfx; i++)
        {
            if (!_matinsVfx[i].Active) continue;
            _matinsVfx[i].Age++;
            if (_matinsVfx[i].Age >= _matinsVfx[i].MaxAge)
                _matinsVfx[i].Active = false;
        }
    }

    public static void DrawMatinsChargeVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float charge01, float seed, Matrix? transformMatrix = null)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzleWorld = crossbowWorld + fwd * 28f;
        Vector2 muzzle = muzzleWorld - Main.screenPosition;

        Color slate = new(34, 48, 72);
        Color silver = new(220, 238, 255);
        Color lunarCyan = new(158, 224, 255);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Lighting.AddLight(muzzleWorld, new Vector3(0.95f, 1.05f, 1.25f) * (0.45f + 0.65f * t));

        sb.Draw(bloom, muzzle, null, Emission(lunarCyan, 0.62f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(18f, 56f, ease) / bloom.Width, SpriteEffects.None, 0f);
        Draw3DGyroscopeQuad(sb, SeraphicRuneRing, muzzleWorld, MathHelper.Lerp(18f, 46f, ease), time * 4.8f + seed, 0.36f, 1.12f, aimAngle, silver * (0.86f * t), true, view, passes: 1);
        DrawSapphireRays(sb, muzzle, MathHelper.Lerp(38f, 108f, ease), aimAngle + time * 1.1f, lunarCyan, silver, Color.White, 0.80f * t, 1.45f, 0.16f, view);

        float ringD = MathHelper.Lerp(74f, 18f, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzle, null, Emission(silver, 0.92f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-18f, 30f);
        sb.Draw(ribbon, barPos - new Vector2(1.5f, 0f), null, Surface(slate, 0.86f), 0f, ribOrig, new Vector2(39f / ribbon.Width, 5.8f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(silver, 0.96f), 0f, ribOrig, new Vector2((36f * t) / ribbon.Width, 2.6f / ribbon.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Выровненный серебряный святой крест (ЛКМ Matins): компактные пропорции и чистая читаемость!
    /// </summary>
    public static void DrawMatinsSilverHolyCross(SpriteBatch sb, ReadOnlySpan<Vector2> trailWorld, Vector2 headWorld, float moveAngle, bool isEmpowered, Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color darkSlate = new(24, 38, 62);
        Color silver = new(224, 240, 255);
        Color lunarCyan = new(148, 224, 255);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: isEmpowered ? 18f : 11f,
                darkOutlineColor: darkSlate,
                primaryGlowColor: isEmpowered ? lunarCyan : silver,
                coreGlowColor: Color.White,
                opacity: isEmpowered ? 0.96f : 0.88f,
                darkAlpha: 0.50f,
                widthTaperPower: 1.46f,
                alphaFadePower: 1.68f,
                coreWidthRatio: 0.42f,
                headOverlapPx: isEmpowered ? 6f : 4f,
                transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Vector2 fwd = moveAngle.ToRotationVector2();
        Vector2 hub = sc - fwd * 5f;

        Texture2D bloom = SoftBloomCircle;
        Texture2D tapered = TaperedRay;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        float scale = isEmpowered ? 0.90f : 0.72f;
        float fwdLen = 48f * scale;
        float backLen = 24f * scale;
        float armLen = 24f * scale;
        float thick = 6.2f * scale;

        sb.Draw(bloom, hub, null, Emission(isEmpowered ? lunarCyan : silver, isEmpowered ? 0.82f : 0.54f), 0f, bloom.Size() * 0.5f, (isEmpowered ? 62f : 42f) / bloom.Width, SpriteEffects.None, 0f);
        if (isEmpowered)
            DrawSapphireRays(sb, hub, 78f, moveAngle + Main.GlobalTimeWrappedHourly * 3.5f, lunarCyan, silver, Color.White, 0.96f, 1.55f, 0.16f, view);

        sb.Draw(tapered, hub, null, Surface(darkSlate, 0.88f), moveAngle, tapOrig, new Vector2((fwdLen * 1.06f) / tapered.Width, (thick * 1.55f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, hub, null, Emission(isEmpowered ? lunarCyan : silver, 0.96f), moveAngle, tapOrig, new Vector2(fwdLen / tapered.Width, (thick * 1.12f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, hub, null, Emission(Color.White, 1.0f), moveAngle, tapOrig, new Vector2((fwdLen * 0.92f) / tapered.Width, (thick * 0.48f) / tapered.Height), SpriteEffects.None, 0f);

        sb.Draw(tapered, hub, null, Surface(darkSlate, 0.86f), moveAngle + MathHelper.Pi, tapOrig, new Vector2((backLen * 1.06f) / tapered.Width, (thick * 1.48f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, hub, null, Emission(silver, 0.96f), moveAngle + MathHelper.Pi, tapOrig, new Vector2(backLen / tapered.Width, (thick * 1.05f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, hub, null, Emission(Color.White, 0.98f), moveAngle + MathHelper.Pi, tapOrig, new Vector2((backLen * 0.88f) / tapered.Width, (thick * 0.44f) / tapered.Height), SpriteEffects.None, 0f);

        for (int s = -1; s <= 1; s += 2)
        {
            float ba = moveAngle + s * MathHelper.PiOver2;
            sb.Draw(tapered, hub, null, Surface(darkSlate, 0.88f), ba, tapOrig, new Vector2((armLen * 1.08f) / tapered.Width, (thick * 1.50f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, hub, null, Emission(isEmpowered ? lunarCyan : silver, 0.96f), ba, tapOrig, new Vector2(armLen / tapered.Width, (thick * 1.06f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, hub, null, Emission(Color.White, 1.0f), ba, tapOrig, new Vector2((armLen * 0.90f) / tapered.Width, (thick * 0.44f) / tapered.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, hub, null, Emission(Color.White, 1.0f), moveAngle, diamond.Size() * 0.5f, new Vector2((12f * scale) / diamond.Width, (9f * scale) / diamond.Height), SpriteEffects.None, 0f);
    }

    public static void DrawMatinsLunarMoth(SpriteBatch sb, Vector2 mothWorld, float orbitTangentAngle, float open01, float seed, Matrix? transformMatrix = null)
    {
        if (Main.dedServ || open01 <= 0.01f) return;
        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 sc = mothWorld - Main.screenPosition;

        Color darkSlate = new(24, 38, 62);
        Color silver = new(226, 242, 255);
        Color lunarCyan = new(152, 226, 255);

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D star = PointedStarRay;

        float flap = MathF.Sin(time * 22f + seed) * 0.48f;
        float pulse = 0.88f + 0.12f * MathF.Sin(time * 7.5f + seed);

        Lighting.AddLight(mothWorld, new Vector3(0.75f, 0.92f, 1.15f) * open01);

        sb.Draw(bloom, sc, null, Emission(lunarCyan, 0.52f * open01 * pulse), 0f, bloom.Size() * 0.5f, 54f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(silver, 0.58f * open01), time * 2.2f + seed, shock.Size() * 0.5f, (42f * open01) / shock.Width, SpriteEffects.None, 0f);

        for (int side = -1; side <= 1; side += 2)
        {
            float upperA = -MathHelper.PiOver2 + side * (0.68f + flap);
            Vector2 uPos = sc + new Vector2(side * 8f, -4f);
            sb.Draw(diamond, uPos, null, Surface(darkSlate, 0.85f * open01), upperA, diamond.Size() * 0.5f, new Vector2(34f / diamond.Width, 13.5f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, uPos, null, Emission(lunarCyan, 0.92f * open01), upperA, diamond.Size() * 0.5f, new Vector2(28f / diamond.Width, 9.5f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, uPos, null, Emission(Color.White, 0.95f * open01), upperA, diamond.Size() * 0.5f, new Vector2(18f / diamond.Width, 4.2f / diamond.Height), SpriteEffects.None, 0f);

            float lowerA = MathHelper.PiOver2 - side * (0.58f + flap * 0.7f);
            Vector2 lPos = sc + new Vector2(side * 6f, 6f);
            sb.Draw(diamond, lPos, null, Surface(darkSlate, 0.82f * open01), lowerA, diamond.Size() * 0.5f, new Vector2(24f / diamond.Width, 9.5f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, lPos, null, Emission(silver, 0.90f * open01), lowerA, diamond.Size() * 0.5f, new Vector2(19f / diamond.Width, 6.2f / diamond.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(star, sc, null, Emission(Color.White, 0.98f * open01), MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(22f / star.Width, 3.6f / star.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Emission(Color.White, 0.95f * open01), 0f, bloom.Size() * 0.5f, 14f / bloom.Width, SpriteEffects.None, 0f);
    }

    public static void DrawMatinsGracefulBeam(SpriteBatch sb, Vector2 bottomWorld, Vector2 topWorld, float widthPx, float lifeProgress, float seed, Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        float envIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(lifeProgress / 0.08f, 0f, 1f));
        float envOut = MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - lifeProgress) / 0.14f, 0f, 1f));
        float alpha = envIn * envOut;
        if (alpha <= 0.01f) return;

        Vector2 sTop = topWorld - Main.screenPosition;
        Vector2 sBot = bottomWorld - Main.screenPosition;
        float height = MathF.Max(120f, sBot.Y - sTop.Y);

        Color softSky = new(138, 212, 255);
        Color silverPearl = new(226, 242, 255);
        Color pureIvory = Color.White;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        float w = widthPx * (0.95f + 0.05f * MathF.Sin(time * 5.2f + seed)) * alpha;

        int lSteps = Math.Clamp((int)(height / 86f), 4, 14);
        for (int li = 0; li <= lSteps; li++)
            Lighting.AddLight(Vector2.Lerp(bottomWorld, topWorld, li / (float)lSteps), new Vector3(1.10f, 1.24f, 1.42f) * alpha);

        sb.Draw(ribbon, sTop, null, Emission(softSky, 0.28f * alpha), MathHelper.PiOver2, ribOrig, new Vector2(height / ribbon.Width, (w * 2.35f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, sTop, null, Emission(silverPearl, 0.36f * alpha), MathHelper.PiOver2, ribOrig, new Vector2(height / ribbon.Width, (w * 1.45f) / ribbon.Height), SpriteEffects.None, 0f);

        const int cPts = 14;
        Span<Vector2> spine = stackalloc Vector2[cPts];
        for (int i = 0; i < cPts; i++)
        {
            float u = i / (float)(cPts - 1);
            float gentleSway = MathF.Sin(u * 6f - time * 4.5f + seed) * 6.5f * MathF.Sin(u * MathHelper.Pi);
            spine[i] = new Vector2(bottomWorld.X + gentleSway, MathHelper.Lerp(bottomWorld.Y, topWorld.Y, u));
        }

        DrawCurvedRibbonMesh(spine, w * 1.05f, softSky, silverPearl, pureIvory, scrollSpeed: 3.6f, turbulence: 0.34f, opacity: 0.88f * alpha, taperStart: true, taperEnd: false, transformMatrix: view);
        DrawCurvedRibbonMesh(spine, w * 0.44f, silverPearl, pureIvory, pureIvory, scrollSpeed: 5.2f, turbulence: 0.22f, opacity: 0.94f * alpha, taperStart: true, taperEnd: false, transformMatrix: view);

        const int rings = 5;
        for (int k = 0; k < rings; k++)
        {
            float frac = ((k / (float)rings) + time * 0.42f) % 1f;
            float rFade = MathF.Sin(frac * MathHelper.Pi) * alpha;
            if (rFade <= 0.04f) continue;

            Vector2 rWorld = Vector2.Lerp(bottomWorld, topWorld, frac);
            float rRad = w * MathHelper.Lerp(0.68f, 1.05f, frac);
            Draw3DGyroscopeQuad(
                sb,
                k % 2 == 0 ? SeraphicRuneRing : SoftShockwaveRing,
                rWorld,
                rRad,
                (k % 2 == 0 ? 1f : -1f) * time * 2.2f + k * 1.4f + seed,
                pitchX: 1.24f,
                yawY: 0.06f * MathF.Sin(time * 2f + k),
                rollAfterZ: 0f,
                tint: (k % 2 == 0 ? silverPearl : softSky) * (0.78f * rFade),
                additive: true,
                transformMatrix: view,
                passes: 1
            );
        }

        Vector2 baseHalo = new((w * 2.4f) / bloom.Width, (w * 0.85f) / bloom.Height);
        sb.Draw(bloom, sBot, null, Emission(softSky, 0.56f * alpha), 0f, bloom.Size() * 0.5f, baseHalo, SpriteEffects.None, 0f);
        sb.Draw(bloom, sBot, null, Emission(pureIvory, 0.72f * alpha), 0f, bloom.Size() * 0.5f, baseHalo * 0.48f, SpriteEffects.None, 0f);
        DrawSapphireRays(sb, sBot, w * 2.2f, time * 0.55f + seed, softSky, silverPearl, pureIvory, 0.82f * alpha, 1.50f, 0.16f, view);
        Draw3DGyroscopeQuad(sb, SeraphicRuneRing, bottomWorld, w * 0.92f, time * 2.4f + seed, 1.24f, 0.05f, 0f, silverPearl * (0.88f * alpha), true, view, passes: 2);
    }

    internal static void DrawAllMatinsWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ) return;

        bool any = false;
        for (int i = 0; i < MaxMatinsVfx; i++)
            if (_matinsVfx[i].Active) { any = true; break; }
        if (!any) return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view
        );

        Color slate = new(28, 44, 72);
        Color silver = new(224, 240, 255);
        Color lunarCyan = new(148, 224, 255);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxMatinsVfx; i++)
        {
            ref readonly MatinsVfx v = ref _matinsVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.26f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(16f, v.RadiusPx * 1.9f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                Lighting.AddLight(v.WorldPos, new Vector3(0.95f, 1.08f, 1.28f) * fade);
                sb.Draw(bloom, sc, null, Emission(lunarCyan, 0.72f * fade), 0f, bloom.Size() * 0.5f, (d * 0.95f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(silver, 0.95f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(44f, 132f, ease), v.Angle + p * 1.4f + v.Seed, lunarCyan, silver, Color.White, 0.96f * fade, 1.45f, 0.16f, view);
                DrawSharpCrossFlare(sc, v.Angle, p, 148f, 12f, slate, silver, Color.White, fade, 0.80f);
            }
            else if (v.Kind == 2)
            {
                float d = MathHelper.Lerp(24f, v.RadiusPx * 1.9f, ease);
                Vector2 s25 = new((d * 0.32f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(lunarCyan, 0.96f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(Color.White, 0.92f * fade), v.Angle, shock.Size() * 0.5f, s25 * 0.78f, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(64f, 210f, ease), v.Angle + p * 2.0f + v.Seed, lunarCyan, silver, Color.White, 1.25f * fade, 1.60f, 0.16f, view);
                DrawSharpCrossFlare(sc, v.Angle, p, 215f, 16f, slate, lunarCyan, Color.White, fade, 0.88f);
            }
            else if (v.Kind == 3)
            {
                BurningShockwaveProfile w = MatinsHolySilverWave with { MaxRadiusPx = v.RadiusPx * 1.15f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.30f, transformMatrix: view);
                sb.Draw(bloom, sc, null, Emission(lunarCyan, 0.78f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.50f * (0.4f + 0.6f * ease)) / bloom.Width, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(95f, v.RadiusPx * 2.25f, ease), time * 2.0f + v.Seed, lunarCyan, silver, Color.White, 1.48f * fade, 1.75f, 0.16f, view);
                DrawSeraphicRiftSlash(sc, MathHelper.PiOver4, p, MathHelper.Lerp(56f, v.RadiusPx * 1.45f, ease), MathHelper.Lerp(28f, 5f, p), slate, lunarCyan, silver, Color.White, fade);
                DrawSeraphicRiftSlash(sc, -MathHelper.PiOver4, p, MathHelper.Lerp(56f, v.RadiusPx * 1.45f, ease), MathHelper.Lerp(28f, 5f, p), slate, lunarCyan, silver, Color.White, fade);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.90f, 20f, slate, silver, Color.White, fade, 0.92f);
            }
            else if (v.Kind == 4 || v.Kind == 5)
            {
                float d = MathHelper.Lerp(18f, v.RadiusPx * 1.8f, ease);
                sb.Draw(shock, sc, null, Emission(lunarCyan, 0.90f * fade), p * 2f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.5f, 11f, slate, lunarCyan, Color.White, fade, 0.85f);
            }
        }

        sb.End();
    }
}

public sealed class MatinsVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawMatinsAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawMatinsAfterProjectiles;
        EffectDrawing.ClearMatinsVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearMatinsVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateMatinsVfx();

    private static void DrawMatinsAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllMatinsWorldVfx(Main.spriteBatch);
    }
}
