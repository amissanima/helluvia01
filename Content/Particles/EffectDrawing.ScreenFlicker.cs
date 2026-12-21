#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private static bool _checkedScreenFlickerFx;
    private static Effect? _screenFlickerFx;

    private static Effect? GetScreenFlickerEffect()
    {
        if (!_checkedScreenFlickerFx)
        {
            _checkedScreenFlickerFx = true;
            const string path = "helluvia01/Content/Effects/ScreenFlicker";
            if (ModContent.FileExists(path + ".fxb"))
                _screenFlickerFx = GetShader(path);
        }
        return _screenFlickerFx is { IsDisposed: false } fx ? fx : null;
    }

    /// <summary>
    /// Применяет многоразовый шейдер пульсирующей подсветки экрана (ScreenFlicker.fxb)
    /// в цепочке постобработки ScreenPostProcessSystem (с мягким процедурным фолбэком).
    /// </summary>
    public static bool ApplyScreenFlickerPass(
        RenderTarget2D source,
        RenderTarget2D destination,
        float intensity,
        float frequencyHz,
        float exposureBoost,
        float vignetteBias,
        Color tint)
    {
        if (Main.dedServ || source == null || destination == null || intensity <= 0.002f)
            return false;

        GraphicsDevice gd = Main.graphics.GraphicsDevice;
        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;

        Effect? fx = GetScreenFlickerEffect();
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity, 0f, 1.25f));
            fx.Parameters["uFrequency"]?.SetValue(Math.Max(0.5f, frequencyHz));
            fx.Parameters["uExposureBoost"]?.SetValue(Math.Clamp(exposureBoost, 0f, 1.2f));
            fx.Parameters["uVignetteBias"]?.SetValue(Math.Clamp(vignetteBias, 0f, 1f));
            fx.Parameters["uTint"]?.SetValue(tint.ToVector3());

            gd.SetRenderTarget(destination);
            gd.Clear(Color.Black);
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.Opaque,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                fx,
                Matrix.Identity
            );
            sb.Draw(source, new Rectangle(0, 0, destination.Width, destination.Height), Color.White);
            sb.End();
            return true;
        }

        // Аккуратный фолбэк, если ScreenFlicker.fxb ещё не скомпилирован
        float wave = 0.5f + 0.5f * MathF.Sin(time * Math.Max(0.5f, frequencyHz) * MathHelper.TwoPi);
        float harmonic = 0.5f + 0.5f * MathF.Sin(time * Math.Max(0.5f, frequencyHz) * 13.7f + 1.8f);
        float pulse = MathF.Pow(Math.Clamp(wave * 0.70f + harmonic * 0.30f, 0f, 1f), 1.35f);
        float sheen = Math.Clamp(exposureBoost * intensity * pulse * 0.32f, 0f, 0.35f);

        gd.SetRenderTarget(destination);
        gd.Clear(Color.Black);
        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        sb.Draw(source, new Rectangle(0, 0, destination.Width, destination.Height), Color.White);
        sb.End();

        if (sheen > 0.004f)
        {
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, destination.Width, destination.Height),
                Emission(tint, sheen));
            sb.End();
        }
        return true;
    }
}
