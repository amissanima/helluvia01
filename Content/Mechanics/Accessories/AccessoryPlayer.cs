#nullable enable
using System;
using System.Collections.Generic;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>Frame-local equipment registry. Mutable mechanics live in feature ModPlayers.</summary>
public sealed class AccessoryPlayer : ModPlayer
{
    private readonly Dictionary<Type, AccessoryProfile> gameplay = new();
    private readonly Dictionary<Type, AccessoryProfile> visible = new();
    public override void ResetEffects() { gameplay.Clear(); visible.Clear(); }
    public override void UpdateDead() => ResetEffects();
    public void Equip(AccessoryProfile profile, bool show)
    {
        gameplay[profile.GetType()] = profile;
        if (show) Show(profile);
    }
    public void Show(AccessoryProfile profile) => visible[profile.GetType()] = profile;
    public T? Get<T>() where T : AccessoryProfile => gameplay.TryGetValue(typeof(T), out var p) ? (T)p : null;
    public T? GetVisual<T>() where T : AccessoryProfile => visible.TryGetValue(typeof(T), out var p) ? (T)p : null;
}
