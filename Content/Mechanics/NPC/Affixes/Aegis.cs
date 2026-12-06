using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
namespace helluvia01.Content.Mechanics.Affixes;
public class Aegis : MonsterAffix
{
    private int _cycleTimer;
    private bool _shieldActive;

    public override Color? TintColor => new Color(255, 215, 90);
    public override int Weight => 80;

    public override void AI(NPC npc)
    {
        _cycleTimer++;
        // 4 секунды щит активен, 4 секунды перезаряжается
        bool shouldBeActive = (_cycleTimer % 480) < 240;

        if (shouldBeActive && !_shieldActive)
        {
            _shieldActive = true;
            npc.defense += 35;
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item29, npc.Center);
        }
        else if (!shouldBeActive && _shieldActive)
        {
            _shieldActive = false;
            npc.defense = Math.Max(0, npc.defense - 25);
        }

        // Пока щит активен — вокруг моба вращаются золотые искры
        if (_shieldActive && Main.netMode != NetmodeID.Server && Main.rand.NextBool(3))
        {
            Vector2 pos = npc.Center + Main.rand.NextVector2CircularEdge(npc.width * 0.7f, npc.height * 0.7f);
            Dust d = Dust.NewDustPerfect(pos, DustID.GoldFlame, Vector2.Zero, Scale: 1.2f);
            d.noGravity = true;
        }
    }
}