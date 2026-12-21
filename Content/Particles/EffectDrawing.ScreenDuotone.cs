#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private static bool _checkedScreenDuotoneFx;
    private static Effect? _screenDuotoneFx;

    private static Effect? GetScreenDuotoneEffect()
    {
        if (!_checkedScreenDuotoneFx)
        {
            _checkedScreenDuotoneFx = true;
            const string path = "helluvia01/Content/Effects/ScreenDuotone";
            if (ModContent.FileExists(path + ".fxb"))
                _screenDuotoneFx = GetShader(path);
        }
        return _screenDuotoneFx is { IsDisposed: false } fx ? fx : null;
    }

    /// <summary>
    /// Применяет чистый плавный дуотон-шейдер (ScreenDuotone.fxb):
    /// мягкие блумы, туманы и фоновое небо не схлопываются в плоские круги и зубья,
    /// а яркие силуэты, глифы, звёзды и лазеры остаются бритвенно-чёткими!
    /// </summary>
    public static bool ApplyScreenDuotonePass(
        RenderTarget2D source,
        RenderTarget2D destination,
        Color bgColor,
        Color fgColor,
        float intensity = 1f,
        float shadowFloor = 0.22f,
        float highlightCeil = 0.68f,
        float edgeAccent = 0.35f)
    {
        if (Main.dedServ || source == null || destination == null || intensity <= 0.002f)
            return false;

        Effect? fx = GetScreenDuotoneEffect();
        if (fx != null)
        {
            GraphicsDevice gd = Main.graphics.GraphicsDevice;
            SpriteBatch sb = Main.spriteBatch;

            fx.Parameters["uTexelSize"]?.SetValue(new Vector2(
                1f / Math.Max(1, source.Width),
                1f / Math.Max(1, source.Height)
            ));
            fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity, 0f, 1f));
            fx.Parameters["uShadowFloor"]?.SetValue(Math.Clamp(shadowFloor, 0.02f, 0.80f));
            fx.Parameters["uHighlightCeil"]?.SetValue(Math.Clamp(highlightCeil, shadowFloor + 0.05f, 1.0f));
            fx.Parameters["uEdgeAccent"]?.SetValue(Math.Clamp(edgeAccent, 0f, 1f));
            fx.Parameters["uBgColor"]?.SetValue(bgColor.ToVector3());
            fx.Parameters["uFgColor"]?.SetValue(fgColor.ToVector3());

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

        // Фолбэк (если ScreenDuotone.fxb ещё не скомпилирован):
        // использует значительно более высокий порог и мягкий контраст, чтобы блумы не превращались в блины!
        var safeMask = MaskedBwParams.FullScreenSilhouette(
            bgColor, fgColor,
            intensity: Math.Clamp(intensity, 0f, 1f),
            threshold: Math.Clamp((shadowFloor + highlightCeil) * 0.52f, 0.24f, 0.55f),
            contrast: 5.5f
        );
        return ApplyMaskedBwPass(source, destination, safeMask);
    }
}
