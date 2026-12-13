#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.NPCs.Town;

public sealed partial class CovenantWitchNPC
{
    // Vertical atlas, 56 x 84 per cell. Every standing pose shares a sole anchor.
    private const int Idle = 0, Airborne = 1;
    private const int WalkFirst = 2, WalkCount = 14, WalkEnd = WalkFirst + WalkCount;
    private const int Listen = WalkEnd, HandToChest = Listen + 1, LowerHand = Listen + 2;
    private const int Sit = LowerHand + 1, SitOffer = Sit + 1, SitRaise = Sit + 2, SitRest = Sit + 3;
    private const int Guard = SitRest + 1, OpenPalm = Guard + 1;
    private const int CastExtend = OpenPalm + 1, CastRelease = CastExtend + 1, CastSettle = CastRelease + 1;
    private const int FrameCount = CastSettle + 1;
    private const float StridePixels = 47f;
    private const float MaxFramesPerTick = 0.25f;
    private const int StopGraceTicks = 3;

    private Vector2? _lastPosition;
    private float _walkPhase;
    private ulong? _poseTick, _lastStepTick;
    private int _pose;
    private ulong? _hitTick, _gestureStart, _lastRitualTick;
    private int _ritualAge, _ritualDirection;
    private bool _ritualReleased;

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (!Main.dedServ && NPC.life > 0 && hit.Damage > 0)
            _hitTick = Main.GameUpdateCount;
    }

    // The ritual projectile supplies its synchronized age and actual impact state.
    // It stops refreshing the pose when it expires or cancels.
    internal void ShowRitualPose(int age, bool released, float targetX)
    {
        _lastRitualTick = Main.GameUpdateCount;
        _ritualAge = age;
        _ritualReleased = released;
        float offset = targetX - NPC.Center.X;
        _ritualDirection = Math.Abs(offset) > 2f ? Math.Sign(offset) : NPC.direction;
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.dedServ || frameHeight <= 0)
            return;

        ulong now = Main.GameUpdateCount;
        if (NPC.IsABestiaryIconDummy || _poseTick != now)
        {
            Vector2 travel = NPC.position - (_lastPosition ?? NPC.position);
            _lastPosition = NPC.position;
            _poseTick = now;
            _pose = SelectPose(travel);
        }
        NPC.frame.X = 0;
        NPC.frame.Y = _pose * frameHeight;
        NPC.frame.Height = frameHeight;
    }

    private int SelectPose(Vector2 travel)
    {
        if (NPC.IsABestiaryIconDummy)
            return WalkFrame(Math.Abs(NPC.velocity.X));

        ulong now = Main.GameUpdateCount;
        NPC.spriteDirection = NPC.direction;
        if (_hitTick is ulong hit && now - hit < 14)
            return now - hit < 8 ? Guard : HandToChest;

        if (_lastRitualTick is ulong cast && now - cast <= 1)
        {
            NPC.spriteDirection = _ritualDirection;
            if (!_ritualReleased)
                return _ritualAge < WitchOccultProfile.CastWindup / 2 ? HandToChest : CastExtend;
            return _ritualAge < WitchOccultProfile.CastWindup + 8 ? CastRelease
                : _ritualAge < WitchOccultProfile.CastLifetime - 7 ? CastSettle : LowerHand;
        }

        bool seated = NPC.ai[0] == 5f; // Vanilla town AI sitting on furniture.
        if (!seated)
        {
            if (!NPC.collideY && Math.Abs(NPC.velocity.Y) > 0.45f)
                return Airborne;

            // Discard teleports / net corrections. Use actual travel on steps and slopes.
            float distance = Math.Abs(travel.X);
            if (distance <= 8f && Math.Abs(travel.Y) <= 16f)
            {
                if (distance > 0.04f)
                {
                    _lastStepTick = now;
                    return WalkFrame(distance);
                }
                if (_lastStepTick is ulong last && now - last <= StopGraceTicks &&
                    _pose >= WalkFirst && _pose < WalkEnd)
                    return _pose;
            }
        }

        _walkPhase = 0f;
        _lastStepTick = null;
        if (_gestureStart is ulong start && now - start < 52)
            return ConversationPose((int)(now - start), seated);

        bool speaking = Main.LocalPlayer.talkNPC == NPC.whoAmI || NPC.ai[0] is 3f or 4f;
        if (speaking)
            return ConversationPose((int)((now + (ulong)NPC.whoAmI * 13) % 156), seated);
        return seated ? SitRest : Idle;
    }

    private int WalkFrame(float distance)
    {
        int frame = WalkFirst + (int)_walkPhase;
        _walkPhase = (_walkPhase + Math.Min(distance * WalkCount / StridePixels, MaxFramesPerTick)) % WalkCount;
        return frame;
    }

    private static int ConversationPose(int tick, bool seated)
    {
        if (seated)
            return tick switch { < 7 => Sit, < 15 => SitRaise, < 37 => SitOffer, < 49 => SitRaise, _ => SitRest };
        return tick switch { < 7 => Listen, < 14 => HandToChest, < 36 => OpenPalm, < 49 => LowerHand, _ => Idle };
    }
}
