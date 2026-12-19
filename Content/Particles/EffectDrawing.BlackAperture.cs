#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private static readonly GlowStyleProfile BlackApertureGlow = new(
        PrimaryColor: new Color(170, 83, 243), SecondaryColor: new Color(96, 55, 174), BloomOpacity: .28f);
    private static readonly Color ApertureInk = new(16, 8, 32);
    internal static readonly Color AperturePrism = new(227, 207, 255);

    internal static float ApertureRamp(float age, float from, float to) =>
        MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((age - from) / (to - from), 0f, 1f));

    internal static void DrawBlackAperture(SpriteBatch sb, Vector2 origin, Vector2 end, Vector2 aim,
        int age, int dashStart, int dashEnd, int collapse, int lifetime, float halfWidth, bool whiteBackdrop, bool compact)
    {
        if (age <= 0 || age >= lifetime)
            return;

        Vector2 path = end - origin;
        float length = path.Length();
        bool hasCorridor = length >= 4f;
        Vector2 along = hasCorridor ? path / length : aim.SafeNormalize(Vector2.UnitX);
        Vector2 across = new(-along.Y, along.X);
        Vector2 start = origin - Main.screenPosition;
        Vector2 mid = start + path * .5f;
        float angle = along.ToRotation();
        float reveal = ApertureRamp(age, 0, dashStart - 4);
        float charge = ApertureRamp(age, dashEnd - 3, collapse);
        float release = age - collapse;
        float tail = 1f - ApertureRamp(age, collapse + 4, lifetime);
        float decoration = compact ? .58f : 1f;
        Color violet = whiteBackdrop ? new Color(107, 43, 175) : BlackApertureGlow.PrimaryColor;
        Color prism = whiteBackdrop ? new Color(66, 21, 119) : AperturePrism;

        // Wind up at the source: an iris compresses toward the aimed slit, not a projected attack path.
        float windup = ApertureRamp(age, 2, dashStart);
        float sourceFade = hasCorridor ? 1f - .72f * ApertureRamp(age, dashStart, dashEnd + 5)
            : 1f - ApertureRamp(age, dashEnd, dashEnd + 8);
        float iris = MathHelper.Lerp(66f, 32f, windup);
        DrawApertureIris(sb, start, iris, angle, age, reveal * sourceFade * tail, violet, prism, whiteBackdrop);
        float gather = reveal * (1f - ApertureRamp(age, dashStart - 1, dashStart + 5)) * decoration;
        if (gather > .01f)
        {
            DrawApertureBlades(sb, start, angle - age * .07f, iris * .54f, gather * .84f, violet, prism, whiteBackdrop, compact);
            for (int i = 0; i < 8; i++)
            {
                float ray = angle + i * MathHelper.TwoPi / 8f + .24f - .4f * windup;
                float reach = (i % 2 == 0 ? 1f : .75f) * MathHelper.Lerp(58f, 17f, windup);
                ApertureMark(sb, SoftDiamondShard, start + ray.ToRotationVector2() * reach,
                    new(10f + 18f * windup, 1.8f), ray, ApertureLight(violet, gather * .53f, whiteBackdrop));
            }
        }

        // A wall-blocked tap never invents a corridor, charge or hit flash.
        if (!hasCorridor)
            return;

        float body = reveal * ApertureRamp(age, dashStart - 1, dashStart + 3) * tail;
        float shut = ApertureRamp(release, 3, 15);
        float liveWidth = halfWidth * (1f - .94f * shut);
        float structure = body * (1f - .90f * shut);
        float edge = body * (.46f + .43f * charge) * (1f - shut);
        float contact = 1f - ApertureRamp(release, 0, 6);

        // Three depth planes: atmosphere behind the cut, ink inside it, and two thin exact-width rails.
        ApertureMark(sb, SoftBloomCircle, mid, new(length + 32f, 24f + liveWidth * 2.9f), angle,
            ApertureLight(BlackApertureGlow.SecondaryColor,
                BlackApertureGlow.BloomOpacity * body * decoration * (.70f + .30f * charge), whiteBackdrop));
        ApertureMark(sb, SoftSharpDiamond, mid, new(length, liveWidth * 1.9f), angle,
            Surface(ApertureInk, structure * (.65f + .20f * charge)));
        ApertureMark(sb, SoftDiamondShard, mid, new(length, 6f + 8f * charge), angle,
            ApertureLight(violet, structure * (.28f + .20f * charge), whiteBackdrop));

        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 rail = start + across * (liveWidth * sign);
            ApertureLine(sb, rail, rail + path, 2.8f, Surface(ApertureInk, edge * .76f));
            ApertureLine(sb, rail, rail + path, 1.15f, ApertureLight(violet, edge, whiteBackdrop));
            float bracket = Math.Min(length * .23f, 12f);
            ApertureLine(sb, rail, rail + along * bracket - across * (bracket * .43f * sign), 1.25f,
                ApertureLight(prism, edge * .9f, whiteBackdrop));
            ApertureLine(sb, rail + path, rail + path - along * bracket - across * (bracket * .43f * sign), 1.25f,
                ApertureLight(prism, edge * .9f, whiteBackdrop));
        }

        if (contact > .01f)
        {
            DrawApertureWake(sb, start, along, across, angle, length, liveWidth, age, charge, body * contact,
                decoration, violet, prism, whiteBackdrop);
            float landing = ApertureRamp(age, dashStart, dashEnd - 2);
            DrawApertureIris(sb, start + path, 21f + 19f * landing - 10f * charge, angle, age,
                body * contact * (.54f + .35f * landing), violet, prism, whiteBackdrop);

            float cinch = ApertureRamp(age, dashEnd + 5, collapse);
            if (cinch > .01f)
            {
                float lockOn = cinch * contact;
                float span = MathHelper.Lerp(length * .72f, Math.Min(30f, length), cinch);
                ApertureMark(sb, SoftShockwaveRing, mid, new(span, liveWidth * (1.6f - cinch)), angle,
                    ApertureLight(violet, lockOn * decoration * .63f, whiteBackdrop));
                ApertureMark(sb, SoftDiamondShard, mid, new(Math.Min(length, 7f + cinch * 15f), 2.6f + cinch * 3f),
                    angle, ApertureLight(prism, lockOn * .91f, whiteBackdrop));
                // The tilted gates stay inside the damage rails and snap shut in sequence.
                for (int i = -2; i <= 2; i++)
                {
                    float stagger = ApertureRamp(age, collapse - 9 + Math.Abs(i) * 1.5f, collapse);
                    float gate = liveWidth * (1.5f - .92f * stagger);
                    Vector2 center = mid + along * (i * length * .16f);
                    ApertureMark(sb, SoftShockwaveRing, center, new(gate, Math.Min(length * .17f, gate * .54f)),
                        angle + MathHelper.PiOver2 - i * .16f,
                        ApertureLight(i == 0 ? prism : violet, lockOn * decoration * (.33f + .44f * stagger), whiteBackdrop));
                }
            }
        }

        if (release >= 0)
            DrawApertureImpact(sb, mid, along, across, angle, length, halfWidth, release, lifetime - collapse, tail, decoration,
                compact, violet, prism, whiteBackdrop);
    }

    private static void DrawApertureIris(SpriteBatch sb, Vector2 at, float size, float angle, float age,
        float alpha, Color violet, Color prism, bool paper)
    {
        if (alpha <= .01f)
            return;

        ApertureMark(sb, SoftBloomCircle, at, new(size * 1.38f, size), angle, ApertureLight(violet, alpha * .23f, paper));
        ApertureMark(sb, SoftShockwaveRing, at, new(size, size * .58f), angle + .24f,
            Surface(ApertureInk, alpha * .84f));
        ApertureMark(sb, SoftShockwaveRing, at, new(size * .93f, size * .51f), angle + .24f,
            ApertureLight(violet, alpha * .79f, paper));
        ApertureMark(sb, SoftShockwaveRing, at, new(size * .71f, size * .42f), angle - .4f + .16f * MathF.Sin(age * .22f),
            ApertureLight(prism, alpha * .42f, paper));
        ApertureMark(sb, SoftSharpDiamond, at, new(size * .65f, size * .29f), angle,
            Surface(ApertureInk, alpha * .93f));
        ApertureMark(sb, SoftDiamondShard, at, new(size * .74f, Math.Max(2f, size * .07f)), angle,
            ApertureLight(prism, alpha * .87f, paper));
    }

    private static void DrawApertureWake(SpriteBatch sb, Vector2 start, Vector2 along, Vector2 across,
        float angle, float length, float width, int age, float charge, float opacity, float decoration,
        Color violet, Color prism, bool paper)
    {
        int packets = Math.Clamp((int)(length / 22f), 2, 11);
        for (int i = 0; i < packets; i++)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float phase = (i / (float)packets + age * (sign < 0 ? .054f : .078f) + (sign > 0 ? .31f : 0f)) % 1f;
                float transit = sign < 0 ? phase : 1f - phase;
                float progress = MathHelper.Lerp(transit, .5f + sign * (.5f - phase * .5f), charge);
                float travel = MathF.Sin(phase * MathHelper.Pi);
                float envelope = MathF.Sin(progress * MathHelper.Pi);
                float shift = width * MathHelper.Lerp(.35f + .23f * MathF.Sin(i * 2.39f + age * .32f), .08f, charge);
                Vector2 point = start + along * (progress * length) + across * (shift * sign);
                float span = Math.Min(9f + 18f * travel, length * envelope * .79f);
                ApertureMark(sb, SoftDiamondShard, point, new(span, 1.7f + 2f * (1f - charge)),
                    angle + sign * .10f * (1f - charge),
                    ApertureLight(i % 3 == 0 ? prism : violet, opacity * travel * decoration * .62f, paper));
                Vector2 edgePoint = start + along * (phase * length) + across * (width * sign);
                ApertureMark(sb, SoftDiamondShard, edgePoint, new(Math.Min(12f, length * travel * .55f), 2f), angle,
                    ApertureLight(prism, opacity * travel * (.30f + .30f * charge), paper));
            }
        }
    }

    private static void DrawApertureImpact(SpriteBatch sb, Vector2 mid, Vector2 along, Vector2 across,
        float angle, float length, float width, float age, float duration, float tail, float decoration, bool compact,
        Color violet, Color prism, bool paper)
    {
        float snap = 1f - ApertureRamp(age, 0f, 7f);
        if (snap > .01f)
        {
            ApertureMark(sb, SoftBloomCircle, mid, new(length + 26f, width * 2.8f), angle,
                ApertureLight(violet, snap * .55f * decoration, paper));
            ApertureMark(sb, PointedStarRay, mid, new(length, 5f + 8f * snap), angle,
                ApertureLight(prism, snap, paper));
            ApertureMark(sb, PointedStarRay, mid, new(width * 1.72f, 4.4f), angle + MathHelper.PiOver2,
                ApertureLight(prism, snap * decoration * .8f, paper));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 at = mid + along * (length * .30f * sign);
                ApertureMark(sb, PointedStarRay, at, new(width * (compact ? 1.65f : 2.45f), 3.5f),
                    angle + MathHelper.PiOver2 + sign * .51f, ApertureLight(violet, snap * decoration * .83f, paper));
            }
        }

        for (int i = 0; i < (compact ? 1 : 2); i++)
        {
            float t = (age - i * 4f) / 16f;
            if (t < 0f || t >= 1f)
                continue;
            float expand = t * (2f - t);
            float opacity = (1f - t) * (1f - t) * tail * decoration;
            Vector2 size = new(MathHelper.Lerp(length * .66f, length + (compact ? 12f : 42f), expand),
                MathHelper.Lerp(width * .44f, width * (compact ? 1.9f : 2.65f), expand));
            ApertureMark(sb, SoftShockwaveRing, mid, size, angle,
                ApertureLight(i == 0 ? violet : prism, opacity * .75f, paper));
        }

        float drift = age / duration;
        for (int i = 0; i < (compact ? 8 : 16); i++)
        {
            int sign = i % 2 == 0 ? 1 : -1;
            float station = Hash01(17f + i * 3.13f) - .5f;
            float speed = .4f + Hash01(3f + i * 9.47f);
            float escape = MathHelper.Lerp(5f + speed * 6f, width * (compact ? 1.03f : 1.55f) * speed,
                ApertureRamp(drift, 0f, .95f));
            Vector2 point = mid + along * (station * length * (.79f + drift * .17f)) + across * (sign * escape);
            ApertureMark(sb, SoftDiamondShard, point, new(6f + (1f - drift) * speed * 13f, 1.6f),
                angle + sign * (.26f + speed * .40f),
                ApertureLight(i % 4 == 0 ? prism : violet, tail * decoration * (.4f + .37f * speed), paper));
        }
    }

    private static Color ApertureLight(Color tint, float strength, bool paper) =>
        paper ? Surface(tint, strength) : Emission(tint, strength);

    private static void ApertureMark(SpriteBatch sb, Texture2D texture, Vector2 at, Vector2 size, float angle, Color tint)
    {
        if (size.X <= 0f || size.Y <= 0f || tint == Color.Transparent)
            return;

        Vector2 dimensions = texture.Size();
        sb.Draw(texture, at, null, tint, angle, dimensions * .5f, size / dimensions, SpriteEffects.None, 0f);
    }

    private static void ApertureLine(SpriteBatch sb, Vector2 from, Vector2 to, float width, Color tint)
    {
        Vector2 delta = to - from;
        ApertureMark(sb, TextureAssets.MagicPixel.Value, (from + to) * .5f,
            new(delta.Length(), width), delta.ToRotation(), tint);
    }
}
