using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
namespace helluvia01.Content.Mechanics.Affixes;
public class Venomous : MonsterAffix
{
    private int _cloudTimer;

    public override Color? TintColor => new Color(130, 220, 90);
    public override int Weight => 90;

    public override void AI(NPC npc)
    {
        _cloudTimer++;

        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(7))
        {
            Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.GreenFairy, Scale: 1.0f);
            d.velocity *= 0.3f;
            d.noGravity = true;
        }

        // Каждые 2.5 секунды выпускает висящее в воздухе споровое облако (на сервере)
        if (Main.netMode != NetmodeID.MultiplayerClient && _cloudTimer >= 150)
        {
            _cloudTimer = 0;
            int dmg = Math.Max(8, (int)(npc.damage * 0.45f));
            int p = Projectile.NewProjectile(
                npc.GetSource_FromAI(),
                npc.Center,
                Main.rand.NextVector2Circular(1.2f, 1.2f),
                ProjectileID.SporeCloud,
                dmg,
                0f,
                Main.myPlayer
            );

            if (Main.projectile.IndexInRange(p))
            {
                Main.projectile[p].hostile = true;
                Main.projectile[p].friendly = false;
                Main.projectile[p].timeLeft = 180;
                Main.projectile[p].netUpdate = true;
            }
        }
    }

    public override void OnPlayerHit(NPC npc, Player target, Player.HurtInfo hurtInfo)
    {
        target.AddBuff(BuffID.Poisoned, 360); // 6 секунд отравления
    }
}