using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
namespace helluvia01.Content.Mechanics.Affixes;

public class Voltaic : MonsterAffix
{
    private int _zapCooldown;

    public override Color? TintColor => new Color(90, 210, 255);
    public override int Weight => 80;

    public override void AI(NPC npc)
    {
        if (_zapCooldown > 0)
            _zapCooldown--;

        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(6))
        {
            Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Electric, Scale: 0.95f);
            d.velocity *= 0.6f;
            d.noGravity = true;
        }

        // Раз в 3 секунды бьёт быстрым электрическим разрядом в ближайшего игрока в радиусе 260 пикселей
        if (Main.netMode != NetmodeID.MultiplayerClient && _zapCooldown <= 0)
        {
            npc.TargetClosest();
            Player target = Main.player[npc.target];

            if (target.active && !target.dead && Vector2.Distance(npc.Center, target.Center) < 260f)
            {
                _zapCooldown = 180;
                Vector2 vel = (target.Center - npc.Center).SafeNormalize(Vector2.UnitX) * 11f;
                int dmg = Math.Max(10, (int)(npc.damage * 0.55f));

                int p = Projectile.NewProjectile(
                    npc.GetSource_FromAI(),
                    npc.Center,
                    vel,
                    ProjectileID.MartianTurretBolt,
                    dmg,
                    2f,
                    Main.myPlayer
                );

                if (Main.projectile.IndexInRange(p))
                {
                    Main.projectile[p].hostile = true;
                    Main.projectile[p].friendly = false;
                    Main.projectile[p].netUpdate = true;
                }
            }
        }
    }
}