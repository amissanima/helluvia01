#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal sealed class DetonatingSealHazard
{
    public Vector2 WorldCenter;
    public int RemainingTicks;
    public int MaxTicks;
    public float RadiusPx;
    public float DamagePercent;
    public Color PrimaryColor;
    public Color AccentColor;
    public Color CoreColor;

    internal static void Spawn(List<DetonatingSealHazard> seals, Player focusPlayer, TowerHazardProfile hp)
    {
        Vector2 spawnPos = focusPlayer.Center + Main.rand.NextVector2Circular(150f, 110f);
        seals.Add(new DetonatingSealHazard
        {
            WorldCenter = spawnPos,
            RemainingTicks = hp.TelegraphTicks,
            MaxTicks = hp.TelegraphTicks,
            RadiusPx = hp.RadiusPx,
            DamagePercent = hp.BaseDamagePercent,
            PrimaryColor = hp.PrimaryColor,
            AccentColor = hp.AccentColor,
            CoreColor = hp.CoreColor
        });
    }

    internal static void Update(List<DetonatingSealHazard> seals)
    {
        for (int i = seals.Count - 1; i >= 0; i--)
        {
            DetonatingSealHazard seal = seals[i];
            seal.RemainingTicks--;

            if (seal.RemainingTicks <= 0)
            {
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f }, seal.WorldCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(seal.WorldCenter, 28, 10f, 22f, seal.PrimaryColor, seal.CoreColor);
                    ScreenPostProcessSystem.TriggerPixelSort(seal.WorldCenter, strength: 0.55f);
                }

                for (int p = 0; p < Main.maxPlayers; p++)
                {
                    Player plr = Main.player[p];
                    if (!plr.active || plr.dead || plr.immune)
                        continue;

                    if (Vector2.DistanceSquared(plr.Center, seal.WorldCenter) <= seal.RadiusPx * seal.RadiusPx)
                    {
                        int dmg = Math.Max(25, (int)(plr.statLifeMax2 * seal.DamagePercent));
                        TowerHazardDamage.Apply(plr, dmg, $"{plr.name} was obliterated by a Spire Hex Seal.");
                    }
                }

                seals.RemoveAt(i);
            }
        }
    }
}
