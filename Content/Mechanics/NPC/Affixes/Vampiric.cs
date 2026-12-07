using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
namespace helluvia01.Content.Mechanics.Affixes;

public class Vampiric : MonsterAffix
{
    public override Color? TintColor => new Color(220, 60, 90);

    public override void AI(NPC npc)
    {
        // Визуал спавним только на клиентах (на выделенном сервере рендера нет)
        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(8))
        {
            Dust dust = Dust.NewDustDirect(
                npc.position,
                npc.width,
                npc.height,
                DustID.Blood,
                Scale: 1.2f
            );
            dust.velocity *= 0.4f;
            dust.noGravity = true;
        }
    }

    public override void OnPlayerHit(NPC npc, Player target, Player.HurtInfo hurtInfo)
    {
        // Лечение и сетевую синхронизацию делает только сервер (или синглплеер)
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (npc.life >= npc.lifeMax)
            return;

        // Восстанавливает 200% от нанесённого игроку урона (минимум 15 ХП)
        int healAmount = Math.Max(15, hurtInfo.Damage * 3);
        healAmount = Math.Min(healAmount, npc.lifeMax - npc.life);

        if (healAmount > 0)
        {
            npc.life += healAmount;
            npc.HealEffect(healAmount, broadcast: true); // Показывает зелёные цифры всем игрокам
            npc.netUpdate = true;
        }
    }
}