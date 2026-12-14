#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Profiles;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal sealed class GravityWellHazard
{
    public Vector2 WorldCenter;
    public int RemainingTicks;
    public float RadiusPx;
    public float DamagePercent;
    public Color PrimaryColor;
    public Color AccentColor;

    internal static void Spawn(List<GravityWellHazard> wells, Player focusPlayer, TowerHazardProfile hp)
    {
        Vector2 wellPos = focusPlayer.Center + Main.rand.NextVector2CircularEdge(260f, 220f);
        wells.Add(new GravityWellHazard
        {
            WorldCenter = wellPos,
            RemainingTicks = hp.TelegraphTicks,
            RadiusPx = hp.RadiusPx,
            DamagePercent = hp.BaseDamagePercent,
            PrimaryColor = hp.PrimaryColor,
            AccentColor = hp.AccentColor
        });
    }

    internal static void Update(List<GravityWellHazard> wells)
    {
        for (int i = wells.Count - 1; i >= 0; i--)
        {
            GravityWellHazard well = wells[i];
            well.RemainingTicks--;

            for (int p = 0; p < Main.maxPlayers; p++)
            {
                well.Pull(Main.player[p]);
            }

            if (well.RemainingTicks <= 0)
                wells.RemoveAt(i);
        }
    }
    internal void Pull(Player player)
    {
        if (!player.active || player.dead)
            return;

        Vector2 delta = WorldCenter - player.Center;
        float distance = delta.Length();
        if (distance > 12f && distance < RadiusPx)
            player.velocity += Vector2.Normalize(delta) * ((1f - distance / RadiusPx) * 0.55f);
    }
}
