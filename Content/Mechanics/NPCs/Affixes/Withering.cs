using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Affixes;

public class Withering : MonsterAffix
{
    public override Color? TintColor => new Color(165, 95, 220);
    public override int Weight => 80;

    public override void AI(NPC npc)
    {
        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(7))
        {
            Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Corruption, Scale: 1.1f);
            d.velocity *= 0.3f;
            d.noGravity = true;
        }
    }

    public override void OnPlayerHit(NPC npc, Player target, Player.HurtInfo hurtInfo)
    {
        // Накладывает Слабость и Проклятие/Тьму
        target.AddBuff(BuffID.Weak, 480);      // 8 секунд
        target.AddBuff(BuffID.Darkness, 300);  // 5 секунд

        // Выжигает до 40 единиц маны у локального игрока
        if (target.whoAmI == Main.myPlayer && target.statMana > 0)
        {
            int drained = Math.Min(40, target.statMana);
            target.statMana -= drained;
            target.manaRegenDelay = (int)target.maxRegenDelay;
        }
    }
}