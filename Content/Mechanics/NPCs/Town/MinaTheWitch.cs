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
public sealed partial class MinaTheWitch : ModNPC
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
        NPC.width = 20;
        NPC.height = 42;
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
        projType = ModContent.ProjectileType<MinaBolt>();
        attackDelay = 10;
    }

    public override void TownNPCAttackProjSpeed(ref float multiplier, ref float gravityCorrection, ref float randomOffset)
    {
        multiplier = 9f;
        gravityCorrection = 0f;
        randomOffset = 0f;
    }
}
