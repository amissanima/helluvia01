using System;
using helluvia01.Content.Particles;
using helluvia01.Content.Mechanics.Perks.WandSynergy;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using V = System.Numerics.Vector2;

namespace helluvia01.Content.Mechanics.TinkerWands.UI;

internal static class WandPreviewPanel
{
    public static Rectangle Canvas(Rectangle card) => new(card.X + 6, card.Y + 23, card.Width - 12, card.Height - 27);

    public static void Draw(SpriteBatch batch, Rectangle card, WandPreviewPlayback playback, Color accent)
    {
        if (playback.Timeline == null)
            return;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        var frame = Color.Lerp(new Color(64, 52, 85), accent, .40f);
        batch.Draw(pixel, card, frame);
        batch.Draw(pixel, new Rectangle(card.X + 1, card.Y + 1, card.Width - 2, card.Height - 2), new Color(11, 9, 20));
        batch.Draw(pixel, new Rectangle(card.X + 1, card.Y + 1, card.Width - 2, 20), new Color(29, 23, 44));
        batch.Draw(pixel, new Rectangle(card.X + 1, card.Y + 20, card.Width - 2, 1), frame * .74f);
        batch.Draw(pixel, new Rectangle(card.X + 1, card.Y + 1, 3, 19), accent);
        Utils.DrawBorderString(batch, "NEXT CAST", new Vector2(card.X + 12, card.Y + 3), new Color(237, 222, 252), .68f);

        bool ready = playback.Status == WandPreviewStatus.Ready;
        var valueColor = playback.ManaLimited ? new Color(255, 183, 119) : new Color(179, 178, 216);
        string detail = "PREVIEW";
        if (ready)
        {
            int roots = playback.Timeline.Roots;
            int payload = playback.Timeline.Cues.Count - roots;
            bool hasPact = false;
            foreach (var cue in playback.Timeline.Cues)
                if (cue.Pacts != WandPactMark.None) { hasPact = true; break; }
            detail = $"{roots} {(roots == 1 ? "shot" : "shots")}";
            if (payload > 0)
                detail += $"  +{payload} on trigger";
            detail += $"  /  {playback.Snapshot.AppliedCooldownTicks / 60f:0.00}s cycle";
        if (playback.Snapshot.TerrariaManaCost > 0)
            detail += $"  /  {playback.Snapshot.TerrariaManaCost} Terraria mana";
            if (hasPact)
                detail += "  /  PACT";
            if (playback.ManaLimited)
                detail += "  /  LOW MANA";
        }
        float detailWidth = FontAssets.MouseText.Value.MeasureString(detail).X;
        float scale = Math.Min(.60f, Math.Max(0f, card.Width - 124f) / Math.Max(1f, detailWidth));
        if (scale >= .36f)
            Utils.DrawBorderString(batch, detail, new Vector2(card.Right - 11f - detailWidth * scale, card.Y + 4), valueColor, scale);

        Rectangle canvas = Canvas(card);
        if (canvas.Width <= 0)
            return;
        var fit = WandPreviewLayout.Fit(new V(canvas.X, canvas.Y), new V(canvas.Width, canvas.Height));
        EffectDrawing.DrawWandPreview(batch, fit, playback.Timeline, playback.Time, accent);
        if (ready)
        {
            int shown = 0, budget = 3;
            foreach (var cue in playback.Timeline.Cues)
            {
                float phase = (playback.Time - cue.Start + .12f) / .42f;
                int ink = WandPactInk.LeadIndex(cue.Pacts & ~(WandPactMark)shown);
                if (ink < 0 || phase < 0f || phase >= 1f) continue;
                shown |= 1 << ink;
                var position = fit.Map(cue.Origin);
                var direction = cue.End - cue.Origin;
                WandPactInk.Draw(batch, new Vector2(position.X, position.Y), MathF.Atan2(direction.Y, direction.X),
                    7f * fit.Scale, ink, phase);
                if (--budget == 0) break;
            }
            int fill = (int)((card.Width - 2) * playback.Time / playback.Timeline.Period);
            if (fill > 0)
                batch.Draw(pixel, new Rectangle(card.X + 1, card.Bottom - 3, fill, 2), accent * .76f);
        }
        else
        {
            bool mana = playback.Status == WandPreviewStatus.Mana;
            string label = mana ? "Not enough wand mana" : "No projectile in this draw";
            string tip = mana ? "Preview resumes when this cast is affordable." : "Slot a projectile card to see it in flight.";
            Utils.DrawBorderString(batch, label, canvas.Center.ToVector2() - new Vector2(0, 8),
                mana ? valueColor : new Color(210, 203, 228), .77f, .5f, .5f);
            Utils.DrawBorderString(batch, tip, canvas.Center.ToVector2() + new Vector2(0, 11),
                new Color(146, 144, 177), .60f, .5f, .5f);
        }
    }
}
