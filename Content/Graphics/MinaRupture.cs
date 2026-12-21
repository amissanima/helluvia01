#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Graphics;

internal static class MinaRupture
{
    private const string Asset = "helluvia01/Content/Effects/MinaRupture";
    private const int Lifetime = 10;
    private static bool _palm;
    private static ulong Duration => _palm ? 23UL : (ulong)Lifetime;
    private static Vector2 _start, _end;
    private static ulong _birth;
    private static bool _valid, _checked;
    private static float _amplitude;
    private static Effect? _effect;
    public static bool Active => _valid && Main.GameUpdateCount - _birth < Duration;

    public static void Trace(Vector2 from, Vector2 to, bool palm)
    {
        if (Main.dedServ || Vector2.DistanceSquared(from, to) < 16f) return;
        if (palm) MinaGravityWake.Trace(from, to);
        _palm = palm;
        _start = from;
        _end = to;
        _amplitude = palm ? 13f : 7f;
        _birth = Main.GameUpdateCount;
        _valid = true;
    }

    public static void Reset()
    {
        MinaGravityWake.Reset();
        _valid = _checked = false;
        _effect = null; // Owned by EffectDrawing's cache.
    }

    public static bool Draw(RenderTarget2D src, RenderTarget2D dst)
    {
        if (!Active) return false;
        if (!_checked)
        {
            _checked = true;
            if (ModContent.FileExists(Asset + ".fxb"))
                _effect = EffectDrawing.GetShader(Asset);
        }

        float t = (Main.GameUpdateCount - _birth) / (float)Lifetime;
        float amount = _amplitude * (1f - t);
        if (_palm && t > 0.7f)
        {
            float release = Math.Clamp((t - 0.7f) / 1.6f, 0f, 1f);
            amount = 0.3f * _amplitude * MathF.Cos(release * MathHelper.TwoPi) * (1f - release);
        }
        if (_effect == null || _effect.IsDisposed)
        {
            // Shipped shader: keep the pressure front at the leading edge.
            return EffectDrawing.ApplyFisheyePass(src, dst,
                Vector2.Lerp(_start, _end, 0.90f), amount * 0.012f, 0.115f + t * 0.055f);
        }

        Vector2 size = new(src.Width, src.Height);
        Vector2 pad = (size - new Vector2(Main.screenWidth, Main.screenHeight)) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 a = Vector2.Transform(_start - Main.screenPosition, view) + pad;
        Vector2 b = Vector2.Transform(_end - Main.screenPosition, view) + pad;
        if (Vector2.DistanceSquared(a, b) < 1f) return false;
        _effect.Parameters["uSize"].SetValue(size);
        _effect.Parameters["uStart"].SetValue(a);
        _effect.Parameters["uEnd"].SetValue(b);
        _effect.Parameters["uFront"].SetValue(16f + 68f * t);
        _effect.Parameters["uAmount"].SetValue(amount);

        GraphicsDevice gd = src.GraphicsDevice;
        gd.SetRenderTarget(dst);
        gd.Viewport = new Viewport(0, 0, dst.Width, dst.Height);
        gd.ScissorRectangle = new Rectangle(0, 0, dst.Width, dst.Height);
        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, _effect, Matrix.Identity);
        sb.Draw(src, gd.ScissorRectangle, Color.White);
        sb.End();
        return true;
    }
}
