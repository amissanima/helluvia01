using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Affixes;
public class Giant : MonsterAffix
{
    public override Color? TintColor => new Color(180, 255, 180);

    // Полей состояния нет — NewInstance() не переопределяем
    public override void OnSpawn(NPC npc)
    {
        // Серверные характеристики (клиент получит их стандартным пакетом SyncNPC)
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            npc.lifeMax = (int)(npc.lifeMax * 1.5f);
            npc.life = npc.lifeMax;
            npc.knockBackResist *= 0.5f;
        }

        // Визуал и хитбокс меняем на обеих сторонах, сохраняя позицию ног на полу
        Vector2 oldBottom = npc.Bottom;
        npc.scale *= 1.35f;
        npc.width = (int)(npc.width * 1.35f);
        npc.height = (int)(npc.height * 1.35f);
        npc.Bottom = oldBottom;
    }
}
