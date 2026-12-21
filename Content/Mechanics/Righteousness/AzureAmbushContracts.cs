#nullable enable
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Righteousness;

public enum AzureAmbushState : byte
{
    Inactive = 0,
    Opening = 1,
    Combat = 2,
    Victory = 3,
    Failed = 4
}

public static class AzureAmbushConfig
{
    public const int TriggerCheckIntervalTicks = 300;
    public const int PostAmbushCooldownTicks = 12 * 60 * 60;
    public const int WorldJoinGraceTicks = 3 * 60 * 60;

    public const float ApostateTriggerChancePerCheck = 0.012f;
    public const float AnathemaTriggerChancePerCheck = 0.028f;

    public const int OpeningDurationTicks = 90;
    public const int VictoryDurationTicks = 180;
    public const int FailedDurationTicks = 75;

    public const int ArenaWidthPx = 1480;
    public const int ArenaHeightPx = 860;
    public const int ArenaPaddingPx = 24;

    public const float MaxSolidTileDensity = 0.26f;

    public const float MinCorruptionDamageScale = 1.00f;
    public const float MaxCorruptionDamageScale = 1.55f;

    /// <summary>Целевой зум камеры во время Рёва Azure Bulwark (125%).</summary>
    public const float RoarFocusZoomMultiplier = 1.25f;
}

public interface IAzurePunisherNPC
{
    float SpawnWeight => 1f;
    AlignmentPhase MinCorruptionToAppear => AlignmentPhase.Apostate;
    void OnSpawnedFromAzurePortal(Player target, float corruptionRatio) { }
}

public static class AzurePunisherRegistry
{
    private static readonly List<int> RegisteredNpcTypes = new();

    public static void Register(int npcType)
    {
        if (npcType > 0 && !RegisteredNpcTypes.Contains(npcType))
            RegisteredNpcTypes.Add(npcType);
    }

    public static void Clear() => RegisteredNpcTypes.Clear();

    public static int PickPunisherNpcType(AlignmentPhase targetPhase)
    {
        if (RegisteredNpcTypes.Count > 0)
        {
            var eligible = new List<(int Type, float Weight)>(RegisteredNpcTypes.Count);
            float totalWeight = 0f;

            for (int i = 0; i < RegisteredNpcTypes.Count; i++)
            {
                int type = RegisteredNpcTypes[i];
                if (ContentSamples.NpcsByNetId.TryGetValue(type, out NPC? sample) &&
                    sample.ModNPC is IAzurePunisherNPC punisher)
                {
                    if (targetPhase <= punisher.MinCorruptionToAppear)
                    {
                        float w = Math.Max(0.1f, punisher.SpawnWeight);
                        eligible.Add((type, w));
                        totalWeight += w;
                    }
                }
            }

            if (eligible.Count > 0)
            {
                float roll = Main.rand.NextFloat(totalWeight);
                float acc = 0f;
                for (int i = 0; i < eligible.Count; i++)
                {
                    acc += eligible[i].Weight;
                    if (roll <= acc)
                        return eligible[i].Type;
                }
                return eligible[^1].Type;
            }
        }

        return Main.hardMode ? NPCID.Paladin : NPCID.PossessedArmor;
    }

    internal static void AutoDiscoverFromMod(Mod mod)
    {
        RegisteredNpcTypes.Clear();
        foreach (ModNPC modNpc in mod.GetContent<ModNPC>())
        {
            if (modNpc is IAzurePunisherNPC)
                Register(modNpc.Type);
        }
    }
}
