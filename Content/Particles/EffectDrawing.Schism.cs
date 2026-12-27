#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle SchismObsidianParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(4, 4, 8),
        MainColor = new Color(168, 178, 206),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.14f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle SchismCrimsonParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(18, 2, 6),
        MainColor = new Color(242, 24, 54),
        CoreColor = new Color(255, 224, 178),
        AlignToVelocity = false,
        AngularVelocity = 0.18f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    private static readonly BurningShockwaveProfile SchismBlackKillWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = new Color(248, 250, 255),
        MidColor = new Color(148, 158, 186),
        TrailColor = new Color(8, 8, 14),
        StartRadiusPx = 12f,
        MaxRadiusPx = 112f,
        EdgeThicknessPx = 15f,
        TrailLengthPx = 56f,
        EdgeJaggednessPx = 14f,
        NoiseFrequency = 9.2f,
        TrailTurbulence = 0.72f,
        FlowSpeed = 4.6f,
        ExpandEasePower = 2.35f
    };

    private static readonly BurningShockwaveProfile SchismComboWave = BurningShockwaveProfile.SolarCrimson with
    {
        CoreColor = new Color(255, 224, 178),
        MidColor = new Color(242, 22, 52),
        TrailColor = new Color(8, 4, 12),
        StartRadiusPx = 14f,
        MaxRadiusPx = 155f,
        EdgeThicknessPx = 18f,
        TrailLengthPx = 74f,
        EdgeJaggednessPx = 16f,
        NoiseFrequency = 9.4f,
        TrailTurbulence = 0.76f,
        FlowSpeed = 5.0f,
        ExpandEasePower = 2.30f
    };

    private struct SchismTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = StanceSwap, 2 = MuzzleShot, 3 = CrossHit, 4 = BlackKillExplosion, 5 = BlackToRedComboExplosion150
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public bool IsRed;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxSchismVfx = 64;
    private static readonly SchismTransientVfx[] _schismVfx = new SchismTransientVfx[MaxSchismVfx];
    private static int _schismVfxCursor;

    public static void SpawnSchismStanceSwap(Vector2 playerWorld, bool toRed)
    {
        if (Main.dedServ)
            return;

        _schismVfx[_schismVfxCursor] = new SchismTransientVfx
        {
            Active = true, Kind = 1, WorldPos = playerWorld, Angle = 0f,
            RadiusPx = 88f, IsRed = toRed, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _schismVfxCursor = (_schismVfxCursor + 1) % MaxSchismVfx;

        Color glow = toRed ? new Color(242, 24, 54) : new Color(185, 196, 224);
        Color core = toRed ? new Color(255, 228, 186) : Color.White;
        SpawnParallaxNeedleWave(playerWorld, 14, 9f, 26f, glow, core, 0.89f, 8, 15, 1.0f);
        ParticleSystem.SpawnBurst(toRed ? SchismCrimsonParticle : SchismObsidianParticle, playerWorld, 10, 3f, 11f, 0.75f, 1.35f);
    }

    public static void SpawnSchismMuzzleShot(Vector2 muzzleWorld, float aimAngle, bool isRed)
    {
        if (Main.dedServ)
            return;

        _schismVfx[_schismVfxCursor] = new SchismTransientVfx
        {
            Active = true, Kind = 2, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = isRed ? 74f : 62f, IsRed = isRed, Age = 0, MaxAge = 15, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _schismVfxCursor = (_schismVfxCursor + 1) % MaxSchismVfx;

        Color glow = isRed ? new Color(242, 24, 54) : new Color(186, 196, 224);
        Color core = isRed ? new Color(255, 232, 188) : Color.White;
        SpawnParallaxNeedleWave(
            muzzleWorld, isRed ? 14 : 10, 8f, isRed ? 28f : 22f,
            glow, core, 0.89f, 7, 14, isRed ? 1.05f : 0.90f,
            coneAngle: aimAngle + MathHelper.Pi, coneSpread: 1.0f
        );
        ParticleSystem.SpawnBurst(isRed ? SchismCrimsonParticle : SchismObsidianParticle, muzzleWorld, isRed ? 8 : 6, 3f, 11f, 0.70f, 1.30f);
    }

    public static void SpawnSchismCrossHit(Vector2 hitWorld, float impactAngle, bool isRed)
    {
        if (Main.dedServ)
            return;

        _schismVfx[_schismVfxCursor] = new SchismTransientVfx
        {
            Active = true, Kind = 3, WorldPos = hitWorld, Angle = impactAngle,
            RadiusPx = isRed ? 115f : 86f, IsRed = isRed, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _schismVfxCursor = (_schismVfxCursor + 1) % MaxSchismVfx;

        Color glow = isRed ? new Color(245, 24, 58) : new Color(190, 200, 226);
        Color core = isRed ? new Color(255, 236, 196) : Color.White;
        SpawnParallaxNeedleWave(hitWorld, isRed ? 12 : 9, 9f, 26f, glow, core, 0.89f, 7, 14, isRed ? 1.15f : 0.95f);
    }

    public static void SpawnSchismBlackKillExplosion(Vector2 epicenterWorld, float radiusPx = 100f)
    {
        if (Main.dedServ)
            return;

        _schismVfx[_schismVfxCursor] = new SchismTransientVfx
        {
            Active = true, Kind = 4, WorldPos = epicenterWorld, Angle = 0f,
            RadiusPx = radiusPx, IsRed = false, Age = 0, MaxAge = 22, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _schismVfxCursor = (_schismVfxCursor + 1) % MaxSchismVfx;

        SpawnParallaxNeedleWave(
            epicenterWorld, 18, 10f, 30f,
            new Color(14, 14, 22), new Color(225, 232, 248), 0.89f, 8, 16, 1.15f
        );
        ParticleSystem.SpawnBurst(SchismObsidianParticle, epicenterWorld, 12, 3f, 12f, 0.85f, 1.50f);
    }

    /// <summary>
    /// Небольшой багрово-обсидиановый взрыв связки Чёрная -> Красная (150% урона)!
    /// </summary>
    public static void SpawnSchismComboExplosion(Vector2 epicenterWorld, float radiusPx = 145f)
    {
        if (Main.dedServ)
            return;

        _schismVfx[_schismVfxCursor] = new SchismTransientVfx
        {
            Active = true, Kind = 5, WorldPos = epicenterWorld, Angle = 0f,
            RadiusPx = radiusPx, IsRed = true, Age = 0, MaxAge = 22, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _schismVfxCursor = (_schismVfxCursor + 1) % MaxSchismVfx;

        SpawnParallaxNeedleWave(epicenterWorld, 20, 11f, 36f, new Color(242, 22, 52), new Color(255, 228, 178), 0.89f, 8, 17, 1.25f);
        SpawnParallaxNeedleWave(epicenterWorld, 12, 9f, 28f, new Color(12, 10, 18), new Color(206, 218, 244), 0.89f, 7, 15, 1.05f);
        ParticleSystem.SpawnBurst(SchismCrimsonParticle, epicenterWorld, 14, 3.5f, 14f, 0.85f, 1.55f);
        ParticleSystem.SpawnBurst(SchismObsidianParticle, epicenterWorld, 8, 3f, 12f, 0.75f, 1.35f);
    }

    internal static void ClearSchismVfx() => Array.Clear(_schismVfx, 0, _schismVfx.Length);

    internal static void UpdateSchismVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxSchismVfx; i++)
        {
            if (!_schismVfx[i].Active) continue;
            _schismVfx[i].Age++;
            if (_schismVfx[i].Age >= _schismVfx[i].MaxAge)
                _schismVfx[i].Active = false;
        }
    }

    private static void DrawGothicCrossShape(
        SpriteBatch sb,
        Vector2 screenCenter,
        float rotation,
        float longLen,
        float crossLen,
        float thickness,
        Color darkCol,
        Color mainCol,
        Color coreCol,
        float opacity)
    {
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Vector2 dOrig = diamond.Size() * 0.5f;
        Vector2 sOrig = star.Size() * 0.5f;

        Vector2 fwd = rotation.ToRotationVector2();
        Vector2 crossBarPos = screenCenter + fwd * (longLen * 0.14f);

        sb.Draw(diamond, screenCenter, null, Surface(darkCol, 0.98f * opacity), rotation, dOrig, new Vector2((longLen * 1.16f) / diamond.Width, (thickness * 1.62f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, screenCenter, null, Emission(mainCol, 0.96f * opacity), rotation, dOrig, new Vector2(longLen / diamond.Width, thickness / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, screenCenter, null, Emission(coreCol, 0.98f * opacity), rotation, sOrig, new Vector2((longLen * 0.86f) / star.Width, (thickness * 0.36f) / star.Height), SpriteEffects.None, 0f);

        float perpRot = rotation + MathHelper.PiOver2;
        float barThick = thickness * 0.86f;
        sb.Draw(diamond, crossBarPos, null, Surface(darkCol, 0.98f * opacity), perpRot, dOrig, new Vector2((crossLen * 1.16f) / diamond.Width, (barThick * 1.62f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, crossBarPos, null, Emission(mainCol, 0.96f * opacity), perpRot, dOrig, new Vector2(crossLen / diamond.Width, barThick / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, crossBarPos, null, Emission(coreCol, 0.98f * opacity), perpRot, sOrig, new Vector2((crossLen * 0.84f) / star.Width, (barThick * 0.36f) / star.Height), SpriteEffects.None, 0f);
    }

    public static void DrawSchismStanceAuraBehindPlayer(
        SpriteBatch sb,
        Vector2 playerWorldCenter,
        bool isRedStance,
        float swapPulse01,
        float blackReady01,
        float redReady01,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 sc = playerWorldCenter - Main.screenPosition;

        Color pitchBlack = new(6, 4, 10);
        Color silver = new(196, 208, 236);
        Color arterial = new(242, 22, 52);
        Color paleGold = new(255, 222, 168);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D hex = CursedHexSeal;

        float beat = EvaluateHeartbeatPulse(time, isRedStance ? 2.15f : 1.35f);
        float haloR = 38f + 7f * beat + 14f * swapPulse01;

        if (isRedStance)
        {
            sb.Draw(bloom, sc, null, Surface(new Color(18, 2, 5), 0.55f), 0f, bloom.Size() * 0.5f, (haloR * 2.55f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, sc, null, Emission(arterial, 0.34f + 0.24f * beat), 0f, bloom.Size() * 0.5f, (haloR * 2.45f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(hex, sc, null, Emission(arterial, 0.52f + 0.28f * beat), time * 1.8f, hex.Size() * 0.5f, (haloR * 2.15f) / hex.Width, SpriteEffects.None, 0f);

            DrawGothicCrossShape(
                sb, sc + new Vector2(0f, -4f), -MathHelper.PiOver2,
                longLen: 74f + 12f * beat, crossLen: 50f + 8f * beat, thickness: 6.2f,
                darkCol: pitchBlack, mainCol: arterial, coreCol: paleGold, opacity: 0.42f + 0.28f * beat
            );
            Draw3DGyroscopeQuad(sb, DemonicRuneRing, playerWorldCenter, haloR * 1.12f, time * 2.8f, 0.92f, 0.34f, 0.14f, arterial * (0.64f + 0.24f * beat), true, view, passes: 1);
        }
        else
        {
            sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.72f), 0f, bloom.Size() * 0.5f, (haloR * 2.55f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, sc, null, Emission(silver, 0.22f + 0.14f * beat), 0f, bloom.Size() * 0.5f, (haloR * 2.25f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, sc, null, Surface(pitchBlack, 0.85f), -time * 1.4f, shock.Size() * 0.5f, (haloR * 2.18f) / shock.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, sc, null, Emission(silver, 0.55f + 0.22f * beat), -time * 1.4f, shock.Size() * 0.5f, (haloR * 2.08f) / shock.Width, SpriteEffects.None, 0f);

            DrawGothicCrossShape(
                sb, sc + new Vector2(0f, -4f), -MathHelper.PiOver2,
                longLen: 72f + 10f * beat, crossLen: 48f + 6f * beat, thickness: 5.8f,
                darkCol: pitchBlack, mainCol: silver, coreCol: Color.White, opacity: 0.36f + 0.20f * beat
            );
            Draw3DGyroscopeQuad(sb, SeraphicRuneRing, playerWorldCenter, haloR * 1.05f, -time * 2.0f, 0.86f, -0.28f, -0.12f, silver * (0.48f + 0.18f * beat), true, view, passes: 1);
        }

        DrawSchismDualCooldownPips(sb, sc + new Vector2(0f, -46f), isRedStance, blackReady01, redReady01, comboPrimed: false);
    }

    private static void DrawSchismDualCooldownPips(
        SpriteBatch sb,
        Vector2 centerScreen,
        bool activeIsRed,
        float blackReady01,
        float redReady01,
        bool comboPrimed)
    {
        Color pitchBlack = new(6, 4, 10);
        Color silver = new(206, 218, 244);
        Color arterial = new(245, 28, 62);
        Color paleGold = new(255, 228, 178);
        Texture2D shock = SoftShockwaveRing;

        Vector2 leftPos = centerScreen + new Vector2(-14f, 0f);
        Vector2 rightPos = centerScreen + new Vector2(14f, 0f);

        float bScale = !activeIsRed ? 1.15f : 0.85f;
        float bOp = blackReady01 >= 0.999f ? 0.95f : MathHelper.Lerp(0.18f, 0.55f, blackReady01);
        if (!activeIsRed)
            sb.Draw(shock, leftPos, null, Emission(silver, 0.65f), 0f, shock.Size() * 0.5f, 22f / shock.Width, SpriteEffects.None, 0f);
        DrawGothicCrossShape(sb, leftPos, -MathHelper.PiOver2, 16f * bScale, 11f * bScale, 3.0f * bScale, pitchBlack, silver, Color.White, bOp);

        float rScale = activeIsRed ? (comboPrimed ? 1.32f : 1.15f) : (comboPrimed ? 1.05f : 0.85f);
        float rOp = redReady01 >= 0.999f ? 0.98f : MathHelper.Lerp(0.18f, 0.55f, redReady01);
        if (activeIsRed || comboPrimed)
            sb.Draw(shock, rightPos, null, Emission(comboPrimed ? paleGold : arterial, comboPrimed ? 0.92f : 0.72f), 0f, shock.Size() * 0.5f, (comboPrimed ? 26f : 22f) / shock.Width, SpriteEffects.None, 0f);
        DrawGothicCrossShape(sb, rightPos, -MathHelper.PiOver2, 16f * rScale, 11f * rScale, 3.0f * rScale, pitchBlack, arterial, comboPrimed ? Color.White : paleGold, rOp);
    }

    public static void DrawSchismChargeVfx(
        SpriteBatch sb,
        Vector2 crossbowWorld,
        float aimAngle,
        float charge01,
        bool isRedStance,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzleWorld = crossbowWorld + fwd * 28f;
        Vector2 muzzleScreen = muzzleWorld - Main.screenPosition;

        Color pitchBlack = new(6, 3, 10);
        Color mainCol = isRedStance ? new Color(245, 24, 56) : new Color(196, 208, 238);
        Color coreCol = isRedStance ? new Color(255, 232, 184) : Color.White;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        if (!isRedStance)
        {
            DrawDimensionalTear(
                worldCenter: muzzleWorld,
                rotation: aimAngle + MathHelper.PiOver2,
                lengthPx: MathHelper.Lerp(18f, 54f, ease),
                widthPx: MathHelper.Lerp(8f, 24f, ease),
                openProgress: ease,
                seed: seed,
                abyssColor: pitchBlack,
                nebulaColor: new Color(92, 102, 134),
                rimColor: mainCol,
                intensity: 1.15f * ease,
                transformMatrix: view
            );
        }
        else
        {
            float sightLen = MathHelper.Lerp(90f, 380f, ease);
            sb.Draw(ribbon, muzzleScreen, null, Emission(mainCol, 0.52f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(6f, 1.8f, t) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, muzzleScreen, null, Emission(coreCol, 0.65f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(2.4f, 0.8f, t) / ribbon.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(bloom, muzzleScreen, null, Surface(pitchBlack, 0.72f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(20f, 52f, ease) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, muzzleScreen, null, Emission(mainCol, 0.52f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(20f, 54f, ease) / bloom.Width, SpriteEffects.None, 0f);

        float ringD = MathHelper.Lerp(70f, 18f, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzleScreen, null, Emission(mainCol, 0.90f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        DrawGothicCrossShape(
            sb,
            muzzleScreen,
            aimAngle,
            longLen: MathHelper.Lerp(18f, isRedStance ? 52f : 44f, ease),
            crossLen: MathHelper.Lerp(12f, isRedStance ? 34f : 28f, ease),
            thickness: MathHelper.Lerp(3.2f, isRedStance ? 7.8f : 6.6f, ease),
            darkCol: pitchBlack,
            mainCol: mainCol,
            coreCol: coreCol,
            opacity: 0.45f + 0.55f * ease
        );
    }

    public static void DrawSchismCrossProjectile(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        bool isRedStance,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color pitchBlack = new(5, 3, 10);
        Color mainCol = isRedStance ? new Color(245, 24, 58) : new Color(188, 200, 232);
        Color coreCol = isRedStance ? new Color(255, 234, 188) : Color.White;

        DrawSeamlessTaperedTrailMesh(
            sb,
            headWorld: headWorld,
            trailWorld: trailWorld,
            maxWidthPx: isRedStance ? 13.5f : 11f,
            darkOutlineColor: pitchBlack,
            primaryGlowColor: isRedStance ? mainCol : new Color(56, 62, 86),
            coreGlowColor: isRedStance ? coreCol : mainCol,
            opacity: isRedStance ? 0.88f : 0.82f,
            darkAlpha: isRedStance ? 0.68f : 0.88f,
            widthTaperPower: 1.52f,
            alphaFadePower: 1.75f,
            coreWidthRatio: 0.34f,
            headOverlapPx: 4f,
            transformMatrix: view
        );

        Vector2 headScreen = headWorld - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;

        sb.Draw(bloom, headScreen, null, Surface(pitchBlack, isRedStance ? 0.70f : 0.86f), 0f, bloom.Size() * 0.5f, (isRedStance ? 34f : 30f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headScreen, null, Emission(mainCol, isRedStance ? 0.62f : 0.42f), 0f, bloom.Size() * 0.5f, (isRedStance ? 38f : 32f) / bloom.Width, SpriteEffects.None, 0f);

        Vector2 s25 = new((24f * 0.32f) / shock.Width, 24f / shock.Height);
        sb.Draw(shock, headScreen - angle.ToRotationVector2() * 6f, null, Emission(mainCol, 0.70f), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        if (!isRedStance)
        {
            DrawGothicCrossShape(sb, headScreen, angle, longLen: 40f, crossLen: 27f, thickness: 6.8f, darkCol: pitchBlack, mainCol: mainCol, coreCol: coreCol, opacity: 1.0f);
            DrawGothicCrossShape(sb, headScreen, angle, longLen: 30f, crossLen: 19f, thickness: 3.6f, darkCol: pitchBlack, mainCol: new Color(20, 22, 34), coreCol: mainCol, opacity: 0.92f);
        }
        else
        {
            DrawGothicCrossShape(sb, headScreen, angle, longLen: 44f, crossLen: 29f, thickness: 7.4f, darkCol: pitchBlack, mainCol: mainCol, coreCol: coreCol, opacity: 1.0f);
        }
    }

    internal static void DrawAllSchismWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < MaxSchismVfx; i++)
            if (_schismVfx[i].Active) { any = true; break; }
        if (!any)
        {
            for (int pi = 0; pi < Main.maxPlayers; pi++)
            {
                Player pl = Main.player[pi];
                if (pl.active && !pl.dead && pl.TryGetModPlayer(out SchismStancePlayer spCheck) && spCheck.IsHoldingSchism)
                {
                    any = true;
                    break;
                }
            }
        }
        if (!any) return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view
        );

        for (int pi = 0; pi < Main.maxPlayers; pi++)
        {
            Player pl = Main.player[pi];
            if (!pl.active || pl.dead || pl.invis) continue;
            if (!pl.TryGetModPlayer(out SchismStancePlayer ssp) || !ssp.IsHoldingSchism) continue;

            bool isRed = ssp.IsRedStance;
            float beat = EvaluateHeartbeatPulse(time, isRed ? 2.15f : 1.35f);
            float haloR = 38f + 7f * beat + 14f * ssp.SwapPulse01;
            Vector2 pWorld = pl.MountedCenter;
            Vector2 pScreen = pWorld - Main.screenPosition;

            if (isRed)
                Draw3DGyroscopeQuad(sb, DemonicRuneRing, pWorld, haloR * 1.10f, time * 2.8f, 0.92f, 0.34f, 0.14f, new Color(242, 22, 52) * (0.64f + 0.24f * beat), true, view, passes: 1);
            else
                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, pWorld, haloR * 1.05f, -time * 2.0f, 0.86f, -0.28f, -0.12f, new Color(196, 208, 236) * (0.48f + 0.18f * beat), true, view, passes: 1);

            if (pi == Main.myPlayer)
                DrawSchismDualCooldownPips(sb, pScreen + new Vector2(0f, -46f), isRed, ssp.BlackReady01, ssp.RedReady01, ssp.IsBlackToRedPrimed);
        }

        Color pitchBlack = new(6, 3, 10);
        Color silver = new(200, 212, 240);
        Color arterial = new(245, 24, 58);
        Color paleGold = new(255, 232, 184);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxSchismVfx; i++)
        {
            ref readonly SchismTransientVfx v = ref _schismVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.28f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.30f);
            Vector2 sc = v.WorldPos - Main.screenPosition;
            Color mainCol = v.IsRed ? arterial : silver;
            Color coreCol = v.IsRed ? paleGold : Color.White;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(26f, v.RadiusPx * 2.1f, ease);
                sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.55f * fade), 0f, bloom.Size() * 0.5f, (d * 0.85f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(mainCol, 0.92f * fade), p * 2.5f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawGothicCrossShape(sb, sc, -MathHelper.PiOver2 + p * 0.35f, MathHelper.Lerp(54f, 122f, ease), MathHelper.Lerp(36f, 82f, ease), MathHelper.Lerp(10f, 3f, p), pitchBlack, mainCol, coreCol, fade);
                DrawSharpCrossFlare(sc, 0f, p, 165f, 13f, pitchBlack, mainCol, coreCol, fade, 0.86f);
            }
            else if (v.Kind == 2)
            {
                float d = MathHelper.Lerp(16f, v.RadiusPx * 1.9f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Surface(pitchBlack, 0.78f * fade), v.Angle, shock.Size() * 0.5f, s25 * 1.10f, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(mainCol, 0.94f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.2f, v.IsRed ? 12f : 9.5f, pitchBlack, mainCol, coreCol, fade, 0.72f);
            }
            else if (v.Kind == 3)
            {
                if (v.IsRed)
                {
                    float sLen = MathHelper.Lerp(60f, v.RadiusPx * 1.55f, ease);
                    float sThick = MathHelper.Lerp(32f, 6f, p);
                    DrawSeraphicRiftSlash(sc, v.Angle + MathHelper.PiOver4, p, sLen, sThick, pitchBlack, arterial, paleGold, Color.White, fade);
                    DrawSeraphicRiftSlash(sc, v.Angle - MathHelper.PiOver4, p, sLen * 0.85f, sThick * 0.85f, pitchBlack, arterial, paleGold, Color.White, fade);
                }
                else
                {
                    DrawGothicCrossShape(sb, sc, v.Angle, MathHelper.Lerp(48f, 118f, ease), MathHelper.Lerp(34f, 82f, ease), MathHelper.Lerp(10f, 2.5f, p), pitchBlack, silver, Color.White, fade);
                }
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.65f, 12f, pitchBlack, mainCol, coreCol, fade, 0.85f);
            }
            else if (v.Kind == 4)
            {
                BurningShockwaveProfile wave = SchismBlackKillWave with { MaxRadiusPx = v.RadiusPx * 1.15f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.18f, transformMatrix: view);
                DrawRadialBlackFlameTongues(sb, sc, v.RadiusPx * 0.90f * ease, p, v.Seed, 10, pitchBlack, new Color(74, 82, 108), silver, 0.95f * fade);
                DrawGothicCrossShape(sb, sc, -MathHelper.PiOver2, MathHelper.Lerp(56f, v.RadiusPx * 1.45f, ease), MathHelper.Lerp(38f, v.RadiusPx * 1.05f, ease), MathHelper.Lerp(12f, 3f, p), pitchBlack, silver, Color.White, fade * 0.90f);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.75f, 14f, pitchBlack, silver, Color.White, fade, 0.88f);
            }
            else if (v.Kind == 5)
            {
                // Небольшой багрово-обсидиановый взрыв связки Чёрная -> Красная (150% урона)!
                BurningShockwaveProfile wave = SchismComboWave with { MaxRadiusPx = v.RadiusPx * 1.14f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.28f, transformMatrix: view);
                DrawRadialBlackFlameTongues(sb, sc, v.RadiusPx * 0.92f * ease, p, v.Seed, 12, pitchBlack, arterial, paleGold, 0.96f * fade);
                DrawSeraphicRiftSlash(sc, MathHelper.PiOver4, p, MathHelper.Lerp(72f, v.RadiusPx * 1.75f, ease), MathHelper.Lerp(34f, 6f, p), pitchBlack, arterial, silver, Color.White, fade);
                DrawSeraphicRiftSlash(sc, -MathHelper.PiOver4, p, MathHelper.Lerp(72f, v.RadiusPx * 1.75f, ease), MathHelper.Lerp(34f, 6f, p), pitchBlack, arterial, paleGold, Color.White, fade);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.85f, 16f, pitchBlack, arterial, paleGold, fade, 0.90f);
            }
        }

        sb.End();
    }
}

public sealed class SchismVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawSchismAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawSchismAfterProjectiles;
        EffectDrawing.ClearSchismVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearSchismVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateSchismVfx();

    private static void DrawSchismAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllSchismWorldVfx(Main.spriteBatch);
    }
}
