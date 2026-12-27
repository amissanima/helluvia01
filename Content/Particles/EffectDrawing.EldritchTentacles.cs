#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

/// <summary>
/// Декларативный стиль живых объёмных щупалец (переиспользуется для Nethermaw, оккультных боссов и оружия).
/// </summary>
public sealed record EldritchTentacleStyle(
    Color OutlineColor,
    Color DorsalChitinColor,
    Color FleshColor,
    Color VeinColor,
    Color SpecularColor,
    Color SuckerColor,
    float BaseWidthPx = 34f,
    float TipWidthPx = 5.5f,
    float RibFrequency = 15.5f,
    float SuckerFrequency = 11.5f,
    float WaveAmplitudePx = 18f,
    float WaveSpeed = 10.5f,
    int DorsalBarbCount = 8,
    int SecondaryFilaments = 2)
{
    public static EldritchTentacleStyle NethermawFlesh { get; } = new(
        OutlineColor: new Color(5, 0, 5),
        DorsalChitinColor: new Color(24, 5, 14),
        FleshColor: new Color(132, 8, 26),
        VeinColor: new Color(248, 22, 54),
        SpecularColor: new Color(255, 212, 218),
        SuckerColor: new Color(168, 16, 44),
        BaseWidthPx: 34f,
        TipWidthPx: 5.5f,
        RibFrequency: 15.5f,
        SuckerFrequency: 11.5f,
        WaveAmplitudePx: 18f,
        WaveSpeed: 10.5f,
        DorsalBarbCount: 8,
        SecondaryFilaments: 2
    );

    public static EldritchTentacleStyle NethermawFrenzy { get; } = NethermawFlesh with
    {
        FleshColor = new Color(158, 10, 32),
        VeinColor = new Color(255, 38, 72),
        SpecularColor = new Color(255, 238, 240),
        BaseWidthPx = 38f,
        TipWidthPx = 6.2f,
        WaveAmplitudePx = 22f,
        WaveSpeed = 15.0f,
        DorsalBarbCount = 10,
        SecondaryFilaments = 3
    };

    public static EldritchTentacleStyle AbyssalVoid { get; } = new(
        OutlineColor: new Color(4, 0, 8),
        DorsalChitinColor: new Color(18, 6, 36),
        FleshColor: new Color(68, 14, 128),
        VeinColor: new Color(196, 58, 255),
        SpecularColor: new Color(238, 216, 255),
        SuckerColor: new Color(112, 24, 185),
        BaseWidthPx: 32f,
        TipWidthPx: 5.0f,
        RibFrequency: 14.0f,
        SuckerFrequency: 10.0f,
        WaveAmplitudePx: 16f,
        WaveSpeed: 9.5f,
        DorsalBarbCount: 7,
        SecondaryFilaments: 2
    );
}

/// <summary>
/// Состояние и органическая кинематика одного щупальца:
/// - В покое: плавно извивается и высматривает добычу от нормали поверхности;
/// - Перед ударом: скручивается в S-образную дугу-замах (cobra coil);
/// - В момент удара: резкий хлёсткий рывок с пролётом сквозь цель (snap overshoot) и бегущей волной отдачи!
/// </summary>
public sealed class EldritchTentacleStrand
{
    public Vector2 CurrentTipWorld;
    public Vector2 AimAnchorWorld;
    public float LashFlash;
    public float CoilAmount;     // 0..1 скручивание перед ударом
    public float WhipWavePhase;  // Бегущая волна удара от корня к кончику
    public float Seed;
    public int AttackCooldown;
    public int MaxCooldown = 30;
    public bool Initialized;

    public void EnsureInitialized(Vector2 rootWorld, Vector2 surfaceNormal, float seed, int initialDelay)
    {
        if (Initialized)
            return;
        Initialized = true;
        Seed = seed;
        CurrentTipWorld = rootWorld + surfaceNormal * 64f;
        AimAnchorWorld = CurrentTipWorld;
        AttackCooldown = initialDelay;
    }

