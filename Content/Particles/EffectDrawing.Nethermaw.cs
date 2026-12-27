#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle NethermawIchorParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(6, 0, 5),
        MainColor = new Color(195, 12, 34),
        CoreColor = new Color(255, 118, 126),
        AlignToVelocity = false,
        BloomHalo = true,
        Lifetime = 24,
        Drag = 0.93f
    };

    private static readonly BurningShockwaveProfile NethermawBreachWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(255, 224, 226),
        MidColor = new Color(238, 20, 48),
        TrailColor = new Color(16, 1, 8),
        StartRadiusPx = 14f,
        MaxRadiusPx = 148f,
        EdgeThicknessPx = 15f,
        TrailLengthPx = 68f,
        EdgeJaggednessPx = 16f,
        NoiseFrequency = 8.8f,
        TrailTurbulence = 0.72f,
        FlowSpeed = 4.2f,
        ExpandEasePower = 2.45f
    };

    private static readonly BurningShockwaveProfile NethermawBrandWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(255, 232, 234),
        MidColor = new Color(248, 22, 54),
        TrailColor = new Color(14, 1, 7),
        StartRadiusPx = 18f,
        MaxRadiusPx = 215f,
        EdgeThicknessPx = 18f,
        TrailLengthPx = 92f,
        EdgeJaggednessPx = 20f,
        NoiseFrequency = 9.2f,
        TrailTurbulence = 0.76f,
        FlowSpeed = 4.5f,
        ExpandEasePower = 2.35f
    };

    private struct NethermawTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = NestBreach, 2 = TentacleClawSlash, 3 = LifeSiphonArc, 4 = BrandImpactRift
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public float Angle;
        public int OwnerPlayerIndex;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxNethermawVfx = 56;
    private static readonly NethermawTransientVfx[] _nethermawVfxPool = new NethermawTransientVfx[MaxNethermawVfx];
    private static int _nethermawVfxCursor;
    private static readonly Vector2[] _siphonArcPts = new Vector2[12];

    public static void SpawnNethermawNestBreach(Vector2 nestWorld, float normalAngle)
    {
        if (Main.dedServ)
            return;
        _nethermawVfxPool[_nethermawVfxCursor] = new NethermawTransientVfx
        {
            Active = true, Kind = 1, StartWorld = nestWorld, EndWorld = nestWorld,
            Angle = normalAngle, OwnerPlayerIndex = -1, Age = 0, MaxAge = 20, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _nethermawVfxCursor = (_nethermawVfxCursor + 1) % MaxNethermawVfx;
    }

    public static void SpawnNethermawTentacleSlash(Vector2 hitWorld, float strikeAngle, bool frenzy)
    {
        if (Main.dedServ)
            return;
        _nethermawVfxPool[_nethermawVfxCursor] = new NethermawTransientVfx
        {
            Active = true, Kind = 2, StartWorld = hitWorld, EndWorld = hitWorld,
            Angle = strikeAngle + Main.rand.NextFloat(-0.35f, 0.35f),
            OwnerPlayerIndex = frenzy ? 1 : 0, Age = 0, MaxAge = 14, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _nethermawVfxCursor = (_nethermawVfxCursor + 1) % MaxNethermawVfx;
    }

    public static void SpawnNethermawLifeSiphon(Vector2 fromWorld, int ownerPlayerIndex)
    {
        if (Main.dedServ)
            return;
        _nethermawVfxPool[_nethermawVfxCursor] = new NethermawTransientVfx
        {
            Active = true, Kind = 3, StartWorld = fromWorld, EndWorld = fromWorld,
            Angle = Main.rand.NextBool() ? 1f : -1f,
            OwnerPlayerIndex = ownerPlayerIndex, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _nethermawVfxCursor = (_nethermawVfxCursor + 1) % MaxNethermawVfx;
    }

    public static void SpawnNethermawBrandImpact(Vector2 hitWorld, float boltAngle)
    {
        if (Main.dedServ)
            return;
        _nethermawVfxPool[_nethermawVfxCursor] = new NethermawTransientVfx
        {
            Active = true, Kind = 4, StartWorld = hitWorld, EndWorld = hitWorld,
            Angle = boltAngle, OwnerPlayerIndex = -1, Age = 0, MaxAge = 26, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _nethermawVfxCursor = (_nethermawVfxCursor + 1) % MaxNethermawVfx;
    }

    internal static void ClearNethermawVfx() => Array.Clear(_nethermawVfxPool, 0, _nethermawVfxPool.Length);

    internal static void UpdateNethermawVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxNethermawVfx; i++)
        {
            if (!_nethermawVfxPool[i].Active) continue;
            _nethermawVfxPool[i].Age++;
            if (_nethermawVfxPool[i].Age >= _nethermawVfxPool[i].MaxAge)
                _nethermawVfxPool[i].Active = false;
        }
    }

    // =========================================================================
    // 1. ЗАРЯД NETHERMAW (ЛКМ 2.2с / ПКМ 2.0с) — ОСТАВЛЕН БЕЗ ИЗМЕНЕНИЙ!
    // =========================================================================

    public static void DrawNethermawChargeVfx(
        SpriteBatch sb,
        Vector2 crossbowWorld,
        float aimAngle,
        float charge01,
        bool isRmbMark,
        float seed)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzle = crossbowWorld - Main.screenPosition + fwd * 30f;

        Color pitchBlack = new(5, 0, 5);
        Color ichorCrimson = new(215, 16, 40);
        Color fleshGlow = new(255, 102, 112);
        Color paleCore = new(255, 226, 224);

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D shock = SoftShockwaveRing;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        float r = MathHelper.Lerp(14f, isRmbMark ? 48f : 42f, ease);
        sb.Draw(bloom, muzzle, null, Surface(pitchBlack, 0.85f * ease), 0f, bloom.Size() * 0.5f, (r * 2.1f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, muzzle, null, Emission(ichorCrimson, (0.42f + 0.45f * t) * ease), 0f, bloom.Size() * 0.5f, (r * 1.9f) / bloom.Width, SpriteEffects.None, 0f);

        for (int i = 0; i < 4; i++)
        {
            float baseAng = aimAngle + (i - 1.5f) * 0.72f + MathF.Sin(time * 9f + i * 1.7f + seed) * 0.25f;
            float len = MathHelper.Lerp(12f, 38f, ease);
            Vector2 tip = muzzle + baseAng.ToRotationVector2() * len;
            DrawBeamSegment(sb, muzzle, tip, 5.2f * ease, Surface(pitchBlack, 0.92f));
            DrawBeamSegment(sb, muzzle, tip, 2.2f * ease, Emission(ichorCrimson, 0.90f));
        }

        if (isRmbMark)
        {
            float sightLen = MathHelper.Lerp(150f, 740f, ease);
            float sightW = MathHelper.Lerp(7.0f, 1.8f, t);
            sb.Draw(ribbon, muzzle, null, Emission(ichorCrimson, 0.42f + 0.50f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, (sightW * 2.0f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, muzzle, null, Emission(paleCore, 0.45f + 0.52f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, sightW / ribbon.Height), SpriteEffects.None, 0f);

            float ringD = MathHelper.Lerp(72f, 18f, ease);
            Vector2 s25 = new((ringD * 0.36f) / shock.Width, ringD / shock.Height);
            sb.Draw(shock, muzzle, null, Emission(fleshGlow, 0.85f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        }
        else if (t > 0.65f)
        {
            float peak = (t - 0.65f) / 0.35f;
            sb.Draw(diamond, muzzle, null, Emission(paleCore, 0.88f * peak), aimAngle + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((36f * peak) / diamond.Width, 3.2f / diamond.Height), SpriteEffects.None, 0f);
        }

        Vector2 barAnchor = crossbowWorld - Main.screenPosition + new Vector2(-18f, 30f);
        sb.Draw(ribbon, barAnchor, null, Surface(pitchBlack, 0.85f), 0f, ribOrig, new Vector2(36f / ribbon.Width, 5.5f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barAnchor, null, Emission(isRmbMark ? fleshGlow : ichorCrimson, 0.95f), 0f, ribOrig, new Vector2((36f * t) / ribbon.Width, 2.8f / ribbon.Height), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 2. ПОЛЁТ БОЛТА TENDRIL BOLT (МЯСИСТО-БАГРОВЫЙ ШЕЙДЕРНЫЙ ХВОСТ ScrollRibbon.fx!)
    // =========================================================================

    public static void DrawNethermawTendrilBoltFlight(
        SpriteBatch sb,
        Texture2D boltTex,
        Texture2D? glowTex,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float rotation,
        Color lightColor,
        bool isMarkBolt,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color pitchBlack = new(5, 0, 5);
        Color arterial = isMarkBolt ? new Color(255, 24, 58) : new Color(218, 16, 42);
        Color coreCol = isMarkBolt ? new Color(255, 224, 226) : new Color(255, 148, 156);

        if (trailWorld.Length >= 2)
        {
            DrawCurvedRibbonMesh(
                worldPoints: trailWorld,
                maxWidthPx: isMarkBolt ? 28f : 24f,
                darkColor: pitchBlack,
                primaryColor: arterial,
                coreColor: coreCol,
                scrollSpeed: isMarkBolt ? 6.2f : 4.2f,
                turbulence: 0.88f,
                opacity: 0.95f,
                taperStart: false,
                taperEnd: true,
                transformMatrix: view
            );
        }

        Vector2 headScreen = headWorld - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, headScreen, null, Surface(pitchBlack, 0.72f), 0f, bloom.Size() * 0.5f, (isMarkBolt ? 52f : 44f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headScreen, null, Emission(arterial, 0.62f), 0f, bloom.Size() * 0.5f, (isMarkBolt ? 48f : 38f) / bloom.Width, SpriteEffects.None, 0f);

        float spriteRot = rotation + MathHelper.PiOver2;
        float scale = isMarkBolt ? 0.54f : 0.50f;
        sb.Draw(boltTex, headScreen, null, isMarkBolt ? new Color(255, 196, 202) : lightColor, spriteRot, boltTex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        if (glowTex != null)
            sb.Draw(glowTex, headScreen, null, Color.White, spriteRot, glowTex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 3. ОВЕРХАУЛ ГНЕЗДА-ПАСТИ НА ТАЙЛЕ (SumiInkBleed + AccretionVortex + Зубастая пасть + СЛЕДЯЩЕЕ ОКО!)
    // =========================================================================

    public static void DrawNethermawNestMaw(
        SpriteBatch sb,
        Vector2 nestWorld,
        Vector2 surfaceNormal,
        Vector2? lookTargetWorld,
        float lifeFade,
        float pulse,
        bool isFrenzy,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || lifeFade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 screenPos = nestWorld - Main.screenPosition;

        Color pitchBlack = new(5, 0, 5);
        Color darkChitin = new(24, 5, 14);
        Color deepBlood = new(136, 8, 26);
        Color arterial = isFrenzy ? new Color(255, 32, 62) : new Color(228, 18, 46);
        Color boneTooth = new(224, 198, 174);
        Color wetSpec = new(255, 224, 228);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shard = SoftDiamondShard;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Vector2 shardOrig = new(shard.Width * 0.14f, shard.Height * 0.5f);

        float beat = EvaluateHeartbeatPulse(time + seed * 0.1f, isFrenzy ? 2.4f : 1.75f);
        float baseR = (28f + 5.5f * beat + 9f * pulse) * lifeFade;
        float nAng = surfaceNormal.ToRotation();

        // 1. Кровавое пятно туши (SumiInkBleed.fxb) + затягивающий кровавый вихрь (AccretionVortex.fx)
        DrawBloodMiasmaZone(sb, nestWorld, baseR * 1.35f, seed, spreadProgress: Math.Clamp(lifeFade * 1.15f, 0.25f, 1f), fadeAlpha: 0.78f * lifeFade);
        DrawAccretionVortex(nestWorld, baseR * 2.45f, (0.85f + 0.35f * pulse) * lifeFade, isFrenzy ? 3.2f : 2.1f, pitchBlack, arterial, wetSpec, view);

        // 2. Тёмная яма-кратер плоти
        sb.Draw(bloom, screenPos, null, Surface(pitchBlack, 0.96f * lifeFade), 0f, bloom.Size() * 0.5f, (baseR * 2.5f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, Emission(deepBlood, (0.62f + 0.28f * beat) * lifeFade), 0f, bloom.Size() * 0.5f, (baseR * 2.25f) / bloom.Width, SpriteEffects.None, 0f);

        // 3. 8 хищных загнутых хитиново-костяных клыков по краю пасти (сжимаются при ударах щупалец!)
        const int fangCount = 8;
        for (int f = 0; f < fangCount; f++)
        {
            float a = nAng + (f - (fangCount - 1) * 0.5f) * 0.68f + MathF.Sin(time * 4.5f + f * 1.9f + seed) * 0.08f;
            float jawSnap = 1f - 0.20f * pulse;
            Vector2 rootPt = screenPos + a.ToRotationVector2() * (baseR * 0.72f * jawSnap);
            float fangLen = baseR * ((f % 2 == 0) ? 0.92f : 0.68f);
            float fangW = (f % 2 == 0) ? 8.2f : 5.8f;

            sb.Draw(shard, rootPt, null, Surface(pitchBlack, 0.98f * lifeFade), a, shardOrig, new Vector2((fangLen * 1.18f) / shard.Width, (fangW * 1.48f) / shard.Height), SpriteEffects.None, 0f);
            sb.Draw(shard, rootPt, null, Surface(f % 2 == 0 ? boneTooth : darkChitin, 0.95f * lifeFade), a, shardOrig, new Vector2(fangLen / shard.Width, fangW / shard.Height), SpriteEffects.None, 0f);
            sb.Draw(shard, rootPt, null, Emission(arterial, 0.55f * lifeFade), a, shardOrig, new Vector2((fangLen * 0.62f) / shard.Width, (fangW * 0.32f) / shard.Height), SpriteEffects.None, 0f);
        }

        // 4. ЖИВОЕ ЭЛЬДРИЧ-ОКО В ЦЕНТРЕ ПАСТИ (зрачок реально следит за атакуемой целью!)
        Vector2 gazeDir = lookTargetWorld is Vector2 tgt
            ? (tgt - nestWorld).SafeNormalize(surfaceNormal)
            : surfaceNormal;
        Vector2 pupilPos = screenPos + gazeDir * (baseR * 0.24f);
        float eyeDiam = baseR * 1.18f;

        sb.Draw(bloom, screenPos, null, Surface(pitchBlack, 0.98f * lifeFade), 0f, bloom.Size() * 0.5f, (eyeDiam * 1.24f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, Emission(arterial, 0.96f * lifeFade), 0f, bloom.Size() * 0.5f, eyeDiam / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, screenPos, null, Emission(wetSpec, (0.55f + 0.35f * beat) * lifeFade), 0f, shock.Size() * 0.5f, (eyeDiam * 0.92f) / shock.Width, SpriteEffects.None, 0f);

        float slitW = MathHelper.Lerp(eyeDiam * 0.24f, eyeDiam * 0.12f, isFrenzy ? 0.85f : pulse);
        float slitAngle = gazeDir.ToRotation() + MathHelper.PiOver2;
        sb.Draw(diamond, pupilPos, null, Surface(pitchBlack, 0.99f * lifeFade), slitAngle, diamond.Size() * 0.5f, new Vector2((eyeDiam * 0.72f) / diamond.Width, slitW / diamond.Height), SpriteEffects.None, 0f);

        Vector2 glintPos = screenPos + new Vector2(-eyeDiam * 0.16f, -eyeDiam * 0.16f);
        sb.Draw(bloom, glintPos, null, Emission(wetSpec, 0.90f * lifeFade), 0f, bloom.Size() * 0.5f, (eyeDiam * 0.28f) / bloom.Width, SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 4. ОВЕРХАУЛ ОКА-МЕТКИ ПКМ НА ВРАГЕ + ПУЛЬСИРУЮЩАЯ НИТЬ РЕГЕНЕРАЦИИ 700PX!
    // =========================================================================

    public static void DrawNethermawMarkOnNpc(
        SpriteBatch sb,
        NPC npc,
        int stacks,
        float fade,
        float popFlash,
        Vector2? regenPlayerWorld)
    {
        if (Main.dedServ || fade <= 0.01f || stacks <= 0)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 center = npc.Center - Main.screenPosition;
        float pop = 1f + popFlash * 0.36f;
        float r = Math.Clamp(MathF.Max(npc.width, npc.height) * 0.48f, 28f, 54f) * pop;

        Color pitchBlack = new(5, 0, 5);
        Color arterial = new(242, 18, 48);
        Color hotRim = new(255, 168, 174);
        Color paleCore = new(255, 238, 240);

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D hex = CursedHexSeal;

        sb.Draw(bloom, center, null, Surface(pitchBlack, 0.82f * fade), 0f, bloom.Size() * 0.5f, (r * 2.45f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(hex, center, null, Surface(pitchBlack, 0.88f * fade), time * 1.25f, hex.Size() * 0.5f, (r * 2.45f) / hex.Width, SpriteEffects.None, 0f);
        sb.Draw(hex, center, null, Emission(arterial, 0.78f * fade), time * 1.25f, hex.Size() * 0.5f, (r * 2.38f) / hex.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, center, null, Emission(hotRim, 0.65f * fade), -time * 1.6f, shock.Size() * 0.5f, (r * 2.05f) / shock.Width, SpriteEffects.None, 0f);

        sb.Draw(diamond, center, null, Surface(pitchBlack, 0.98f * fade), 0f, diamond.Size() * 0.5f, new Vector2((r * 2.35f) / diamond.Width, (r * 1.22f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, Emission(arterial, 0.96f * fade), 0f, diamond.Size() * 0.5f, new Vector2((r * 2.02f) / diamond.Width, (r * 0.92f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, center, null, Emission(hotRim, 0.74f * fade), 0f, bloom.Size() * 0.5f, (r * 0.95f) / bloom.Width, SpriteEffects.None, 0f);

        Vector2 pupilOff = regenPlayerWorld is Vector2 pw
            ? (pw - npc.Center).SafeNormalize(Vector2.Zero) * (r * 0.16f)
            : Vector2.Zero;
        sb.Draw(diamond, center + pupilOff, null, Surface(pitchBlack, 0.99f * fade), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((r * 0.90f) / diamond.Width, (r * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, center + new Vector2(-r * 0.22f, -r * 0.14f), null, Emission(paleCore, 0.90f * fade), 0f, bloom.Size() * 0.5f, (r * 0.26f) / bloom.Width, SpriteEffects.None, 0f);

        for (int s = 0; s < stacks; s++)
        {
            float a = time * 2.2f + s * (MathHelper.TwoPi / stacks);
            Vector2 eyePos = center + a.ToRotationVector2() * (r * 1.42f);
            sb.Draw(diamond, eyePos, null, Surface(pitchBlack, 0.96f * fade), a + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(22f / diamond.Width, 12f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, eyePos, null, Emission(hotRim, 0.96f * fade), a + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(17f / diamond.Width, 7.5f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, eyePos, null, Surface(pitchBlack, 0.98f * fade), a, diamond.Size() * 0.5f, new Vector2(7f / diamond.Width, 2.2f / diamond.Height), SpriteEffects.None, 0f);
        }

        if (regenPlayerWorld is Vector2 pWorld)
        {
            Vector2 pScreen = pWorld - Main.screenPosition;
            DrawVoidSlackTether(sb, center, pScreen, time * 1.6f, 0.42f * fade, pitchBlack, arterial, sagPx: 24f);

            for (int orb = 0; orb < 3; orb++)
            {
                float u = (time * 1.15f + orb / 3f) % 1f;
                Vector2 pt = EvaluateVoidTetherPoint(center, pScreen, u, time * 1.6f, 24f);
                float oFade = MathF.Sin(u * MathHelper.Pi) * fade;
                sb.Draw(bloom, pt, null, Emission(arterial, 0.85f * oFade), 0f, bloom.Size() * 0.5f, 20f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, pt, null, Emission(paleCore, 0.92f * oFade), 0f, bloom.Size() * 0.5f, 8f / bloom.Width, SpriteEffects.None, 0f);
            }
        }
    }

    // =========================================================================
    // 5. МИРОВОЙ РЕНДЕР ВСЕХ РАЗОВЫХ VFX NETHERMAW (BREACH, CLAW-REND, SIPHON, BRAND RIFT)
    // =========================================================================

    internal static void DrawAllNethermawWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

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

        Color pitchBlack = new(5, 0, 5);
        Color arterial = new(238, 20, 48);
        Color fleshHighlight = new(255, 192, 198);
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxNethermawVfx; i++)
        {
            ref readonly NethermawTransientVfx v = ref _nethermawVfxPool[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.25f);
            if (fade <= 0.01f) continue;

            if (v.Kind == 1)
            {
                BurningShockwaveProfile bw = NethermawBreachWave with { Seed = v.Seed };
                DrawBurningShockwave(sb, v.StartWorld, p, in bw, opacity: 1.15f, transformMatrix: view);
                DrawSharpCrossFlare(v.StartWorld - Main.screenPosition, v.Angle, p, 155f, 12f, pitchBlack, arterial, fleshHighlight, fade, 0.65f);
            }
            else if (v.Kind == 2)
            {
                bool frenzy = v.OwnerPlayerIndex > 0;
                float len = frenzy ? 148f : 112f;
                float thick = frenzy ? 44f : 32f;
                Vector2 sc = v.StartWorld - Main.screenPosition;
                DrawSeraphicRiftSlash(sc, v.Angle, p, len, thick, pitchBlack, arterial, new Color(165, 8, 28), fleshHighlight, (frenzy ? 1.05f : 0.85f) * fade);
                DrawSharpCrossFlare(sc, v.Angle, p, len * 0.92f, frenzy ? 11f : 8f, pitchBlack, arterial, fleshHighlight, fade, 0.42f);
            }
            else if (v.Kind == 3)
            {
                int pIdx = v.OwnerPlayerIndex;
                if ((uint)pIdx < Main.maxPlayers && Main.player[pIdx].active)
                {
                    Vector2 endW = Main.player[pIdx].MountedCenter;
                    Vector2 startW = v.StartWorld;
                    Vector2 d = endW - startW;
                    Vector2 perp = new Vector2(-d.Y, d.X).SafeNormalize(Vector2.UnitY);
                    Vector2 ctrl = (startW + endW) * 0.5f + perp * (v.Angle * MathF.Min(120f, d.Length() * 0.35f));

                    for (int s = 0; s < _siphonArcPts.Length; s++)
                    {
                        float u = s / (float)(_siphonArcPts.Length - 1);
                        float inv = 1f - u;
                        _siphonArcPts[s] = inv * inv * startW + 2f * inv * u * ctrl + u * u * endW;
                    }

                    DrawCurvedRibbonMesh(
                        worldPoints: _siphonArcPts,
                        maxWidthPx: MathHelper.Lerp(16f, 5f, p),
                        darkColor: pitchBlack,
                        primaryColor: arterial,
                        coreColor: fleshHighlight,
                        scrollSpeed: 6.5f,
                        turbulence: 0.72f,
                        opacity: 0.90f * fade,
                        taperStart: true,
                        taperEnd: true,
                        transformMatrix: view
                    );

                    int headIdx = Math.Clamp((int)(p * (_siphonArcPts.Length - 1)), 0, _siphonArcPts.Length - 1);
                    Vector2 orbScreen = _siphonArcPts[headIdx] - Main.screenPosition;
                    sb.Draw(bloom, orbScreen, null, Emission(arterial, 0.92f * fade), 0f, bloom.Size() * 0.5f, 28f / bloom.Width, SpriteEffects.None, 0f);
                    sb.Draw(bloom, orbScreen, null, Emission(fleshHighlight, 0.96f * fade), 0f, bloom.Size() * 0.5f, 11f / bloom.Width, SpriteEffects.None, 0f);
                }
            }
            else if (v.Kind == 4)
            {
                float ease = 1f - MathF.Pow(1f - p, 2.35f);
                Vector2 sc = v.StartWorld - Main.screenPosition;

                BurningShockwaveProfile bw = NethermawBrandWave with { Seed = v.Seed };
                DrawBurningShockwave(sb, v.StartWorld, p, in bw, opacity: 1.25f, transformMatrix: view);

                DrawDimensionalTear(
                    worldCenter: v.StartWorld,
                    rotation: v.Angle + MathHelper.PiOver2,
                    lengthPx: MathHelper.Lerp(64f, 220f, ease),
                    widthPx: 64f * fade,
                    openProgress: fade,
                    seed: v.Seed,
                    abyssColor: pitchBlack,
                    nebulaColor: arterial,
                    rimColor: fleshHighlight,
                    intensity: 1.40f * fade,
                    transformMatrix: view
                );

                Draw3DGyroscopeQuad(
                    sb, DemonicRuneRing, v.StartWorld,
                    radiusPx: MathHelper.Lerp(42f, 175f, ease),
                    spinZ: time * 4.2f + v.Seed,
                    pitchX: 0.85f, yawY: 0.38f, rollAfterZ: v.Angle,
                    tint: arterial * (0.92f * fade),
                    additive: true, transformMatrix: view, passes: 2
                );

                if (v.Age < MinaDashHitRayTicks)
                    DrawMinaDashHitRays(sb, v.StartWorld, v.Angle, v.Age);

                DrawSharpCrossFlare(sc, v.Angle, p, 235f, 18f, pitchBlack, arterial, fleshHighlight, fade, 0.85f);
            }
        }

        sb.End();
    }
}

public sealed class NethermawVfxSystem : ModSystem
{
    public override void Load()
    {
        On_Main.DrawProjectiles += DrawNethermawEffectsAfterProjectiles;
    }

    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawNethermawEffectsAfterProjectiles;
        EffectDrawing.ClearNethermawVfx();
    }

    public override void ClearWorld() => EffectDrawing.ClearNethermawVfx();

    public override void PostUpdateProjectiles() => EffectDrawing.UpdateNethermawVfx();

    private static void DrawNethermawEffectsAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllNethermawWorldVfx(Main.spriteBatch);
    }
}
