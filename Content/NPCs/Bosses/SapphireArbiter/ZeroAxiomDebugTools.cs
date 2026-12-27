#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.NPCs.Bosses.SapphireArbiter.Attacks;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter;

public sealed class ZeroAxiomSummonItem : ModItem
{
    public override string Texture => "Terraria/Images/Item_" + ItemID.ManaCrystal;

    public override LocalizedText DisplayName =>
        Language.GetOrRegister("Mods.helluvia01.Items.ZeroAxiomSummonItem.DisplayName", () => "Theorem Key (Zero Axiom)");

    public override LocalizedText Tooltip =>
        Language.GetOrRegister("Mods.helluvia01.Items.ZeroAxiomSummonItem.Tooltip",
            () => "Summons The Zero Axiom\nNot consumable");

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 24;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 30;
        Item.useAnimation = 30;
        Item.rare = ItemRarityID.Cyan;
        Item.consumable = false;
    }

    public override bool CanUseItem(Player player) =>
        !NPC.AnyNPCs(ModContent.NPCType<SapphireArbiterBoss>());

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.25f }, player.Center);
            int type = ModContent.NPCType<SapphireArbiterBoss>();

            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.NewNPC(player.GetSource_ItemUse(Item), (int)player.Center.X, (int)player.Center.Y - 240, type);
            else
                NetMessage.SendData(MessageID.SpawnBossUseLicenseStartEvent, number: player.whoAmI, number2: type);
        }
        return true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.FallenStar, 1)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}

/// <summary>
/// Чат-команда для тестирования всех фаз, перехода и 3D-атак Фазы 2:
/// /zeroaxiom            — спавн (Фаза 1, Атака 1) или деспавн
/// /zeroaxiom 1..8       — Фаза 1, Атаки 1..8
/// /zeroaxiom t | t1..t4 — Переходная атака в Фазу 2 (Акты 1..4)
/// /zeroaxiom p2         — Фаза 2 (Color Swap!), Атака 1 (3D-решётка + 90° параболы + 3D Z-туннель)
/// /zeroaxiom p2 1..5    — Фаза 2, Атака 1..5 (4 = Orbital Bloom, 5 = Crosswave Arch!)
/// </summary>
public sealed class ZeroAxiomDebugCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "zeroaxiom";
    public override string Usage => "/zeroaxiom [1..8 | t | t1..t4 | p2 [1..5]]";
    public override string Description => "Spawns or despawns The Zero Axiom (Phase 1 attacks 1-8, transition t/t1-t4, Phase 2 3D attacks p2 1-3).";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        int type = ModContent.NPCType<SapphireArbiterBoss>();

        int attackIdx = -1;
        int phaseNum = -1;
        bool startTransition = false;
        int transitionAct = 1;
        bool hasArgs = false;

        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i].Trim().ToLowerInvariant();
            if (int.TryParse(a, out int num) && num is >= 1 and <= 8)
            {
                attackIdx = num - 1;
                hasArgs = true;
            }
            else if (a is "p1" or "p2" or "p3")
            {
                phaseNum = a[1] - '0';
                hasArgs = true;
            }
            else if (a is "2-1" or "2-2" or "2-3" or "2-4" or "2-5")
            {
                phaseNum = 2;
                attackIdx = (a[2] - '0') - 1;
                hasArgs = true;
            }
            else if (a is "t" or "transition")
            {
                startTransition = true;
                transitionAct = 1;
                hasArgs = true;
            }
            else if (a is "t1" or "t2" or "t3" or "t4")
            {
                startTransition = true;
                transitionAct = a[1] - '0';
                hasArgs = true;
            }
        }

        bool removedAny = false;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.type == type)
            {
                n.active = false;
                removedAny = true;
            }
        }

        if (removedAny && !hasArgs)
        {
            caller.Reply("The Zero Axiom despawned.", new Color(255, 130, 160));
            return;
        }

        SapphireArbiterBoss.PendingDebugAttackIndex = attackIdx;
        SapphireArbiterBoss.PendingDebugPhase = phaseNum;
        SapphireArbiterBoss.PendingDebugStartPhase2Transition = startTransition;
        Phase2TransitionAttack.PendingStartAct = transitionAct;

        Player p = caller.Player;
        NPC.NewNPC(p.GetSource_FromThis(), (int)p.Center.X, (int)p.Center.Y - 240, type);

        if (startTransition)
        {
            caller.Reply($"The Zero Axiom summoned (Phase 2 Transition — Act {transitionAct}).", new Color(228, 178, 255));
        }
        else if (phaseNum >= 2)
        {
            int p2Atk = (attackIdx >= 0 ? (attackIdx % 5) : 0) + 1;
            caller.Reply($"The Zero Axiom summoned (Phase {phaseNum} 3D — Attack {p2Atk}).", new Color(86, 224, 255));
        }
        else
        {
            string atkLabel = attackIdx >= 0 ? $"Attack {attackIdx + 1}" : "Attack 1";
            caller.Reply($"The Zero Axiom summoned (Phase 1, {atkLabel}).", new Color(255, 220, 110));
        }
    }
}
