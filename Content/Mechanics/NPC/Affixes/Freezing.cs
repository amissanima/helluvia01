using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
namespace helluvia01.Content.Mechanics.Affixes;


public class Freezing : MonsterAffix
{
    public override Color? TintColor => new Color(100, 190, 255);

    public override void AI(NPC npc)
    {
        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(5))
        {
            Dust dust = Dust.NewDustDirect(
                npc.position,
                npc.width,
                npc.height,
                DustID.IceTorch,
                Scale: 1.3f
            );
            dust.velocity *= 0.3f;
            dust.noGravity = true;
        }
    }

    public override void OnPlayerHit(NPC npc, Player target, Player.HurtInfo hurtInfo)
    {
        // Наложение баффов в Terraria безопасно на клиенте локального игрока,
        // так как OnHitPlayer срабатывает для атакуемого клиента и синхронизируется автоматически
        target.AddBuff(BuffID.Chilled, 300); // 5 секунд замедления (300 тиков)

        // С шансом 20% замораживает на 1.5 секунды
        if (Main.rand.NextBool(5))
        {
            target.AddBuff(BuffID.Frozen, 90);
            SoundEngine.PlaySound(SoundID.Item28, target.Center);
        }
    }
}