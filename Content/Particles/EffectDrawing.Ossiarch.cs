#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle OssiarchBloodSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(10, 0, 5),
        MainColor = new Color(238, 18, 52),
        CoreColor = new Color(255, 224, 218),
        AlignToVelocity = false,
        AngularVelocity = 0.18f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle OssiarchEctoSparkParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(12, 2, 24),
        MainColor = new Color(176, 42, 242),
        CoreColor = new Color(246, 226, 255),
        Lifetime = 18,
        Drag = 0.90f,
        StretchBySpeed = 5.2f
    };

    private static readonly BurningShockwaveProfile OssiarchAnchorWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(255, 232, 224),
        MidColor = new Color(238, 18, 52),
        TrailColor = new Color(42, 6, 68),
        StartRadiusPx = 16f,
        MaxRadiusPx = 195f,
        EdgeThicknessPx = 24f,
        TrailLengthPx = 98f,
        EdgeJaggednessPx = 20f,
        NoiseFrequency = 9.2f,
        TrailTurbulence = 0.78f,
        FlowSpeed = 4.6f,
        ExpandEasePower = 2.30f
    };

    private struct OssiarchVfx
    {
        public bool Active;
        public byte Kind; // 1 = SpearMuzzle, 2 = CloseRangeHit, 3 = AnchorEmbed, 4 = ChainSnap
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public float Angle;
        public float Scale;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxOssiarchVfx = 56;
    private static readonly OssiarchVfx[] _ossiarchVfx = new OssiarchVfx[MaxOssiarchVfx];
    private static int _ossiarchVfxCursor;
    private static Texture2D? _cachedOssiarchChainTex;
    private static bool _checkedOssiarchChainTex;

    private static Texture2D? GetOssiarchChainTexture()
    {
        if (!_checkedOssiarchChainTex)
        {
            _checkedOssiarchChainTex = true;
            if (ModContent.HasAsset(ChainLinkSpritePath))
                _cachedOssiarchChainTex = ModContent.Request<Texture2D>(ChainLinkSpritePath, AssetRequestMode.ImmediateLoad).Value;
        }
        return _cachedOssiarchChainTex is { IsDisposed: false } t ? t : null;
    }

    public static void SpawnOssiarchSpearMuzzle(Vector2 muzzleWorld, float aimAngle, bool isAnchorThrow)
    {
        if (Main.dedServ) return;
        _ossiarchVfx[_ossiarchVfxCursor] = new OssiarchVfx
        {
            Active = true, Kind = 1, StartWorld = muzzleWorld, Angle = aimAngle,
            Scale = isAnchorThrow ? 1.35f : 1.0f, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _ossiarchVfxCursor = (_ossiarchVfxCursor + 1) % MaxOssiarchVfx;

        SpawnParallaxNeedleWave(muzzleWorld, isAnchorThrow ? 22 : 16, 10f, 36f, new Color(238, 18, 52), new Color(255, 228, 220), 0.89f, 8, 16, 1.24f, coneAngle: aimAngle, coneSpread: 0.82f);
        SpawnParallaxNeedleWave(muzzleWorld, 10, 8f, 24f, new Color(168, 42, 232), new Color(8, 0, 8), 0.89f, 7, 14, 1.0f, coneAngle: aimAngle + MathHelper.Pi, coneSpread: 1.0f);
        ParticleSystem.SpawnBurst(OssiarchBloodSparkParticle, muzzleWorld, 12, 3.2f, 13f, 0.75f, 1.45f);
        ParticleSystem.SpawnBurst(OssiarchEctoSparkParticle, muzzleWorld, 8, 3.5f, 14f, 0.70f, 1.35f);
    }

    public static void SpawnOssiarchSpearImpact(Vector2 hitWorld, float angle, float proximityBonus01)
    {
        if (Main.dedServ) return;
        _ossiarchVfx[_ossiarchVfxCursor] = new OssiarchVfx
        {
            Active = true, Kind = 2, StartWorld = hitWorld, Angle = angle,
            Scale = 0.85f + 0.75f * proximityBonus01, Age = 0, MaxAge = proximityBonus01 > 0.55f ? 20 : 14, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _ossiarchVfxCursor = (_ossiarchVfxCursor + 1) % MaxOssiarchVfx;
        int nCount = proximityBonus01 > 0.55f ? 22 : 10;
        SpawnParallaxNeedleWave(hitWorld, nCount, 10f, 30f + 16f * proximityBonus01, new Color(238, 18, 52), Color.White, 0.89f, 7, 16, 1.05f + 0.35f * proximityBonus01);
        ParticleSystem.SpawnBurst(OssiarchBloodSparkParticle, hitWorld, proximityBonus01 > 0.55f ? 14 : 6, 3f, 14f, 0.75f, 1.50f);
    }

    public static void SpawnOssiarchAnchorEmbed(Vector2 anchorWorld, float angle)
    {
        if (Main.dedServ) return;
        _ossiarchVfx[_ossiarchVfxCursor] = new OssiarchVfx
        {
            Active = true, Kind = 3, StartWorld = anchorWorld, Angle = angle,
            Scale = 1.0f, Age = 0, MaxAge = 26, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _ossiarchVfxCursor = (_ossiarchVfxCursor + 1) % MaxOssiarchVfx;
        SpawnParallaxNeedleWave(anchorWorld, 28, 12f, 44f, new Color(238, 18, 52), Color.White, 0.90f, 10, 20, 1.45f);
        ParticleSystem.SpawnBurst(OssiarchBloodSparkParticle, anchorWorld, 18, 4f, 16f, 0.85f, 1.65f);
        ParticleSystem.SpawnBurst(OssiarchEctoSparkParticle, anchorWorld, 14, 4f, 15f, 0.80f, 1.55f);
    }

    public static void SpawnOssiarchChainBreak(Vector2 startWorld, Vector2 endWorld)
    {
        if (Main.dedServ) return;
        _ossiarchVfx[_ossiarchVfxCursor] = new OssiarchVfx
        {
            Active = true, Kind = 4, StartWorld = startWorld, EndWorld = endWorld,
            Angle = (endWorld - startWorld).ToRotation(), Scale = 1.0f, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _ossiarchVfxCursor = (_ossiarchVfxCursor + 1) % MaxOssiarchVfx;
        SpawnParallaxNeedleWave(startWorld, 14, 9f, 28f, new Color(238, 18, 52), new Color(255, 224, 214), 0.89f, 7, 14, 1.10f);
    }

    internal static void ClearOssiarchVfx() => Array.Clear(_ossiarchVfx, 0, _ossiarchVfx.Length);

    internal static void UpdateOssiarchVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxOssiarchVfx; i++)
        {
            if (!_ossiarchVfx[i].Active) continue;
            _ossiarchVfx[i].Age++;
            if (_ossiarchVfx[i].Age >= _ossiarchVfx[i].MaxAge)
                _ossiarchVfx[i].Active = false;
        }
    }

    public static void DrawOssiarchChargeVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float charge01, float seed, Matrix? transformMatrix = null)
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

        Color pitchBlack = new(6, 0, 5);
        Color crimson = new(238, 18, 52);
        Color boneIvory = new(255, 238, 220);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D hex = CursedHexSeal;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Lighting.AddLight(muzzleWorld, new Vector3(1.05f, 0.14f, 0.30f) * (0.45f + 0.65f * t));

        sb.Draw(bloom, muzzle, null, Surface(pitchBlack, 0.78f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(18f, 56f, ease) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, muzzle, null, Emission(crimson, 0.70f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(22f, 64f, ease) / bloom.Width, SpriteEffects.None, 0f);

        float sealD = MathHelper.Lerp(26f, 62f, ease);
        Vector2 hex25 = new((sealD * 0.36f) / hex.Width, sealD / hex.Height);
        sb.Draw(hex, muzzle, null, Emission(crimson, 0.88f * t), aimAngle + time * 3.2f, hex.Size() * 0.5f, hex25, SpriteEffects.None, 0f);

        float ringD = MathHelper.Lerp(78f, 18f, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzle, null, Surface(pitchBlack, 0.85f * t), aimAngle, shock.Size() * 0.5f, s25 * 1.12f, SpriteEffects.None, 0f);
        sb.Draw(shock, muzzle, null, Emission(boneIvory, 0.90f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-18f, 30f);
        sb.Draw(ribbon, barPos - new Vector2(1.5f, 0f), null, Surface(pitchBlack, 0.90f), 0f, ribOrig, new Vector2(39f / ribbon.Width, 6.2f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(crimson, 0.96f), 0f, ribOrig, new Vector2((36f * t) / ribbon.Width, 2.8f / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void DrawOssiarchBoneSpear(SpriteBatch sb, ReadOnlySpan<Vector2> trailWorld, Vector2 headWorld, float angle, float seed, Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color pitchBlack = new(6, 0, 5);
        Color crimson = new(238, 18, 52);
        Color boneIvory = new(255, 238, 220);
        Color ectoViolet = new(168, 42, 232);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld, 12f, pitchBlack, crimson, boneIvory,
                opacity: 0.92f, darkAlpha: 0.86f, widthTaperPower: 1.46f, alphaFadePower: 1.70f, coreWidthRatio: 0.34f, headOverlapPx: 4f, transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shard = SoftDiamondShard;
        Texture2D star = PointedStarRay;
        Vector2 shardOrig = new(shard.Width * 0.14f, shard.Height * 0.5f);

        sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.84f), 0f, bloom.Size() * 0.5f, 30f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Emission(crimson, 0.64f), 0f, bloom.Size() * 0.5f, 36f / bloom.Width, SpriteEffects.None, 0f);

        for (int s = -1; s <= 1; s += 2)
        {
            float bAng = angle + MathHelper.Pi - s * 0.44f;
            Vector2 bPos = sc - fwd * 5f + perp * (s * 2.0f);
            sb.Draw(shard, bPos, null, Surface(pitchBlack, 0.98f), bAng, shardOrig, new Vector2(22f / shard.Width, 6.2f / shard.Height), SpriteEffects.None, 0f);
            sb.Draw(shard, bPos, null, Emission(boneIvory, 0.92f), bAng, shardOrig, new Vector2(18f / shard.Width, 3.6f / shard.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, sc + fwd * 4f, null, Surface(pitchBlack, 0.98f), angle, diamond.Size() * 0.5f, new Vector2(48f / diamond.Width, 10.5f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 4f, null, Emission(crimson, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(42f / diamond.Width, 7.5f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc + fwd * 6f, null, Emission(boneIvory, 0.98f), angle, star.Size() * 0.5f, new Vector2(36f / star.Width, 2.8f / star.Height), SpriteEffects.None, 0f);

        if (trailWorld.Length >= 4)
        {
            Vector2 tailSc = trailWorld[Math.Min(trailWorld.Length - 1, 5)] - Main.screenPosition;
            DrawUltraHDLightning(sb, tailSc, sc, MathF.Floor(Main.GlobalTimeWrappedHourly * 26f) + seed, 1.6f, 9f, 0.76f, pitchBlack, ectoViolet, crimson, spawnBranches: false);
        }
    }

    public static void DrawOssiarchAnchorCross(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float spinRot,
        bool isEmbedded,
        float tension01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;
        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color pitchBlack = new(5, 0, 5);
        Color crimson = new(242, 18, 52);
        Color boneIvory = new(255, 236, 218);
        Color ectoViolet = new(168, 42, 232);

        if (!isEmbedded && trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld, 16f, pitchBlack, crimson, boneIvory,
                opacity: 0.90f, darkAlpha: 0.90f, widthTaperPower: 1.42f, alphaFadePower: 1.68f, coreWidthRatio: 0.30f, headOverlapPx: 4f, transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        float scale = isEmbedded ? (0.86f + 0.12f * tension01) : 0.84f;
        sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.90f), 0f, bloom.Size() * 0.5f, (48f * scale) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Emission(crimson, 0.70f + 0.25f * tension01), 0f, bloom.Size() * 0.5f, (56f * scale) / bloom.Width, SpriteEffects.None, 0f);

        if (isEmbedded)
        {
            Draw3DGyroscopeQuad(sb, DemonicRuneRing, headWorld, 46f + 12f * tension01, time * 4.5f + seed, 0.85f, 0.35f, spinRot, crimson * 0.90f, true, view, passes: 2);
            Draw3DGyroscopeQuad(sb, CursedHexSeal, headWorld, 34f + 8f * tension01, -time * 5.2f - seed, -0.75f, 0.42f, -spinRot, ectoViolet * 0.78f, true, view, passes: 1);
        }

        for (int axis = 0; axis < 2; axis++)
        {
            float a = spinRot + axis * MathHelper.PiOver2;
            float len = (axis == 0 ? 52f : 40f) * scale;
            float thick = (axis == 0 ? 11.2f : 9.8f) * scale;
            sb.Draw(diamond, sc, null, Surface(pitchBlack, 0.99f), a, diamond.Size() * 0.5f, new Vector2((len * 1.14f) / diamond.Width, (thick * 1.52f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(crimson, 0.96f), a, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, thick / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(star, sc, null, Emission(boneIvory, 0.98f), a, star.Size() * 0.5f, new Vector2((len * 0.82f) / star.Width, (thick * 0.38f) / star.Height), SpriteEffects.None, 0f);
        }
    }

    private static void DrawOssiarchActiveChain(SpriteBatch sb, Vector2 playerWorld, Vector2 anchorWorld, float tension01, float time, Matrix view)
    {
        Vector2 sA = playerWorld - Main.screenPosition;
        Vector2 sB = anchorWorld - Main.screenPosition;
        Vector2 delta = sB - sA;
        float dist = delta.Length();
        if (dist < 10f)
            return;

        Color pitchBlack = new(6, 0, 5);
        Color crimson = new(242, 18, 52);
        Color boneIvory = new(255, 236, 218);
        Texture2D? chainTex = GetOssiarchChainTexture();
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        float sag = MathHelper.Lerp(Math.Clamp(dist * 0.09f, 6f, 26f), 0f, tension01);
        float rot = delta.ToRotation();

        int lSteps = Math.Clamp((int)(dist / 120f), 2, 7);
        for (int li = 0; li <= lSteps; li++)
            Lighting.AddLight(Vector2.Lerp(playerWorld, anchorWorld, li / (float)lSteps), new Vector3(0.75f, 0.10f, 0.22f) * (0.45f + 0.55f * tension01));

        DrawVoidSlackTether(sb, sA, sB, time, 0.88f, pitchBlack, crimson, sagPx: sag);

        if (chainTex != null)
        {
            DrawChainTether(
                sb, chainTex, sA, sB, time,
                sagPx: sag,
                scale: MathHelper.Lerp(0.60f, 0.50f, tension01),
                overlapRatio: 0.28f,
                tintColor: Color.Lerp(new Color(186, 152, 146), boneIvory, 0.45f * tension01),
                crimsonGlowColor: crimson,
                opacity: 0.98f,
                maxLinks: 72,
                sway: tension01 < 0.45f
            );
        }

        if (tension01 > 0.25f)
        {
            float strA = Math.Clamp((tension01 - 0.25f) / 0.75f, 0f, 1f);
            sb.Draw(ribbon, sA, null, Emission(crimson, 0.65f * strA), rot, ribOrig, new Vector2(dist / ribbon.Width, (6.5f * strA) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, sA, null, Emission(boneIvory, 0.86f * strA), rot, ribOrig, new Vector2(dist / ribbon.Width, (2.0f * strA) / ribbon.Height), SpriteEffects.None, 0f);

            DrawUltraHDLightning(
                sb, sA, sB,
                seed: MathF.Floor(time * 26f) * 6.3f,
                thicknessPx: 2.2f * strA,
                maxDisplacementPx: MathHelper.Lerp(14f, 6f, tension01),
                opacity: 0.82f * strA,
                darkShadowColor: pitchBlack,
                primaryGlowColor: crimson,
                coreColor: boneIvory,
                spawnBranches: false,
                sagPx: sag,
                tetherTime: time
            );
        }
    }

    internal static void DrawAllOssiarchWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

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

        int anchorType = ModContent.ProjectileType<OssiarchAnchorCross>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.type != anchorType || p.ModProjectile is not OssiarchAnchorCross anc)
                continue;
            Player pl = Main.player[p.owner];
            if (!pl.active || pl.dead) continue;

            float tens = anc.IsEmbedded && pl.TryGetModPlayer(out OssiarchChainPlayer ocp) ? ocp.Tension01 : 0.15f;
            DrawOssiarchActiveChain(sb, pl.MountedCenter, p.Center, tens, time, view);
        }

        Color pitchBlack = new(6, 0, 5);
        Color crimson = new(242, 18, 52);
        Color boneIvory = new(255, 236, 218);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxOssiarchVfx; i++)
        {
            ref readonly OssiarchVfx v = ref _ossiarchVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.26f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sA = v.StartWorld - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(18f, 118f * v.Scale, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(bloom, sA, null, Surface(pitchBlack, 0.80f * fade), 0f, bloom.Size() * 0.5f, (d * 0.92f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, sA, null, Emission(crimson, 0.78f * fade), 0f, bloom.Size() * 0.5f, (d * 1.05f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sA, null, Surface(pitchBlack, 0.88f * fade), v.Angle, shock.Size() * 0.5f, s25 * 1.12f, SpriteEffects.None, 0f);
                sb.Draw(shock, sA, null, Emission(crimson, 0.96f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sA, v.Angle, p, 165f * v.Scale, 13f * v.Scale, pitchBlack, crimson, boneIvory, fade, 0.80f);
            }
            else if (v.Kind == 2)
            {
                float sLen = MathHelper.Lerp(56f, 175f * v.Scale, ease);
                DrawSeraphicRiftSlash(sA, v.Angle + MathHelper.PiOver4, p, sLen, MathHelper.Lerp(32f * v.Scale, 6f, p), pitchBlack, crimson, crimson, boneIvory, fade);
                if (v.Scale > 1.25f)
                    DrawSeraphicRiftSlash(sA, v.Angle - MathHelper.PiOver4, p, sLen * 0.92f, MathHelper.Lerp(28f * v.Scale, 5f, p), pitchBlack, crimson, crimson, boneIvory, fade);
                DrawSharpCrossFlare(sA, v.Angle, p, 165f * v.Scale, 14f * v.Scale, pitchBlack, crimson, boneIvory, fade, 0.88f);
            }
            else if (v.Kind == 3)
            {
                BurningShockwaveProfile w = OssiarchAnchorWave with { Seed = v.Seed };
                DrawBurningShockwave(sb, v.StartWorld, p, in w, opacity: 1.30f, transformMatrix: view);
                DrawRadialBlackFlameTongues(sb, sA, 155f * ease, p, v.Seed, 10, pitchBlack, crimson, boneIvory, 0.92f * fade);
                DrawSharpCrossFlare(sA, v.Angle, p, 240f, 18f, pitchBlack, crimson, boneIvory, fade, 0.90f);
            }
            else if (v.Kind == 4)
            {
                Vector2 sB = v.EndWorld - Main.screenPosition;
                DrawUltraHDLightning(sb, sA, sB, MathF.Floor(time * 28f) + v.Seed, 2.8f * fade, 22f, fade, pitchBlack, crimson, boneIvory, spawnBranches: false);
                DrawSharpCrossFlare(sA, v.Angle, p, 145f, 11f, pitchBlack, crimson, boneIvory, fade, 0.78f);
            }
        }

        sb.End();
    }
}

public sealed class OssiarchVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawOssiarchAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawOssiarchAfterProjectiles;
        EffectDrawing.ClearOssiarchVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearOssiarchVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateOssiarchVfx();

    private static void DrawOssiarchAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllOssiarchWorldVfx(Main.spriteBatch);
    }
}
