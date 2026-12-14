using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
namespace helluvia01.Content.Mechanics.Affixes;

public class Thorns : MonsterAffix
{
    private int _cooldown;

    public override Color? TintColor => new Color(160, 220, 90);

    // Есть таймер _cooldown, поэтому каждому мобу выдаём свой экземпляр

    public override void AI(NPC npc)
    {
        if (_cooldown > 0)
            _cooldown--;

        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(10))
        {
            Dust dust = Dust.NewDustDirect(
                npc.position,
                npc.width,
                npc.height,
                DustID.JungleSpore,
                Scale: 1.0f
            );
            dust.velocity *= 0.2f;
            dust.noGravity = true;
        }
    }

    public override void OnHitByAnything(NPC npc, Player attacker, NPC.HitInfo hit, int damageDone)
    {
        // Защита от спама (например, от быстрого оружия вроде Last Prism или Zenith) — срабатывает раз в 0.5 сек
        if (_cooldown > 0)
            return;

        // Наносим урон только на клиенте самого атакующего игрока (стандарт Terraria для Player.Hurt)
        if (attacker.whoAmI != Main.myPlayer || attacker.immune)
            return;

        // Возвращаем 25% от нанесённого урона, но не больше 40% от базового урона моба (для баланса)
        int maxCap = Math.Max(10, (int)(npc.damage * 0.4f));
        int reflectDamage = Math.Clamp((int)(damageDone * 0.25f), 5, maxCap);

        int hitDirection = attacker.Center.X < npc.Center.X ? -1 : 1;

        attacker.Hurt(
            PlayerDeathReason.ByNPC(npc.whoAmI),
            reflectDamage,
            hitDirection,
            pvp: false,
            quiet: false,
            cooldownCounter: 1
        );

        _cooldown = 30; // 30 тиков = 0.5 секунды
    }
}