    /// <summary>
    /// Обновляет органическую кинематику щупальца на 1 игровой тик.
    /// Возвращает true ровно в момент хлёсткого удара по target!
    /// </summary>
    public bool Update(
        Vector2 rootWorld,
        Vector2 surfaceNormal,
        NPC? target,
        int strandIndex,
        int totalStrands,
        int strikeIntervalTicks,
        bool isFrenzy)
    {
        float time = Main.GlobalTimeWrappedHourly;

        if (LashFlash > 0f)
            LashFlash = MathF.Max(0f, LashFlash - 0.075f);
        WhipWavePhase = MathF.Max(0f, WhipWavePhase - 0.065f);

        if (target == null)
        {
            CoilAmount = MathHelper.Lerp(CoilAmount, 0f, 0.14f);
            float spread = (strandIndex - (totalStrands - 1) * 0.5f) * 0.44f;
            float sway = MathF.Sin(time * 2.4f + Seed) * 0.34f + MathF.Cos(time * 1.5f + Seed * 1.7f) * 0.16f;
            float ang = surfaceNormal.ToRotation() + spread + sway;
            float len = 84f + 26f * MathF.Sin(time * 3.1f + Seed * 1.3f);
            Vector2 idleTip = rootWorld + ang.ToRotationVector2() * len;
            CurrentTipWorld = Vector2.Lerp(CurrentTipWorld, idleTip, 0.14f);
            AimAnchorWorld = CurrentTipWorld;
            return false;
        }

        if (AttackCooldown > 0)
            AttackCooldown--;

        Vector2 toTarget = target.Center - rootWorld;
        float dist = MathF.Max(16f, toTarget.Length());
        Vector2 dir = toTarget / dist;
        Vector2 perp = new(-dir.Y, dir.X);
        float sideSign = (strandIndex % 2 == 0) ? 1f : -1f;

        // Фаза замаха (последние 7 тиков перед ударом): щупальце отводится назад и вбок, как хлыст!
        if (AttackCooldown <= 7 && AttackCooldown > 0)
        {
            float windup01 = 1f - (AttackCooldown / 7f);
            CoilAmount = MathHelper.Lerp(CoilAmount, windup01, 0.38f);
            Vector2 coilBack = target.Center - dir * (48f + 24f * windup01) + perp * (sideSign * (42f + 22f * windup01));
            CurrentTipWorld = Vector2.Lerp(CurrentTipWorld, coilBack, 0.28f);
            AimAnchorWorld = target.Center;
            return false;
        }

        // Момент хлёсткого удара!
        if (AttackCooldown <= 0)
        {
            MaxCooldown = Math.Max(12, strikeIntervalTicks + Main.rand.Next(-2, 3));
            AttackCooldown = MaxCooldown;
            LashFlash = 1.0f;
            WhipWavePhase = 1.0f;
            CoilAmount = 0f;

            // Резкий пролёт кончика сквозь цель на 24px (эффект настоящего хлыста!)
            Vector2 strikeTip = target.Center + dir * 24f + perp * (sideSign * Main.rand.NextFloat(4f, 16f));
            CurrentTipWorld = strikeTip;
            AimAnchorWorld = target.Center;
            return true;
        }

        // Фаза восстановления / хищного выслеживания после удара
        CoilAmount = MathHelper.Lerp(CoilAmount, 0f, 0.16f);
        float hoverSpread = (strandIndex - (totalStrands - 1) * 0.5f) * 24f;
        Vector2 stalkPos = target.Center
            - dir * MathF.Min(68f, dist * 0.22f)
            + perp * (hoverSpread + MathF.Sin(time * (isFrenzy ? 7.5f : 5.2f) + Seed) * 26f);
        CurrentTipWorld = Vector2.Lerp(CurrentTipWorld, stalkPos, 0.18f);
        AimAnchorWorld = target.Center;
        return false;
    }
}

public static partial class EffectDrawing
{
    private const int TentacleSplineSegments = 26;
    private static readonly Vector2[] _tentacleWorldPts = new Vector2[TentacleSplineSegments + 1];
    private static readonly VertexPositionColorTexture[] _tentacleVerts = new VertexPositionColorTexture[(TentacleSplineSegments + 1) * 2];

    private static bool _checkedEldritchTentacleFx;
    private static Effect? _eldritchTentacleFx;

    private static Effect? GetEldritchTentacleEffect()
    {
        if (!_checkedEldritchTentacleFx)
        {
            _checkedEldritchTentacleFx = true;
            const string path = "helluvia01/Content/Effects/EldritchTentacle";
            if (ModContent.FileExists(path + ".fxb"))
                _eldritchTentacleFx = GetShader(path);
        }
        return _eldritchTentacleFx is { IsDisposed: false } fx ? fx : null;
    }

