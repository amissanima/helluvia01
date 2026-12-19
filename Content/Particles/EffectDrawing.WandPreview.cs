using System;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using V = System.Numerics.Vector2;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    // UI-only counterpart to the wand world effects. Share their premultiplied materials,
    // but do not call any world shader, light, particle, sound or weapon-fire hooks.
    internal static void DrawWandPreview(SpriteBatch batch, WandPreviewFit fit, WandPreviewTimeline timeline, float time, Color accent)
    {
        var ink = new WandPreviewInk(batch, fit);
        Color slate = Color.Lerp(new Color(90, 98, 137), accent, .21f);
        Color white = new(255, 241, 232);
        for (int x = 20; x <= 400; x += 20)
        {
            ink.Line(new(x, 14), new(x, 74), 1, Surface(slate, x % 80 == 20 ? .17f : .08f));
            ink.Line(new(x, 43), new(x, 46), 1, Surface(slate, .38f));
        }
        for (int y = 20; y <= 68; y += 24)
            ink.Line(new(12, y), new(408, y), 1, Surface(slate, y == 44 ? .28f : .13f));
        ink.Line(new(8, 9), new(21, 9), 1, Surface(slate, .65f));
        ink.Line(new(8, 9), new(8, 17), 1, Surface(slate, .65f));
        ink.Line(new(399, 79), new(412, 79), 1, Surface(slate, .65f));
        ink.Line(new(412, 71), new(412, 79), 1, Surface(slate, .65f));
        if (timeline.Roots == 0)
            return;

        V muzzle = WandPreviewTimeline.Muzzle;
        float charge = time < WandPreviewTimeline.Launch ? time / WandPreviewTimeline.Launch : 0f;
        float kick = Math.Clamp(1f - (time - WandPreviewTimeline.Launch) / .14f, 0f, 1f);
        if (time < WandPreviewTimeline.Launch)
            kick = 0f;
        Color lead = SpellRegistry.Get(timeline.Cues[0].Spell)?.AccentColor ?? accent;
        ink.Stamp(SoftBloomCircle, muzzle, new(40, 36), 0, Emission(lead, .15f + .33f * charge + .30f * kick));
        ink.Stamp(SoftShockwaveRing, muzzle, new(19 + 16 * charge, 25 + 12 * charge), .2f, Emission(lead, .28f + .38f * charge));
        ink.Stamp(SoftDiamondShard, muzzle - new V(4f + 3f * kick, 0), new(27, 10), 0, Surface(lead, .75f));
        ink.Stamp(PointedStarRay, muzzle, new(14 + 28 * kick, 3 + 6 * kick), 0, Emission(white, .52f + .43f * kick));

        // Forecast a few representative flight lanes, then hand off to the moving cores.
        int guides = 0;
        foreach (var cue in timeline.Cues)
        {
            Color hue = SpellRegistry.Get(cue.Spell)?.AccentColor ?? accent;
            bool trigger = cue.Traits.HasFlag(WandPreviewTraits.Trigger);
            float age = time - cue.Start;
            if (cue.Depth == 0 && age < .10f && guides++ < 8)
            {
                float opacity = (.12f + .32f * charge) * (1f - Math.Clamp(age / .10f, 0f, 1f));
                for (int i = 0; i < 8; i++)
                {
                    float t = (i + 1) / 10f;
                    ink.Line(cue.PositionAt(MathHelper.Lerp(cue.Start, cue.Impact, t)),
                        cue.PositionAt(MathHelper.Lerp(cue.Start, cue.Impact, t + .035f)), 1.2f, Surface(hue, opacity));
                }
                ink.Stamp(SoftShockwaveRing, cue.End, new(16, 20), 0, Surface(hue, opacity * 1.4f));
            }
            if (age < 0f || time > cue.Impact + WandPreviewTimeline.ImpactHold)
                continue;
            if (time >= cue.Impact)
            {
                float phase = (time - cue.Impact) / WandPreviewTimeline.ImpactHold;
                float remain = 1f - phase;
                float strength = trigger || cue.Traits.HasFlag(WandPreviewTraits.Explosive) ? 1f : .68f;
                ink.Stamp(SoftBloomCircle, cue.End, new(30, 28), 0, Emission(hue, .65f * remain * strength));
                ink.Stamp(SoftShockwaveRing, cue.End, new(10 + 38 * phase, 10 + 38 * phase),
                    0f, Emission(hue, .88f * remain * strength));
                ink.Stamp(PointedStarRay, cue.End, new(13 + 26 * phase, 3 + 6 * remain), .44f, Emission(white, remain * remain * strength));
                if (trigger)
                    ink.Stamp(PointedStarRay, cue.End, new(12 + 20 * phase, 5), 2.01f, Emission(hue, remain));
                continue;
            }
            DrawWandPreviewHead(ink, cue, time, hue, white);
        }
    }

    private static void DrawWandPreviewHead(WandPreviewInk ink, WandPreviewCue cue, float time, Color hue, Color white)
    {
        V p = cue.PositionAt(time);
        V previous = cue.PositionAt(time - .025f);
        V direction = p - previous;
        float angle = MathF.Atan2(direction.Y, direction.X);
        float age = time - cue.Start;
        float spin = age * 13f;
        float scale = (cue.Depth > 0 ? .82f : 1f) * (cue.Traits.HasFlag(WandPreviewTraits.Heavy) ? 1.28f : 1f);
        float entry = .45f + .55f * Math.Clamp(age / .06f, 0f, 1f);
        Color hot = Color.Lerp(hue, white, .60f);
        ink.Stamp(SoftBloomCircle, p, new V(35f, 27f) * scale, 0, Emission(hue, .46f * entry));
        if (cue.Traits.HasFlag(WandPreviewTraits.Field) || cue.Traits.HasFlag(WandPreviewTraits.Trigger))
            ink.Stamp(SoftShockwaveRing, p, new V(19, 19) * scale, 0, Emission(hue, .63f));
        if (cue.Traits.HasFlag(WandPreviewTraits.Orbit))
        {
            var orbit = new V(MathF.Cos(spin), MathF.Sin(spin)) * 10f * scale;
            ink.Stamp(SoftDiamondShard, p + orbit, new(5, 4), spin, Emission(hot, .9f));
            ink.Stamp(SoftDiamondShard, p - orbit, new(5, 4), spin, Emission(hot, .9f));
        }

        if (cue.Form == WandPreviewForm.Drill)
        {
            ink.Line(cue.Origin, p, 14f, Emission(hue, .17f));
            ink.Line(cue.Origin, p, 4.3f, Emission(hue, .65f));
            ink.Line(cue.Origin, p, 1.8f, Surface(hot, .95f));
            ink.Stamp(PointedStarRay, p, new(25, 7), angle, Emission(hot, .92f));
            return;
        }

        if (cue.Form != WandPreviewForm.Circle && cue.Form != WandPreviewForm.Saw)
        {
            var tail = p;
            for (int i = 1; i <= 4; i++)
            {
                V sample = cue.PositionAt(time - i * .026f);
                ink.Line(sample, tail, (5 - i) * 1.1f * scale, Emission(hue, (5 - i) * .12f));
                tail = sample;
            }
        }

        switch (cue.Form)
        {
            case WandPreviewForm.Orb:
                ink.Stamp(SoftBloomCircle, p, new V(13, 13) * scale, 0, Surface(hue, .94f));
                ink.Stamp(SoftShockwaveRing, p, new V(14, 14) * scale, spin, Emission(hot, .90f));
                ink.Stamp(SoftDiamondShard, p + new V(-1, -2), new V(5, 5) * scale, spin, Emission(white, .86f));
                break;
            case WandPreviewForm.Saw:
                ink.Stamp(CursedHexSeal, p, new V(26, 26) * scale, spin * 2f, Emission(hue, .94f));
                ink.Stamp(SoftShockwaveRing, p, new V(15, 15) * scale, 0, Surface(hot, .82f));
                ink.Stamp(PointedStarRay, p, new V(14, 5) * scale, spin * 2f, Emission(white, .72f));
                break;
            case WandPreviewForm.Rift:
                ink.Stamp(SoftShockwaveRing, p, new V(12, 21) * scale, angle + .45f, Emission(hue, .94f));
                ink.Stamp(PointedStarRay, p, new V(21, 5) * scale, angle - .72f, Emission(hot, .87f));
                break;
            case WandPreviewForm.Circle:
                float breath = 25 + 7 * MathF.Sin(age * 6f);
                ink.Stamp(SoftShockwaveRing, p, new V(breath, breath) * scale, 0, Emission(hue, .94f));
                ink.Stamp(CursedHexSeal, p, new V(breath, breath) * scale, spin * .27f, Emission(hot, .63f));
                break;
            case WandPreviewForm.Vortex:
                ink.Stamp(SoftVortexSwirl, p, new V(30, 30) * scale, -spin, Emission(hue, .96f));
                ink.Stamp(SoftBloomCircle, p, new V(14, 14) * scale, 0, Surface(new Color(8, 3, 15), .97f));
                ink.Stamp(SoftShockwaveRing, p, new V(10, 18) * scale, spin, Emission(hot, .72f));
                break;
            default:
                bool volley = cue.Form == WandPreviewForm.Volley;
                ink.Stamp(SoftDiamondShard, p, new V(volley ? 19 : 16, volley ? 4 : 8) * scale, angle, Surface(hue, .98f));
                ink.Stamp(PointedStarRay, p, new V(volley ? 14 : 12, 3) * scale, angle, Emission(hot, .92f));
                break;
        }
    }

    private readonly struct WandPreviewInk(SpriteBatch batch, WandPreviewFit fit)
    {
        public void Stamp(Texture2D texture, V center, V size, float angle, Color color)
        {
            V stamp = fit.ClipStamp(center, size, angle);
            if (stamp.X <= 0f || stamp.Y <= 0f)
                return;
            V point = fit.Map(center);
            batch.Draw(texture, new Vector2(point.X, point.Y), null, color, angle, texture.Size() * .5f,
                new Vector2(stamp.X / texture.Width, stamp.Y / texture.Height), SpriteEffects.None, 0f);
        }

        public void Line(V a, V b, float width, Color color)
        {
            V d = b - a;
            if (d.LengthSquared() >= .04f)
                Stamp(TextureAssets.MagicPixel.Value, (a + b) * .5f, new(d.Length(), width), MathF.Atan2(d.Y, d.X), color);
        }
    }
}
