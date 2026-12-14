using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
namespace helluvia01.Content.Mechanics.Affixes;

public class Blinking : MonsterAffix
{
    private int _teleportCooldown;

    public override Color? TintColor => new Color(200, 110, 255);
    public override int Weight => 80;

    public override void AI(NPC npc)
    {
        if (_teleportCooldown > 0)
            _teleportCooldown--;

        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(12))
        {
            Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Shadowflame, Scale: 1.1f);
            d.velocity *= 0.3f;
            d.noGravity = true;
        }
    }

    public override void OnHitByAnything(NPC npc, Player attacker, NPC.HitInfo hit, int damageDone)
    {
        // Телепортацию рассчитывает и синхронизирует только сервер
        if (Main.netMode == NetmodeID.MultiplayerClient || _teleportCooldown > 0 || !attacker.active || attacker.dead)
            return;

        // Пробуем найти свободную точку позади игрока (в 120-180 пикселях)
        int behindDir = -attacker.direction;
        Vector2 targetCenter = attacker.Center + new Vector2(behindDir * Main.rand.Next(120, 180), -20f);
        Vector2 topLeft = targetCenter - new Vector2(npc.width * 0.5f, npc.height * 0.5f);

        if (!Collision.SolidCollision(topLeft, npc.width, npc.height))
        {
            // Эффект исчезновения в старой точке (отправляем через netUpdate)
            npc.Teleport(topLeft, TeleportationStyleID.RodOfDiscord);
            npc.velocity = Vector2.Zero;
            _teleportCooldown = 180; // Раз в 3 секунды
            npc.netUpdate = true;
        }
    }
}