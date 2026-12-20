using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    // The existing palm-strike strip supplies the gesture. Keep the same
    // attachment on server and client (the server has no sprite textures).
    private const float WardHandX = 46f;
    private const float WardHandY = 4f;
    internal Vector2 WardHand => NPC.Center +
        new Vector2(NPC.spriteDirection >= 0 ? WardHandX : -WardHandX, WardHandY).RotatedBy(NPC.rotation);

    private ulong _gestureSeen;
    private bool _gestureValid, _gestureHeld;
    private int _gestureSlot, _gestureKind;
    private float _gestureProgress;

    internal bool CanBeginWardGesture => CanSendRuby && !IsMotionLockedToVelocity &&
        CurrentDashTell == DashTell.None && !PalmFollowupPause && !_miniMeditationActive && !AnyWardHolding;

    internal void PublishWardGesture(int slot, int kind, float progress)
    {
        _gestureSeen = Main.GameUpdateCount;
        _gestureValid = true;
        _gestureSlot = slot;
        _gestureKind = kind;
        _gestureProgress = Math.Clamp(progress, 0f, 1f);
    }

    private bool GesturePresent => _gestureValid && Main.GameUpdateCount - _gestureSeen <= 1 && CanSendRuby;

    private bool HoldWardGesture()
    {
        bool hold = GesturePresent && CanBeginWardGesture &&
            (_gestureKind == 0 || (_gestureKind == 1 && _gestureProgress < 0.23f) ||
                (_gestureKind == 2 && _gestureProgress >= 0.48f && _gestureProgress <= 0.84f));
        if (!hold)
        {
            if (_gestureHeld)
            {
                _gestureHeld = false;
                if (Main.netMode != NetmodeID.MultiplayerClient) NPC.netUpdate = true;
                if (CanBeginWardGesture)
                {
                    NPC.damage = Balance.BaseContactDamage;
                    SetAnimState(MinaAnimState.Hover, forceRestart: true);
                }
            }
            return false;
        }
        if (!_gestureHeld && Main.netMode != NetmodeID.MultiplayerClient)
            NPC.netUpdate = true;
        _gestureHeld = true;
        NPC.velocity *= 0.55f;
        NPC.rotation *= 0.7f;
        NPC.damage = 0;
        _spriteBlurIntensity *= 0.75f;
        _palmAuraIntensity *= 0.65f;
        int frame = _gestureKind == 1 ? 2 :
            _gestureKind == 2 ? (_gestureProgress < 0.67f ? 2 : 1) :
            _gestureProgress < 0.30f ? 0 : 1;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, frame);
        return true;
    }

    internal static Color GestureColor(int slot) => slot switch
    {
        0 => new Color(255, 30, 65),
        1 => new Color(148, 105, 224),
        _ => new Color(231, 246, 255)
    };

    private void DrawWardGesture(SpriteBatch sb, Vector2 screen)
    {
        if (!GesturePresent) return;
        float t = _gestureProgress;
        float build = _gestureKind == 0 ? MathHelper.SmoothStep(0f, 1f, Math.Min(1f, 1.7f * t)) : 1f;
        float pulse = _gestureKind == 0 ? 0.35f + 0.65f * build :
            _gestureKind == 1 ? (1f - t) * (1f - t) : Math.Max(0f, 1f - Math.Abs(t - 0.67f) * 3f);
        if (pulse <= 0.01f) return;

        Vector2 p = WardHand - screen;
        Color tint = GestureColor(_gestureSlot);
        Color white = Color.Lerp(tint, Color.White, 0.85f);
        float spin = Main.GlobalTimeWrappedHourly * 4.5f;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        Texture2D glow = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        float diameter = _gestureKind == 1 ? 44f + 174f * t :
            _gestureKind == 2 ? 100f - 45f * t : 86f + 27f * build;
        sb.Draw(glow, p, null, EffectDrawing.Emission(tint, pulse * 0.48f),
            0f, glow.Size() * 0.5f, (94f + 32f * pulse) / glow.Width, SpriteEffects.None, 0f);
        for (int i = 0; i < 3; i++)
        {
            float rot = spin * (i % 2 == 0 ? 1f : -0.85f) + i * MathHelper.Pi / 3f;
            float d = diameter * (1f - i * 0.12f);
            float ratio = i == 0 ? 1f : 0.32f + 0.18f * MathF.Sin(spin * 0.5f + i);
            sb.Draw(ring, p, null, EffectDrawing.Emission(i == 1 ? white : tint, pulse * (i == 0 ? 0.65f : 0.48f)),
                rot, ring.Size() * 0.5f, new Vector2(d / ring.Width, d * ratio / ring.Height), SpriteEffects.None, 0f);
        }
        for (int i = 0; i < 8; i++)
        {
            float angle = i * MathHelper.PiOver4 + spin * 0.45f;
            Vector2 axis = angle.ToRotationVector2();
            Vector2 node = p + axis * (diameter * 0.40f);
            Stroke(sb, node - axis * 4f, node + axis * 5f, 1.4f,
                EffectDrawing.Emission(white, 0.60f * pulse));
            sb.Draw(diamond, node, null, EffectDrawing.Emission(white, pulse * 0.83f),
                angle, diamond.Size() * 0.5f, new Vector2(10f, 3.5f) / diamond.Size(), SpriteEffects.None, 0f);
        }
        EffectDrawing.DrawSharpCrossFlare(p, spin * 0.2f, 0.15f, 56f + 74f * pulse,
            5f + 9f * pulse, new Color(25, 6, 36), tint, white, pulse, 0.43f);
    }
}

