using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace helluvia01.Content.Effects;

[Autoload(Side = ModSide.Client)]
public sealed class SolarisHeatSystem : ModSystem
{
    public const string FilterKey = "helluvia01:HeatArcDistortion";

    private static bool _loaded;
    private static uint _lastUpdateFrame;
    private static float _bestScreenDistSq;
    private static Asset<Texture2D>? _noiseTexture;

    public override void PostSetupContent()
    {
        if (Main.dedServ)
            return;

        const string shaderPath = "helluvia01/Content/Effects/HeatArcDistortion";
        if (!ModContent.HasAsset(shaderPath))
        {
            Mod.Logger.Warn($"[SolarisHeatSystem] Шейдер не найден по пути: {shaderPath}");
            return;
        }

        Asset<Effect> shaderAsset = ModContent.Request<Effect>(shaderPath, AssetRequestMode.ImmediateLoad);
        _noiseTexture = Main.Assets.Request<Texture2D>("Images/Misc/Perlin", AssetRequestMode.ImmediateLoad);

        ScreenShaderData shaderData = new(shaderAsset, "HeatArcDistortionPass");
        shaderData.UseImage(_noiseTexture, 1);

        Filters.Scene[FilterKey] = new Filter(shaderData, EffectPriority.VeryHigh);
        Filters.Scene[FilterKey].Load();
        _loaded = true;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || !_loaded)
            return;

        Filter filter = Filters.Scene[FilterKey];
        if (filter.IsActive() && Main.GameUpdateCount - _lastUpdateFrame > 2)
        {
            Filters.Scene.Deactivate(FilterKey);
        }
    }

    public override void OnWorldUnload()
    {
        if (!Main.dedServ && _loaded && Filters.Scene[FilterKey].IsActive())
            Filters.Scene.Deactivate(FilterKey);
    }

    public override void Unload()
    {
        if (!Main.dedServ && _loaded && Filters.Scene[FilterKey].IsActive())
            Filters.Scene.Deactivate(FilterKey);

        _noiseTexture = null;
        _loaded = false;
    }

    /// <summary>
    /// Обновляет параметры экранного искажения воздуха перед летящей дугой.
    /// </summary>
    public static void UpdateArcDistortion(Vector2 worldCenter, float rotation, float radiusPixels, float bandOffsetPixels, float intensity)
    {
        if (Main.dedServ || !_loaded || intensity <= 0.01f)
            return;

        Filter filter = Filters.Scene[FilterKey];

        Vector2 screenCenter = Vector2.Transform(
            worldCenter - Main.screenPosition,
            Main.GameViewMatrix.TransformationMatrix
        );
        Vector2 screenMid = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float distSq = Vector2.DistanceSquared(screenCenter, screenMid);

        uint currentFrame = Main.GameUpdateCount;
        if (_lastUpdateFrame == currentFrame)
        {
            if (distSq >= _bestScreenDistSq)
                return;
        }
        else
        {
            _lastUpdateFrame = currentFrame;
        }
        _bestScreenDistSq = distSq;

        if (!filter.IsActive())
            Filters.Scene.Activate(FilterKey, worldCenter);

        filter.Opacity = 1f;

        Vector2 forward = new(MathF.Cos(rotation), MathF.Sin(rotation));
        float clampedIntensity = Math.Clamp(intensity, 0f, 1f);
        float invBandWidth = 1f / Math.Max(22f, bandOffsetPixels * 1.15f);

        ScreenShaderData shaderData = filter.GetShader();
        shaderData.UseTargetPosition(worldCenter);
        shaderData.UseDirection(forward);
        shaderData.UseIntensity(clampedIntensity);

        if (_noiseTexture != null)
            shaderData.UseImage(_noiseTexture, 1);

        Viewport vp = Main.instance.GraphicsDevice.Viewport;
        float aspectRatio = (float)vp.Height / Math.Max(1, vp.Width);

        Effect fx = shaderData.Shader;
        fx.Parameters["uBandRadius"]?.SetValue(radiusPixels + bandOffsetPixels);
        fx.Parameters["uInvBandWidth"]?.SetValue(invBandWidth);
        fx.Parameters["uScreenParams"]?.SetValue(new Vector2(aspectRatio, Main.LocalPlayer.gravDir));
    }
}