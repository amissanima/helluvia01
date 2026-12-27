#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private struct DuskfangTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = DashBurst, 2 = FanProcFlash, 3 = StandardMuzzleShot
        public Vector2 WorldPos;
        public float Angle;
        public int Age;
        public int MaxAge;
    }

    private const int MaxDuskfangVfx = 32;
    private static readonly DuskfangTransientVfx[] _duskfangVfx = new DuskfangTransientVfx[MaxDuskfangVfx];
    private static int _duskfangVfxCursor;

    public static void SpawnDuskfangDashBurst(Vector2 worldPos, float angle)
    {
        if (Main.dedServ)
            return;
        _duskfangVfx[_duskfangVfxCursor] = new DuskfangTransientVfx
        {
            Active = true, Kind = 1, WorldPos = worldPos, Angle = angle, Age = 0, MaxAge = 16
        };
        _duskfangVfxCursor = (_duskfangVfxCursor + 1) % MaxDuskfangVfx;
    }

    public static void SpawnDuskfangShotVfx(Vector2 muzzleWorld, float angle, bool isFanProc)
    {
        if (Main.dedServ)
            return;

        _duskfangVfx[_duskfangVfxCursor] = new DuskfangTransientVfx
        {
            Active = true,
            Kind = isFanProc ? (byte)2 : (byte)3,
            WorldPos = muzzleWorld,
            Angle = angle,
            Age = 0,
            MaxAge = isFanProc ? 12 : 9
        };
        _duskfangVfxCursor = (_duskfangVfxCursor + 1) % MaxDuskfangVfx;

        Vector2 dir = angle.ToRotationVector2();
        int count = isFanProc ? 6 : 3;
        for (int i = 0; i < count; i++)
        {
            Vector2 vel = dir.RotatedBy(Main.rand.NextFloat(-0.62f, 0.62f)) * Main.rand.NextFloat(3.8f, isFanProc ? 10.5f : 7.2f);
            ParticleSystem.Spawn(
                i % 2 == 0 ? TenebrisVoidWispParticle : StormNeedleParticle,
                muzzleWorld + dir * 4f,
                vel,
                scaleMult: Main.rand.NextFloat(0.45f, isFanProc ? 0.90f : 0.68f),
                lifetimeOverride: Main.rand.Next(8, 14)
            );
        }
    }

    internal static void ClearDuskfangVfx() => Array.Clear(_duskfangVfx, 0, _duskfangVfx.Length);

    internal static void UpdateDuskfangVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxDuskfangVfx; i++)
        {
            if (!_duskfangVfx[i].Active) continue;
            _duskfangVfx[i].Age++;
            if (_duskfangVfx[i].Age >= _duskfangVfx[i].MaxAge)
                _duskfangVfx[i].Active = false;
        }
    }

    public static void DrawDuskfangShadowArrow(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        bool isSideBonus,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color abyssDark = new(6, 9, 20);
        Color deepIndigo = new(34, 62, 128);
        Color fangCyan = isSideBonus ? new Color(110, 232, 240) : new Color(68, 186, 212);
        Color paleCore = new(220, 248, 255);

        DrawSeamlessTaperedTrailMesh(
            sb,
            headWorld: headWorld,
            trailWorld: trailWorld,
            maxWidthPx: isSideBonus ? 8.0f : 10.0f,
            darkOutlineColor: abyssDark,
            primaryGlowColor: deepIndigo,
            coreGlowColor: fangCyan,
            opacity: 0.78f,
            darkAlpha: 0.80f,
            widthTaperPower: 1.50f,
            alphaFadePower: 1.75f,
            coreWidthRatio: 0.34f,
            headOverlapPx: 3f,
            transformMatrix: view
        );

        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D bloom = SoftBloomCircle;

        float len = isSideBonus ? 30f : 38f;
        float w = isSideBonus ? 5.2f : 6.4f;

        sb.Draw(bloom, headScreen, null, Surface(abyssDark, 0.70f), 0f, bloom.Size() * 0.5f, (isSideBonus ? 18f : 24f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headScreen, null, Emission(fangCyan, 0.40f), 0f, bloom.Size() * 0.5f, (isSideBonus ? 20f : 26f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 3f, null, Surface(abyssDark, 0.98f), angle, diamond.Size() * 0.5f, new Vector2((len * 1.14f) / diamond.Width, (w * 1.50f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 3f, null, Emission(fangCyan, 0.94f), angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, w / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * 4f, null, Emission(paleCore, 0.96f), angle, star.Size() * 0.5f, new Vector2((len * 0.80f) / star.Width, (w * 0.36f) / star.Height), SpriteEffects.None, 0f);
    }

    public static void DrawDuskfangHarpoonBolt(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color abyssDark = new(4, 7, 16);
        Color deepIndigo = new(28, 72, 156);
        Color fangCyan = new(96, 228, 242);
        Color paleCore = Color.White;

        DrawSeamlessTaperedTrailMesh(
            sb,
            headWorld: headWorld,
            trailWorld: trailWorld,
            maxWidthPx: 18f,
            darkOutlineColor: abyssDark,
            primaryGlowColor: deepIndigo,
            coreGlowColor: fangCyan,
            opacity: 0.88f,
            darkAlpha: 0.84f,
            widthTaperPower: 1.48f,
            alphaFadePower: 1.68f,
            coreWidthRatio: 0.36f,
            headOverlapPx: 4.5f,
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

        sb.Draw(bloom, headScreen, null, Surface(abyssDark, 0.78f), 0f, bloom.Size() * 0.5f, 38f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headScreen, null, Emission(fangCyan, 0.58f), 0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);

        Vector2 barbBase = headScreen - fwd * 8f;
        for (int s = -1; s <= 1; s += 2)
        {
            float bAng = angle + MathHelper.Pi - s * 0.44f;
            Vector2 bPos = barbBase + perp * (s * 2.4f);
            sb.Draw(shard, bPos, null, Surface(abyssDark, 0.98f), bAng, shardOrig, new Vector2(38f / shard.Width, 8.5f / shard.Height), SpriteEffects.None, 0f);
            sb.Draw(shard, bPos, null, Emission(fangCyan, 0.94f), bAng, shardOrig, new Vector2(32f / shard.Width, 5.8f / shard.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, headScreen + fwd * 4f, null, Surface(abyssDark, 0.98f), angle, diamond.Size() * 0.5f, new Vector2(62f / diamond.Width, 14.5f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 4f, null, Emission(fangCyan, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(54f / diamond.Width, 10.0f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * 5f, null, Emission(paleCore, 0.98f), angle, star.Size() * 0.5f, new Vector2(48f / star.Width, 3.8f / star.Height), SpriteEffects.None, 0f);
    }

    public static void DrawDuskfangRangeBoundaryRing(SpriteBatch sb, Vector2 playerWorld, float maxRangePx)
    {
        if (Main.dedServ)
            return;

        Vector2 c = playerWorld - Main.screenPosition;
        Texture2D shock = SoftShockwaveRing;
        float d = maxRangePx * 2f;
        sb.Draw(shock, c, null, Emission(new Color(72, 198, 224), 0.34f), 0f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
    }

    internal static void DrawAllDuskfangWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < MaxDuskfangVfx; i++)
            if (_duskfangVfx[i].Active) { any = true; break; }
        if (!any) return;

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        Texture2D shock = SoftShockwaveRing;
        Color abyssDark = new(5, 8, 18);
        Color fangCyan = new(86, 218, 236);
        Color paleCore = Color.White;

        for (int i = 0; i < MaxDuskfangVfx; i++)
        {
            ref readonly DuskfangTransientVfx v = ref _duskfangVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.3f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.3f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(20f, 132f, ease);
                Vector2 s25 = new((d * 0.36f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(fangCyan, 0.90f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, 165f, 12f, abyssDark, fangCyan, paleCore, fade, 0.72f);
            }
            else if (v.Kind == 2)
            {
                float d = MathHelper.Lerp(14f, 60f, ease);
                Vector2 s25 = new((d * 0.36f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(fangCyan, 0.88f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, 86f, 6.8f, abyssDark, fangCyan, paleCore, fade * 0.92f, 0.65f);
            }
            else if (v.Kind == 3)
            {
                float d = MathHelper.Lerp(10f, 38f, ease);
                Vector2 s25 = new((d * 0.36f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(fangCyan, 0.72f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, 48f, 4.4f, abyssDark, fangCyan, paleCore, fade * 0.82f, 0.55f);
            }
        }

        sb.End();
    }
}

public sealed class DuskfangVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawDuskfangAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawDuskfangAfterProjectiles;
        EffectDrawing.ClearDuskfangVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearDuskfangVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateDuskfangVfx();

    private static void DrawDuskfangAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllDuskfangWorldVfx(Main.spriteBatch);
    }
}