public sealed partial class MinaAmuletWardOrbProjectile
{
    // Reserve a positive range of ai[2] for the cast. It is synchronized by
    // the existing projectile packets and still counts as an active ward.
    private const int WardCastBase = 100000;
    private const int WardCastTicks = 24;
    private const float CatchPoint = 2f / 3f;
    private bool WardCasting => Projectile.ai[2] >= WardCastBase;

    // Called only when the ward is orbiting / cooling down / casting.
    // Return true at release; the original first attack tick starts at the hand.
    private bool PrepareWardLaunch(MinaTheWitchBoss boss, Vector2 orbit)
    {
        if (!WardCasting)
        {
            Projectile.Center = orbit;
            if (Age < 0)
            {
                Projectile.ai[2]++;
                return false;
            }
            if (Main.netMode == NetmodeID.MultiplayerClient || !boss.CanSendWard(SlotIndex) ||
                !boss.CanBeginWardGesture)
                return false;
            boss.ClaimWardSlot(SlotIndex);
            Projectile.ai[2] = WardCastBase;
            Projectile.netUpdate = true;
        }

        if (!boss.CanSendRuby)
        {
            Projectile.ai[2] = 0;
            Projectile.Center = orbit;
            Projectile.netUpdate = Main.netMode != NetmodeID.MultiplayerClient;
            return false;
        }

        int tick = (int)Projectile.ai[2] - WardCastBase;
        float t = Math.Clamp(tick / (float)(WardCastTicks - 1), 0f, 1f);
        Vector2 hand = boss.WardHand;
        float arrival = MathHelper.SmoothStep(0f, 1f, Unit(t / 0.63f));
        Vector2 bow = new Vector2(0f, -48f * MathF.Sin(arrival * MathHelper.Pi));
        Projectile.Center = Vector2.Lerp(orbit, hand, arrival) + bow;
        boss.PublishWardGesture(SlotIndex, 0, t);

        if (tick + 1 < WardCastTicks)
        {
            Projectile.ai[2]++;
            return false;
        }

        Projectile.Center = hand;
        Projectile.ai[2] = 0;
        boss.PublishWardGesture(SlotIndex, 1, 0f);
        PlayWardGestureBurst(hand, false);
        Projectile.netUpdate = Main.netMode != NetmodeID.MultiplayerClient;
        return true;
    }

    private void PlayWardGestureBurst(Vector2 position, bool catchWard)
    {
        if (Main.dedServ) return;
        Color tint = MinaTheWitchBoss.GestureColor(SlotIndex);
        SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.58f, Pitch = catchWard ? 0.42f : -0.15f }, position);
        EffectDrawing.SpawnParallaxNeedleWave(position, catchWard ? 12 : 18, 4f, 19f, tint, Color.White,
            drag: 0.9f, minLife: 10, maxLife: 23, lengthScale: 0.85f);
    }

    private Vector2 WardDockPosition(MinaTheWitchBoss boss, Vector2 orbit, float back)
    {
        float t = Unit(back);
        Vector2 hand = boss.WardHand;
        if (t >= 0.35f)
            boss.PublishWardGesture(SlotIndex, 2, t);
        // At exactly 24 / 36 ticks, the returning ward touches the palm.
        if (Math.Abs(t - CatchPoint) < 0.007f)
            PlayWardGestureBurst(hand, true);
        if (t <= CatchPoint)
        {
            float u = Unit(t / CatchPoint);
            Vector2 path = Vector2.SmoothStep(_fracture, hand, u);
            return path + new Vector2(0f, -58f * MathF.Sin(u * MathHelper.Pi));
        }
        float settle = Unit((t - CatchPoint) / (1f - CatchPoint));
        return Vector2.SmoothStep(hand, orbit, settle) +
            new Vector2(0f, -23f * MathF.Sin(settle * MathHelper.Pi));
    }
}
