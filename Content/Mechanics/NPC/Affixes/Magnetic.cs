using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
namespace helluvia01.Content.Mechanics.Affixes;

public class Magnetic : MonsterAffix
{
    private int _pulseTimer;

    public override Color? TintColor => new Color(110, 160, 255);
    public override int Weight => 85;

    public override void AI(NPC npc)
    {
        _pulseTimer++;

        // Каждые 3 секунды (180 тиков) даёт магнитный импульс на 40 тиков
        bool isPulling = (_pulseTimer % 180) > 140;

        if (!isPulling)
            return;

        // Визуальное кольцо притяжения на клиентах
        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(2))
        {
            Vector2 offset = Main.rand.NextVector2CircularEdge(90f, 90f);
            Dust d = Dust.NewDustPerfect(npc.Center + offset, DustID.Electric, -offset * 0.08f, Scale: 0.9f);
            d.noGravity = true;
        }

        // Притягиваем локального игрока на его клиенте (чтобы не конфликтовать с сетевой физикой игрока)
        if (Main.netMode != NetmodeID.Server)
        {
            Player localPlayer = Main.LocalPlayer;
            if (localPlayer.active && !localPlayer.dead)
            {
                Vector2 toNpc = npc.Center - localPlayer.Center;
                float dist = toNpc.Length();
                if (dist > 30f && dist < 380f)
                {
                    toNpc.Normalize();
                    localPlayer.velocity += toNpc * 0.65f;
                }
            }
        }
    }
}