    /// <summary>
    /// Ультимативный переиспользуемый рендер объёмного 3D-щупальца:
    /// 1) Строит 26-сегментную живую кривую Безье с S-образным замахом, бегущей волной удара и змеиным извиванием;
    /// 2) Рисует бесшовный GPU TriangleStrip-меш через шейдер EldritchTentacle.fxb (3D-освещение, мокрый блеск,
    ///    хитиновые пластины, алые жилы, присоски и бритвенный чёрный контур) + чистый фолбэк ScrollRibbon.fx;
    /// 3) Добавляет загнутые хитиновые шипы вдоль спины, вторичные вьющиеся кровавые усики и жало-коготь на конце!
    /// </summary>
    public static void DrawEldritchTentacle(
        SpriteBatch sb,
        Vector2 rootWorld,
        Vector2 tipWorld,
        Vector2 surfaceNormal,
        in EldritchTentacleStyle style,
        float lashFlash,
        float coilAmount,
        float whipWavePhase,
        float frenzy01,
        float seed,
        float opacity = 1f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 delta = tipWorld - rootWorld;
        float dist = delta.Length();
        if (dist < 10f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix activeTransform = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 dir = delta / dist;
        Vector2 perp = new(-dir.Y, dir.X);
        float sideBias = (Hash01(seed * 3.17f) >= 0.5f) ? 1f : -1f;

        // 1. Живая кубическая кривая Безье (вырыв из нормали -> S-образный изгиб -> хлёсткий выпад!)
        float archLift = MathF.Min(130f, dist * 0.36f);
        float coilBulge = (34f + 56f * coilAmount) * sideBias;
        Vector2 ctrl1 = rootWorld
            + surfaceNormal * archLift
            + perp * (coilBulge + MathF.Sin(time * 4.8f + seed) * 26f);
        Vector2 ctrl2 = Vector2.Lerp(rootWorld, tipWorld, 0.66f)
            + perp * (-coilBulge * 0.72f + MathF.Cos(time * 6.2f + seed * 1.9f) * (32f * (1f - 0.55f * lashFlash)));

        float waveAmp = style.WaveAmplitudePx * (1f - 0.45f * lashFlash);
        float waveSpd = style.WaveSpeed;

        for (int i = 0; i <= TentacleSplineSegments; i++)
        {
            float u = i / (float)TentacleSplineSegments;
            float inv = 1f - u;

            Vector2 p = (inv * inv * inv) * rootWorld
                + (3f * inv * inv * u) * ctrl1
                + (3f * inv * u * u) * ctrl2
                + (u * u * u) * tipWorld;

            float env = MathF.Sin(u * MathHelper.Pi);
            float slither = MathF.Sin(u * 10.5f - time * waveSpd + seed) * (waveAmp * env);
            float whipImpulse = whipWavePhase > 0.01f
                ? MathF.Sin((u - (1f - whipWavePhase)) * 18f) * MathF.Exp(-MathF.Abs(u - (1f - whipWavePhase)) * 5.5f) * (24f * whipWavePhase * env)
                : 0f;

            _tentacleWorldPts[i] = p + perp * (slither + whipImpulse);
        }

        // 2. Мягкая тёмно-багровая дымка под основанием и телом
        Texture2D bloom = SoftBloomCircle;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        for (int g = 0; g <= 3; g++)
        {
            int idx = (g * TentacleSplineSegments) / 4;
            Vector2 gScreen = _tentacleWorldPts[idx] - Main.screenPosition;
            float u = g / 4f;
            float gDiam = MathHelper.Lerp(style.BaseWidthPx * 2.4f, style.BaseWidthPx * 1.1f, u);
            sb.Draw(bloom, gScreen, null, Surface(style.OutlineColor, 0.42f * opacity), 0f, bloomOrig, (gDiam * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, gScreen, null, Emission(style.VeinColor, (0.14f + 0.16f * lashFlash + 0.08f * frenzy01) * opacity), 0f, bloomOrig, gDiam / bloom.Width, SpriteEffects.None, 0f);
        }

        // 3. Основное объёмное 3D-тело щупальца: GPU TriangleStrip + шейдер EldritchTentacle.fxb!
        Effect? fx = GetEldritchTentacleEffect();
        if (fx != null)
        {
            BuildTentacleStripVertices(style, lashFlash, opacity);

            GraphicsDevice gd = Main.instance.GraphicsDevice;
            Viewport vp = gd.Viewport;
            Matrix projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);
            Matrix wvp = activeTransform * projection;

            sb.End();

            fx.CurrentTechnique = fx.Techniques["EldritchTentacle"];
            fx.Parameters["uWVP"]?.SetValue(wvp);
            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uOpacity"]?.SetValue(opacity);
            fx.Parameters["uLashFlash"]?.SetValue(Math.Clamp(lashFlash, 0f, 1f));
            fx.Parameters["uFrenzy"]?.SetValue(Math.Clamp(frenzy01, 0f, 1f));
            fx.Parameters["uRibFreq"]?.SetValue(style.RibFrequency);
            fx.Parameters["uSuckerFreq"]?.SetValue(style.SuckerFrequency);
            fx.Parameters["uOutlineColor"]?.SetValue(style.OutlineColor.ToVector3());
            fx.Parameters["uChitinColor"]?.SetValue(style.DorsalChitinColor.ToVector3());
            fx.Parameters["uFleshColor"]?.SetValue(style.FleshColor.ToVector3());
            fx.Parameters["uVeinColor"]?.SetValue(style.VeinColor.ToVector3());
            fx.Parameters["uSpecColor"]?.SetValue(style.SpecularColor.ToVector3());
            fx.Parameters["uSuckerColor"]?.SetValue(style.SuckerColor.ToVector3());

            gd.BlendState = BlendState.AlphaBlend;
            gd.RasterizerState = RasterizerState.CullNone;
            gd.DepthStencilState = DepthStencilState.None;

            foreach (EffectPass pass in fx.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, _tentacleVerts, 0, TentacleSplineSegments * 2);
            }

            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                activeTransform
            );
        }
        else
        {
            DrawCurvedRibbonMesh(
                worldPoints: _tentacleWorldPts,
                maxWidthPx: style.BaseWidthPx * 0.95f,
                darkColor: style.OutlineColor,
                primaryColor: style.FleshColor,
                coreColor: style.VeinColor,
                scrollSpeed: 3.4f,
                turbulence: 0.72f,
                opacity: opacity,
                taperStart: false,
                taperEnd: true,
                transformMatrix: activeTransform,
                startWidthScale: 1.0f,
                endWidthScale: 0.16f
            );
        }

