#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle EpitaphBloodAshParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(6, 0, 4),
        MainColor = new Color(238, 16, 48),
        CoreColor = new Color(255, 220, 224),
        AlignToVelocity = false,
        AngularVelocity = 0.16f,
        BloomHalo = true,
        Lifetime = 24,
        Drag = 0.92f
    };

    private static readonly BurningShockwaveProfile EpitaphSwapWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(255, 226, 230),
        MidColor = new Color(238, 16, 48),
        TrailColor = new Color(10, 0, 6),
        StartRadiusPx = 16f,
        MaxRadiusPx = 225f,
        EdgeThicknessPx = 24f,
        TrailLengthPx = 115f,
        EdgeJaggednessPx = 22f,
        NoiseFrequency = 9.0f,
        TrailTurbulence = 0.78f,
        FlowSpeed = 4.6f,
        ExpandEasePower = 2.35f
    };

    private struct EpitaphSwapBurstVfx
    {
        public bool Active;
        public byte Kind; // 1 = SwapExplosion, 2 = CloneSummon, 3 = CloneResetBurst, 4 = CometHit
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private struct EpitaphTetherVfx
    {
        public bool Active;
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxEpitaphBursts = 48;
    private const int MaxEpitaphTethers = 16;
    private static readonly EpitaphSwapBurstVfx[] _epitaphBursts = new EpitaphSwapBurstVfx[MaxEpitaphBursts];
    private static readonly EpitaphTetherVfx[] _epitaphTethers = new EpitaphTetherVfx[MaxEpitaphTethers];
    private static int _epitaphBurstCursor;
    private static int _epitaphTetherCursor;

    public static void SpawnEpitaphSwapExplosion(Vector2 epicenterWorld, float radiusPx = 175f)
    {
        if (Main.dedServ)
            return;

        _epitaphBursts[_epitaphBurstCursor] = new EpitaphSwapBurstVfx
        {
            Active = true, Kind = 1, WorldPos = epicenterWorld, Angle = Main.rand.NextFloat(MathHelper.TwoPi),
            RadiusPx = radiusPx, Age = 0, MaxAge = 28, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _epitaphBurstCursor = (_epitaphBurstCursor + 1) % MaxEpitaphBursts;

        SpawnParallaxNeedleWave(epicenterWorld, 26, 12f, 44f, new Color(238, 16, 48), Color.White, 0.90f, 10, 22, 1.48f);
        SpawnParallaxNeedleWave(epicenterWorld, 18, 10f, 36f, new Color(8, 0, 6), new Color(238, 16, 48), 0.90f, 9, 18, 1.32f);
        ParticleSystem.SpawnBurst(EpitaphBloodAshParticle, epicenterWorld, 18, 4f, 16f, 0.90f, 1.85f);
        ParticleSystem.SpawnBurst(UmbralDarkWispParticle, epicenterWorld, 14, 3f, 14f, 0.95f, 1.75f);
    }

    public static void SpawnEpitaphSwapTether(Vector2 departureWorld, Vector2 arrivalWorld, int durationTicks = 60)
    {
        if (Main.dedServ)
            return;

        _epitaphTethers[_epitaphTetherCursor] = new EpitaphTetherVfx
        {
            Active = true,
            StartWorld = departureWorld,
            EndWorld = arrivalWorld,
            Age = 0,
            MaxAge = Math.Max(20, durationTicks),
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _epitaphTetherCursor = (_epitaphTetherCursor + 1) % MaxEpitaphTethers;
    }

    public static void SpawnEpitaphCloneSummon(Vector2 worldPos)
    {
        if (Main.dedServ)
            return;

        _epitaphBursts[_epitaphBurstCursor] = new EpitaphSwapBurstVfx
        {
            Active = true, Kind = 2, WorldPos = worldPos, Angle = 0f,
            RadiusPx = 78f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _epitaphBurstCursor = (_epitaphBurstCursor + 1) % MaxEpitaphBursts;
        ParticleSystem.SpawnBurst(EpitaphBloodAshParticle, worldPos, 10, 3f, 11f, 0.70f, 1.30f);
        ParticleSystem.SpawnBurst(UmbralDarkWispParticle, worldPos, 8, 2.5f, 9f, 0.80f, 1.40f);
    }

    public static void SpawnEpitaphCloneDismiss(Vector2 worldPos)
    {
        if (Main.dedServ)
            return;

        _epitaphBursts[_epitaphBurstCursor] = new EpitaphSwapBurstVfx
        {
            Active = true, Kind = 3, WorldPos = worldPos, Angle = 0f,
            RadiusPx = 92f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _epitaphBurstCursor = (_epitaphBurstCursor + 1) % MaxEpitaphBursts;
        SpawnParallaxNeedleWave(worldPos, 14, 8f, 26f, new Color(8, 0, 6), new Color(238, 16, 48), 0.89f, 8, 16, 1.10f);
    }

    public static void SpawnEpitaphCometImpact(Vector2 hitWorld, float angle)
    {
        if (Main.dedServ)
            return;

        _epitaphBursts[_epitaphBurstCursor] = new EpitaphSwapBurstVfx
        {
            Active = true, Kind = 4, WorldPos = hitWorld, Angle = angle,
            RadiusPx = 110f, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _epitaphBurstCursor = (_epitaphBurstCursor + 1) % MaxEpitaphBursts;
        SpawnParallaxNeedleWave(hitWorld, 12, 9f, 28f, new Color(238, 16, 48), new Color(8, 0, 6), 0.89f, 7, 15, 1.15f);
    }

    internal static void ClearEpitaphVfx()
    {
        Array.Clear(_epitaphBursts, 0, _epitaphBursts.Length);
        Array.Clear(_epitaphTethers, 0, _epitaphTethers.Length);
    }

    internal static void UpdateEpitaphVfx()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxEpitaphBursts; i++)
        {
            if (!_epitaphBursts[i].Active) continue;
            _epitaphBursts[i].Age++;
            if (_epitaphBursts[i].Age >= _epitaphBursts[i].MaxAge)
                _epitaphBursts[i].Active = false;
        }

        for (int i = 0; i < MaxEpitaphTethers; i++)
        {
            if (!_epitaphTethers[i].Active) continue;
            _epitaphTethers[i].Age++;
            if (_epitaphTethers[i].Age >= _epitaphTethers[i].MaxAge)
                _epitaphTethers[i].Active = false;
        }
    }

    public static void DrawEpitaphBlackComet(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color pitchBlack = new(4, 0, 6);
        Color arterial = new(242, 16, 48);
        Color boneCore = new(255, 224, 228);

        DrawSeamlessTaperedTrailMesh(
            sb,
            headWorld: headWorld,
            trailWorld: trailWorld,
            maxWidthPx: 13f,
            darkOutlineColor: pitchBlack,
            primaryGlowColor: arterial,
            coreGlowColor: boneCore,
            opacity: 0.88f,
            darkAlpha: 0.94f,
            widthTaperPower: 1.52f,
            alphaFadePower: 1.74f,
            coreWidthRatio: 0.28f,
            headOverlapPx: 4f,
            transformMatrix: view
        );

        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shard = SoftDiamondShard;
        Texture2D star = PointedStarRay;
        Texture2D bloom = SoftBloomCircle;
        Vector2 shardOrig = new(shard.Width * 0.14f, shard.Height * 0.5f);

        sb.Draw(bloom, headScreen, null, Surface(pitchBlack, 0.90f), 0f, bloom.Size() * 0.5f, 28f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headScreen, null, Emission(arterial, 0.54f), 0f, bloom.Size() * 0.5f, 32f / bloom.Width, SpriteEffects.None, 0f);

        Vector2 wingBase = headScreen - fwd * 5f;
        for (int s = -1; s <= 1; s += 2)
        {
            float wAng = angle + MathHelper.Pi - s * 0.42f;
            Vector2 wPos = wingBase + perp * (s * 1.8f);
            sb.Draw(shard, wPos, null, Surface(pitchBlack, 0.98f), wAng, shardOrig, new Vector2(24f / shard.Width, 6.0f / shard.Height), SpriteEffects.None, 0f);
            sb.Draw(shard, wPos, null, Emission(arterial, 0.88f), wAng, shardOrig, new Vector2(20f / shard.Width, 3.0f / shard.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, headScreen + fwd * 3f, null, Emission(arterial, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(44f / diamond.Width, 9.8f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 3f, null, Surface(pitchBlack, 0.99f), angle, diamond.Size() * 0.5f, new Vector2(38f / diamond.Width, 6.6f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * 5f, null, Emission(boneCore, 0.95f), angle, star.Size() * 0.5f, new Vector2(30f / star.Width, 2.2f / star.Height), SpriteEffects.None, 0f);
    }

    public static void DrawEpitaphCloneAuraAndSeal(
        SpriteBatch sb,
        Vector2 cloneWorldCenter,
        float open01,
        float firePulse,
        bool isSelectedTarget,
        float seed,
        Matrix? transformMatrix = null,
        float hoverRadiusPx = 19f)
    {
        if (Main.dedServ || open01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 sc = cloneWorldCenter - Main.screenPosition;
        Color pitchBlack = new(5, 0, 5);
        Color arterial = new(242, 16, 48);
        Color paleCrimson = new(255, 198, 208);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D hex = CursedHexSeal;
        Texture2D star = PointedStarRay;

        float beat = EvaluateHeartbeatPulse(time, isSelectedTarget ? 2.4f : 1.4f);
        float halo = (40f + 9f * beat + 18f * firePulse) * open01;

        sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.80f * open01), 0f, bloom.Size() * 0.5f, (halo * 1.95f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Emission(arterial, (0.44f + 0.32f * beat + 0.35f * firePulse) * open01), 0f, bloom.Size() * 0.5f, (halo * 1.85f) / bloom.Width, SpriteEffects.None, 0f);

        Vector2 footPos = sc + new Vector2(0f, 20f);
        Vector2 footRing = new((halo * 1.65f) / hex.Width, (halo * 0.54f) / hex.Height);
        sb.Draw(hex, footPos, null, Emission(arterial, (0.68f + 0.25f * beat) * open01), time * 1.6f + seed, hex.Size() * 0.5f, footRing, SpriteEffects.None, 0f);

        // Компактный круг точного хитбокса наведения (диаметр = hoverRadiusPx * 2 = 38px — ровно в 2 раза меньше старого 74px круга!)
        float hoverD = (hoverRadiusPx * 2f) * open01;
        if (isSelectedTarget)
        {
            float pulseD = hoverD + 4f * beat;
            sb.Draw(shock, sc, null, Emission(paleCrimson, 0.96f * open01), -time * 3.0f, shock.Size() * 0.5f, pulseD / shock.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, sc, null, Emission(arterial, 0.88f * open01), time * 2.2f, shock.Size() * 0.5f, (pulseD * 1.16f) / shock.Width, SpriteEffects.None, 0f);
            sb.Draw(star, sc + new Vector2(0f, -34f), null, Emission(arterial, 0.96f * open01), 0f, star.Size() * 0.5f, new Vector2(24f / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
            sb.Draw(star, sc + new Vector2(0f, -34f), null, Emission(paleCrimson, 0.96f * open01), MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(24f / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
        }
        else
        {
            // Едва заметное кольцо границы наведения, чтобы игрок видел точный хитбокс клона
            sb.Draw(shock, sc, null, Emission(arterial, 0.34f * open01), -time * 1.4f, shock.Size() * 0.5f, hoverD / shock.Width, SpriteEffects.None, 0f);
        }
    }

    internal static void DrawAllEpitaphWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < MaxEpitaphBursts; i++)
            if (_epitaphBursts[i].Active) { any = true; break; }
        if (!any)
        {
            for (int i = 0; i < MaxEpitaphTethers; i++)
                if (_epitaphTethers[i].Active) { any = true; break; }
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

        Color pitchBlack = new(5, 0, 5);
        Color arterial = new(242, 16, 48);
        Color paleCrimson = new(255, 220, 226);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        for (int i = 0; i < MaxEpitaphTethers; i++)
        {
            ref readonly EpitaphTetherVfx t = ref _epitaphTethers[i];
            if (!t.Active) continue;

            float p = Math.Clamp(t.Age / (float)Math.Max(1, t.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.35f);
            if (fade <= 0.01f) continue;

            Vector2 aScreen = t.StartWorld - Main.screenPosition;
            Vector2 bScreen = t.EndWorld - Main.screenPosition;
            Vector2 delta = bScreen - aScreen;
            float len = delta.Length();
            if (len < 6f) continue;

            float rot = delta.ToRotation();
            float w = MathHelper.Lerp(18f, 3.5f, p);

            sb.Draw(ribbon, aScreen, null, Surface(pitchBlack, 0.94f * fade), rot, ribOrig, new Vector2(len / ribbon.Width, (w * 1.9f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, aScreen, null, Emission(arterial, 0.90f * fade), rot, ribOrig, new Vector2(len / ribbon.Width, (w * 0.92f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, aScreen, null, Emission(paleCrimson, 0.92f * fade), rot, ribOrig, new Vector2(len / ribbon.Width, (w * 0.28f) / ribbon.Height), SpriteEffects.None, 0f);

            DrawCrimsonLightning(t.StartWorld, t.EndWorld, p, t.Seed, 0.58f * fade, blackMode: true, tint: arterial, transformMatrix: view);
            DrawUltraHDLightning(sb, aScreen, bScreen, MathF.Floor(time * 26f) + t.Seed, 2.6f * fade, 24f * (0.4f + 0.6f * fade), fade, pitchBlack, arterial, paleCrimson, spawnBranches: false);
        }

        for (int i = 0; i < MaxEpitaphBursts; i++)
        {
            ref readonly EpitaphSwapBurstVfx v = ref _epitaphBursts[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.24f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                DrawBloodMiasmaZone(sb, v.WorldPos, v.RadiusPx * 0.85f, v.Seed, Math.Clamp(p * 2.2f, 0.1f, 1f), 0.92f * fade);

                BurningShockwaveProfile wave = EpitaphSwapWave with { MaxRadiusPx = v.RadiusPx * 1.25f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.32f, transformMatrix: view);

                DrawRadialBlackFlameTongues(sb, sc, v.RadiusPx * 0.96f * ease, p, v.Seed, 12, pitchBlack, arterial, paleCrimson, 0.96f * fade);

                float slashLen = MathHelper.Lerp(70f, v.RadiusPx * 1.75f, ease);
                float slashThick = MathHelper.Lerp(42f, 8f, p);
                DrawSeraphicRiftSlash(sc, v.Angle + MathHelper.PiOver4, p, slashLen, slashThick, pitchBlack, arterial, arterial, paleCrimson, fade);
                DrawSeraphicRiftSlash(sc, v.Angle - MathHelper.PiOver4, p, slashLen * 0.90f, slashThick * 0.85f, pitchBlack, arterial, arterial, paleCrimson, fade);

                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.75f, 20f, pitchBlack, arterial, paleCrimson, fade, 0.92f);
            }
            else if (v.Kind == 2 || v.Kind == 3)
            {
                float d = MathHelper.Lerp(24f, v.RadiusPx * 2.0f, ease);
                sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.72f * fade), 0f, bloom.Size() * 0.5f, (d * 0.9f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(arterial, 0.92f * fade), p * 2.5f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 2.1f, 12f, pitchBlack, arterial, paleCrimson, fade, 0.82f);
            }
            else if (v.Kind == 4)
            {
                float sLen = MathHelper.Lerp(50f, v.RadiusPx * 1.55f, ease);
                DrawSeraphicRiftSlash(sc, v.Angle + MathHelper.PiOver4, p, sLen, MathHelper.Lerp(28f, 6f, p), pitchBlack, arterial, arterial, paleCrimson, fade);
                DrawSeraphicRiftSlash(sc, v.Angle - MathHelper.PiOver4, p, sLen * 0.88f, MathHelper.Lerp(24f, 5f, p), pitchBlack, arterial, arterial, paleCrimson, fade);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.5f, 12f, pitchBlack, arterial, paleCrimson, fade, 0.85f);
            }
        }

        sb.End();
    }
}

public sealed class EpitaphVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawEpitaphAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawEpitaphAfterProjectiles;
        EffectDrawing.ClearEpitaphVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearEpitaphVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateEpitaphVfx();

    private static void DrawEpitaphAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllEpitaphWorldVfx(Main.spriteBatch);
    }
}
