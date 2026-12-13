using System;
using System.IO;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Items;

namespace helluvia01.Content.Projectiles;

[Autoload(Side = ModSide.Client)]
public sealed class WitnessSilhouettes : ModSystem
{
    private static readonly ConditionalWeakTable<Texture2D, byte[]> Alpha = new();
    private static readonly Canvas[] Players = new Canvas[Main.maxPlayers];

    private static byte[] ReadAlpha(Texture2D texture)
    {
        if (texture.Format != SurfaceFormat.Color)
        {
            using var png = new MemoryStream();
            texture.SaveAsPng(png, texture.Width, texture.Height);
            png.Position = 0;
            using var rgba = Texture2D.FromStream(texture.GraphicsDevice, png);
            return ReadAlpha(rgba);
        }
        var colors = new Color[texture.Width * texture.Height];
        texture.GetData(colors);
        var alpha = new byte[colors.Length];
        for (int i = 0; i < colors.Length; i++) alpha[i] = colors[i].A;
        return alpha;
    }

    private sealed class Canvas
    {
        public Texture2D Texture;
        public byte[] Mask;
        public int[] Queue;
        public Color[] Outline;

        public void Prepare(int w, int h)
        {
            if (Texture == null || Texture.IsDisposed || Texture.Width < w || Texture.Height < h)
            {
                Texture?.Dispose();
                Texture = new Texture2D(Main.graphics.GraphicsDevice, (w+15)/16*16, (h+15)/16*16);
                int capacity = Texture.Width * Texture.Height;
                Mask = new byte[capacity];
                Queue = new int[capacity];
                Outline = new Color[capacity];
            }
            Array.Clear(Mask, 0, w*h);
            Array.Clear(Outline, 0, w*h);
        }

        // Only empty pixels reachable from outside the assembled pose may touch the white line.
        public void Trace(int w, int h)
        {
            int read = 0, write = 1;
            Queue[0] = 0;
            Mask[0] = 2;
            while (read < write)
            {
                int i = Queue[read++];
                if (i%w > 0) Visit(i-1);
                if (i%w < w-1) Visit(i+1);
                if (i >= w) Visit(i-w);
                if (i+w < w*h) Visit(i+w);
            }
            void Visit(int i)
            {
                if (Mask[i] == 1) Outline[i] = Color.White;
                else if (Mask[i] == 0)
                {
                    Mask[i] = 2;
                    Queue[write++] = i;
                }
            }
        }
    }

    private readonly struct Layer
    {
        private readonly Rectangle frame;
        private readonly Vector2 position, scale, origin;
        private readonly float cos, sin;
        public readonly Rectangle Bounds;

        public Layer(DrawData data)
        {
            frame = data.sourceRect ?? data.texture.Bounds;
            position = data.position;
            scale = data.scale;
            if (data.useDestinationRectangle)
            {
                position = data.destinationRectangle.TopLeft();
                scale = data.destinationRectangle.Size() / frame.Size();
            }
            origin = data.origin;
            cos = MathF.Cos(data.rotation);
            sin = MathF.Sin(data.rotation);
            Vector2 half = frame.Size()*.5f;
            Vector2 delta = (half-origin)*scale;
            Vector2 center = position + new Vector2(cos*delta.X-sin*delta.Y, sin*delta.X+cos*delta.Y);
            Vector2 extent = new(Math.Abs(cos*half.X*scale.X)+Math.Abs(sin*half.Y*scale.Y),
                Math.Abs(sin*half.X*scale.X)+Math.Abs(cos*half.Y*scale.Y));
            int left = (int)MathF.Floor(center.X-extent.X), top = (int)MathF.Floor(center.Y-extent.Y);
            Bounds = new Rectangle(left, top, (int)MathF.Ceiling(center.X+extent.X)-left,
                (int)MathF.Ceiling(center.Y+extent.Y)-top);
        }

        public void Stamp(DrawData data, Rectangle area, byte[] mask)
        {
            if (scale.X == 0 || scale.Y == 0) return;
            var alpha = Alpha.GetValue(data.texture, ReadAlpha);
            var range = Rectangle.Intersect(Bounds, area);
            for (int y = range.Top; y < range.Bottom; y++)
            for (int x = range.Left; x < range.Right; x++)
            {
                float dx = x+.5f-position.X, dy = y+.5f-position.Y;
                int u = (int)MathF.Floor(origin.X+(cos*dx+sin*dy)/scale.X);
                int v = (int)MathF.Floor(origin.Y+(cos*dy-sin*dx)/scale.Y);
                if ((uint)u >= frame.Width || (uint)v >= frame.Height) continue;
                if ((data.effect & SpriteEffects.FlipHorizontally) != 0) u = frame.Width-1-u;
                if ((data.effect & SpriteEffects.FlipVertically) != 0) v = frame.Height-1-v;
                int tx = frame.X+u, ty = frame.Y+v;
                if ((uint)tx < data.texture.Width && (uint)ty < data.texture.Height &&
                    alpha[ty*data.texture.Width+tx] >= 64)
                    mask[(y-area.Y)*area.Width+x-area.X] = 1;
            }
        }
    }

    internal static void ReplacePose(ref PlayerDrawSet info)
    {
        var parts = info.DrawDataCache;
        if (info.shadow != 0) { parts.Clear(); return; }
        Rectangle area = Rectangle.Empty;
        foreach (var part in parts)
        {
            if (part.texture == null || part.color.A == 0) continue;
            var bounds = new Layer(part).Bounds;
            area = area.IsEmpty ? bounds : Rectangle.Union(area, bounds);
        }
        if (area.IsEmpty) { parts.Clear(); return; }
        area.Inflate(2, 2);
        var canvas = Players[info.drawPlayer.whoAmI] ??= new Canvas();
        canvas.Prepare(area.Width, area.Height);
        foreach (var part in parts)
            if (part.texture != null && part.color.A != 0)
                new Layer(part).Stamp(part, area, canvas.Mask);
        canvas.Trace(area.Width, area.Height);
        var frame = new Rectangle(0, 0, area.Width, area.Height);
        canvas.Texture.SetData(0, frame, canvas.Outline, 0, frame.Width*frame.Height);
        parts.Clear();
        parts.Add(new DrawData(canvas.Texture, area.TopLeft(), frame, Color.White, 0, Vector2.Zero, 1, SpriteEffects.None, 0));
    }

    public override void Unload()
    {
        foreach (var canvas in Players)
            if (canvas?.Texture is { } texture) Main.QueueMainThreadAction(texture.Dispose);
        Array.Clear(Players);
        Alpha.Clear();
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class WitnessPencilPlayer : ModPlayer
{
    public override void TransformDrawData(ref PlayerDrawSet info)
    {
        if (Main.gameMenu || info.headOnlyRender || (uint)info.drawPlayer.whoAmI >= Main.maxPlayers ||
            !Main.LocalPlayer.GetModPlayer<WitnessPlayer>().ShowPaintedWorld) return;
        WitnessSilhouettes.ReplacePose(ref info);
    }
}
