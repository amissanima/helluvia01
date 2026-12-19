using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Town;

[AutoloadHead]
public sealed class MinaTheWitch : ModNPC
{
    private const string ShopName = "Shop";
    private const string Keys = "Mods.helluvia01.NPCs.MinaTheWitch.";
    private const int Idle = 0, Airborne = 1, WalkFirst = 2, WalkCount = 14;
    private const int Listen = 16, HandToChest = 17, LowerHand = 18;
    private const int Sit = 19, SitOffer = 20, SitRaise = 21, SitRest = 22;
    private const int Guard = 23, OpenPalm = 24, CastExtend = 25, CastRelease = 26, CastSettle = 27;
    private const int FrameCount = CastSettle + 1;
    private const float StridePixels = 42f;
    private Vector2? previousPosition;
    private ulong? lastTick, lastStep, greeting, hit, casting;
    private float walkPhase;
    private int pose;

    public override string Texture => "helluvia01/Content/Assets/NPCs/MinaTheWitch";
    public override string HeadTexture => Texture + "_Head";

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = FrameCount;
        NPCID.Sets.ExtraFramesCount[Type] = FrameCount - Listen;
        NPCID.Sets.AttackFrameCount[Type] = 4;
        NPCID.Sets.NPCFramingGroup[Type] = NPCID.Sets.NPCFramingGroup[NPCID.Mechanic];
        NPCID.Sets.DangerDetectRange[Type] = 480;
        NPCID.Sets.AttackType[Type] = 0;
        NPCID.Sets.AttackTime[Type] = 36;
        NPCID.Sets.AttackAverageChance[Type] = 30;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers
        {
            Velocity = 1f, Direction = -1
        });
    }

    public override void SetDefaults()
    {
        NPC.townNPC = true;
        NPC.friendly = true;
        NPC.width = 24;
        NPC.height = 46;
        NPC.aiStyle = NPCAIStyleID.Passive;
        NPC.damage = 16;
        NPC.defense = 15;
        NPC.lifeMax = 250;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.knockBackResist = 0.5f;
        DrawOffsetY = 4f;
        AnimationType = NPCID.Mechanic;
    }

    public override bool CanTownNPCSpawn(int numTownNPCs) => true;
    public override List<string> SetNPCNameList() => new() { Language.GetTextValue(Keys + "Name") };

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry) =>
        entry.Info.Add(new FlavorTextBestiaryInfoElement(Keys + "Bestiary"));

    public override string GetChat()
    {
        greeting = Main.GameUpdateCount;
        return Language.GetTextValue(Keys + "Greeting");
    }

    public override void AddShops()
    {
        // Intentionally empty until Mina's inventory is designed.
        new NPCShop(Type, ShopName).Register();
    }

    public override void SetChatButtons(ref string button, ref string button2) =>
        button = Language.GetTextValue("LegacyInterface.28");

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (firstButton)
            shopName = ShopName;
    }

    public override void TownNPCAttackStrength(ref int damage, ref float knockback)
    {
        damage = 16;
        knockback = 2f;
    }

    public override void TownNPCAttackCooldown(ref int cooldown, ref int randExtraCooldown)
    {
        cooldown = 36;
        randExtraCooldown = 12;
    }

    public override void TownNPCAttackProj(ref int projType, ref int attackDelay)
    {
        projType = ProjectileID.AmethystBolt;
        attackDelay = 10;
    }

    public override void TownNPCAttackProjSpeed(ref float multiplier, ref float gravityCorrection, ref float randomOffset)
    {
        multiplier = 9f;
        gravityCorrection = 0f;
        randomOffset = 0f;
    }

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
