#nullable enable
using helluvia01.Content.Mechanics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Buffs;

/// <summary>
/// Дебафф TOXYN — накапливаемое био-токсичное разложение, скейлящееся по ходу всей прогрессии
/// (Vanilla + Calamity/Infernum + Ragnarok) и разгоняемое будущими аксессуарами, бронёй и перками.
/// </summary>
public sealed class ToxynDebuff : ModBuff
{
    public override string Texture => "helluvia01/Content/Buffs/ToxynDebuff";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.LongerExpertDebuff[Type] = true;
    }

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
    {
        buffName = "TOXYN";
        tip = "Corroded by compounding bio-toxic venom that scales with progression and TOXYN potency.";
        rare = ItemRarityID.Lime;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        if (npc.TryGetGlobalNPC(out ToxynGlobalNPC g))
            g.HasToxyn = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetModPlayer<ToxynPlayer>().AfflictedByToxyn = true;
    }
}
