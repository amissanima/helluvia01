#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle DreadwireSparkParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(6, 2, 10),
        MainColor = new Color(224, 24, 58),
        CoreColor = new Color(255, 224, 232),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 4.8f
    };

    private static readonly BurningShockwaveProfile DreadwireBlastWave = BurningShockwaveProfile.SolarCrimson with
    {
        CoreColor = new Color(255, 226, 148),
        MidColor = new Color(255, 108, 28),
        TrailColor = new Color(16, 2, 6),
        StartRadiusPx = 18f,
        MaxRadiusPx = 240f,
        EdgeThicknessPx = 24f,
        TrailLengthPx = 112f,
        EdgeJaggednessPx = 22f,
        NoiseFrequency = 9.4f,
        TrailTurbulence = 0.78f,
        FlowSpeed = 5.2f,
        ExpandEasePower = 2.30f
    };

    private struct DreadwireVfx
    {
        public bool Active;
        public byte Kind; // 0 = SnapSpark, 1 = ExplosiveDetonation, 2 = ModeToggleRing
        public bool IsExplosive;
        public Vector2 WorldPos;
        public Vector2 EndWorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxDreadVfx = 64;
    private static readonly DreadwireVfx[] _dreadVfx = new DreadwireVfx[MaxDreadVfx];
    private static int _dreadVfxCursor;

    public static void SpawnDreadwireSnapSpark(Vector2 hitWorld, float wireAngle)
    {
        if (Main.dedServ)
            return;

        _dreadVfx[_dreadVfxCursor] = new DreadwireVfx
        {
            Active = true, Kind = 0, WorldPos = hitWorld, Angle = wireAngle, Age = 0, MaxAge = 14, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _dreadVfxCursor = (_dreadVfxCursor + 1) % MaxDreadVfx;
        ParticleSystem.SpawnBurst(DreadwireSparkParticle, hitWorld, 8, 3f, 13f, 0.70f, 1.25f);
    }

    public static void SpawnDreadwireModeToggleRing(Vector2 playerWorld, bool toExplosive)
    {
        if (Main.dedServ)
            return;

        _dreadVfx[_dreadVfxCursor] = new DreadwireVfx
        {
            Active = true, Kind = 2, IsExplosive = toExplosive, WorldPos = playerWorld,
            RadiusPx = 86f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _dreadVfxCursor = (_dreadVfxCursor + 1) % MaxDreadVfx;
        ParticleSystem.SpawnBurst(toExplosive ? TartarusEmberParticle : DreadwireSparkParticle, playerWorld, 12, 3f, 12f, 0.75f, 1.35f);
    }

    public static void SpawnDreadwireExplosiveDetonation(Vector2 epicenterWorld, Vector2 anchorA, Vector2 anchorB, float radiusPx)
    {
        if (Main.dedServ)
            return;

        _dreadVfx[_dreadVfxCursor] = new DreadwireVfx
        {
            Active = true, Kind = 1, IsExplosive = true, WorldPos = epicenterWorld, EndWorldPos = anchorB,
            Angle = (anchorB - anchorA).ToRotation(), RadiusPx = radiusPx, Age = 0, MaxAge = 28, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _dreadVfxCursor = (_dreadVfxCursor + 1) % MaxDreadVfx;

        SpawnParallaxNeedleWave(epicenterWorld, 28, 12f, 44f, new Color(255, 92, 24), new Color(255, 234, 152), 0.90f, 10, 22, 1.48f);
        SpawnParallaxNeedleWave(epicenterWorld, 18, 10f, 36f, new Color(10, 2, 8), new Color(242, 28, 52), 0.90f, 9, 18, 1.32f);
        ParticleSystem.SpawnBurst(TartarusEmberParticle, epicenterWorld, 20, 4f, 16f, 0.95f, 1.95f);
        ParticleSystem.SpawnBurst(UmbralDarkWispParticle, epicenterWorld, 14, 3.5f, 14f, 0.90f, 1.75f);
        ParticleSystem.SpawnBurst(TartarusEmberParticle, anchorA, 8, 3f, 12f, 0.75f, 1.35f);
        ParticleSystem.SpawnBurst(TartarusEmberParticle, anchorB, 8, 3f, 12f, 0.75f, 1.35f);
    }

    internal static void ClearDreadwireVfx() => Array.Clear(_dreadVfx, 0, _dreadVfx.Length);

    internal static void UpdateDreadwireVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxDreadVfx; i++)
        {
            if (!_dreadVfx[i].Active) continue;
            _dreadVfx[i].Age++;
            if (_dreadVfx[i].Age >= _dreadVfx[i].MaxAge)
                _dreadVfx[i].Active = false;
        }
    }

    public static void DrawDreadwireAnchorBolt(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        bool isEmbedded,
        bool isPaired,
        bool isExplosiveMode,
        float pulse01,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color pitchBlack = new(6, 2, 10);
        Color mainCol = isExplosiveMode
            ? (isPaired ? new Color(255, 112, 28) : new Color(235, 76, 36))
            : (isPaired ? new Color(236, 22, 62) : new Color(168, 42, 148));
        Color core = isExplosiveMode ? new Color(255, 240, 172) : new Color(255, 226, 234);

        if (!isEmbedded && trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld, 14f, pitchBlack, mainCol, core,
                opacity: 0.85f, darkAlpha: 0.86f, widthTaperPower: 1.46f, alphaFadePower: 1.70f, coreWidthRatio: 0.30f, headOverlapPx: 5f, transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D hex = CursedHexSeal;
        Texture2D star = PointedStarRay;

        if (isEmbedded)
        {
            float beat = 0.5f + 0.5f * MathF.Sin(time * (isExplosiveMode ? 9.5f : 4.2f) + headWorld.X * 0.03f);
            float d = 28f + 12f * pulse01 + 5f * beat;

            sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.86f), 0f, bloom.Size() * 0.5f, (d * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, sc, null, Emission(mainCol, 0.52f + 0.36f * pulse01 + 0.14f * beat), 0f, bloom.Size() * 0.5f, (d * 1.55f) / bloom.Width, SpriteEffects.None, 0f);

            // Готическая гекс-печать-замок на каждом вбитом якоре!
            sb.Draw(hex, sc, null, Emission(mainCol, (isPaired ? 0.72f : 0.44f) + 0.24f * pulse01), time * (isExplosiveMode ? 2.6f : 1.3f), hex.Size() * 0.5f, (30f + 8f * pulse01) / hex.Width, SpriteEffects.None, 0f);

            if (isPaired)
            {
                sb.Draw(shock, sc, null, Surface(pitchBlack, 0.85f), -time * 2.2f, shock.Size() * 0.5f, (30f + 8f * pulse01) / shock.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(mainCol, 0.88f), -time * 2.2f, shock.Size() * 0.5f, (26f + 8f * pulse01) / shock.Width, SpriteEffects.None, 0f);
            }
        }

        // Острый оккультный кол-якорь с поперечной гардой
        sb.Draw(diamond, sc, null, Surface(pitchBlack, 0.98f), angle, diamond.Size() * 0.5f, new Vector2(42f / diamond.Width, 11.0f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(mainCol, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(36f / diamond.Width, 6.4f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc, null, Emission(core, 0.96f), angle, star.Size() * 0.5f, new Vector2(24f / star.Width, 2.6f / star.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Surface(pitchBlack, 0.94f), angle + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(20f / diamond.Width, 6.0f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(mainCol, 0.92f), angle + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(16f / diamond.Width, 3.2f / diamond.Height), SpriteEffects.None, 0f);
    }

    internal static void DrawAllDreadwireWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        int boltType = ModContent.ProjectileType<DreadwireAnchorBolt>();

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view
        );

        Color pitchBlack = new(6, 2, 10);
        Color arterial = new(236, 22, 62);
        Color paleCore = new(255, 226, 234);
        Color blastOrange = new(255, 118, 28);
        Color blastGold = new(255, 236, 158);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D star = PointedStarRay;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        // 1. Продвинутая отрисовка всех активных ловушек-растяжек Dreadwire!
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.type != boltType || p.ModProjectile is not DreadwireAnchorBolt a)
                continue;
            if (!a.IsEmbedded || !a.IsPairLeader)
                continue;
            if (!a.TryGetPartner(out DreadwireAnchorBolt? b) || b == null)
                continue;

            Vector2 wA = a.Projectile.Center;
            Vector2 wB = b.Projectile.Center;
            Vector2 sA = wA - Main.screenPosition;
            Vector2 sB = wB - Main.screenPosition;
            Vector2 delta = sB - sA;
            float len = delta.Length();
            if (len < 6f) continue;

            float rot = delta.ToRotation();
            float twang = MathF.Max(a.TripPulse01, b.TripPulse01);
            bool exp = a.IsExplosiveModeForOwner;
            Color wireMain = exp ? blastOrange : arterial;
            Color wireCore = exp ? blastGold : paleCore;

            // 1a. Двойная живая оккультная струна + мягкий световой шлейф
            DrawVoidSlackTether(sb, sA, sB, time, 0.94f, pitchBlack, wireMain, sagPx: 4.5f * (1f - twang));
            sb.Draw(ribbon, sA, null, Surface(pitchBlack, 0.92f), rot, ribOrig, new Vector2(len / ribbon.Width, (9.5f + 5f * twang) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, sA, null, Emission(wireMain, 0.78f + 0.22f * twang), rot, ribOrig, new Vector2(len / ribbon.Width, (4.2f + 3.6f * twang) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, sA, null, Emission(wireCore, 0.68f + 0.32f * twang), rot, ribOrig, new Vector2(len / ribbon.Width, (1.5f + 1.5f * twang) / ribbon.Height), SpriteEffects.None, 0f);

            // 1b. Бегущие энергетические ромбы-зубцы (или мины-детонаторы во взрывном режиме!) вдоль всей нити!
            int nodes = Math.Clamp((int)(len / 68f), 2, 12);
            for (int n = 1; n < nodes; n++)
            {
                float frac = n / (float)nodes;
                Vector2 pt = Vector2.Lerp(sA, sB, frac);
                float pulse = 0.65f + 0.35f * MathF.Sin(time * (exp ? 11f : 5.5f) - frac * 6.28f + a.PairId);

                if (exp)
                {
                    // Взрывные заряды-детонаторы, мигающие вдоль растяжки!
                    sb.Draw(bloom, pt, null, Emission(blastOrange, 0.58f * pulse), 0f, bloom.Size() * 0.5f, (26f + 8f * pulse) / bloom.Width, SpriteEffects.None, 0f);
                    sb.Draw(diamond, pt, null, Surface(pitchBlack, 0.95f), rot + MathHelper.PiOver4, diamond.Size() * 0.5f, new Vector2(15f / diamond.Width, 15f / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, pt, null, Emission(blastGold, 0.96f * pulse), rot + MathHelper.PiOver4, diamond.Size() * 0.5f, new Vector2(9.5f / diamond.Width, 9.5f / diamond.Height), SpriteEffects.None, 0f);
                }
                else
                {
                    // Острые бритвенные шипы вдоль тёмной тетивы!
                    sb.Draw(diamond, pt, null, Surface(pitchBlack, 0.92f), rot + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(16f / diamond.Width, 5.5f / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, pt, null, Emission(arterial, 0.85f * pulse), rot + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(12f / diamond.Width, 2.8f / diamond.Height), SpriteEffects.None, 0f);
                }
            }

            // 1c. Бегущая искра-патруль по нити + разряд молнии при активации!
            float patrolU = ((time * (exp ? 1.55f : 0.95f) + a.PairId * 0.31f) % 1f);
            Vector2 patrolSc = Vector2.Lerp(sA, sB, patrolU);
            sb.Draw(star, patrolSc, null, Emission(wireCore, 0.92f), rot, star.Size() * 0.5f, new Vector2(22f / star.Width, 4.5f / star.Height), SpriteEffects.None, 0f);

            if (twang > 0.08f || (exp && MathF.Sin(time * 16f + a.PairId) > 0.72f))
            {
                float str = MathF.Max(twang, 0.45f);
                DrawUltraHDLightning(sb, sA, sB, MathF.Floor(time * 28f) + a.PairId * 13f, (exp ? 2.4f : 2.0f) * str, 14f, str, pitchBlack, wireMain, wireCore, spawnBranches: false);
            }
        }

        // 2. Вспышки, переключения режима и взрывы взрывных ловушек!
        for (int i = 0; i < MaxDreadVfx; i++)
        {
            ref readonly DreadwireVfx v = ref _dreadVfx[i];
            if (!v.Active) continue;
            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.26f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 0)
            {
                DrawSharpCrossFlare(sc, v.Angle, p, 108f, 9.5f, pitchBlack, arterial, paleCore, fade, 0.76f);
            }
            else if (v.Kind == 1)
            {
                // Взрыв взрывной ловушки (230px)!
                BurningShockwaveProfile w = DreadwireBlastWave with { MaxRadiusPx = v.RadiusPx * 1.12f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.32f, transformMatrix: view);
                DrawRadialBlackFlameTongues(sb, sc, v.RadiusPx * 0.92f * ease, p, v.Seed, 14, pitchBlack, blastOrange, blastGold, 0.96f * fade);
                DrawSeraphicRiftSlash(sc, v.Angle, p, v.RadiusPx * 1.85f, MathHelper.Lerp(38f, 6f, p), pitchBlack, arterial, blastOrange, blastGold, fade);
                DrawSeraphicRiftSlash(sc, v.Angle + MathHelper.PiOver2, p, v.RadiusPx * 1.40f, MathHelper.Lerp(30f, 5f, p), pitchBlack, blastOrange, blastGold, Color.White, fade * 0.92f);
                sb.Draw(bloom, sc, null, Emission(blastOrange, 0.74f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.25f) / bloom.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.85f, 20f, pitchBlack, blastOrange, blastGold, fade, 0.90f);
            }
            else if (v.Kind == 2)
            {
                Color c = v.IsExplosive ? blastOrange : arterial;
                Color coreC = v.IsExplosive ? blastGold : paleCore;
                float d = MathHelper.Lerp(24f, v.RadiusPx * 2.0f, ease);
                sb.Draw(shock, sc, null, Emission(c, 0.92f * fade), p * 2.5f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.9f, 12f, pitchBlack, c, coreC, fade, 0.85f);
            }
        }

        sb.End();
    }
}

public sealed class DreadwireVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawDreadwireAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawDreadwireAfterProjectiles;
        EffectDrawing.ClearDreadwireVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearDreadwireVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateDreadwireVfx();

    private static void DrawDreadwireAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllDreadwireWorldVfx(Main.spriteBatch);
    }
}
