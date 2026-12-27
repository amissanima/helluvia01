#nullable enable
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Buffs;

/// <summary>
/// Primordial Flame — сквозной масштабируемый дебафф первородного чёрно-багрово-оранжевого пламени
/// (аналог системы TOXYN для огненно-оккультных оружий мода).
/// </summary>
public sealed class PrimordialFlameDebuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.LongerExpertDebuff[Type] = false;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        // Логика стаков, прогрессирующего DPS, среза брони и взрывов обрабатывается в PrimordialFlameGlobalNPC.
    }
}
