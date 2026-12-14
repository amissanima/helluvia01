using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
namespace helluvia01.Content.Mechanics.Affixes;

public class Swift : MonsterAffix
{
    public override Color? TintColor => new Color(120, 230, 255);

    public override void AI(NPC npc)
    {
        // Аккуратно добавляем дополнительное смещение по горизонтали, не ломая физику ИИ
        if (Math.Abs(npc.velocity.X) > 0.5f)
        {
            // Проверяем, не упрётся ли моб в стену при ускорении (+45% к скорости)
            float extraStepX = npc.velocity.X * 0.45f;
            Vector2 nextPos = npc.position + new Vector2(extraStepX, 0f);

            if (!Collision.SolidCollision(nextPos, npc.width, npc.height))
            {
                npc.position.X = nextPos.X;
            }
        }

        // Визуальный шлейф ветра / скорости
        if (Main.netMode != NetmodeID.Server && npc.velocity.LengthSquared() > 2f && Main.rand.NextBool(3))
        {
            Dust dust = Dust.NewDustDirect(
                npc.position,
                npc.width,
                npc.height,
                DustID.Cloud,
                -npc.velocity.X * 0.3f,
                -npc.velocity.Y * 0.3f,
                Alpha: 120,
                Scale: 1.1f
            );
            dust.noGravity = true;
        }
    }
}