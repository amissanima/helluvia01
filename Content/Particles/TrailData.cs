using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;

namespace helluvia01.Content.Particles
{
    public readonly record struct TrailSettings(
        Asset<Texture2D> Texture,
        float MaxLength,
        float HeadRadius,
        Color HeadColor,
        Color TailColor,
        BlendState BlendState = null)
    {
        // A profile can specify a mod asset path without requesting a texture on the server.
        public string TexturePath { get; init; }
        // t is normalized distance along the visible ribbon: 0 at its head, 1 at its tail.
        // Radius is a half-width in world pixels. Color supplies a straight RGBA tint.
        public Func<float, Vector2, float> RadiusAt { get; init; }
        public Func<float, Vector2, Color> ColorAt { get; init; }
        public float? Opacity { get; init; }
        public BlendState EffectiveBlendState => BlendState ?? BlendState.Additive;
    }

    public interface ITrailProjectile
    {
        TrailSettings TrailSettings { get; }
        // Newest first, in world coordinates. Null uses Terraria's projectile history.
        // An explicitly empty path draws nothing. The renderer only borrows the memory during draw.
        ReadOnlyMemory<Vector2>? TrailPoints => null;
    }
}
