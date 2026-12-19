using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Graphics;

// Displace the capture's UVs with a travelling pair of compression fronts.
// BasicEffect supplies the platform-native textured vertex/pixel shaders.
internal static class MinaRupture
{
    private const int Columns = 144, Rows = 84, Lifetime = 10;
    private static readonly VertexPositionTexture[] Mesh = new VertexPositionTexture[(Columns + 1) * (Rows + 1)];
    private static readonly short[] Indices = BuildIndices();
    private static BasicEffect _shader;
    private static Vector2 _start, _end;
    private static ulong _birth;
    private static bool _valid;
    private static float _amplitude;
    public static bool Active => _valid && Main.GameUpdateCount - _birth < Lifetime;

    public static void Trace(Vector2 from, Vector2 to, bool palm)
    {
        if (Main.dedServ || Vector2.DistanceSquared(from, to) < 16f) return;
        _start = from;
        _end = to;
        _amplitude = palm ? 13f : 7f;
        _birth = Main.GameUpdateCount;
        _valid = true;
    }

    public static void Reset(bool dispose)
    {
        _valid = false;
        if (!dispose) return;
        _shader?.Dispose();
        _shader = null;
    }

    private static short[] BuildIndices()
    {
        short[] result = new short[Columns * Rows * 6];
        int n = 0;
        for (int y = 0; y < Rows; y++)
        for (int x = 0; x < Columns; x++)
        {
            int a = y * (Columns + 1) + x, b = a + Columns + 1;
            result[n++] = (short)a;
            result[n++] = (short)b;
            result[n++] = (short)(a + 1);
            result[n++] = (short)(a + 1);
            result[n++] = (short)b;
            result[n++] = (short)(b + 1);
        }
        return result;
    }

    public static bool Draw(RenderTarget2D src, RenderTarget2D dst)
    {
        if (!Active) return false;
        var gd = src.GraphicsDevice;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 a = Vector2.Transform(_start - Main.screenPosition, view);
        Vector2 b = Vector2.Transform(_end - Main.screenPosition, view);
        Vector2 size = new(src.Width, src.Height);
        Vector2 axis = b - a;
        float length = axis.Length();
        if (length < 1f) return false;
        axis /= length;
        Vector2 normal = new(-axis.Y, axis.X);
        float t = (Main.GameUpdateCount - _birth) / (float)Lifetime;
        float front = 16f + t * 68f;
        int n = 0;
        for (int y = 0; y <= Rows; y++)
        for (int x = 0; x <= Columns; x++)
        {
            Vector2 uv = new(x / (float)Columns, y / (float)Rows);
            Vector2 pos = uv * size;
            float along = Vector2.Dot(pos - a, axis);
            float side = Vector2.Dot(pos - a, normal);
            float outside = along - Math.Clamp(along, 0f, length);
            float error = MathF.Abs(side) - front;
            float w = MathF.Max(0f, 1f - (outside * outside + error * error) / 1600f);
            float shift = w * w * (1f - t) * _amplitude * Math.Clamp(side / 16f, -1f, 1f);
            Mesh[n++] = new VertexPositionTexture(new Vector3(pos, 0f), uv + normal * shift / size);
        }

        _shader ??= new BasicEffect(gd) { TextureEnabled = true };
        _shader.Projection = Matrix.CreateOrthographicOffCenter(0, size.X, size.Y, 0, 0, 1);
        _shader.Texture = src;
        var blend = gd.BlendState;
        var raster = gd.RasterizerState;
        var depth = gd.DepthStencilState;
        var sampler = gd.SamplerStates[0];
        gd.SetRenderTarget(dst);
        try
        {
            gd.BlendState = BlendState.Opaque;
            gd.RasterizerState = RasterizerState.CullNone;
            gd.DepthStencilState = DepthStencilState.None;
            _shader.CurrentTechnique.Passes[0].Apply();
            gd.SamplerStates[0] = SamplerState.LinearClamp;
            gd.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, Mesh, 0, Mesh.Length, Indices, 0, Indices.Length / 3);
        }
        finally
        {
            _shader.Texture = null;
            gd.Textures[0] = null;
            gd.BlendState = blend;
            gd.RasterizerState = raster;
            gd.DepthStencilState = depth;
            gd.SamplerStates[0] = sampler;
            gd.SetRenderTarget(null);
        }
        return true;
    }
}
