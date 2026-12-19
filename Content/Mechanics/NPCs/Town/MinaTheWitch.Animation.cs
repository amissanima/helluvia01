using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.NPCs.Town;

public sealed partial class MinaTheWitch
{
    public override void HitEffect(NPC.HitInfo hitInfo)
    {
        if (!Main.dedServ && NPC.life > 0)
            hit = Main.GameUpdateCount;
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.dedServ || frameHeight <= 0)
            return;

        ulong now = Main.GameUpdateCount;
        if (lastTick != now)
        {
            lastTick = now;
            Vector2 delta = NPC.position - (previousPosition ?? NPC.position);
            previousPosition = NPC.position;
            pose = SelectPose(now, delta);
        }
        NPC.frame.Y = pose * frameHeight;
    }

    private int SelectPose(ulong now, Vector2 delta)
    {
        if (NPC.IsABestiaryIconDummy)
            return Walk(Math.Abs(NPC.velocity.X));

        NPC.spriteDirection = NPC.direction;
        // Passive town AI uses state 12 for projectile attacks.
        if (NPC.ai[0] != 12f)
            casting = null;
        if (hit is ulong h && now - h < 12)
            return now - h < 7 ? Guard : HandToChest;
        if (NPC.ai[0] == 12f)
        {
            casting ??= now;
            return (now - casting.Value) switch
            {
                < 4 => HandToChest, < 10 => CastExtend, < 18 => CastRelease,
                < 27 => CastSettle, _ => LowerHand
            };
        }

        bool seated = NPC.ai[0] == 5f;
        if (!seated)
        {
            if (!NPC.collideY && Math.Abs(NPC.velocity.Y) > 0.45f)
                return Airborne;

            float dx = Math.Abs(delta.X);
            if (dx <= 8f && Math.Abs(delta.Y) <= 16f)
            {
                if (dx > 0.04f)
                {
                    lastStep = now;
                    return Walk(dx);
                }
                if (lastStep is ulong step && now - step <= 3 && pose >= WalkFirst && pose < Listen)
                    return pose;
            }
        }

        walkPhase = 0f;
        lastStep = null;
        bool chatting = Main.LocalPlayer.talkNPC == NPC.whoAmI || NPC.ai[0] is 3f or 4f;
        if (greeting is ulong start && (chatting || now - start < 50))
            return Gesture((int)((now - start) % 160), seated);
        if (chatting)
            return Gesture((int)(now % 160), seated);
        return seated ? SitRest : Idle;
    }

    private int Walk(float distance)
    {
        int frame = WalkFirst + (int)walkPhase;
        walkPhase = (walkPhase + Math.Min(distance * WalkCount / StridePixels, 0.5f)) % WalkCount;
        return frame;
    }

    private static int Gesture(int t, bool seated) => seated
        ? t switch { < 8 => Sit, < 16 => SitOffer, < 34 => SitRaise, < 48 => SitOffer, _ => SitRest }
        : t switch { < 8 => Listen, < 16 => HandToChest, < 36 => OpenPalm, < 48 => LowerHand, _ => Idle };
}
