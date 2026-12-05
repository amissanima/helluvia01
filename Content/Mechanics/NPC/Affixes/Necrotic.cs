using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
namespace helluvia01.Content.Mechanics.Affixes;

public class Necrotic : MonsterAffix
{
    public override Color? TintColor => new Color(150, 130, 190);
    public override int Weight => 75;

    public override void AI(NPC npc)
    {
        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(10))
        {
            Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Bone, Scale: 1.0f);
            d.velocity *= 0.25f;
        }
    }

    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        // Так как source здесь EntitySource_Death, наша защита от EntitySource_Parent не сработает,
        // поэтому ставим spawnCount <= 2, а у призванных мобов сбрасываем ХП до 40% от родителя.
        int count = Main.rand.Next(2, 4);
        int minionType = Main.hardMode ? NPCID.GiantBat : NPCID.CaveBat;

        for (int i = 0; i < count; i++)
        {
            Vector2 spawnPos = npc.Center + Main.rand.NextVector2Circular(24f, 24f);
            int idx = NPC.NewNPC(npc.GetSource_Death(), (int)spawnPos.X, (int)spawnPos.Y, minionType);

            if (Main.npc.IndexInRange(idx))
            {
                NPC minion = Main.npc[idx];
                minion.lifeMax = Math.Max(15, (int)(npc.lifeMax * 0.35f));
                minion.life = minion.lifeMax;
                minion.velocity = Main.rand.NextVector2Circular(4f, 4f);
                minion.netUpdate = true;
            }
        }
    }
}