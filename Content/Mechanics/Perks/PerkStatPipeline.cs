#nullable enable
using System;
using System.Collections.Generic;

using Terraria;

namespace helluvia01.Content.Mechanics.Perks;

/// <summary>Composes explicitly named perk stat values; effects opt in at their point of use.</summary>
public static class PerkStatPipeline
{
    private static readonly Dictionary<(string Perk, string Stat), Provider[]> Providers = new();

    /// <summary>Registers one transform for an exact perk/stat pair. Dispose the handle on unload.</summary>
    public static IDisposable Register(string providerId, string perkId, string statId, Func<Player, float, float> transform)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(perkId);
        ArgumentException.ThrowIfNullOrWhiteSpace(statId);
        ArgumentNullException.ThrowIfNull(transform);

        var key = (perkId, statId);
        var provider = new Provider(key, providerId, transform);
        lock (Providers)
        {
            Provider[] previous = Providers.GetValueOrDefault(key) ?? Array.Empty<Provider>();
            if (Array.Exists(previous, existing => existing.Id == providerId))
                throw new ArgumentException("Provider ID is already registered for this perk stat.", nameof(providerId));

            var next = new Provider[previous.Length + 1];
            previous.CopyTo(next, 0);
            next[^1] = provider;
            Array.Sort(next, (a, b) => StringComparer.Ordinal.Compare(a.Id, b.Id));
            Providers[key] = next;
        }
        return provider;
    }

    /// <summary>Resolves a magnitude or neutral delta, not a multiplier. A seal never affects this path.</summary>
    public static float Resolve(Player player, string perkId, string statId, float baseValue)
    {
        if (!float.IsFinite(baseValue) || baseValue == 0f)
            return 0f;

        Provider[]? providers;
        lock (Providers)
            Providers.TryGetValue((perkId, statId), out providers);
        if (providers == null)
            return baseValue;

        float bound = MathF.CopySign((float)Math.Min(4d * Math.Abs(baseValue), float.MaxValue), baseValue);
        float min = Math.Min(0f, bound);
        float max = Math.Max(0f, bound);
        float current = baseValue;
        foreach (Provider provider in providers)
        {
            float result;
            try { result = provider.Transform(player, current); }
            catch (Exception) { continue; }

            if (float.IsFinite(result))
                current = Math.Clamp(result, min, max);
        }
        return current;
    }

    /// <summary>Resolves a harmful magnitude or neutral delta, applying the equipped seal last.</summary>
    public static float ResolveDownside(Player player, string perkId, string statId, float baseValue)
    {
        float remaining = player.TryGetModPlayer(out PactSealPlayer seal) ? seal.RemainingDownside(perkId) : 1f;
        return remaining == 0f ? 0f : Resolve(player, perkId, statId, baseValue) * remaining;
    }

    internal static void ClearProviders()
    {
        lock (Providers)
            Providers.Clear();
    }

    private sealed class Provider((string Perk, string Stat) key, string id, Func<Player, float, float> transform) : IDisposable
    {
        internal string Id { get; } = id;
        internal Func<Player, float, float> Transform { get; } = transform;

        public void Dispose()
        {
            lock (Providers)
            {
                if (!Providers.TryGetValue(key, out Provider[]? providers) || !Array.Exists(providers, item => item == this))
                    return;

                if (providers.Length == 1)
                    Providers.Remove(key);
                else
                    Providers[key] = Array.FindAll(providers, item => item != this);
            }
        }
    }
}