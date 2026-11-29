#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

// Omit optional effect groups to disable them. Geometry is in texture pixels, angles in radians.
public sealed record MeleeWeaponProfile
{
    public string? Texture { get; init; }
    public Point? ItemSize { get; init; }
    public int? Rarity { get; init; }
    public int? Value { get; init; }
    public int? Damage { get; init; }
    public int? Crit { get; init; }
    public float? Knockback { get; init; }
    public int? UseTicks { get; init; }
    public bool? AutoReuse { get; init; }
    public Vector2? Grip { get; init; }
    public float? TipAngle { get; init; }
    public float? Length { get; init; }
    public float? Scale { get; init; }
    public IReadOnlyList<MeleeStroke?>? Combo { get; init; }
    public MeleeStroke? Alternate { get; init; }
    public int? ComboWindowTicks { get; init; }
    public IReadOnlyList<BladeArc?>? Arcs { get; init; }
    public CrescentProfile? Crescent { get; init; }
    public HipProfile? Hip { get; init; }
    public ParticleStyle? Particles { get; init; }
    public Action<Player>? Aura { get; init; }
    public Action<Vector2>? Hit { get; init; }
    public Action<Vector2>? Critical { get; init; }
    public Action<Vector2>? Defeat { get; init; }
    public bool? BroadcastHits { get; init; }
    public int? CriticalInterval { get; init; }
    public SoundStyle? SwingSound { get; init; }
    public Vector3? BladeLight { get; init; }
    public string? ChargeTexture { get; init; }
    public Color? SheenColor { get; init; }
    public TrailSettings? TipTrail { get; init; }
    internal int ComboCount => Combo is { Count: > 0 } ? Combo.Count : 1;
    internal MeleeStroke Primary(int index) => Combo is { Count: > 0 } ? Combo[index] ?? Basic : Basic;
    private static readonly MeleeStroke Basic = new();
    internal static MeleeWeaponProfile? For(int type) => type >= Terraria.ID.ItemID.Count && type < ItemLoader.ItemCount
        ? (ItemLoader.GetItem(type) as CustomMeleeWeapon)?.Profile : null;
}

public sealed record HipProfile(float? Scale = null, float? Angle = null, Vector2? Offset = null);
public sealed record BladeArc(string? Texture = null, Vector2? Top = null, Vector2? Bottom = null,
    float? Depth = null, float? Lag = null, float? Radius = null, float? Opacity = null, Color? Tint = null);
public sealed record ParticleStyle(string? Texture = null, Color? Tint = null, float? Scale = null,
    float? Lifetime = null, int? SlashCount = null, int? LaunchCount = null, int? DefeatCount = null,
    int? CriticalBurst = null, int? HitSparks = null, int? CriticalSparks = null, int? AuraInterval = null,
    string? SmallPetal = null, string? LargePetal = null, string? Flower = null, string? Spark = null,
    string? CriticalSprite = null, int? SwingCount = null, int? AuraCount = null, float? AuraRadius = null);
public sealed record CrescentProfile(float? Speed = null, float? DamageMultiplier = null, int? Lifetime = null,
    bool? TileCollision = null, bool? BloomOnHit = null, bool? BloomOnTile = null, float? BloomDamage = null,
    string? Texture = null, string? Ribbon = null, SoundStyle? LaunchSound = null, Vector2? Acceleration = null,
    BloomProfile? Bloom = null, Vector3? Light = null, float? ArcScale = null);
public sealed record BloomProfile(int? Radius = null, int? Lifetime = null, string? Texture = null,
    string? Spark = null, SoundStyle? Sound = null, Vector3? Light = null);

public sealed record MeleeStroke(float? Ready = null, float? Drawn = null, float? Follow = null, float? Rest = null,
    float? WindupEnd = null, float? CutEnd = null, bool? ContactDamage = null, float? ActionTime = null,
    int? ParticleCount = null, IReadOnlyList<BladeArc?>? Arcs = null, TrailSettings? TipTrail = null)
{
    internal float Start => Math.Clamp(WindupEnd ?? .22f, .001f, .998f);
    internal float End => Math.Clamp(CutEnd ?? .73f, Start + .001f, .999f);
    public float AngleAt(float t)
    {
        if (t < Start)
            return MathHelper.SmoothStep(Ready ?? .18f, Drawn ?? 1.5f, t / Start);
        if (t < End)
            return MathHelper.SmoothStep(Drawn ?? 1.5f, Follow ?? -1.47f, (t - Start) / (End - Start));
        return MathHelper.SmoothStep(Follow ?? -1.47f, Rest ?? -.65f, (t - End) / (1f - End));
    }
}
