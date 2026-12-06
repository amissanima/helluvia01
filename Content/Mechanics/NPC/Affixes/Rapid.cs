using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Affixes;

public class Rapid : MonsterAffix
{
    private int _tickCounter;
    private bool _isExtraTick;

    public override Color? TintColor => new Color(255, 195, 80);
    public override int Weight => 85;

    public override void AI(NPC npc)
    {
        if (_isExtraTick)
            return;

        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(8))
        {
            Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Torch, Scale: 1.0f);
            d.velocity *= 0.4f;
            d.noGravity = true;
        }

        _tickCounter++;

        // Каждые 2 тика прокручиваем ИИ моба ещё раз (+50% к скорости таймеров атак/стрельбы/прыжков),
        // но откатываем сдвиг позиции, чтобы ускорялись именно атаки, а не скорость бега (для бега есть Swift).
        if (_tickCounter >= 2)
        {
            _tickCounter = 0;
            Vector2 savedPos = npc.position;

            _isExtraTick = true;
            try
            {
                npc.AI();
            }
            finally
            {
                _isExtraTick = false;
            }

            npc.position = savedPos;
        }
    }
}