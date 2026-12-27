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
    public static readonly ParticleSystemStyle ArgentveilSilverSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(24, 34, 58),
        MainColor = new Color(188, 218, 255),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.20f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle ArgentveilSteelNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(22, 32, 54),
        MainColor = new Color(156, 204, 255),
        CoreColor = Color.White,
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 5.4f
    };

    private static readonly BurningShockwaveProfile ArgentveilSilverWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = Color.White,
        MidColor = new Color(196, 226, 255),
        TrailColor = new Color(92, 138, 215),
        StartRadiusPx = 14f,
        MaxRadiusPx = 145f,
        EdgeThicknessPx = 16f,
        TrailLengthPx = 68f,
        EdgeJaggednessPx = 12f,
        NoiseFrequency = 8.4f,
        TrailTurbulence = 0.45f,
        FlowSpeed = 4.5f,
        ExpandEasePower = 2.30f
    };

    private struct ArgentveilVfx
    {
        public bool Active;
        public byte Kind; // 1 = MuzzleShot, 2 = DashBurstStart/Exit, 3 = PhaseCut, 4 = Afterimage, 5 = AwakenRing, 6 = ShardHit
        public Vector2 WorldPos;
        public float Angle;
        public float Scale;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxArgentVfx = 80;
    private static readonly ArgentveilVfx[] _argentVfx = new ArgentveilVfx[MaxArgentVfx];
    private static int _argentVfxCursor;

    public static void SpawnArgentveilMuzzle(Vector2 muzzleWorld, float aimAngle, bool isPhantom)
    {
        if (Main.dedServ) return;
        _argentVfx[_argentVfxCursor] = new ArgentveilVfx
        {
            Active = true, Kind = 1, WorldPos = muzzleWorld, Angle = aimAngle,
            Scale = isPhantom ? 1.25f : 1.0f, Age = 0, MaxAge = 14, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _argentVfxCursor = (_argentVfxCursor + 1) % MaxArgentVfx;

        SpawnParallaxNeedleWave(muzzleWorld, isPhantom ? 16 : 12, 10f, 34f, new Color(188, 220, 255), Color.White, 0.89f, 7, 15, isPhantom ? 1.22f : 1.05f, coneAngle: aimAngle, coneSpread: 0.75f);
        ParticleSystem.SpawnBurst(ArgentveilSilverSparkParticle, muzzleWorld, isPhantom ? 10 : 7, 3f, 12f, 0.65f, 1.30f);
    }

    public static void SpawnArgentveilDashBurst(Vector2 worldPos, float dashAngle, bool isExit)
    {
        if (Main.dedServ) return;
        _argentVfx[_argentVfxCursor] = new ArgentveilVfx
        {
            Active = true, Kind = 2, WorldPos = worldPos, Angle = dashAngle,
            Scale = isExit ? 0.68f : 1.0f, Age = 0, MaxAge = 20, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _argentVfxCursor = (_argentVfxCursor + 1) % MaxArgentVfx;

        SpawnParallaxNeedleWave(worldPos, 20, 11f, 38f, new Color(188, 222, 255), Color.White, 0.90f, 8, 17, 1.28f, coneAngle: dashAngle + (isExit ? 0f : MathHelper.Pi), coneSpread: 1.05f);
        ParticleSystem.SpawnBurst(ArgentveilSilverSparkParticle, worldPos, 14, 3.5f, 14f, 0.75f, 1.50f);
    }

    public static void SpawnArgentveilPhaseCut(Vector2 worldPos, float dashAngle)
    {
        if (Main.dedServ) return;
        _argentVfx[_argentVfxCursor] = new ArgentveilVfx
        {
            Active = true, Kind = 3, WorldPos = worldPos, Angle = dashAngle,
            Scale = 1.0f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _argentVfxCursor = (_argentVfxCursor + 1) % MaxArgentVfx;
        SpawnParallaxNeedleWave(worldPos, 16, 10f, 34f, new Color(216, 236, 255), Color.White, 0.89f, 7, 15, 1.20f);
    }

    public static void SpawnArgentveilDashAfterimage(Vector2 worldPos, float dashAngle, int dir)
    {
        if (Main.dedServ) return;
        _argentVfx[_argentVfxCursor] = new ArgentveilVfx
        {
            Active = true, Kind = 4, WorldPos = worldPos, Angle = dashAngle,
            Scale = dir, Age = 0, MaxAge = 14, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _argentVfxCursor = (_argentVfxCursor + 1) % MaxArgentVfx;
    }

    public static void SpawnArgentveilAwakenRing(Vector2 playerWorld)
    {
        if (Main.dedServ) return;
        _argentVfx[_argentVfxCursor] = new ArgentveilVfx
        {
            Active = true, Kind = 5, WorldPos = playerWorld, Angle = 0f,
            Scale = 1.0f, Age = 0, MaxAge = 24, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _argentVfxCursor = (_argentVfxCursor + 1) % MaxArgentVfx;
        ParticleSystem.SpawnBurst(ArgentveilSilverSparkParticle, playerWorld, 16, 3.5f, 13f, 0.75f, 1.45f);
    }

    public static void SpawnArgentveilHitSpark(Vector2 hitWorld, float angle)
    {
        if (Main.dedServ) return;
        _argentVfx[_argentVfxCursor] = new ArgentveilVfx
        {
            Active = true, Kind = 6, WorldPos = hitWorld, Angle = angle,
            Scale = 1.0f, Age = 0, MaxAge = 12, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _argentVfxCursor = (_argentVfxCursor + 1) % MaxArgentVfx;
        SpawnParallaxNeedleWave(hitWorld, 8, 8f, 24f, new Color(196, 224, 255), Color.White, 0.88f, 6, 12, 0.92f);
    }

    internal static void ClearArgentveilVfx() => Array.Clear(_argentVfx, 0, _argentVfx.Length);

    internal static void UpdateArgentveilVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxArgentVfx; i++)
        {
            if (!_argentVfx[i].Active) continue;
            _argentVfx[i].Age++;
            if (_argentVfx[i].Age >= _argentVfx[i].MaxAge)
                _argentVfx[i].Active = false;
        }
    }

    public static void DrawArgentveilArrow(SpriteBatch sb, ReadOnlySpan<Vector2> trailWorld, Vector2 headWorld, float angle, bool isPhantomShot, bool isSmallShard, Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color darkSlate = new(24, 34, 58);
        Color silverGlow = isPhantomShot ? new Color(172, 218, 255) : new Color(206, 226, 248);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: isSmallShard ? 5.5f : (isPhantomShot ? 11.5f : 8.5f),
                darkOutlineColor: darkSlate,
                primaryGlowColor: silverGlow,
                coreGlowColor: Color.White,
                opacity: isSmallShard ? 0.80f : 0.92f,
                darkAlpha: 0.55f,
                widthTaperPower: 1.52f,
                alphaFadePower: 1.75f,
                coreWidthRatio: 0.38f,
                headOverlapPx: isSmallShard ? 2.5f : 4f,
                transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        // Компактные выровненные серебряные стрелы (34px / 44px фантом / 22px осколок)
        float len = isSmallShard ? 22f : (isPhantomShot ? 44f : 34f);
        float w = isSmallShard ? 4.4f : (isPhantomShot ? 7.4f : 5.8f);

        sb.Draw(bloom, sc, null, Emission(silverGlow, isSmallShard ? 0.36f : 0.54f), 0f, bloom.Size() * 0.5f, (isSmallShard ? 18f : 30f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 2f, null, Surface(darkSlate, 0.92f), angle, diamond.Size() * 0.5f, new Vector2((len * 1.12f) / diamond.Width, (w * 1.45f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 2f, null, Emission(silverGlow, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, w / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc + fwd * 4f, null, Emission(Color.White, 0.98f), angle, star.Size() * 0.5f, new Vector2((len * 0.84f) / star.Width, (w * 0.36f) / star.Height), SpriteEffects.None, 0f);
    }

    public static void DrawArgentveilPhantomVisual(SpriteBatch sb, Vector2 worldPos, Texture2D bowTex, Texture2D? glowTex, float aimAngle, int facing, float drawProgress01, float alpha, float seed, Matrix? transformMatrix = null)
    {
        if (Main.dedServ || alpha <= 0.01f) return;
        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 sc = worldPos - Main.screenPosition;

        Color darkSlate = new(24, 34, 58);
        Color silver = new(196, 226, 255);
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Lighting.AddLight(worldPos, new Vector3(0.85f, 0.98f, 1.25f) * alpha);

        // 1. Сияющий серебряный силуэт фантома-лучника + 3D гравированное кольцо под ногами!
        Draw3DGyroscopeQuad(sb, SeraphicRuneRing, worldPos + new Vector2(0f, 18f), 38f * alpha, time * 4.5f + seed, 1.20f, 0.08f, 0f, silver * (0.85f * alpha), true, view, passes: 1);
        sb.Draw(bloom, sc, null, Emission(silver, 0.52f * alpha), 0f, bloom.Size() * 0.5f, 78f / bloom.Width, SpriteEffects.None, 0f);

        // Элегантный серебряный силуэт фантома (голова + развевающийся плащ-ромб!)
        sb.Draw(diamond, sc + new Vector2(0f, 2f), null, Surface(darkSlate, 0.65f * alpha), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(56f / diamond.Width, 24f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + new Vector2(0f, 2f), null, Emission(silver, 0.80f * alpha), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(50f / diamond.Width, 18f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, sc + new Vector2(0f, -16f), null, Emission(Color.White, 0.92f * alpha), 0f, bloom.Size() * 0.5f, 18f / bloom.Width, SpriteEffects.None, 0f);

        // 2. Серебряный лук Argentveil в руках фантома + натянутая нить света!
        Vector2 bowPos = sc + aimAngle.ToRotationVector2() * 14f;
        SpriteEffects fx = facing < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
        sb.Draw(bowTex, bowPos, null, Emission(silver, 0.92f * alpha), aimAngle, bowTex.Size() * 0.5f, 0.38f, fx, 0f);
        if (glowTex != null)
            sb.Draw(glowTex, bowPos, null, Emission(Color.White, 0.98f * alpha), aimAngle, glowTex.Size() * 0.5f, 0.38f, fx, 0f);

        if (drawProgress01 > 0.05f && drawProgress01 < 0.99f)
        {
            Vector2 mz = bowPos + aimAngle.ToRotationVector2() * 16f;
            float rd = MathHelper.Lerp(54f, 14f, drawProgress01);
            Vector2 s25 = new((rd * 0.34f) / shock.Width, rd / shock.Height);
            sb.Draw(shock, mz, null, Emission(Color.White, 0.92f * alpha), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
            sb.Draw(ribbon, mz, null, Emission(silver, 0.38f * drawProgress01 * alpha), aimAngle, ribOrig, new Vector2(280f / ribbon.Width, 2.2f / ribbon.Height), SpriteEffects.None, 0f);
        }
    }

    internal static void DrawAllArgentveilWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ) return;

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

        Color darkSlate = new(24, 34, 58);
        Color silver = new(196, 226, 255);
        Color iceBlue = new(132, 186, 255);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        // 1. Аккуратная серебряная полоска пробуждения 8 сек под ногами, пока дэш ещё не разблокирован!
        Player local = Main.LocalPlayer;
        if (local != null && local.active && !local.dead
            && local.TryGetModPlayer(out ArgentveilDashPlayer adp) && adp.IsHoldingArgentveil && !adp.IsDashUnlocked)
        {
            float wp = adp.WarmupProgress01;
            Vector2 barPos = local.Bottom - Main.screenPosition + new Vector2(-22f, 14f);
            sb.Draw(ribbon, barPos - new Vector2(2f, 0f), null, Surface(darkSlate, 0.85f), 0f, ribOrig, new Vector2(48f / ribbon.Width, 6.0f / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, barPos, null, Emission(silver, 0.94f), 0f, ribOrig, new Vector2((44f * wp) / ribbon.Width, 3.0f / ribbon.Height), SpriteEffects.None, 0f);
        }

        for (int i = 0; i < MaxArgentVfx; i++)
        {
            ref readonly ArgentveilVfx v = ref _argentVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.28f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(16f, 88f * v.Scale, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                Lighting.AddLight(v.WorldPos, new Vector3(0.85f, 0.95f, 1.18f) * fade);
                sb.Draw(bloom, sc, null, Emission(silver, 0.72f * fade), 0f, bloom.Size() * 0.5f, (d * 0.92f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(silver, 0.95f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(Color.White, 0.88f * fade), v.Angle, shock.Size() * 0.5f, s25 * 0.80f, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(40f, 118f * v.Scale, ease), v.Angle + p * 1.4f + v.Seed, iceBlue, silver, Color.White, 0.92f * fade, 1.45f, 0.16f, view);
                DrawSharpCrossFlare(sc, v.Angle, p, 138f * v.Scale, 11f * v.Scale, darkSlate, silver, Color.White, fade, 0.78f);
            }
            else if (v.Kind == 2)
            {
                // Исправленные 2.5D-круги строго в сторону дэша (v.Angle):
                // 1-й (основной) 2.5D-круг на позиции вспышки + 2-й (выдвинутый вперёд вдоль дэша) заметно МЕНЬШЕ!
                // Также выходной круг (v.Scale = 0.68f) меньше стартового (v.Scale = 1.0f)!
                Vector2 fwd = v.Angle.ToRotationVector2();
                Texture2D runeRing = SeraphicRuneRing;

                float d1 = MathHelper.Lerp(34f, 186f * v.Scale, ease);
                Vector2 s25_1 = new((d1 * 0.32f) / shock.Width, d1 / shock.Height);
                Vector2 rune25_1 = new((d1 * 0.32f) / runeRing.Width, d1 / runeRing.Height);

                float d2 = d1 * 0.62f; // Второй круг ощутимо меньше первого!
                Vector2 sc2 = sc + fwd * MathHelper.Lerp(14f, 44f * v.Scale, ease);
                Vector2 s25_2 = new((d2 * 0.32f) / shock.Width, d2 / shock.Height);
                Vector2 rune25_2 = new((d2 * 0.32f) / runeRing.Width, d2 / runeRing.Height);

                sb.Draw(bloom, sc, null, Emission(iceBlue, 0.56f * fade), 0f, bloom.Size() * 0.5f, (d1 * 0.85f) / bloom.Width, SpriteEffects.None, 0f);

                // 1-й большой 2.5D-круг (строго перпендикулярно вектору дэша!)
                sb.Draw(shock, sc, null, Surface(darkSlate, 0.72f * fade), v.Angle, shock.Size() * 0.5f, s25_1 * 1.12f, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(iceBlue, 0.92f * fade), v.Angle, shock.Size() * 0.5f, s25_1, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(Color.White, 0.90f * fade), v.Angle, shock.Size() * 0.5f, s25_1 * 0.88f, SpriteEffects.None, 0f);
                sb.Draw(runeRing, sc, null, Emission(silver, 0.72f * fade), v.Angle, runeRing.Size() * 0.5f, rune25_1 * 0.94f, SpriteEffects.None, 0f);

                // 2-й меньший 2.5D-круг, выдвинутый вперёд в сторону дэша!
                sb.Draw(shock, sc2, null, Surface(darkSlate, 0.65f * fade), v.Angle, shock.Size() * 0.5f, s25_2 * 1.14f, SpriteEffects.None, 0f);
                sb.Draw(shock, sc2, null, Emission(silver, 0.96f * fade), v.Angle, shock.Size() * 0.5f, s25_2, SpriteEffects.None, 0f);
                sb.Draw(shock, sc2, null, Emission(Color.White, 0.94f * fade), v.Angle, shock.Size() * 0.5f, s25_2 * 0.84f, SpriteEffects.None, 0f);
                sb.Draw(runeRing, sc2, null, Emission(Color.White, 0.62f * fade), v.Angle, runeRing.Size() * 0.5f, rune25_2 * 0.90f, SpriteEffects.None, 0f);

                DrawSeraphicRiftSlash(sc, v.Angle, p, MathHelper.Lerp(64f, 185f * v.Scale, ease), MathHelper.Lerp(28f, 5f, p), darkSlate, iceBlue, silver, Color.White, fade);
                DrawSharpCrossFlare(sc, v.Angle, p, 185f * v.Scale, 13f * v.Scale, darkSlate, silver, Color.White, fade, 0.82f);
            }
            else if (v.Kind == 3)
            {
                DrawSeraphicRiftSlash(sc, v.Angle + MathHelper.PiOver4, p, MathHelper.Lerp(56f, 180f, ease), MathHelper.Lerp(30f, 5f, p), darkSlate, iceBlue, silver, Color.White, fade);
                DrawSeraphicRiftSlash(sc, v.Angle - MathHelper.PiOver4, p, MathHelper.Lerp(56f, 180f, ease), MathHelper.Lerp(30f, 5f, p), darkSlate, iceBlue, silver, Color.White, fade);
                DrawSharpCrossFlare(sc, v.Angle, p, 185f, 14f, darkSlate, silver, Color.White, fade, 0.88f);
            }
            else if (v.Kind == 4)
            {
                // Грациозный серебряный фантом-след игрока вдоль линии дэша!
                sb.Draw(bloom, sc, null, Emission(iceBlue, 0.36f * fade), 0f, bloom.Size() * 0.5f, 58f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, sc, null, Emission(silver, 0.68f * fade), v.Angle, diamond.Size() * 0.5f, new Vector2(68f / diamond.Width, 16f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, sc, null, Emission(Color.White, 0.82f * fade), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(44f / diamond.Width, 10f / diamond.Height), SpriteEffects.None, 0f);
            }
            else if (v.Kind == 5)
            {
                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, v.WorldPos, MathHelper.Lerp(26f, 118f, ease), time * 4.5f, 1.12f, 0.16f, 0f, silver * (0.92f * fade), true, view, passes: 2);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(58f, 195f, ease), time * 1.8f + v.Seed, iceBlue, silver, Color.White, 1.15f * fade, 1.50f, 0.16f, view);
            }
            else if (v.Kind == 6)
            {
                DrawSharpCrossFlare(sc, v.Angle, p, 118f, 9.5f, darkSlate, silver, Color.White, fade, 0.78f);
            }
        }

        sb.End();
    }
}

public sealed class ArgentveilVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawArgentAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawArgentAfterProjectiles;
        EffectDrawing.ClearArgentveilVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearArgentveilVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateArgentveilVfx();

    private static void DrawArgentAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllArgentveilWorldVfx(Main.spriteBatch);
    }
}