        // 4. Загнутые хитиновые шипы вдоль спинного гребня щупальца!
        Texture2D shard = SoftDiamondShard;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 shardOrig = new(shard.Width * 0.12f, shard.Height * 0.5f);
        int barbCount = Math.Clamp(style.DorsalBarbCount, 0, 12);
        for (int b = 0; b < barbCount; b++)
        {
            float frac = MathHelper.Lerp(0.14f, 0.84f, b / (float)Math.Max(1, barbCount - 1));
            int idx = Math.Clamp((int)(frac * TentacleSplineSegments), 1, TentacleSplineSegments - 1);
            Vector2 prev = _tentacleWorldPts[idx - 1];
            Vector2 curr = _tentacleWorldPts[idx];
            Vector2 next = _tentacleWorldPts[idx + 1];

            Vector2 tangent = (next - prev).SafeNormalize(Vector2.UnitX);
            Vector2 dorsalNormal = new(-tangent.Y, tangent.X);
            float bodyHalfW = MathHelper.Lerp(style.BaseWidthPx * 0.42f, style.TipWidthPx * 0.55f, MathF.Pow(frac, 0.72f));

            Vector2 barbRootScreen = (curr - dorsalNormal * (bodyHalfW * 0.65f)) - Main.screenPosition;
            float barbAng = (-tangent * 0.55f - dorsalNormal * 0.85f).ToRotation();
            float barbLen = MathHelper.Lerp(26f, 11f, frac) * (1f + 0.18f * lashFlash);
            float barbThick = MathHelper.Lerp(7.8f, 3.2f, frac);

            sb.Draw(shard, barbRootScreen, null, Surface(style.OutlineColor, 0.98f * opacity), barbAng, shardOrig, new Vector2((barbLen * 1.18f) / shard.Width, (barbThick * 1.45f) / shard.Height), SpriteEffects.None, 0f);
            sb.Draw(shard, barbRootScreen, null, Surface(style.DorsalChitinColor, 0.95f * opacity), barbAng, shardOrig, new Vector2(barbLen / shard.Width, barbThick / shard.Height), SpriteEffects.None, 0f);
            sb.Draw(shard, barbRootScreen, null, Emission(style.VeinColor, (0.62f + 0.35f * lashFlash) * opacity), barbAng, shardOrig, new Vector2((barbLen * 0.72f) / shard.Width, (barbThick * 0.36f) / shard.Height), SpriteEffects.None, 0f);
        }

