using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Affixes;

public class Mirage : MonsterAffix
{
    private int _cooldown;

    public override Color? TintColor => new Color(160, 225, 255);
    public override int Weight => 75;

    public override void AI(NPC npc)
    {
        if (_cooldown > 0)
            _cooldown--;

        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(9))
        {
            Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.SpectreStaff, Scale: 1.1f);
            d.velocity *= 0.3f;
            d.noGravity = true;
        }
    }

    public override void OnHitByAnything(NPC npc, Player attacker, NPC.HitInfo hit, int damageDone)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || _cooldown > 0)
            return;

        _cooldown = 420; // Раз в 7 секунд
        SoundEngine.PlaySound(SoundID.Item8, npc.Center);

        for (int i = 0; i < 2; i++)
        {
            Vector2 spawnPos = npc.Center + new Vector2(i == 0 ? -48f : 48f, -12f);
            if (Collision.SolidCollision(spawnPos - npc.Size * 0.5f, npc.width, npc.height))
                spawnPos = npc.Center;

            int idx = NPC.NewNPC(npc.GetSource_FromAI(), (int)spawnPos.X, (int)spawnPos.Y, npc.type);
            if (Main.npc.IndexInRange(idx))
            {
                NPC decoy = Main.npc[idx];
                decoy.lifeMax = 1;
                decoy.life = 1;
                decoy.damage = 0;       // Иллюзия не наносит контактного урона
                decoy.alpha = 110;      // Полупрозрачный призрачный вид
                decoy.timeLeft = 360;   // Исчезает через 6 секунд
                decoy.velocity = new Vector2(i == 0 ? -3f : 3f, -2f);
                decoy.netUpdate = true;
            }
        }
    }
}