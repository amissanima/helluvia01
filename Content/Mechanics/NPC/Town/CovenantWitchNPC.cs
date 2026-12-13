#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using helluvia01.Content.Items.Currency;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Town;

[AutoloadHead]
public sealed class CovenantWitchNPC : ModNPC
{
    private enum DialogueTopic : byte
    {
        Greeting = 0,
        Rarities = 1,
        AngelicTrials = 2
    }

    private DialogueTopic _topic = DialogueTopic.Greeting;

    /// <summary>
    /// Временный фоллбэк на Дриаду до добавления кастомного листа анимации CovenantWitchNPC.png
    /// и иконки головы CovenantWitchNPC_Head.png.
    /// </summary>
    public override string Texture => "helluvia01/Content/Assets/NPCs/CovenantWitchNPC";
    public override string HeadTexture => "helluvia01/Content/Assets/NPCs/CovenantWitchNPC_Head";

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 23;
        NPCID.Sets.ExtraFramesCount[Type] = 9;
        NPCID.Sets.AttackFrameCount[Type] = 4;
        NPCID.Sets.NPCFramingGroup[Type] = NPCID.Sets.NPCFramingGroup[NPCID.Mechanic];
        NPCID.Sets.DangerDetectRange[Type] = 650;
        NPCID.Sets.AttackType[Type] = 0;
        NPCID.Sets.AttackTime[Type] = 60;
        NPCID.Sets.AttackAverageChance[Type] = 25;
        NPCID.Sets.HatOffsetY[Type] = 4;
        // ... остальной код SetStaticDefaults без изменений
    }

    public override void SetDefaults()
    {
        NPC.townNPC = true;
        NPC.friendly = true;
        NPC.width = 24;
        NPC.height = 46;
        NPC.aiStyle = NPCAIStyleID.Passive;
        NPC.damage = 28;
        NPC.defense = 24;
        NPC.lifeMax = 12450;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.knockBackResist = 0.5f;

        DrawOffsetY = 4f; // Compensates for the new two-pixel bottom padding.
        AnimationType = NPCID.Mechanic;
    }

    // BEGIN WITCH WALK V2
    private const int WitchWalkFirst = 2;
    private const int WitchWalkCount = 12;
    private const float WitchWalkPixelsPerFrame = 5f;
    private float _witchWalkPhase;
    private bool _witchWasWalking;
    private bool _witchFrameHookLogged;
    private bool _witchCycleLogged;
    private int _witchWalkTransitions;
    private int _witchPreviousWalkFrame = -1;
    private Vector2 _witchPreviousPosition;
    private bool _witchHasPreviousPosition;

    public override void FindFrame(int frameHeight)
    {
        if (Main.dedServ || frameHeight <= 0)
            return;

        // NPCLoader already calls VanillaFindFrame using AnimationType.
        // Keep its social/attack/sitting frames; own only idle, jump and walk.
        if (!_witchFrameHookLogged)
        {
            _witchFrameHookLogged = true;
            Mod.Logger.Info($"[WitchAnimV2] frameHeight={frameHeight}, frames={Main.npcFrameCount[Type]}, animationType={AnimationType}");
        }

        Vector2 delta = _witchHasPreviousPosition ? NPC.position - _witchPreviousPosition : Vector2.Zero;
        _witchPreviousPosition = NPC.position;
        _witchHasPreviousPosition = true;

        // Ignore position discontinuities from town teleportation/network snaps.
        bool smallDelta = System.MathF.Abs(delta.X) <= 8f && System.MathF.Abs(delta.Y) <= 8f;
        float vx = System.MathF.Abs(NPC.velocity.X);
        if (smallDelta)
            vx = System.MathF.Max(vx, System.MathF.Abs(delta.X));

        bool grounded = NPC.collideY || System.MathF.Abs(NPC.velocity.Y) <= 0.05f ||
            (smallDelta && System.MathF.Abs(delta.Y) <= 0.15f && NPC.velocity.Y >= 0f && NPC.velocity.Y <= 0.45f);
        bool locomotion = NPC.ai[0] == 0f || NPC.ai[0] == 1f || NPC.ai[0] == 8f;
        int frame = System.Math.Clamp(NPC.frame.Y / frameHeight, 0, 22);

        if (locomotion && grounded && vx > 0.08f)
        {
            if (!_witchWasWalking)
                _witchWalkPhase = 0f;
            else
                _witchWalkPhase = (_witchWalkPhase + System.Math.Clamp(vx, 0.25f, 4f) / WitchWalkPixelsPerFrame) % WitchWalkCount;

            frame = WitchWalkFirst + (int)_witchWalkPhase;
            _witchWasWalking = true;
            if (NPC.direction != 0)
                NPC.spriteDirection = NPC.direction;

            if (frame != _witchPreviousWalkFrame)
            {
                _witchPreviousWalkFrame = frame;
                _witchWalkTransitions++;
                if (!_witchCycleLogged && _witchWalkTransitions >= WitchWalkCount)
                {
                    _witchCycleLogged = true;
                    Mod.Logger.Info($"[WitchAnimV2] walk frames advanced { _witchWalkTransitions } times; frame={frame}, vx={vx:F2}, ai={NPC.ai[0]}");
                }
            }
        }
        else
        {
            _witchWasWalking = false;
            _witchWalkPhase = 0f;
            _witchPreviousWalkFrame = -1;
            if (locomotion)
            {
                frame = grounded ? 0 : 1;
                if (NPC.direction != 0)
                    NPC.spriteDirection = NPC.direction;
            }
        }

        NPC.frame.X = 0;
        NPC.frame.Y = frame * frameHeight;
        NPC.frame.Height = frameHeight;
    }
    // END WITCH WALK V2

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(
        [
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface,
            new FlavorTextBestiaryInfoElement(
                "Veiled beneath a tilted brim of midnight velvet, she inscribes binding covenants in blood and Helluvia sigils."
            )
        ]);
    }

    public override bool CanTownNPCSpawn(int numTownNPCs)
    {
        // Приходит в город сразу после убийства первого босса (или если у игрока уже есть валюта Helluvia)
        if (NPC.downedBoss1 || NPC.downedSlimeKing)
            return true;

        int sigilType = ModContent.ItemType<HelluviaSigilItem>();
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p.active && p.CountItem(sigilType) > 0)
                return true;
        }

        return false;
    }

    public override List<string> SetNPCNameList() =>
    [
        "Vespera",
        "Morrigan",
        "Nocturne",
        "Lilith",
        "Seraphina",
        "Carmilla"
    ];

    public override string GetChat()
    {
        _topic = DialogueTopic.Greeting;
        int helluviaCount = Main.LocalPlayer.CountItem(ModContent.ItemType<HelluviaSigilItem>());

        return Main.rand.Next(4) switch
        {
            0 => $"Keep your voice low beneath the brim. Bring me Helluvia sigils—you carry {helluviaCount}—and I will stitch any covenant directly into your soul.",
            1 => "Every boon carries a toll. Some take your armor; others take your sight when the screen bleeds crimson.",
            2 => "The pale veil hides the upper half of my face so I need not look upon the fools who bind four Diabolical pacts at once.",
            _ => "A covenant unbound is merely ink on dead vellum. Open the Codex if you wish to weave—or sever—your fate."
        };
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = "Covenant Codex";
        button2 = _topic switch
        {
            DialogueTopic.Greeting => "Ask: Rarities",
            DialogueTopic.Rarities => "Ask: Angelic Trials",
            _ => "Ask: Rarities"
        };
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (firstButton)
        {
            Main.npcChatText = string.Empty;
            ModContent.GetInstance<PerkSelectionUISystem>().OpenCodexFromNpc(NPC.whoAmI);
            return;
        }

        if (_topic == DialogueTopic.Rarities)
        {
            _topic = DialogueTopic.AngelicTrials;
            Main.npcChatText = BuildAngelicTrialsDialogue();
        }
        else
        {
            _topic = DialogueTopic.Rarities;
            Main.npcChatText = BuildRaritiesDialogue();
        }
    }

    private static string BuildRaritiesDialogue()
    {
        return
            "Six orders govern the Codex:\n" +
            "[c/C62A40:Profane] — raw trade-offs of flesh and steel, stackable up to five ranks.\n" +
            "[c/FFC844:Ascendant] — golden disciplines of rhythm, velocity, and spatial poise.\n" +
            "[c/FF4826:Cataclysmic] — volatile phenomena that scar the battlefield and scorch the unwary.\n" +
            "[c/73E2FF:Angelic] — razor-thin judgment wheels opened only by surviving lethal trials.\n" +
            "[c/EE1240:Diabolical] — ruinous pacts that demand your vision, sanity, or life.\n" +
            "[c/F2722A:Heretic] — forbidden fusions awakened when specific covenants are bound together.";
    }
    

    private static string BuildAngelicTrialsDialogue()
    {
        int totalAngelic = 0;
        int unlockedAngelic = 0;
        IReadOnlyList<PerkDefinition> all = PerkRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Rarity != PerkRarity.Angelic)
                continue;

            totalAngelic++;
            if (all[i].IsUnlocked(Main.LocalPlayer))
                unlockedAngelic++;
        }

        return
            $"Angelic covenants do not answer mere gold ({unlockedAngelic}/{totalAngelic} awakened):\n" +
            "• [c/73E2FF:Saving Grace] — endure a mortal blow from a boss above 35% Life without dying, or conquer a Master/Infernum trial.\n" +
            "• [c/73E2FF:Litany of the Severed Bell] — survive taking massive single-hit burst damage during a boss encounter.\n" +
            "• [c/73E2FF:Concordat of the Pierced Horizon] — land an unbroken precision streak against a boss without taking a single scratch.";
    }

    public override void FindFrame(int frameHeight)
    {
        // Если сидит на стуле
        if (NPC.IsABestiaryIconDummy)
        {
            NPC.frameCounter = 0;
            NPC.frame.Y = 0;
            return;
        }

        // Атака (только когда Town NPC действительно в фазе атаки, а не при ходьбе)
        if (NPC.ai[0] == 1f && NPC.ai[1] > 0f)
        {
            NPC.frameCounter += 0.25;
            int attackFrame = 19 + ((int)NPC.frameCounter % 4);
            NPC.frame.Y = attackFrame * frameHeight;
            return;
        }

        // Разговор (когда открыто окно чата с этим NPC)
        if (Main.LocalPlayer.talkNPC == NPC.whoAmI)
        {
            NPC.frameCounter += 0.12;
            int talkFrame = ((int)NPC.frameCounter % 2) == 0 ? 14 : 15;
            NPC.frame.Y = talkFrame * frameHeight;
            return;
        }

        // В воздухе / прыжок / падение (кадр 1)
        if (NPC.velocity.Y != 0f)
        {
            NPC.frameCounter = 0;
            NPC.frame.Y = 1 * frameHeight;
            return;
        }

        // Ходьба по горизонтали (кадры 2..13 — 12 кадров)
        if (System.Math.Abs(NPC.velocity.X) > 0.15f)
        {
            NPC.frameCounter += System.Math.Abs(NPC.velocity.X) * 0.18f;
            int walkFrame = 2 + ((int)NPC.frameCounter % 12);
            NPC.frame.Y = walkFrame * frameHeight;
            return;
        }

        // Покой / стойка (кадр 0)
        NPC.frameCounter = 0;
        NPC.frame.Y = 0;
    }

    public override void TownNPCAttackStrength(ref int damage, ref float knockback)
    {
        damage = 124;
        knockback = 3.5f;
    }

    public override void TownNPCAttackCooldown(ref int cooldown, ref int randExtraCooldown)
    {
        cooldown = 24;
        randExtraCooldown = 16;
    }

    public override void TownNPCAttackProj(ref int projType, ref int attackDelay)
    {
        projType = ModContent.ProjectileType<global::helluvia01.Content.NPCs.Town.CovenantWitchRitual>();
        attackDelay = 4;
    }

    public override void TownNPCAttackProjSpeed(ref float multiplier, ref float gravityCorrection, ref float randomOffset)
    {
        multiplier = 12f;
        gravityCorrection = 0f;
        randomOffset = 0f;
    }

    public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        // Лёгкая оккультная пульсация у подола ведьмы
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 pos = NPC.Bottom - screenPos + new Vector2(0f, -6f);
        float pulse = 0.85f + 0.15f * System.MathF.Sin(Main.GlobalTimeWrappedHourly * 3.4f);

        spriteBatch.Draw(
            bloom,
            pos,
            null,
            EffectDrawing.Emission(new Color(185, 20, 48), 0.24f),
            0f,
            bloom.Size() * 0.5f,
            new Vector2((44f * pulse) / bloom.Width, (14f * pulse) / bloom.Height),
            SpriteEffects.None,
            0f
        );
    }
}