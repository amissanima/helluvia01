using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Affixes;

public class Molten : MonsterAffix
{
    private int _trailTimer;

    public override Color? TintColor => new Color(255, 135, 45);
    public override int Weight => 85;

    public override void AI(NPC npc)
    {
        _trailTimer++;

        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(4))
        {
            Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Flare, Scale: 1.3f);
            d.velocity *= 0.4f;
            d.noGravity = true;
        }

        // Раз в секунду оставляет под собой огненный снаряд-ловушку (Коктейль Молотова / греческий огонь)
        if (Main.netMode != NetmodeID.MultiplayerClient && _trailTimer >= 60)
        {
            _trailTimer = 0;
            int dmg = Math.Max(8, (int)(npc.damage * 0.45f));
            int p = Projectile.NewProjectile(
                npc.GetSource_FromAI(),
                npc.Bottom - new Vector2(0f, 8f),
                new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), -1.5f),
                ProjectileID.GreekFire1,
                dmg,
                1f,
                Main.myPlayer
            );

            if (Main.projectile.IndexInRange(p))
            {
                Main.projectile[p].hostile = true;
                Main.projectile[p].friendly = false;
                Main.projectile[p].timeLeft = 150;
                Main.projectile[p].netUpdate = true;
            }
        }
    }

    public override void OnPlayerHit(NPC npc, Player target, Player.HurtInfo hurtInfo)
    {
        target.AddBuff(BuffID.OnFire, 300); // 5 секунд горения
    }
}