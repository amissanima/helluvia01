#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI.Chat;
using helluvia01.Content.Mechanics;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle MournstarCrimsonSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(8, 0, 10),
        MainColor = new Color(242, 22, 68),
        CoreColor = new Color(255, 218, 232),
        AlignToVelocity = false,
        AngularVelocity = 0.20f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle MournstarVioletShardParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(10, 0, 18),
        MainColor = new Color(176, 42, 252),
        CoreColor = new Color(248, 226, 255),
        Lifetime = 18,
        Drag = 0.90f,
        StretchBySpeed = 5.4f
    };

    private static readonly BurningShockwaveProfile MournstarCollapseWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(255, 224, 238),
        MidColor = new Color(238, 22, 68),
        TrailColor = new Color(118, 16, 186),
        StartRadiusPx = 22f,
        MaxRadiusPx = 360f,
        EdgeThicknessPx = 28f,
        TrailLengthPx = 148f,
        EdgeJaggednessPx = 24f,
        NoiseFrequency = 9.4f,
        TrailTurbulence = 0.82f,
        FlowSpeed = 5.0f,
        ExpandEasePower = 2.28f
    };

    private struct MournstarVfx
    {
        public bool Active;
        public byte Kind; // 1 = MuzzleRed, 2 = MuzzlePurple, 3 = ArithmeticDetonation, 4 = OverloadPop, 5 = PrimeDelayedPop, 6 = ArrowHit
        public byte Flags; // bit0=Even, bit1=Div3, bit2=Div5, bit3=Prime, bit4=Absolute30
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxMournVfx = 64;
    private static readonly MournstarVfx[] _mournVfx = new MournstarVfx[MaxMournVfx];
    private static int _mournVfxCursor;

    public static void SpawnMournstarMuzzle(Vector2 muzzleWorld, float aimAngle, bool isPurpleMultiply)
    {
        if (Main.dedServ) return;
        _mournVfx[_mournVfxCursor] = new MournstarVfx
        {
            Active = true, Kind = isPurpleMultiply ? (byte)2 : (byte)1, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = 82f, Age = 0, MaxAge = 14, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _mournVfxCursor = (_mournVfxCursor + 1) % MaxMournVfx;

        Color c = isPurpleMultiply ? new Color(176, 42, 252) : new Color(242, 22, 68);
        SpawnParallaxNeedleWave(muzzleWorld, 16, 10f, 34f, c, Color.White, 0.89f, 7, 15, 1.18f, coneAngle: aimAngle, coneSpread: 0.78f);
        ParticleSystem.SpawnBurst(isPurpleMultiply ? MournstarVioletShardParticle : MournstarCrimsonSparkParticle, muzzleWorld, 10, 3.2f, 13f, 0.70f, 1.38f);
    }

    public static void SpawnMournstarArrowHit(Vector2 hitWorld, float angle, bool isPurple)
    {
        if (Main.dedServ) return;
        _mournVfx[_mournVfxCursor] = new MournstarVfx
        {
            Active = true, Kind = 6, Flags = isPurple ? (byte)1 : (byte)0, WorldPos = hitWorld, Angle = angle,
            RadiusPx = 92f, Age = 0, MaxAge = 13, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _mournVfxCursor = (_mournVfxCursor + 1) % MaxMournVfx;
        Color c = isPurple ? new Color(176, 42, 252) : new Color(242, 22, 68);
        SpawnParallaxNeedleWave(hitWorld, 9, 8f, 26f, c, Color.White, 0.89f, 6, 13, 1.02f);
    }

    public static void SpawnMournstarArithmeticDetonation(Vector2 epicWorld, int n, bool isEven, bool div3, bool div5, bool isPrime, bool isAbsolute, float radiusPx)
    {
        if (Main.dedServ) return;
        byte flags = 0;
        if (isEven) flags |= 1;
        if (div3) flags |= 2;
        if (div5) flags |= 4;
        if (isPrime) flags |= 8;
        if (isAbsolute) flags |= 16;

        _mournVfx[_mournVfxCursor] = new MournstarVfx
        {
            Active = true, Kind = 3, Flags = flags, WorldPos = epicWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = isAbsolute ? 38 : 28, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _mournVfxCursor = (_mournVfxCursor + 1) % MaxMournVfx;

        Color cA = isAbsolute ? new Color(255, 226, 128) : (isEven ? new Color(176, 42, 252) : new Color(242, 22, 68));
        SpawnParallaxNeedleWave(epicWorld, isAbsolute ? 42 : 24, 12f, isAbsolute ? 54f : 42f, cA, Color.White, 0.90f, 10, 22, isAbsolute ? 1.60f : 1.35f);
        ParticleSystem.SpawnBurst(MournstarCrimsonSparkParticle, epicWorld, isAbsolute ? 26 : 16, 4f, 17f, 0.85f, 1.75f);
        ParticleSystem.SpawnBurst(MournstarVioletShardParticle, epicWorld, isAbsolute ? 20 : 12, 4f, 16f, 0.80f, 1.65f);
    }

    public static void SpawnMournstarOverloadPop(Vector2 worldPos)
    {
        if (Main.dedServ) return;
        _mournVfx[_mournVfxCursor] = new MournstarVfx
        {
            Active = true, Kind = 4, WorldPos = worldPos, Angle = 0f,
            RadiusPx = 115f, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _mournVfxCursor = (_mournVfxCursor + 1) % MaxMournVfx;
        SpawnParallaxNeedleWave(worldPos, 14, 7f, 22f, new Color(255, 72, 72), new Color(12, 0, 6), 0.88f, 6, 13, 0.95f);
    }

    public static void SpawnMournstarPrimeEchoPop(Vector2 worldPos)
    {
        if (Main.dedServ) return;
        _mournVfx[_mournVfxCursor] = new MournstarVfx
        {
            Active = true, Kind = 5, WorldPos = worldPos, Angle = 0f,
            RadiusPx = 175f, Age = 0, MaxAge = 20, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _mournVfxCursor = (_mournVfxCursor + 1) % MaxMournVfx;
        SpawnParallaxNeedleWave(worldPos, 20, 11f, 38f, Color.White, new Color(242, 22, 68), 0.90f, 8, 17, 1.30f);
    }

    internal static void ClearMournstarVfx() => Array.Clear(_mournVfx, 0, _mournVfx.Length);

    internal static void UpdateMournstarVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxMournVfx; i++)
        {
            if (!_mournVfx[i].Active) continue;
            _mournVfx[i].Age++;
            if (_mournVfx[i].Age >= _mournVfx[i].MaxAge)
                _mournVfx[i].Active = false;
        }
    }

    public static void DrawMournstarArrow(SpriteBatch sb, ReadOnlySpan<Vector2> trailWorld, Vector2 headWorld, float angle, byte variant, float seed, Matrix? transformMatrix = null)
    {
        // variant: 0 = Red (+1), 1 = Purple (x2), 2 = Triune Echo Homing Void Spear
        if (Main.dedServ) return;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color pitchBlack = new(5, 0, 8);
        Color primary = variant == 0 ? new Color(242, 22, 68) : (variant == 1 ? new Color(176, 42, 252) : new Color(218, 86, 255));
        Color core = variant == 0 ? new Color(255, 222, 232) : new Color(248, 228, 255);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: variant == 2 ? 10.5f : 12.5f,
                darkOutlineColor: pitchBlack,
                primaryGlowColor: primary,
                coreGlowColor: core,
                opacity: 0.94f,
                darkAlpha: 0.86f,
                widthTaperPower: 1.48f,
                alphaFadePower: 1.72f,
                coreWidthRatio: 0.36f,
                headOverlapPx: 4f,
                transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        float len = variant == 2 ? 38f : 46f;
        float w = variant == 2 ? 7.0f : 8.8f;

        sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.84f), 0f, bloom.Size() * 0.5f, 28f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Emission(primary, 0.68f), 0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 3f, null, Surface(pitchBlack, 0.98f), angle, diamond.Size() * 0.5f, new Vector2((len * 1.12f) / diamond.Width, (w * 1.48f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 3f, null, Emission(primary, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, w / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc + fwd * 4f, null, Emission(core, 0.98f), angle, star.Size() * 0.5f, new Vector2((len * 0.84f) / star.Width, (w * 0.36f) / star.Height), SpriteEffects.None, 0f);

        if (trailWorld.Length >= 4)
        {
            Vector2 tailSc = trailWorld[Math.Min(trailWorld.Length - 1, 5)] - Main.screenPosition;
            DrawUltraHDLightning(sb, tailSc, sc, MathF.Floor(Main.GlobalTimeWrappedHourly * 28f) + seed, 1.9f, 11f, 0.78f, pitchBlack, primary, core, spawnBranches: false);
        }
    }

    internal static void DrawAllMournstarWorldVfx(SpriteBatch sb)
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

        Color pitchBlack = new(5, 0, 8);
        Color crimson = new(242, 22, 68);
        Color violet = new(176, 42, 252);
        Color goldAbs = new(255, 228, 128);
        Color core = new(255, 228, 240);
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;

        // 1. Чёткий математический HUD над каждой целью: N / T, STEPS K/K_min, свойства T и Q.E.D. Streak!
        int localStreak = Main.LocalPlayer != null && Main.LocalPlayer.active && Main.LocalPlayer.TryGetModPlayer(out MournstarPrimePlayer lmpp)
            ? lmpp.ProofStreak : 0;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.life <= 0) continue;
            if (!npc.TryGetGlobalNPC(out MournstarGravityGlobalNPC mg) || !mg.HasActiveEquation) continue;

            int n = mg.CurrentN;
            int targetT = mg.TargetT;
            int steps = mg.StepsUsed;
            int minSteps = mg.OptimalSteps;
            bool solvedPerfect = mg.IsSolvedPerfectly;
            bool solvedAny = mg.IsSolvedAny;
            bool overSteps = steps > minSteps;
            bool dangerDouble = !solvedAny && (n > 0 ? n * 2 > targetT : 2 > targetT);

            bool isEven = (targetT % 2) == 0;
            bool div3 = (targetT % 3) == 0;
            bool div5 = (targetT % 5) == 0;
            bool isPrime = MournstarGravityGlobalNPC.IsPrime(targetT);

            Color badgeCol = solvedPerfect ? goldAbs
                : solvedAny ? new Color(216, 152, 255)
                : overSteps ? new Color(255, 84, 92)
                : dangerDouble ? new Color(255, 138, 96)
                : new Color(224, 142, 255);

            float ringR = Math.Clamp(MathF.Max(npc.width, npc.height) * 0.55f + 22f, 44f, 155f);
            Draw3DGyroscopeQuad(sb, DemonicRuneRing, npc.Center, ringR, time * (solvedPerfect ? 5.6f : 2.8f) + i, 1.10f, 0.22f, 0.12f, badgeCol * (solvedPerfect ? 0.92f : 0.62f), true, view, passes: solvedPerfect ? 2 : 1);

            Vector2 labelSc = npc.Top - Main.screenPosition + new Vector2(0f, -44f);
            float pulse = solvedPerfect ? (1.14f + 0.10f * MathF.Sin(time * 15f)) : (dangerDouble ? (1.0f + 0.10f * MathF.Sin(time * 14f)) : 1.0f);

            sb.Draw(bloom, labelSc, null, Surface(pitchBlack, 0.80f), 0f, bloom.Size() * 0.5f, 58f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, labelSc, null, Emission(badgeCol, solvedPerfect ? 0.72f : 0.45f), 0f, bloom.Size() * 0.5f, (66f * pulse) / bloom.Width, SpriteEffects.None, 0f);

            var font = FontAssets.MouseText.Value;
            string eqText = solvedPerfect ? $"Q.E.D. {n}/{targetT}!" : $"{n} / {targetT}";
            Vector2 eqSize = font.MeasureString(eqText);
            ChatManager.DrawColorCodedStringWithShadow(sb, font, eqText, labelSc, badgeCol, 0f, eqSize * 0.5f, new Vector2(1.36f * pulse));

            string stepText = $"STEPS {steps}/{minSteps}" + (localStreak > 0 ? $"  •  ×{localStreak}" : "");
            Color stepCol = overSteps ? new Color(255, 86, 94) : (solvedPerfect ? Color.White : new Color(255, 228, 152));
            Vector2 stepSize = font.MeasureString(stepText);
            ChatManager.DrawColorCodedStringWithShadow(sb, font, stepText, labelSc + new Vector2(0f, 19f), stepCol, 0f, stepSize * 0.5f, new Vector2(0.80f));

            string props = $"{(isEven ? "÷2" : "ODD")}{(div3 ? "·÷3" : "")}{(div5 ? "·÷5" : "")}{(isPrime ? "·★PRIME" : "")}";
            Vector2 propSize = font.MeasureString(props);
            ChatManager.DrawColorCodedStringWithShadow(sb, font, props, labelSc + new Vector2(0f, 33f), Color.Lerp(badgeCol, Color.White, 0.35f), 0f, propSize * 0.5f, new Vector2(0.72f));
        }

        // 2. Транзиентные вспышки (выстрелы Red/Purple, детонация по делителям, Overload, Prime Echo!)
        for (int i = 0; i < MaxMournVfx; i++)
        {
            ref readonly MournstarVfx v = ref _mournVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.24f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1 || v.Kind == 2)
            {
                Color c = v.Kind == 2 ? violet : crimson;
                float d = MathHelper.Lerp(16f, v.RadiusPx * 1.85f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                Lighting.AddLight(v.WorldPos, c.ToVector3() * (1.15f * fade));
                sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.80f * fade), 0f, bloom.Size() * 0.5f, (d * 0.92f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, sc, null, Emission(c, 0.78f * fade), 0f, bloom.Size() * 0.5f, (d * 1.05f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(c, 0.95f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, 148f, 12f, pitchBlack, c, core, fade, 0.80f);
            }
            else if (v.Kind == 3)
            {
                bool isEven = (v.Flags & 1) != 0;
                bool div5 = (v.Flags & 4) != 0;
                bool isPrime = (v.Flags & 8) != 0;
                bool isAbs = (v.Flags & 16) != 0;

                Color mainC = isAbs ? goldAbs : (isPrime ? Color.White : (isEven ? violet : crimson));
                Lighting.AddLight(v.WorldPos, mainC.ToVector3() * (1.45f * fade));

                BurningShockwaveProfile w = MournstarCollapseWave with { MaxRadiusPx = v.RadiusPx * 1.15f, MidColor = mainC, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: isAbs ? 1.42f : 1.25f, transformMatrix: view);

                int slashes = isAbs ? 6 : (isEven ? 2 : 4);
                for (int s = 0; s < slashes; s++)
                {
                    float a = (s / (float)slashes) * MathHelper.Pi + 0.32f;
                    DrawSeraphicRiftSlash(sc, a, p, MathHelper.Lerp(85f, v.RadiusPx * 1.65f, ease), MathHelper.Lerp(34f, 6f, p), pitchBlack, mainC, s % 2 == 0 ? crimson : violet, core, fade);
                }

                if (div5 || isAbs || isPrime)
                    DrawSapphireRays(sb, sc, MathHelper.Lerp(110f, v.RadiusPx * 2.25f, ease), time * 2.2f + v.Seed, violet, mainC, Color.White, 1.42f * fade, 1.75f, 0.16f, view);

                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.95f, isAbs ? 26f : 18f, pitchBlack, mainC, Color.White, fade, 0.92f);
            }
            else if (v.Kind == 4)
            {
                float d = MathHelper.Lerp(24f, v.RadiusPx * 1.6f, ease);
                sb.Draw(shock, sc, null, Emission(new Color(255, 78, 78), 0.85f * fade), p * 2f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
            }
            else if (v.Kind == 5)
            {
                DrawSeraphicRiftSlash(sc, MathHelper.PiOver4, p, MathHelper.Lerp(64f, 215f, ease), MathHelper.Lerp(32f, 5f, p), pitchBlack, Color.White, crimson, Color.White, fade);
                DrawSeraphicRiftSlash(sc, -MathHelper.PiOver4, p, MathHelper.Lerp(64f, 215f, ease), MathHelper.Lerp(32f, 5f, p), pitchBlack, Color.White, violet, Color.White, fade);
                DrawSharpCrossFlare(sc, 0f, p, 225f, 18f, pitchBlack, Color.White, Color.White, fade, 0.92f);
            }
            else if (v.Kind == 6)
            {
                Color c = v.Flags > 0 ? violet : crimson;
                DrawSharpCrossFlare(sc, v.Angle, p, 118f, 10f, pitchBlack, c, core, fade, 0.80f);
            }
        }

        sb.End();
    }
}

public sealed class MournstarVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawMournAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawMournAfterProjectiles;
        EffectDrawing.ClearMournstarVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearMournstarVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateMournstarVfx();

    private static void DrawMournAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllMournstarWorldVfx(Main.spriteBatch);
    }
}
