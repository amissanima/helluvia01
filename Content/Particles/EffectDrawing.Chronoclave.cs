#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle ChronoclaveEmeraldParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(8, 38, 28),
        MainColor = new Color(62, 238, 168),
        CoreColor = new Color(234, 255, 244),
        AlignToVelocity = false,
        AngularVelocity = 0.16f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle ChronoclaveGoldGearParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(54, 38, 10),
        MainColor = new Color(255, 212, 108),
        CoreColor = new Color(255, 248, 220),
        AlignToVelocity = false,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.93f
    };

    private static readonly BurningShockwaveProfile ChronoclaveReleaseWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = new Color(255, 250, 232),
        MidColor = new Color(255, 206, 86),
        TrailColor = new Color(62, 238, 168),
        StartRadiusPx = 16f,
        MaxRadiusPx = 220f,
        EdgeThicknessPx = 18f,
        TrailLengthPx = 92f,
        EdgeJaggednessPx = 12f,
        NoiseFrequency = 8.2f,
        TrailTurbulence = 0.58f,
        FlowSpeed = 4.2f,
        ExpandEasePower = 2.25f
    };

    private struct ChronoclaveTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = StasisToggle, 2 = BoltUnfreezeBurst, 3 = MuzzleShot, 4 = TierLevelUpRing
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public Color Tint;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxChronoVfx = 56;
    private static readonly ChronoclaveTransientVfx[] _chronoVfx = new ChronoclaveTransientVfx[MaxChronoVfx];
    private static int _chronoVfxCursor;

    /// <summary>
    /// Палитра по секундам стазиса (0..6с MAX!):
    /// 0с мята -> 1с изумруд -> 2с аква-циан -> 3с золото -> 4с янтарь -> 5с алый -> 6с ослепительный хроно-белый MAX!
    /// </summary>
    public static (Color darkCol, Color mainCol, Color coreCol) GetChronoclaveStasisPalette(int stasisSec)
    {
        return Math.Clamp(stasisSec, 0, 6) switch
        {
            0 => (new Color(8, 30, 22), new Color(62, 238, 168), new Color(234, 255, 244)),
            1 => (new Color(8, 38, 28), new Color(46, 248, 152), new Color(230, 255, 240)),
            2 => (new Color(8, 34, 58), new Color(56, 226, 255), new Color(235, 252, 255)),
            3 => (new Color(44, 28, 6), new Color(255, 204, 68), new Color(255, 250, 214)),
            4 => (new Color(48, 16, 4), new Color(255, 134, 38), new Color(255, 240, 188)),
            5 => (new Color(46, 6, 16), new Color(255, 52, 96), new Color(255, 232, 238)),
            _ => (new Color(18, 26, 46), new Color(255, 232, 138), Color.White) // 6s MAX!
        };
    }

    public static void SpawnChronoclaveMuzzleShot(Vector2 muzzleWorld, float aimAngle, bool stasisMode)
    {
        if (Main.dedServ)
            return;

        _chronoVfx[_chronoVfxCursor] = new ChronoclaveTransientVfx
        {
            Active = true, Kind = 3, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = stasisMode ? 48f : 42f, Tint = stasisMode ? new Color(255, 214, 108) : new Color(62, 238, 168),
            Age = 0, MaxAge = 11, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _chronoVfxCursor = (_chronoVfxCursor + 1) % MaxChronoVfx;
        ParticleSystem.SpawnBurst(stasisMode ? ChronoclaveGoldGearParticle : ChronoclaveEmeraldParticle, muzzleWorld, 5, 2.5f, 9f, 0.55f, 1.05f);
    }

    public static void SpawnChronoclaveStasisToggle(Vector2 playerWorld, bool enteringStasis, int releasedCount)
    {
        if (Main.dedServ)
            return;

        _chronoVfx[_chronoVfxCursor] = new ChronoclaveTransientVfx
        {
            Active = true, Kind = 1, WorldPos = playerWorld, Angle = 0f,
            RadiusPx = enteringStasis ? 110f : (145f + releasedCount * 14f),
            Tint = enteringStasis ? new Color(62, 238, 168) : new Color(255, 214, 96),
            Age = 0, MaxAge = enteringStasis ? 18 : 26, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _chronoVfxCursor = (_chronoVfxCursor + 1) % MaxChronoVfx;
        ParticleSystem.SpawnBurst(enteringStasis ? ChronoclaveEmeraldParticle : ChronoclaveGoldGearParticle, playerWorld, 12, 3f, 12f, 0.75f, 1.35f);
    }

    public static void SpawnChronoclaveStasisLevelUp(Vector2 boltWorld, float angle, int stasisSec)
    {
        if (Main.dedServ)
            return;

        var (_, mainCol, _) = GetChronoclaveStasisPalette(stasisSec);
        _chronoVfx[_chronoVfxCursor] = new ChronoclaveTransientVfx
        {
            Active = true, Kind = 4, WorldPos = boltWorld, Angle = angle,
            RadiusPx = 30f + stasisSec * 6f, Tint = mainCol,
            Age = 0, MaxAge = 13, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _chronoVfxCursor = (_chronoVfxCursor + 1) % MaxChronoVfx;
    }

    public static void SpawnChronoclaveBoltRelease(Vector2 boltWorld, float angle, int stasisSec)
    {
        if (Main.dedServ)
            return;

        var (_, mainCol, coreCol) = GetChronoclaveStasisPalette(stasisSec);
        _chronoVfx[_chronoVfxCursor] = new ChronoclaveTransientVfx
        {
            Active = true, Kind = 2, WorldPos = boltWorld, Angle = angle,
            RadiusPx = 46f + stasisSec * 8f, Tint = mainCol,
            Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _chronoVfxCursor = (_chronoVfxCursor + 1) % MaxChronoVfx;

        SpawnParallaxNeedleWave(
            boltWorld, 7 + stasisSec, 8f, 22f + stasisSec * 2.5f,
            mainCol, coreCol, 0.89f, 7, 14, 0.90f + stasisSec * 0.08f,
            coneAngle: angle, coneSpread: 0.85f
        );
    }

    internal static void ClearChronoclaveVfx() => Array.Clear(_chronoVfx, 0, _chronoVfx.Length);

    internal static void UpdateChronoclaveVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxChronoVfx; i++)
        {
            if (!_chronoVfx[i].Active) continue;
            _chronoVfx[i].Age++;
            if (_chronoVfx[i].Age >= _chronoVfx[i].MaxAge)
                _chronoVfx[i].Active = false;
        }
    }

    public static void DrawChronoclaveDrawVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float charge01, bool stasisMode)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzle = crossbowWorld - Main.screenPosition + fwd * 28f;

        Color emerald = new(62, 238, 168);
        Color brassGold = new(255, 214, 112);
        Color col = stasisMode ? brassGold : emerald;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        sb.Draw(bloom, muzzle, null, Emission(col, 0.55f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(18f, 48f, ease) / bloom.Width, SpriteEffects.None, 0f);
        float ringD = MathHelper.Lerp(64f, 18f, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzle, null, Emission(col, 0.90f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        if (stasisMode)
            sb.Draw(ribbon, muzzle, null, Emission(brassGold, 0.34f * t), aimAngle, ribOrig, new Vector2(360f / ribbon.Width, 3.0f / ribbon.Height), SpriteEffects.None, 0f);

        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-16f, 30f);
        sb.Draw(ribbon, barPos, null, Surface(new Color(12, 28, 22), 0.86f), 0f, ribOrig, new Vector2(32f / ribbon.Width, 4.8f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(col, 0.96f), 0f, ribOrig, new Vector2((32f * t) / ribbon.Width, 2.2f / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void DrawChronoclaveBolt(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        bool isFrozen,
        int stasisSeconds,
        float stasisSubSec01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        var (darkCol, mainCol, coreCol) = GetChronoclaveStasisPalette(stasisSeconds);

        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        float frac6 = Math.Clamp(stasisSeconds / 6f, 0f, 1f);
        float chargeScale = 1f + stasisSeconds * 0.04f;

        if (isFrozen)
        {
            float teleLen = 360f + stasisSeconds * 48f;
            float teleAlpha = MathHelper.Lerp(0.24f, 0.52f, frac6);
            float teleW = MathHelper.Lerp(3.2f, 6.2f, frac6);

            sb.Draw(ribbon, headScreen + fwd * 14f, null, Emission(mainCol, teleAlpha), angle, ribOrig, new Vector2(teleLen / ribbon.Width, teleW / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, headScreen + fwd * 14f, null, Emission(coreCol, teleAlpha * 0.85f), angle, ribOrig, new Vector2(teleLen / ribbon.Width, (teleW * 0.36f) / ribbon.Height), SpriteEffects.None, 0f);

            float arrowPhase = (time * (1.8f + stasisSeconds * 0.35f) + seed * 0.17f) % 1f;
            Vector2 arrowPt = headScreen + fwd * (24f + arrowPhase * (teleLen * 0.85f));
            sb.Draw(diamond, arrowPt, null, Emission(coreCol, teleAlpha * 1.45f), angle, diamond.Size() * 0.5f, new Vector2(18f / diamond.Width, 4.0f / diamond.Height), SpriteEffects.None, 0f);

            float pulse = 0.94f + 0.06f * MathF.Sin(time * (6f + stasisSeconds * 2.2f) + seed);
            float haloD = (42f + stasisSeconds * 8.0f) * pulse;
            sb.Draw(bloom, headScreen, null, Surface(darkCol, 0.60f), 0f, bloom.Size() * 0.5f, (haloD * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, headScreen, null, Emission(mainCol, 0.42f + stasisSeconds * 0.07f), 0f, bloom.Size() * 0.5f, (haloD * 1.25f) / bloom.Width, SpriteEffects.None, 0f);

            float r25D = (34f + stasisSeconds * 6.0f) * pulse;
            Vector2 s25 = new((r25D * 0.34f) / shock.Width, r25D / shock.Height);
            sb.Draw(shock, headScreen - fwd * 6f, null, Emission(mainCol, 0.82f + 0.025f * stasisSeconds), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

            if (stasisSeconds >= 2)
            {
                float outerD = (48f + stasisSeconds * 5.5f) * pulse;
                sb.Draw(shock, headScreen, null, Emission(coreCol, 0.48f + 0.06f * stasisSeconds), -time * (2.2f + stasisSeconds * 0.5f) + seed, shock.Size() * 0.5f, outerD / shock.Width, SpriteEffects.None, 0f);
            }

            if (stasisSeconds >= 4)
            {
                float snap = MathF.Floor(time * 22f);
                Vector2 arcA = headScreen - fwd * 26f;
                Vector2 arcB = headScreen + fwd * 28f;
                DrawPureWhiteStormLightning(sb, arcA, arcB, 4, 8f + stasisSeconds, 1.4f + stasisSeconds * 0.16f, mainCol, snap * 7.3f + seed, withFork: false, opacity: 0.78f);
            }

            if (stasisSeconds >= 6)
            {
                // 6s MAX: ослепительная звезда максимальной перегрузки времени!
                DrawSymmetricStar(sb, headScreen, 76f * pulse, 7.5f * pulse, mainCol, 0.96f);
            }
        }
        else
        {
            DrawSeamlessTaperedTrailMesh(
                sb,
                headWorld: headWorld,
                trailWorld: trailWorld,
                maxWidthPx: 11.5f * chargeScale,
                darkOutlineColor: darkCol,
                primaryGlowColor: mainCol,
                coreGlowColor: coreCol,
                opacity: 0.84f + stasisSeconds * 0.02f,
                darkAlpha: 0.65f,
                widthTaperPower: 1.50f,
                alphaFadePower: 1.75f,
                coreWidthRatio: 0.35f,
                headOverlapPx: 4f,
                transformMatrix: view
            );

            sb.Draw(bloom, headScreen, null, Emission(mainCol, 0.54f + stasisSeconds * 0.05f), 0f, bloom.Size() * 0.5f, (28f * chargeScale) / bloom.Width, SpriteEffects.None, 0f);
        }

        float len = 40f * chargeScale;
        float w = 7.2f * chargeScale;
        sb.Draw(diamond, headScreen + fwd * 3f, null, Surface(darkCol, 0.96f), angle, diamond.Size() * 0.5f, new Vector2((len * 1.12f) / diamond.Width, (w * 1.46f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 3f, null, Emission(mainCol, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, w / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * 4f, null, Emission(coreCol, 0.98f), angle, star.Size() * 0.5f, new Vector2((len * 0.82f) / star.Width, (w * 0.36f) / star.Height), SpriteEffects.None, 0f);
    }

    internal static void DrawAllChronoclaveWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < MaxChronoVfx; i++)
            if (_chronoVfx[i].Active) { any = true; break; }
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

        Color darkJade = new(8, 28, 20);
        Texture2D shock = SoftShockwaveRing;

        for (int i = 0; i < MaxChronoVfx; i++)
        {
            ref readonly ChronoclaveTransientVfx v = ref _chronoVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.28f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                BurningShockwaveProfile wave = ChronoclaveReleaseWave with { MaxRadiusPx = v.RadiusPx * 1.12f, MidColor = v.Tint, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.12f, transformMatrix: view);
                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, v.WorldPos, MathHelper.Lerp(28f, v.RadiusPx * 0.85f, ease), -time * 4.8f + v.Seed, 0.82f, 0.32f, 0.14f, v.Tint * (0.85f * fade), true, view, passes: 1);
            }
            else if (v.Kind == 2)
            {
                float d = MathHelper.Lerp(16f, v.RadiusPx * 2.0f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(v.Tint, 0.94f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.1f, 10f, darkJade, v.Tint, Color.White, fade, 0.78f);
            }
            else if (v.Kind == 3)
            {
                float d = MathHelper.Lerp(12f, v.RadiusPx * 1.8f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(v.Tint, 0.85f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.0f, 6.5f, darkJade, v.Tint, Color.White, fade, 0.65f);
            }
            else if (v.Kind == 4)
            {
                float d = MathHelper.Lerp(18f, v.RadiusPx * 1.9f, ease);
                sb.Draw(shock, sc, null, Emission(v.Tint, 0.88f * fade), p * 2f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
            }
        }

        sb.End();
    }
}

public sealed class ChronoclaveVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawChronoclaveAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawChronoclaveAfterProjectiles;
        EffectDrawing.ClearChronoclaveVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearChronoclaveVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateChronoclaveVfx();

    private static void DrawChronoclaveAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllChronoclaveWorldVfx(Main.spriteBatch);
    }
}
