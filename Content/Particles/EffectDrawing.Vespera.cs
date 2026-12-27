#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle VesperaMoonMoteParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(16, 36, 92),
        MainColor = new Color(96, 178, 255),
        CoreColor = new Color(238, 248, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.14f,
        BloomHalo = true,
        Lifetime = 24,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle VesperaSapphireShardParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(18, 42, 112),
        MainColor = new Color(76, 168, 255),
        CoreColor = Color.White,
        Lifetime = 18,
        Drag = 0.90f,
        StretchBySpeed = 4.6f
    };

    private static readonly BurningShockwaveProfile VesperaMoonWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = new Color(242, 250, 255),
        MidColor = new Color(86, 176, 255),
        TrailColor = new Color(22, 54, 152),
        StartRadiusPx = 16f,
        MaxRadiusPx = 200f,
        EdgeThicknessPx = 18f,
        TrailLengthPx = 82f,
        EdgeJaggednessPx = 14f,
        NoiseFrequency = 8.4f,
        TrailTurbulence = 0.62f,
        FlowSpeed = 3.8f,
        ExpandEasePower = 2.30f
    };

    private struct VesperaBeamVfx
    {
        public bool Active;
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public int BounceLevel;
        public bool IsFull3Crit;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private struct VesperaShatterVfx
    {
        public bool Active;
        public byte Kind; // 1 = MuzzleShot, 2 = MirrorReflectFlash, 3 = Full3CathedralShatter
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxVesperaBeams = 40;
    private const int MaxVesperaShatters = 40;
    private static readonly VesperaBeamVfx[] _vesperaBeams = new VesperaBeamVfx[MaxVesperaBeams];
    private static readonly VesperaShatterVfx[] _vesperaShatters = new VesperaShatterVfx[MaxVesperaShatters];
    private static int _vesperaBeamCursor;
    private static int _vesperaShatterCursor;

    public static void SpawnVesperaBeamSegment(Vector2 startWorld, Vector2 endWorld, int bounceLevel, bool isFull3Crit)
    {
        if (Main.dedServ)
            return;

        _vesperaBeams[_vesperaBeamCursor] = new VesperaBeamVfx
        {
            Active = true,
            StartWorld = startWorld,
            EndWorld = endWorld,
            BounceLevel = bounceLevel,
            IsFull3Crit = isFull3Crit,
            Age = 0,
            MaxAge = isFull3Crit ? 22 : 16,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _vesperaBeamCursor = (_vesperaBeamCursor + 1) % MaxVesperaBeams;
    }

    public static void SpawnVesperaMuzzleShot(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ)
            return;

        _vesperaShatters[_vesperaShatterCursor] = new VesperaShatterVfx
        {
            Active = true, Kind = 1, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = 38f, Age = 0, MaxAge = 11, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _vesperaShatterCursor = (_vesperaShatterCursor + 1) % MaxVesperaShatters;

        ParticleSystem.SpawnBurst(VesperaMoonMoteParticle, muzzleWorld, 5, 2.5f, 8.5f, 0.55f, 1.05f);
    }

    public static void SpawnVesperaMirrorReflect(Vector2 mirrorWorld, float outAngle)
    {
        if (Main.dedServ)
            return;

        _vesperaShatters[_vesperaShatterCursor] = new VesperaShatterVfx
        {
            Active = true, Kind = 2, WorldPos = mirrorWorld, Angle = outAngle,
            RadiusPx = 68f, Age = 0, MaxAge = 15, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _vesperaShatterCursor = (_vesperaShatterCursor + 1) % MaxVesperaShatters;

        ParticleSystem.SpawnBurst(VesperaMoonMoteParticle, mirrorWorld, 8, 3f, 11f, 0.65f, 1.25f);
    }

    public static void SpawnVesperaCathedralShatter(Vector2 epicenterWorld, float radiusPx = 185f)
    {
        if (Main.dedServ)
            return;

        _vesperaShatters[_vesperaShatterCursor] = new VesperaShatterVfx
        {
            Active = true, Kind = 3, WorldPos = epicenterWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = 26, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _vesperaShatterCursor = (_vesperaShatterCursor + 1) % MaxVesperaShatters;

        SpawnParallaxNeedleWave(
            epicenterWorld, 22, 10f, 34f,
            new Color(86, 178, 255), Color.White, 0.89f, 9, 18, 1.25f
        );
        ParticleSystem.SpawnBurst(VesperaMoonMoteParticle, epicenterWorld, 16, 4f, 14f, 0.85f, 1.55f);
    }

    internal static void ClearVesperaVfx()
    {
        Array.Clear(_vesperaBeams, 0, _vesperaBeams.Length);
        Array.Clear(_vesperaShatters, 0, _vesperaShatters.Length);
    }

    internal static void UpdateVesperaVfx()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxVesperaBeams; i++)
        {
            if (!_vesperaBeams[i].Active) continue;
            _vesperaBeams[i].Age++;
            if (_vesperaBeams[i].Age >= _vesperaBeams[i].MaxAge)
                _vesperaBeams[i].Active = false;
        }

        for (int i = 0; i < MaxVesperaShatters; i++)
        {
            if (!_vesperaShatters[i].Active) continue;
            _vesperaShatters[i].Age++;
            if (_vesperaShatters[i].Age >= _vesperaShatters[i].MaxAge)
                _vesperaShatters[i].Active = false;
        }
    }

    public static void DrawVesperaDrawVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float charge01)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzle = crossbowWorld - Main.screenPosition + fwd * 28f;

        Color deepSapphire = new(24, 62, 168);
        Color sapphire = new(86, 178, 255);
        Color moonWhite = new(238, 248, 255);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        sb.Draw(bloom, muzzle, null, Emission(sapphire, 0.55f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(16f, 44f, ease) / bloom.Width, SpriteEffects.None, 0f);
        float ringD = MathHelper.Lerp(62f, 16f, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzle, null, Emission(moonWhite, 0.88f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        float sightLen = MathHelper.Lerp(90f, 420f, ease);
        sb.Draw(ribbon, muzzle, null, Emission(sapphire, 0.45f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(5.5f, 1.5f, t) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, muzzle, null, Emission(moonWhite, 0.62f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(2.0f, 0.7f, t) / ribbon.Height), SpriteEffects.None, 0f);

        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-16f, 30f);
        sb.Draw(ribbon, barPos, null, Surface(deepSapphire, 0.84f), 0f, ribOrig, new Vector2(32f / ribbon.Width, 4.8f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(moonWhite, 0.95f), 0f, ribOrig, new Vector2((32f * t) / ribbon.Width, 2.2f / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void DrawVesperaBolt(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        bool isGlassShard,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color deepNight = new(10, 22, 56);
        Color sapphire = new(82, 172, 255);
        Color moonWhite = new(238, 248, 255);

        DrawSeamlessTaperedTrailMesh(
            sb,
            headWorld: headWorld,
            trailWorld: trailWorld,
            maxWidthPx: isGlassShard ? 10f : 15f,
            darkOutlineColor: deepNight,
            primaryGlowColor: sapphire,
            coreGlowColor: moonWhite,
            opacity: isGlassShard ? 0.76f : 0.84f,
            darkAlpha: 0.65f,
            widthTaperPower: 1.50f,
            alphaFadePower: 1.80f,
            coreWidthRatio: 0.34f,
            headOverlapPx: 5f,
            transformMatrix: view
        );

        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D bloom = SoftBloomCircle;

        float len = isGlassShard ? 32f : 52f;
        float w = isGlassShard ? 6.5f : 9.2f;

        sb.Draw(bloom, headScreen, null, Emission(sapphire, 0.50f), 0f, bloom.Size() * 0.5f, (isGlassShard ? 24f : 38f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 4f, null, Surface(deepNight, 0.96f), angle, diamond.Size() * 0.5f, new Vector2((len * 1.15f) / diamond.Width, (w * 1.52f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 4f, null, Emission(sapphire, 0.95f), angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, w / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * 6f, null, Emission(moonWhite, 0.98f), angle, star.Size() * 0.5f, new Vector2((len * 0.82f) / star.Width, (w * 0.36f) / star.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Готическая сапфировая витражная арка-зеркало Vespera с 2.5D-глубиной и лунными рунами!
    /// </summary>
    public static void DrawVesperaMirror(
        SpriteBatch sb,
        Vector2 mirrorWorld,
        float facingAngle,
        float open01,
        float reflectFlash,
        int mirrorIndex,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || open01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 sc = mirrorWorld - Main.screenPosition;

        Color deepNight = new(8, 16, 44);
        Color royalSapphire = new(46, 126, 255);
        Color iceBlue = new(156, 224, 255);
        Color moonWhite = new(244, 250, 255);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        float pulse = 1f + 0.06f * MathF.Sin(time * 6.5f + seed) + 0.30f * reflectFlash;
        float h = 76f * open01 * pulse;
        float w = 30f * open01 * pulse;

        // 1. Витражная линза зеркала (AbyssWindow.fx в лунно-сапфировой палитре!)
        sb.Draw(bloom, sc, null, Surface(deepNight, 0.65f * open01), 0f, bloom.Size() * 0.5f, (h * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Emission(royalSapphire, (0.42f + 0.42f * reflectFlash) * open01), 0f, bloom.Size() * 0.5f, (h * 1.38f) / bloom.Width, SpriteEffects.None, 0f);

        DrawDimensionalTear(
            worldCenter: mirrorWorld,
            rotation: facingAngle + MathHelper.PiOver2,
            lengthPx: h * 1.25f,
            widthPx: w * 1.35f,
            openProgress: open01,
            seed: seed,
            abyssColor: deepNight,
            nebulaColor: royalSapphire,
            rimColor: Color.Lerp(iceBlue, moonWhite, 0.5f + 0.5f * reflectFlash),
            intensity: (1.15f + 0.65f * reflectFlash) * open01,
            transformMatrix: view
        );

        // 2. Серебряная готическая рама 2.5D + вершина-шпиль и направление прицеливания к боссу!
        Vector2 frameScale = new((w * 1.25f) / shock.Width, (h * 1.15f) / shock.Height);
        sb.Draw(shock, sc, null, Surface(deepNight, 0.90f * open01), facingAngle, shock.Size() * 0.5f, frameScale * 1.08f, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(iceBlue, (0.86f + 0.14f * reflectFlash) * open01), facingAngle, shock.Size() * 0.5f, frameScale, SpriteEffects.None, 0f);

        Vector2 fwd = facingAngle.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);
        // Верхний и нижний готические шпили витража
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 spirePos = sc + perp * (s * h * 0.56f);
            float spRot = facingAngle + (s > 0 ? MathHelper.PiOver2 : -MathHelper.PiOver2);
            sb.Draw(diamond, spirePos, null, Surface(deepNight, 0.95f * open01), spRot, diamond.Size() * 0.5f, new Vector2(22f / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, spirePos, null, Emission(moonWhite, 0.92f * open01), spRot, diamond.Size() * 0.5f, new Vector2(18f / diamond.Width, 3.6f / diamond.Height), SpriteEffects.None, 0f);
        }

        // Тонкий указатель-призма спереди зеркала (показывает, куда зеркало сейчас нацелено!)
        Vector2 aimTip = sc + fwd * (w * 0.72f + 10f);
        sb.Draw(diamond, aimTip, null, Emission(moonWhite, 0.85f * open01), facingAngle, diamond.Size() * 0.5f, new Vector2(18f / diamond.Width, 4.2f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc, null, Emission(moonWhite, (0.65f + 0.35f * reflectFlash) * open01), facingAngle + time * 1.2f, star.Size() * 0.5f, new Vector2((34f + 22f * reflectFlash) / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
    }

    internal static void DrawAllVesperaWorldVfx(SpriteBatch sb)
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

        Color deepNight = new(10, 22, 58);
        Color sapphire = new(74, 162, 255);
        Color iceBlue = new(172, 232, 255);
        Color moonWhite = new(244, 250, 255);
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        // 1. Ослепительные сапфирово-серебряные лучи каскадного отражения между зеркалами!
        for (int i = 0; i < MaxVesperaBeams; i++)
        {
            ref readonly VesperaBeamVfx b = ref _vesperaBeams[i];
            if (!b.Active) continue;

            float p = Math.Clamp(b.Age / (float)Math.Max(1, b.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.32f);
            if (fade <= 0.01f) continue;

            Vector2 aScreen = b.StartWorld - Main.screenPosition;
            Vector2 bScreen = b.EndWorld - Main.screenPosition;
            Vector2 delta = bScreen - aScreen;
            float len = delta.Length();
            if (len < 4f) continue;

            float rot = delta.ToRotation();
            float baseW = (14f + b.BounceLevel * 6.5f) * (b.IsFull3Crit ? 1.28f : 1f) * fade;

            sb.Draw(ribbon, aScreen, null, Surface(deepNight, 0.72f * fade), rot, ribOrig, new Vector2(len / ribbon.Width, (baseW * 1.65f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, aScreen, null, Emission(sapphire, 0.92f * fade), rot, ribOrig, new Vector2(len / ribbon.Width, (baseW * 1.15f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, aScreen, null, Emission(iceBlue, 0.95f * fade), rot, ribOrig, new Vector2(len / ribbon.Width, (baseW * 0.56f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, aScreen, null, Emission(moonWhite, 0.98f * fade), rot, ribOrig, new Vector2(len / ribbon.Width, (baseW * 0.24f) / ribbon.Height), SpriteEffects.None, 0f);

            if (b.IsFull3Crit)
            {
                DrawPureWhiteStormLightning(sb, aScreen, bScreen, 8, 16f, 2.4f * fade, sapphire, MathF.Floor(time * 24f) + b.Seed, withFork: false, opacity: 0.72f * fade);
            }
        }

        // 2. Вспышки выстрела, отражения на зеркалах и соборный лунный взрыв (после 3-го зеркала!)
        for (int i = 0; i < MaxVesperaShatters; i++)
        {
            ref readonly VesperaShatterVfx v = ref _vesperaShatters[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.28f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.30f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(12f, v.RadiusPx * 1.8f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(sapphire, 0.85f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.1f, 6.5f, deepNight, sapphire, moonWhite, fade, 0.65f);
            }
            else if (v.Kind == 2)
            {
                float d = MathHelper.Lerp(22f, v.RadiusPx * 2.1f, ease);
                sb.Draw(shock, sc, null, Emission(iceBlue, 0.92f * fade), 0f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.3f, 11f, deepNight, sapphire, moonWhite, fade, 0.80f);
            }
            else if (v.Kind == 3)
            {
                // 3-е зеркало -> 100% КРИТ Лунный Витражный Взрыв!
                BurningShockwaveProfile wave = VesperaMoonWave with { MaxRadiusPx = v.RadiusPx * 1.15f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.22f, transformMatrix: view);
                sb.Draw(bloom, sc, null, Emission(sapphire, 0.64f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.45f * (0.4f + 0.6f * ease)) / bloom.Width, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(80f, v.RadiusPx * 2.1f, ease), time * 2.1f + v.Seed, deepNight, sapphire, moonWhite, 1.32f * fade, 1.65f, 0.14f, view);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.75f, 18f, deepNight, sapphire, moonWhite, fade, 0.88f);
            }
        }

        sb.End();
    }
}

public sealed class VesperaVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawVesperaAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawVesperaAfterProjectiles;
        EffectDrawing.ClearVesperaVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearVesperaVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateVesperaVfx();

    private static void DrawVesperaAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllVesperaWorldVfx(Main.spriteBatch);
    }
}
