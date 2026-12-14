using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Affixes;

public class Splitter : MonsterAffix
{
    public override Color? TintColor => new Color(120, 255, 170);
    public override int Weight => 70;

    public override void AI(NPC npc)
    {
        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(10))
        {
            Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.SlimeBunny, Scale: 1.1f);
            d.velocity *= 0.25f;
            d.noGravity = true;
        }
    }

    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        SoundEngine.PlaySound(SoundID.NPCDeath1, npc.Center);

        for (int i = 0; i < 2; i++)
        {
            Vector2 offset = new Vector2(i == 0 ? -16f : 16f, -8f);
            int idx = NPC.NewNPC(npc.GetSource_Death(), (int)(npc.Center.X + offset.X), (int)(npc.Center.Y + offset.Y), npc.type);

            if (Main.npc.IndexInRange(idx))
            {
                NPC clone = Main.npc[idx];
                clone.scale *= 0.7f;
                clone.width = Math.Max(12, (int)(clone.width * 0.7f));
                clone.height = Math.Max(12, (int)(clone.height * 0.7f));
                clone.lifeMax = Math.Max(10, (int)(npc.lifeMax * 0.45f));
                clone.life = clone.lifeMax;
                clone.damage = Math.Max(5, (int)(npc.damage * 0.65f));
                clone.velocity = new Vector2((i == 0 ? -3.5f : 3.5f), -3f);
                clone.netUpdate = true;
            }
        }
    }
}