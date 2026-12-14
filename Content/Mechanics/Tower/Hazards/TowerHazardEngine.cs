#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal sealed class TowerHazardState
{
    internal readonly List<TowerHazardProfile> Profiles = new();
    internal readonly List<DetonatingSealHazard> Seals = new();
    internal readonly List<PhantomBladeHazard> Blades = new();
    internal readonly List<JudgementRayHazard> Rays = new();
    internal readonly List<GravityWellHazard> Wells = new();
    internal bool Dirty;
    internal int Ticks;
    internal float FogIntensity;
    internal string FogTierName = string.Empty;
    internal Color FogPrimaryColor = new(175, 16, 42);

    internal void Reset()
    {
        Profiles.Clear();
        Seals.Clear();
        Blades.Clear();
        Rays.Clear();
        Wells.Clear();
        Ticks = 0;
        Dirty = false;
        FogIntensity = 0f;
        FogTierName = string.Empty;
    }
}

public static class TowerHazardEngine
{
    private static TowerHazardState Current => TowerRunSystem.Run.Floor.Hazards;

    public static IReadOnlyList<TowerHazardProfile> ActiveProfiles => Current.Profiles;
    public static float ActiveFogIntensity => Current.FogIntensity;
    public static string ActiveFogTierName => Current.FogTierName;

    public static void Reset() => Current.Reset();

    public static void InitializeForFloor(TowerFloorProfile floorProfile, UnifiedRandom rng)
    {
        Reset();
        var state = Current;

        HashSet<string> addedIds = new(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < floorProfile.GuaranteedHazardIds.Count; i++)
        {
            string id = floorProfile.GuaranteedHazardIds[i];
            if (addedIds.Add(id) && TowerHazardRegistry.TryGet(id, out var hp) && hp != null)
                state.Profiles.Add(hp);
        }

        if (floorProfile.RandomHazardPool.Count > 0 && floorProfile.RandomHazardCount > 0)
        {
            List<string> candidates = new(floorProfile.RandomHazardPool);
            int picks = Math.Min(floorProfile.RandomHazardCount, candidates.Count);
            for (int p = 0; p < picks; p++)
            {
                int idx = rng.Next(candidates.Count);
                string pickedId = candidates[idx];
                candidates.RemoveAt(idx);

                if (addedIds.Add(pickedId) && TowerHazardRegistry.TryGet(pickedId, out var hp) && hp != null)
                    state.Profiles.Add(hp);
            }
        }

        // Инициализируем постоянные эффекты (например, случайную силу багрового тумана)
        for (int i = 0; i < state.Profiles.Count; i++)
        {
            TowerHazardProfile hp = state.Profiles[i];
            if (hp.Mechanic == TowerHazardMechanicType.VolumetricCrimsonFog)
            {
                int tierRoll = hp.RandomizeFogTier ? rng.Next(3) : 0; // 0 = Слабый, 1 = Средний, 2 = Сильный
                if (tierRoll == 0)
                {
                    state.FogIntensity = hp.MinFogIntensity;
                    state.FogTierName = "WEAK FOG";
                }
                else if (tierRoll == 1)
                {
                    state.FogIntensity = MathHelper.Lerp(hp.MinFogIntensity, hp.MaxFogIntensity, 0.5f);
                    state.FogTierName = "DENSE FOG";
                }
                else
                {
                    state.FogIntensity = hp.MaxFogIntensity;
                    state.FogTierName = "ABYSSAL FOG";
                }
                state.FogPrimaryColor = hp.PrimaryColor;
            }
        }
    }

    public static void UpdateHazards(TowerFloorLayoutData layout, Player focusPlayer)
    {
        var state = Current;
        if (Main.netMode == NetmodeID.MultiplayerClient || state.Profiles.Count == 0)
            return;

        int seals = state.Seals.Count;
        int rays = state.Rays.Count;
        int wells = state.Wells.Count;
        int blades = state.Blades.Count;
        state.Ticks++;

        for (int i = 0; i < state.Profiles.Count; i++)
        {
            TowerHazardProfile hp = state.Profiles[i];
            if (hp.TriggerIntervalTicks <= 0)
                continue;
            switch (hp.Mechanic)
            {
                case TowerHazardMechanicType.DetonatingHexSeal:
                    if (state.Ticks % hp.TriggerIntervalTicks == 60 && state.Seals.Count < hp.MaxActiveInstances)
                        DetonatingSealHazard.Spawn(state.Seals, focusPlayer, hp);
                    break;
                case TowerHazardMechanicType.PhantomCirclingBlades:
                    PhantomBladeHazard.Spawn(state.Blades, focusPlayer, hp);
                    break;
                case TowerHazardMechanicType.VolumetricJudgementRays:
                    if (state.Ticks % hp.TriggerIntervalTicks == 90 && state.Rays.Count < hp.MaxActiveInstances)
                        JudgementRayHazard.Spawn(state.Rays, layout, focusPlayer, hp);
                    break;
                case TowerHazardMechanicType.AbyssalGravityWell:
                    if (state.Ticks % hp.TriggerIntervalTicks == 80 && state.Wells.Count < hp.MaxActiveInstances)
                        GravityWellHazard.Spawn(state.Wells, focusPlayer, hp);
                    break;
                case TowerHazardMechanicType.SpireLightningStorm:
                    if (state.Ticks % hp.TriggerIntervalTicks == 110 && state.Rays.Count < hp.MaxActiveInstances)
                        JudgementRayHazard.SpawnLightning(state.Rays, focusPlayer, hp);
                    break;
            }
        }

        DetonatingSealHazard.Update(state.Seals);
        PhantomBladeHazard.Update(state.Blades, focusPlayer);
        JudgementRayHazard.Update(state.Rays);
        GravityWellHazard.Update(state.Wells);
        state.Dirty |= seals != state.Seals.Count || rays != state.Rays.Count ||
            wells != state.Wells.Count || blades != state.Blades.Count;
    }

    internal static void UpdateClientVisuals(TowerHazardState state)
    {
        foreach (var seal in state.Seals)
            seal.RemainingTicks = Math.Max(0, seal.RemainingTicks - 1);
        foreach (var ray in state.Rays)
            ray.RemainingTicks = Math.Max(0, ray.RemainingTicks - 1);
        foreach (var blade in state.Blades)
        {
            if (blade.State == BladePhase.Dash && blade.StateTimer-- > 0)
                blade.WorldPos += blade.Velocity;
        }
        foreach (var well in state.Wells)
        {
            if (well.RemainingTicks-- > 0)
                well.Pull(Main.LocalPlayer);
        }
    }

    public static void DrawHazards(SpriteBatch sb) => TowerHazardRenderer.Draw(sb, Current);
}
