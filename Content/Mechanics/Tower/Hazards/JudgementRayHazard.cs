#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Profiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal sealed class JudgementRayHazard
{
    public Vector2 OriginWorld;
    public Vector2 EndWorld;
    public int RemainingTicks;
    public int TelegraphTicks;
    public int FireTicks;
    public float HalfWidthPx;
    public float DamagePercent;
    public Color PrimaryColor;
    public Color AccentColor;
    public Color CoreColor;

    internal static void SpawnLightning(List<JudgementRayHazard> rays, Player focusPlayer, TowerHazardProfile hp)
    {
        // Молниевой разряд по диагонали через позицию игрока
        Vector2 dir = Main.rand.NextVector2Unit();
        rays.Add(new JudgementRayHazard
        {
            OriginWorld = focusPlayer.Center - dir * 1100f,
            EndWorld = focusPlayer.Center + dir * 1100f,
            TelegraphTicks = hp.TelegraphTicks,
            FireTicks = 24,
            RemainingTicks = hp.TelegraphTicks + 24,
            HalfWidthPx = hp.RadiusPx,
            DamagePercent = hp.BaseDamagePercent,
            PrimaryColor = hp.PrimaryColor,
            AccentColor = hp.AccentColor,
            CoreColor = hp.CoreColor
        });
    }

    internal static void Spawn(List<JudgementRayHazard> rays, TowerFloorLayoutData layout, Player focusPlayer, TowerHazardProfile hp)
    {
        bool verticalStrike = Main.rand.NextBool();
        Vector2 origin;
        Vector2 end;

        if (verticalStrike)
        {
            float targetX = focusPlayer.Center.X + Main.rand.NextFloat(-48f, 48f);
            origin = new Vector2(targetX, layout.TileBounds.Top * 16f);
            end = new Vector2(targetX, (layout.WalkableFloorY + 2) * 16f);
        }
        else
        {
            float targetY = focusPlayer.Center.Y + Main.rand.NextFloat(-36f, 36f);
            origin = new Vector2(layout.TileBounds.Left * 16f, targetY);
            end = new Vector2(layout.TileBounds.Right * 16f, targetY);
        }

        rays.Add(new JudgementRayHazard
        {
            OriginWorld = origin,
            EndWorld = end,
            TelegraphTicks = hp.TelegraphTicks,
            FireTicks = 32,
            RemainingTicks = hp.TelegraphTicks + 32,
            HalfWidthPx = hp.RadiusPx,
            DamagePercent = hp.BaseDamagePercent,
            PrimaryColor = hp.PrimaryColor,
            AccentColor = hp.AccentColor,
            CoreColor = hp.CoreColor
        });
    }

    internal static void Update(List<JudgementRayHazard> rays)
    {
        for (int i = rays.Count - 1; i >= 0; i--)
        {
            JudgementRayHazard ray = rays[i];
            ray.RemainingTicks--;

            if (ray.RemainingTicks == ray.FireTicks && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.15f }, Main.LocalPlayer.Center);
            }

            // Активная фаза луча — наносим урон всем на линии огня
            if (ray.RemainingTicks <= ray.FireTicks && ray.RemainingTicks > 0)
            {
                for (int p = 0; p < Main.maxPlayers; p++)
                {
                    Player plr = Main.player[p];
                    if (!plr.active || plr.dead || plr.immune)
                        continue;

                    float hitPoint = 0f;
                    if (Collision.CheckAABBvLineCollision(plr.position, plr.Size, ray.OriginWorld, ray.EndWorld, ray.HalfWidthPx * 1.4f, ref hitPoint))
                    {
                        int dmg = Math.Max(25, (int)(plr.statLifeMax2 * ray.DamagePercent));
                        TowerHazardDamage.Apply(plr, dmg, $"{plr.name} was incinerated by a Seraphic Judgement Beam.");
                    }
                }
            }

            if (ray.RemainingTicks <= 0)
                rays.RemoveAt(i);
        }
    }
}
