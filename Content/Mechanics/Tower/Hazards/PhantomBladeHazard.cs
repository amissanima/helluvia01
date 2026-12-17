#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Profiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal enum BladePhase { Orbit, Aim, Dash }

internal sealed class PhantomBladeHazard
{
    public Vector2 WorldPos;
    public Vector2 Velocity;
    public float OrbitAngle;
    public float BladeRotation;
    public BladePhase State;
    public int StateTimer;
    public int TelegraphTicks;
    public float RadiusPx;
    public Vector2 DashDir;
    public float DamagePercent;
    public Color PrimaryColor;
    public Color AccentColor;
    public Color CoreColor;

    internal static void Spawn(List<PhantomBladeHazard> blades, Player focusPlayer, TowerHazardProfile hp)
    {
        while (blades.Count < hp.MaxActiveInstances)
        {
            float startAngle = (blades.Count / (float)Math.Max(1, hp.MaxActiveInstances)) * MathHelper.TwoPi;
            blades.Add(new PhantomBladeHazard
            {
                WorldPos = focusPlayer.Center + startAngle.ToRotationVector2() * 340f,
                OrbitAngle = startAngle,
                State = BladePhase.Orbit,
                TelegraphTicks = hp.TelegraphTicks,
                RadiusPx = hp.RadiusPx,
                StateTimer = 90 + blades.Count * 35,
                DamagePercent = hp.BaseDamagePercent,
                PrimaryColor = hp.PrimaryColor,
                AccentColor = hp.AccentColor,
                CoreColor = hp.CoreColor
            });
        }
    }

    internal static void Update(List<PhantomBladeHazard> blades, Player focusPlayer)
    {
        for (int i = 0; i < blades.Count; i++)
        {
            PhantomBladeHazard blade = blades[i];
            blade.StateTimer--;

            if (blade.State == BladePhase.Orbit)
            {
                // Орбитальное патрулирование вокруг игрока по этажу
                blade.OrbitAngle += 0.032f;
                blade.BladeRotation += 0.24f;
                Vector2 desired = focusPlayer.Center + new Vector2(
                    MathF.Cos(blade.OrbitAngle + i) * 320f,
                    MathF.Sin(blade.OrbitAngle * 1.3f + i) * 220f
                );
                blade.WorldPos = Vector2.Lerp(blade.WorldPos, desired, 0.06f);

                if (blade.StateTimer <= 0)
                {
                    blade.State = BladePhase.Aim;
                    blade.StateTimer = blade.TelegraphTicks;
                    blade.DashDir = Vector2.Normalize(focusPlayer.Center - blade.WorldPos + Vector2.UnitY * 0.001f);
                }
            }
            else if (blade.State == BladePhase.Aim)
            {
                // Фаза прицеливания прямо в игрока
                blade.DashDir = Vector2.Normalize(focusPlayer.Center - blade.WorldPos + Vector2.UnitY * 0.001f);
                blade.BladeRotation = blade.DashDir.ToRotation();

                if (blade.StateTimer <= 0)
                {
                    blade.State = BladePhase.Dash;
                    blade.StateTimer = 42;
                    blade.Velocity = blade.DashDir * 21f;
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.2f }, blade.WorldPos);
                }
            }
            else
            {
                // Скоростной выпад сквозь игрока
                blade.WorldPos += blade.Velocity;
                blade.BladeRotation = blade.Velocity.ToRotation();

                for (int p = 0; p < Main.maxPlayers; p++)
                {
                    Player plr = Main.player[p];
                    if (!plr.active || plr.dead || plr.immune)
                        continue;

                    if (Vector2.DistanceSquared(plr.Center, blade.WorldPos) <= blade.RadiusPx * blade.RadiusPx)
                    {
                        int dmg = Math.Max(20, (int)(plr.statLifeMax2 * blade.DamagePercent));
                        TowerHazardDamage.Apply(plr, dmg, $"{plr.name} was skewered by a Phantom Spire Blade.");
                    }
                }

                if (blade.StateTimer <= 0)
                {
                    blade.State = BladePhase.Orbit;
                    blade.StateTimer = 140 + Main.rand.Next(60);
                }
            }
        }
    }
}
