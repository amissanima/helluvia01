using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Affixes;

public class Berserk : MonsterAffix
{
    private int _baseDamage = -1;

    public override Color? TintColor => new Color(255, 70, 70);
    public override int Weight => 85;

    public override void OnSpawn(NPC npc)
    {
        _baseDamage = npc.damage;
    }

    public override void AI(NPC npc)
    {
        if (_baseDamage < 0)
            _baseDamage = npc.damage;

        float missingHpRatio = 1f - MathHelper.Clamp((float)npc.life / Math.Max(1, npc.lifeMax), 0f, 1f);

        // При 1% ХП урон вырастает на +80%, а скорость движения на +50%
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            npc.damage = (int)(_baseDamage * (1f + missingHpRatio * 0.8f));
        }

        if (missingHpRatio > 0.1f && Math.Abs(npc.velocity.X) > 0.3f)
        {
            Vector2 nextPos = npc.position + new Vector2(npc.velocity.X * (missingHpRatio * 0.5f), 0f);
            if (!Collision.SolidCollision(nextPos, npc.width, npc.height))
                npc.position.X = nextPos.X;
        }

        // Чем ниже ХП, тем чаще летят красные искры ярости
        if (Main.netMode != NetmodeID.Server && missingHpRatio > 0.25f && Main.rand.NextFloat() < missingHpRatio * 0.5f)
        {
            Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.LifeDrain, Scale: 1.2f);
            d.velocity = new Vector2(0f, -1.5f);
            d.noGravity = true;
        }
    }
}