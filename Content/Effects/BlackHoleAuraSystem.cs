#nullable enable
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
public sealed class BlackHoleAuraSystem : ModSystem
{
    public const string FilterKey = "helluvia01:BlackHoleAura";

    private static bool _loaded;
    private static float _currentIntensity;
    private static Asset<Texture2D>? _noiseTexture;

    public override void PostSetupContent()
    {
        if (Main.dedServ)
            return;

        const string shaderPath = "helluvia01/Content/Effects/BlackHoleAura";
        if (!ModContent.HasAsset(shaderPath))
        {
            Mod.Logger.Warn($"[BlackHoleAuraSystem] Шейдер не найден по пути: {shaderPath}");
            return;
        }

        Asset<Effect> shaderAsset = ModContent.Request<Effect>(shaderPath, AssetRequestMode.ImmediateLoad);
        _noiseTexture = Main.Assets.Request<Texture2D>("Images/Misc/Perlin", AssetRequestMode.ImmediateLoad);

        ScreenShaderData shaderData = new(shaderAsset, "BlackHoleAuraPass");
        shaderData.UseImage(_noiseTexture, 1);

        Filters.Scene[FilterKey] = new Filter(shaderData, EffectPriority.High);
        Filters.Scene[FilterKey].Load();
        _loaded = true;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || !_loaded)
            return;

        Player player = Main.LocalPlayer;
        bool hasWeapon = player.active && !player.dead && HasBlackHoleWeaponInInventory(player);

        float targetIntensity = hasWeapon ? 1f : 0f;
        _currentIntensity = MathHelper.Lerp(_currentIntensity, targetIntensity, 0.08f);

        Filter filter = Filters.Scene[FilterKey];

        if (_currentIntensity <= 0.005f)
        {
            _currentIntensity = 0f;
            if (filter.IsActive())
                Filters.Scene.Deactivate(FilterKey);
            return;
        }

        if (!filter.IsActive())
            Filters.Scene.Activate(FilterKey, player.Center);

        filter.Opacity = 1f;

        Viewport vp = Main.instance.GraphicsDevice.Viewport;
        float aspectRatio = (float)vp.Height / Math.Max(1, vp.Width);

        // Передаём всё через штатные методы ScreenShaderData — движок сам применит их в Apply()
        ScreenShaderData shaderData = filter.GetShader();
        shaderData.UseTargetPosition(player.Center);
        shaderData.UseIntensity(_currentIntensity);
        shaderData.UseProgress(190f); // Радиус ауры в мировых пикселях (без умножения на zoom)
        shaderData.UseDirection(new Vector2(aspectRatio, player.gravDir));
    }

    private static bool HasBlackHoleWeaponInInventory(Player player)
    {
        // Замените YourBlackHoleWeapon на имя класса вашего оружия
        int targetItemType = ModContent.ItemType<Content.Items.Absolute>();

        if (!Main.mouseItem.IsAir && Main.mouseItem.type == targetItemType)
            return true;

        for (int i = 0; i < 50; i++)
        {
            Item item = player.inventory[i];
            if (!item.IsAir && item.type == targetItemType)
                return true;
        }

        return false;
    }

    public override void OnWorldUnload()
    {
        _currentIntensity = 0f;
        if (!Main.dedServ && _loaded && Filters.Scene[FilterKey].IsActive())
            Filters.Scene.Deactivate(FilterKey);
    }

    public override void Unload()
    {
        _currentIntensity = 0f;
        if (!Main.dedServ && _loaded && Filters.Scene[FilterKey].IsActive())
            Filters.Scene.Deactivate(FilterKey);

        _noiseTexture = null;
        _loaded = false;
    }
}