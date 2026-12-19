using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    private const int ChargeTicks = 6, MissMargin = 24, EchoLife = 16;
    private readonly Vector2[] _seals = new Vector2[5];
    private int _sealCount, _charge, _missTicks;
    private bool _weaving, _crossed, _pendingMiss;
    private Vector2 _palmOrigin, _previousRelative, _missPoint;
    private readonly record struct Echo(Vector2 Center, Rectangle Frame, float Scale,
        float Rotation, SpriteEffects Flip, Vector2 Left, Vector2 Right, Vector2 Jewel, ulong Birth);
    private Echo? _recent, _older;

    private void RecordSeal(Vector2 point, bool close)
    {
        bool distinct = true;
        for (int i = 0; i < _sealCount; i++)
            if (Vector2.DistanceSquared(point, _seals[i]) < 100f * 100f) distinct = false;
        if (distinct && _sealCount < _seals.Length) _seals[_sealCount++] = point;
        if (!close) return;
        _weaving = false;
        int count = _sealCount;
        _sealCount = 0;
        if (count < 3 || Main.netMode == NetmodeID.MultiplayerClient) return;

        // Sort around the centroid. Five distinct launch sites trace a pentagram.
        Vector2 center = Vector2.Zero;
        for (int i = 0; i < count; i++) center += _seals[i];
        center /= count;
        for (int i = 1; i < count; i++)
        {
            Vector2 p = _seals[i];
            int j = i;
            while (j > 0 && (_seals[j - 1] - center).ToRotation() > (p - center).ToRotation())
            {
                _seals[j] = _seals[j - 1];
                j--;
            }
            _seals[j] = p;
        }
        int step = count == 5 ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            Vector2 from = _seals[i], to = _seals[(i + step) % count];
            if (Vector2.DistanceSquared(from, to) > 1800f * 1800f) continue;
            Projectile.NewProjectile(NPC.GetSource_FromAI(), from, Vector2.Zero,
                ModContent.ProjectileType<MinaAxiomPrismNodeProjectile>(),
                GetScaledProjectileDamage(0.85f), 0f, Main.myPlayer, to.X, to.Y, _orbProfile.OrbCount);
        }
    }

    private void CaptureEcho(Vector2 at)
    {
        Rectangle frame = GetFrameRect(TextureAssets.Npc[Type].Value, _currentFrameIndex);
        float scale = GetDrawScale(frame);
        var anchor = Visuals.FrameAnchors[_currentFrameIndex];
        Vector2 Pin(float x, float y) => GetLocalAnchorWorld(new Vector2(x, y), frame, scale);
        _older = _recent;
        _recent = new Echo(at, frame, scale, NPC.rotation, CurrentSpriteEffects,
            Pin(anchor.EyeMidX - anchor.EyeHalfSpreadX, anchor.EyeMidY),
            Pin(anchor.EyeMidX + anchor.EyeHalfSpreadX, anchor.EyeMidY),
            Pin(anchor.AmuletX, anchor.AmuletY), Main.GameUpdateCount);
    }

    private void TickDashFeedback()
    {
        if (_missTicks > 0) _missTicks--;
        if (_charge > 0) Lighting.AddLight(NPC.Center, 1f, 0.7f, 0.35f);
    }

    // Sweep in relative coordinates so player movement also contributes.
    private void TrackPass()
    {
        Player p = Main.LocalPlayer;
        Vector2 now = NPC.Center - p.Center;
        Vector2 prev = _previousRelative;
        _previousRelative = now;
        MinaRupture.Trace(_palmOrigin, NPC.Center, true);
        if (_crossed || !p.active || p.dead) return;
        Vector2 half = (NPC.Size + p.Size) * 0.5f;
        float cp = 0f;
        if (Collision.CheckAABBvLineCollision(-half, half * 2f, prev, now, 1f, ref cp))
        {
            _crossed = true;
            return;
        }
        float before = Vector2.Dot(prev, _strikeDir), after = Vector2.Dot(now, _strikeDir);
        if (!_pendingMiss && (before > 0 || after < 0 || after <= before)) return;
        if (!_pendingMiss)
        {
            Vector2 delta = Vector2.Lerp(prev, now, -before / (after - before));
            Vector2 gap = delta - Vector2.Clamp(delta, -half, half);
            if (gap.LengthSquared() <= 0f || gap.LengthSquared() > MissMargin * MissMargin || p.immune)
            {
                _crossed = true;
                return;
            }
            _missPoint = p.Center + delta;
            _pendingMiss = true;
        }
        // Wait until the entire swept hitbox has cleared the player's plane.
        if (after <= half.Length()) return;
        _crossed = true;
        if (p.immune) return;
        _missTicks = 9;
        SoundEngine.PlaySound(SoundID.Item1 with { Pitch = 0.72f, Volume = 0.8f }, p.Center);
        PulseCamera(p.Center, _strikeDir, strength: 4f, vibrationCps: 12f, frames: 5);
        EffectDrawing.SpawnParallaxNeedleWave(p.Center, 10, 4f, 13f, Visuals.Palette.AmuletGold, Color.White);
    }

    internal static void Stroke(SpriteBatch sb, Vector2 a, Vector2 b, float width, Color tint)
    {
        Vector2 d = b - a;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(pixel, a, null, tint, d.ToRotation(),
            new Vector2(0f, pixel.Height * 0.5f),
            new Vector2(d.Length() / pixel.Width, width / pixel.Height), SpriteEffects.None, 0f);
    }

    private void DrawDashFeedback(SpriteBatch sb, Texture2D tex, Vector2 screen)
    {
        Color gold = new Color(255, 185, 72, 0);
        Color hot = new Color(255, 245, 214, 0);
        void DrawEcho(Echo? snapshot)
        {
            if (snapshot is not Echo e) return;
            float age = Main.GameUpdateCount - e.Birth;
            if (age >= EchoLife) return;
            float decay = Math.Clamp((age - 5f) / (EchoLife - 5f), 0f, 1f);
            Rectangle frame = e.Frame;
            for (int y = 0; y < frame.Height; y += 4)
            {
                Rectangle strip = new(frame.X, frame.Y + y, frame.Width, Math.Min(4, frame.Height - y));
                float slip = MathF.Sin(y * 73.1f) * decay * decay * 49f;
                Vector2 offset = new(slip, (y - frame.Height * 0.5f) * e.Scale * (1f - decay * decay));
                sb.Draw(tex, e.Center - screen + offset.RotatedBy(e.Rotation), strip,
                    new Color(21, 9, 30) * (0.86f * (1f - decay)), e.Rotation,
                    new Vector2(frame.Width * 0.5f, 0f), e.Scale, e.Flip, 0f);
            }
            EffectDrawing.DrawMinaAmuletAndEyes(sb, e.Left - screen, e.Right - screen, e.Jewel - screen,
                0.85f, Main.GlobalTimeWrappedHourly, 1f - decay, Visuals.Palette);
        }
        DrawEcho(_older);
        DrawEcho(_recent);
        for (int i = 0; i < _sealCount; i++)
        {
            Vector2 mid = _seals[i] - screen;
            for (int j = 0; j < 5; j++)
            {
                float angle = j * MathHelper.TwoPi / 5f + _sanctumRotation;
                Stroke(sb, mid + angle.ToRotationVector2() * 19f,
                    mid + (angle + MathHelper.TwoPi * 0.4f).ToRotationVector2() * 19f, 1.5f, gold * 0.72f);
            }
        }
        if (_charge > 0)
        {
            var frame = GetFrameRect(tex, _currentFrameIndex);
            var anchor = Visuals.FrameAnchors[_currentFrameIndex];
            Vector2 mid = GetLocalAnchorWorld(new Vector2(anchor.AmuletX, anchor.AmuletY), frame, GetDrawScale(frame)) - screen;
            float t = _charge / (float)ChargeTicks;
            for (int i = 0; i < 24; i++)
            {
                Vector2 dir = (i * MathHelper.TwoPi / 24f + t * 0.48f).ToRotationVector2();
                float r = 7f + t * t * (110f + i % 4 * 23f);
                Stroke(sb, mid + dir * r, mid + dir * (r + 32f * t), 1.7f, i % 3 == 0 ? hot : gold);
            }
            Stroke(sb, mid - Vector2.UnitX * 42f, mid + Vector2.UnitX * 42f, 2f, hot * (1f - t));
        }
        if (_missTicks > 0)
        {
            Vector2 mid = Main.LocalPlayer.Center - screen;
            float fade = _missTicks / 9f;
            for (int i = 0; i < 24; i++)
            {
                Vector2 scale = new(18f + 12f * (1f - fade), 30f);
                Stroke(sb, mid + (i * MathHelper.Pi / 12f).ToRotationVector2() * scale,
                    mid + ((i + 1) * MathHelper.Pi / 12f).ToRotationVector2() * scale, 2f, hot * fade);
            }
            Stroke(sb, mid, _missPoint - screen, 2f, gold * fade);
        }
    }
}
