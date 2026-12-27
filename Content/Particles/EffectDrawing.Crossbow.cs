#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private struct CrossbowSubtleWave
    {
        public bool Active;
        public Vector2 WorldPos;
        public float MaxRadius;
        public float Opacity;
        public int Age;
        public int MaxAge;
    }

    private const int MaxCrossbowWaves = 32;
    private static readonly CrossbowSubtleWave[] _crossbowWaves = new CrossbowSubtleWave[MaxCrossbowWaves];
    private static int _crossbowWaveCursor;

    /// <summary>
    /// Еле заметный прозрачный shockwave от игрока при выстреле из арбалета.
    /// </summary>
    public static void SpawnCrossbowSubtleShockwave(Vector2 worldCenter, float maxRadiusPx = 64f, float opacity = 0.24f)
    {
        if (Main.dedServ)
            return;

        _crossbowWaves[_crossbowWaveCursor] = new CrossbowSubtleWave
        {
            Active = true,
            WorldPos = worldCenter,
            MaxRadius = maxRadiusPx,
            Opacity = Math.Clamp(opacity, 0.05f, 0.55f),
            Age = 0,
            MaxAge = 12
        };
        _crossbowWaveCursor = (_crossbowWaveCursor + 1) % MaxCrossbowWaves;
    }

    internal static void ClearCrossbowVfx() => Array.Clear(_crossbowWaves, 0, _crossbowWaves.Length);

    internal static void UpdateCrossbowVfx()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxCrossbowWaves; i++)
        {
            if (!_crossbowWaves[i].Active)
                continue;
            _crossbowWaves[i].Age++;
            if (_crossbowWaves[i].Age >= _crossbowWaves[i].MaxAge)
                _crossbowWaves[i].Active = false;
        }
    }

    internal static void DrawAllCrossbowVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        Texture2D shock = SoftShockwaveRing;
        Vector2 orig = shock.Size() * 0.5f;
        Color mist = new(214, 228, 244);

        for (int i = 0; i < MaxCrossbowWaves; i++)
        {
            ref readonly CrossbowSubtleWave w = ref _crossbowWaves[i];
            if (!w.Active)
                continue;

            float p = Math.Clamp(w.Age / (float)w.MaxAge, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - p, 2.2f);
            float fade = MathF.Pow(1f - p, 1.35f) * w.Opacity;
            if (fade <= 0.008f)
                continue;

            Vector2 pos = w.WorldPos - Main.screenPosition;
            float diam = MathHelper.Lerp(16f, w.MaxRadius * 2f, ease);
            sb.Draw(shock, pos, null, Emission(mist, fade), 0f, orig, diam / shock.Width, SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Чистый аккуратный визуал натяжения ЛКМ на арбалете (1.6с):
    /// тонкая стальная линия натяжения + маленький блик в момент приближения к 100%.
    /// </summary>
    public static void DrawCrossbowDrawVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float draw01)
    {
        if (Main.dedServ || draw01 <= 0.02f)
            return;

        Vector2 center = crossbowWorld - Main.screenPosition;
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 tip = center + fwd * 22f;

        Color steel = new(196, 214, 236);
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D star = PointedStarRay;

        // Тонкий световой индикатор прогресса натяжения вдоль направляющей арбалета
        float barLen = 28f * draw01;
        sb.Draw(ribbon, center - fwd * 6f, null, Emission(steel, 0.35f + 0.45f * draw01),
            aimAngle, new Vector2(0f, ribbon.Height * 0.5f), new Vector2(barLen / ribbon.Width, 3.0f / ribbon.Height), SpriteEffects.None, 0f);

        if (draw01 > 0.72f)
        {
            float peak = (draw01 - 0.72f) / 0.28f;
            float sLen = MathHelper.Lerp(10f, 32f, peak);
            sb.Draw(star, tip, null, Emission(Color.White, 0.85f * peak),
                aimAngle, star.Size() * 0.5f, new Vector2(sLen / star.Width, 2.8f / star.Height), SpriteEffects.None, 0f);
            sb.Draw(star, tip, null, Emission(steel, 0.75f * peak),
                aimAngle + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((sLen * 0.65f) / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Визуал 4-секундной предзарядки Тройного Залпа ПКМ (3 стальных сегмента-пипса над персонажем).
    /// </summary>
    public static void DrawCrossbowPrechargeVfx(
        SpriteBatch sb,
        Vector2 playerWorld,
        float aimAngle,
        float charge01,
        int volleyShots)
    {
        if (Main.dedServ)
            return;

        Vector2 overhead = playerWorld - Main.screenPosition + new Vector2(0f, -44f);
        Color darkSteel = new(24, 28, 36);
        Color brightSteel = new(204, 224, 248);
        Color lockedGold = new(255, 228, 152);

        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;

        int count = Math.Max(1, volleyShots);
        float spacing = 16f;
        for (int i = 0; i < count; i++)
        {
            float segStart = i / (float)count;
            float segEnd = (i + 1) / (float)count;
            float fill = Math.Clamp((charge01 - segStart) / MathF.Max(0.01f, segEnd - segStart), 0f, 1f);

            float xOff = (i - (count - 1) * 0.5f) * spacing;
            Vector2 p = overhead + new Vector2(xOff, 0f);

            // Тёмное гнездо болта
            sb.Draw(diamond, p, null, Surface(darkSteel, 0.82f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(14f / diamond.Width, 7.5f / diamond.Height), SpriteEffects.None, 0f);
            if (fill > 0.02f)
            {
                Color col = fill >= 0.99f ? lockedGold : brightSteel;
                sb.Draw(bloom, p, null, Emission(col, 0.42f * fill), 0f, bloom.Size() * 0.5f, 20f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, p, null, Emission(col, 0.95f * fill), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((12f * fill) / diamond.Width, (5.2f * fill) / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    /// <summary>
    /// Чёткий 0.5с телеграф от персонажа перед каждым из 3 выстрелов Тройного Залпа ПКМ!
    /// </summary>
    public static void DrawCrossbowVolleyTelegraph(
        SpriteBatch sb,
        Vector2 playerWorld,
        float aimAngle,
        float shotProgress01,
        int shotIndex,
        int totalShots)
    {
        if (Main.dedServ)
            return;

        float p = Math.Clamp(shotProgress01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - p, 2.0f);
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 origin = playerWorld - Main.screenPosition + fwd * 22f;

        Color steelTint = new(182, 212, 246);
        Color lockTint = new(255, 224, 146);
        Color activeCol = Color.Lerp(steelTint, lockTint, MathF.Pow(p, 2.2f));

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D star = PointedStarRay;
        Texture2D shock = SoftShockwaveRing;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        // Тонкая прицельная линия телеграфа от персонажа, сужающаяся и вспыхивающая прямо перед выстрелом!
        float len = MathHelper.Lerp(140f, 760f, ease);
        float w = MathHelper.Lerp(8.0f, 1.8f, p);
        float alpha = MathHelper.Lerp(0.28f, 0.88f, p);

        sb.Draw(ribbon, origin, null, Emission(activeCol, alpha * 0.65f), aimAngle, ribOrig, new Vector2(len / ribbon.Width, (w * 2.2f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, origin, null, Emission(Color.White, alpha * 0.95f), aimAngle, ribOrig, new Vector2(len / ribbon.Width, w / ribbon.Height), SpriteEffects.None, 0f);

        // Сжимающееся 2.5D кольцо фокуса у дула арбалета
        float ringD = MathHelper.Lerp(46f, 14f, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, origin, null, Emission(activeCol, 0.72f * p), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        if (p > 0.72f)
        {
            float lockFlash = (p - 0.72f) / 0.28f;
            sb.Draw(star, origin, null, Emission(Color.White, 0.95f * lockFlash),
                aimAngle + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((44f * lockFlash) / star.Width, 3.6f / star.Height), SpriteEffects.None, 0f);
        }

        // Остаток болтов залпа над головой (маленькие пипсы)
        int remaining = Math.Max(0, totalShots - shotIndex);
        Vector2 overhead = playerWorld - Main.screenPosition + new Vector2(0f, -44f);
        Texture2D diamond = SoftSharpDiamond;
        for (int i = 0; i < remaining; i++)
        {
            float xOff = (i - (remaining - 1) * 0.5f) * 14f;
            Vector2 pip = overhead + new Vector2(xOff, 0f);
            sb.Draw(diamond, pip, null, Emission(lockTint, 0.92f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(11f / diamond.Width, 4.6f / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Чистая отрисовка сверхбыстрого арбалетного болта: спрайт болта + GlowMask + аккуратный тонкий скоростной шлейф.
    /// </summary>
    public static void DrawCrossbowBoltVisual(
        SpriteBatch sb,
        Texture2D boltTex,
        Texture2D? glowTex,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float velocityAngle,
        float scale,
        Color lightColor,
        Color streakColor,
        Color streakCore)
    {
        if (Main.dedServ)
            return;

        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        if (trailWorld.Length >= 2)
        {
            int count = trailWorld.Length;
            float maxIdx = Math.Max(1f, count - 1);
            for (int i = count - 1; i >= 1; i--)
            {
                Vector2 a = trailWorld[i] - Main.screenPosition;
                Vector2 b = trailWorld[i - 1] - Main.screenPosition;
                Vector2 d = b - a;
                float len = d.Length();
                if (len < 0.3f) continue;

                float u = i / maxIdx;
                float fade = MathF.Pow(1f - u, 1.35f);
                float ang = d.ToRotation();
                sb.Draw(ribbon, a, null, Emission(streakColor, 0.52f * fade), ang, ribOrig, new Vector2((len + 2f) / ribbon.Width, (7.5f * (1f - u)) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, a, null, Emission(streakCore, 0.78f * fade), ang, ribOrig, new Vector2((len + 2f) / ribbon.Width, (2.6f * (1f - u)) / ribbon.Height), SpriteEffects.None, 0f);
            }
        }

        // Текстура болта нарисована вертикально остриём вверх -> поворачиваем на +PiOver2
        Vector2 headScreen = headWorld - Main.screenPosition;
        float spriteRot = velocityAngle + MathHelper.PiOver2;
        Vector2 origin = boltTex.Size() * 0.5f;

        sb.Draw(boltTex, headScreen, null, lightColor, spriteRot, origin, scale, SpriteEffects.None, 0f);
        if (glowTex != null)
            sb.Draw(glowTex, headScreen, null, Color.White, spriteRot, glowTex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
    }
}

public sealed class CrossbowVfxSystem : ModSystem
{
    public override void Load()
    {
        On_Main.DrawProjectiles += DrawCrossbowEffectsAfterProjectiles;
    }

    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawCrossbowEffectsAfterProjectiles;
        EffectDrawing.ClearCrossbowVfx();
    }

    public override void ClearWorld() => EffectDrawing.ClearCrossbowVfx();

    public override void PostUpdateProjectiles() => EffectDrawing.UpdateCrossbowVfx();

    private static void DrawCrossbowEffectsAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (Main.dedServ)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        EffectDrawing.DrawAllCrossbowVfx(sb);
        sb.End();
    }
}
