using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Mechanics;

public sealed class CrimsonScreenEffects : ModSystem
{
    private static Vector2 waveOrigin;
    private static int timer;
    private static int maxDuration;
    private static float waveIntensity;

    private static Texture2D? mistTex;
    private static Texture2D? vignetteTex;

    public static void TriggerBloodNovaWave(Vector2 worldCenter, float intensity = 1f, int durationTicks = 65)
    {
        if (Main.dedServ)
            return;

        waveOrigin = worldCenter;
        maxDuration = Math.Max(15, durationTicks);
        timer = maxDuration;
        waveIntensity = intensity;

        if (Filters.Scene["Shockwave"] != null)
        {
            if (!Filters.Scene["Shockwave"].IsActive())
                Filters.Scene.Activate("Shockwave", worldCenter);

            Filters.Scene["Shockwave"].GetShader()
                .UseTargetPosition(worldCenter)
                .UseProgress(0.01f)
                .UseOpacity(90f * intensity)
                .UseColor(3f, 0.085f, 1.4f); // 3 кольца, узкий фронт 0.085 экрана — чёткий дисторшен
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        var shockwave = Filters.Scene["Shockwave"];
        if (timer <= 0)
        {
            if (shockwave != null && shockwave.IsActive())
                Filters.Scene.Deactivate("Shockwave");
            return;
        }

        timer--;
        float progress = 1f - (timer / (float)maxDuration);
        float easedProgress = 1f - MathF.Pow(1f - progress, 1.75f);
        float fade = 1f - MathF.Pow(progress, 1.5f);

        if (shockwave != null && shockwave.IsActive())
        {
            shockwave.GetShader()
                .UseTargetPosition(waveOrigin)
                .UseProgress(easedProgress * 1.25f)
                .UseOpacity(90f * waveIntensity * fade)
                .UseColor(3f, 0.085f, 1.4f);
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (timer <= 0 || maxDuration <= 0)
            return;

        int index = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Entity Health Bars"));
        if (index == -1)
            index = 0;

        layers.Insert(index, new LegacyGameInterfaceLayer(
            "helluvia01: Crimson Nova Mist",
            delegate
            {
                DrawScreenBloodMist(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.Game
        ));
    }

    private static void DrawScreenBloodMist(SpriteBatch sb)
    {
        EnsureTextures();
        if (mistTex == null || mistTex.IsDisposed || vignetteTex == null || vignetteTex.IsDisposed)
            return;

        float progress = 1f - (timer / (float)maxDuration);
        float eased = 1f - MathF.Pow(1f - progress, 1.8f);
        // Быстрый выход на пик за первые 15% времени и долгое затухание тумана
        float attack = MathHelper.Clamp(progress / 0.14f, 0f, 1f);
        float decay = 1f - MathF.Pow(progress, 1.45f);
        float lifeFade = attack * decay * MathHelper.Clamp(waveIntensity, 0.5f, 1.25f);
        if (lifeFade <= 0.01f)
            return;

        Vector2 screenCenter = waveOrigin - Main.screenPosition;
        float screenDiag = MathF.Sqrt(Main.screenWidth * Main.screenWidth + Main.screenHeight * Main.screenHeight);

        // 1. Полноэкранная багровая завеса и кровавая виньетка по краям монитора (AlphaBlend)
        Rectangle fullScreen = new(0, 0, Main.screenWidth, Main.screenHeight);
        sb.Draw(TextureAssets.MagicPixel.Value, fullScreen, new Color(95, 6, 18) * (0.28f * lifeFade));
        sb.Draw(vignetteTex, fullScreen, new Color(150, 10, 26) * (0.65f * lifeFade));

        // 2. Расходящиеся от игрока клубы густого кровавого тумана (сначала тёмная основа, затем светящийся алый слой)
        Vector2 mistOrigin = new(mistTex.Width * 0.5f, mistTex.Height * 0.5f);
        float diameter = screenDiag * 2.35f * (0.18f + 0.82f * eased);
        float scale = diameter / mistTex.Width;
        float spin = progress * 0.55f;

        // Тёмно-багровый плотный дым (виден на светлом фоне днём)
        sb.Draw(mistTex, screenCenter, null, new Color(55, 4, 12) * (0.75f * lifeFade),
            spin, mistOrigin, scale, SpriteEffects.None, 0f);

        // Переключаем SpriteBatch в Additive, чтобы алый туман ярко светился даже в полной темноте
        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

        // Основной слой расходящегося алого тумана
        sb.Draw(mistTex, screenCenter, null, new Color(195, 18, 38) * (0.62f * lifeFade),
            spin, mistOrigin, scale, SpriteEffects.None, 0f);

        // Встречный вихревой слой для объёмных клубов
        sb.Draw(mistTex, screenCenter, null, new Color(150, 12, 28) * (0.52f * lifeFade),
            -spin * 1.35f + 1.1f, mistOrigin, scale * 0.88f, SpriteEffects.FlipHorizontally, 0f);

        // Яркий гребень ударной волны
        sb.Draw(mistTex, screenCenter, null, new Color(255, 55, 75) * (0.38f * lifeFade),
            spin * 1.7f, mistOrigin, scale * 1.06f, SpriteEffects.None, 0f);

        // Возвращаем стандартный AlphaBlend для следующих слоёв UI
        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
    }

    private static void EnsureTextures()
    {
        if (mistTex == null || mistTex.IsDisposed)
        {
            const int size = 256;
            mistTex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            Vector2 center = new(size * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 diff = new Vector2(x, y) - center;
                    float dist = diff.Length() / (size * 0.5f);
                    if (dist >= 1f)
                    {
                        data[y * size + x] = Color.Transparent;
                        continue;
                    }

                    float angle = MathF.Atan2(diff.Y, diff.X);

                    // Многослойные турбулентные клубы тумана
                    float n1 = MathF.Sin(angle * 4f + dist * 7f);
                    float n2 = MathF.Cos(angle * 7f - dist * 11f + 1.3f);
                    float n3 = MathF.Sin(angle * 13f + dist * 16f - 0.7f);
                    float clouds = MathHelper.Clamp(0.55f + 0.25f * n1 + 0.15f * n2 + 0.10f * n3, 0.15f, 1f);

                    // Туман плотный по всему радиусу, с лёгким просветом прямо на персонаже и мягким краем
                    float innerClear = MathHelper.SmoothStep(0.02f, 0.22f, dist);
                    float outerFade = 1f - MathHelper.SmoothStep(0.62f, 1.0f, dist);

                    float alpha = MathHelper.Clamp(innerClear * outerFade * clouds * 1.35f, 0f, 1f);
                    data[y * size + x] = Color.White * alpha;
                }
            }

            mistTex.SetData(data);
        }

        if (vignetteTex == null || vignetteTex.IsDisposed)
        {
            const int vSize = 128;
            vignetteTex = new Texture2D(Main.graphics.GraphicsDevice, vSize, vSize);
            Color[] vData = new Color[vSize * vSize];
            Vector2 center = new(vSize * 0.5f);

            for (int y = 0; y < vSize; y++)
            {
                for (int x = 0; x < vSize; x++)
                {
                    Vector2 norm = (new Vector2(x, y) - center) / (vSize * 0.5f);
                    float edgeDist = MathHelper.Clamp(norm.Length() / 1.414f, 0f, 1f);
                    float vignette = MathHelper.SmoothStep(0.25f, 1.0f, edgeDist);
                    vData[y * vSize + x] = Color.White * vignette;
                }
            }

            vignetteTex.SetData(vData);
        }
    }

    public override void Unload()
    {
        mistTex = null;
        vignetteTex = null;
    }

    public override void OnWorldUnload()
    {
        timer = 0;
        if (!Main.dedServ && Filters.Scene["Shockwave"] != null && Filters.Scene["Shockwave"].IsActive())
            Filters.Scene.Deactivate("Shockwave");
    }
}