        // 5. Вторичные тонкие вьющиеся паразитические усики-нити, срывающиеся со средней части щупальца!
        int ciliaCount = Math.Clamp(style.SecondaryFilaments, 0, 4);
        for (int c = 0; c < ciliaCount; c++)
        {
            float anchorU = 0.32f + c * 0.18f;
            int idx = Math.Clamp((int)(anchorU * TentacleSplineSegments), 2, TentacleSplineSegments - 2);
            Vector2 cRoot = _tentacleWorldPts[idx] - Main.screenPosition;
            Vector2 cTang = (_tentacleWorldPts[idx + 1] - _tentacleWorldPts[idx - 1]).SafeNormalize(Vector2.UnitX);
            float cSide = (c % 2 == 0) ? 1f : -1f;
            float baseAng = cTang.ToRotation() + cSide * (0.65f + 0.25f * MathF.Sin(time * 7.5f + seed + c * 2.3f));

            Vector2 prevPt = cRoot;
            const int cSegs = 5;
            float segStep = MathHelper.Lerp(8.5f, 12.5f, frenzy01);
            for (int s = 1; s <= cSegs; s++)
            {
                float su = s / (float)cSegs;
                float ang = baseAng + MathF.Sin(time * 11f - su * 4.5f + seed + c * 3.1f) * 0.55f;
                Vector2 nextPt = prevPt + ang.ToRotationVector2() * segStep;
                float w = MathHelper.Lerp(4.2f, 1.0f, su);
                DrawBeamSegment(sb, prevPt, nextPt, w * 1.55f, Surface(style.OutlineColor, 0.90f * opacity));
                DrawBeamSegment(sb, prevPt, nextPt, w * 0.78f, Emission(style.VeinColor, (0.68f + 0.30f * lashFlash) * opacity * (1f - su * 0.45f)));
                prevPt = nextPt;
            }
        }

        // 6. Хитиновое зазубренное жало-копьё на самом кончике + вспышка хлёсткого удара!
        Vector2 tipScreen = _tentacleWorldPts[TentacleSplineSegments] - Main.screenPosition;
        Vector2 tipDir = (_tentacleWorldPts[TentacleSplineSegments] - _tentacleWorldPts[TentacleSplineSegments - 2]).SafeNormalize(dir);
        float tipAng = tipDir.ToRotation();
        Vector2 diamOrig = diamond.Size() * 0.5f;

        sb.Draw(diamond, tipScreen, null, Surface(style.OutlineColor, 0.98f * opacity), tipAng, diamOrig, new Vector2(38f / diamond.Width, 12.5f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, tipScreen, null, Emission(style.VeinColor, (0.90f + 0.10f * lashFlash) * opacity), tipAng, diamOrig, new Vector2(32f / diamond.Width, 6.2f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, tipScreen + tipDir * 3f, null, Emission(style.SpecularColor, (0.68f + 0.32f * lashFlash) * opacity), tipAng, diamOrig, new Vector2(20f / diamond.Width, 2.4f / diamond.Height), SpriteEffects.None, 0f);

        if (lashFlash > 0.08f)
        {
            sb.Draw(bloom, tipScreen, null, Emission(style.VeinColor, 0.78f * lashFlash * opacity), 0f, bloomOrig, (76f * lashFlash) / bloom.Width, SpriteEffects.None, 0f);
            DrawSharpCrossFlare(tipScreen, tipAng, 1f - lashFlash, 108f, 11f, style.OutlineColor, style.VeinColor, style.SpecularColor, lashFlash * opacity, 0.62f);
        }
    }

    private static void BuildTentacleStripVertices(in EldritchTentacleStyle style, float lashFlash, float opacity)
    {
        float baseHalf = style.BaseWidthPx * 0.5f * (1f + 0.12f * lashFlash);
        float tipHalf = style.TipWidthPx * 0.5f;

        for (int i = 0; i <= TentacleSplineSegments; i++)
        {
            float u = i / (float)TentacleSplineSegments;
            Vector2 prev = _tentacleWorldPts[Math.Max(0, i - 1)];
            Vector2 next = _tentacleWorldPts[Math.Min(TentacleSplineSegments, i + 1)];
            Vector2 tangent = (next - prev).SafeNormalize(Vector2.UnitX);
            Vector2 normal = new(-tangent.Y, tangent.X);

            float halfW = MathHelper.Lerp(baseHalf, tipHalf, MathF.Pow(u, 0.72f));
            Vector2 screenPos = _tentacleWorldPts[i] - Main.screenPosition;
            Color vCol = Color.White * opacity;

            _tentacleVerts[i * 2] = new VertexPositionColorTexture(
                new Vector3(screenPos - normal * halfW, 0f),
                vCol,
                new Vector2(u, 0f)
            );
            _tentacleVerts[i * 2 + 1] = new VertexPositionColorTexture(
                new Vector3(screenPos + normal * halfW, 0f),
                vCol,
                new Vector2(u, 1f)
            );
        }
    }
}
