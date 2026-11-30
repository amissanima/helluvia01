#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;
using static helluvia01.Content.Mechanics.MeleeStroke;

namespace helluvia01.Content.Mechanics;

// Omit optional effect groups to disable them. Geometry is in texture pixels, angles in radians.
public sealed record MeleeWeaponProfile
{

    public float? HitBox { get; init; }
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
    public SwingDustProfile? SwingDust { get; init; }
    public LaunchEffectProfile? LaunchEffect { get; init; }
    internal static MeleeWeaponProfile? For(int type) => type >= Terraria.ID.ItemID.Count && type < ItemLoader.ItemCount
        ? (ItemLoader.GetItem(type) as CustomMeleeWeapon)?.Profile : null;
}

public sealed record HipProfile(float? Scale = null, float? Angle = null, Vector2? Offset = null);
public sealed record BladeArc(string? Texture = null, Vector2? Top = null, Vector2? Bottom = null,
    float? Depth = null, float? Lag = null, float? Radius = null, float? Opacity = null, Color? Tint = null,
    bool Normalized = false, bool Emission = false);
public sealed record ParticleStyle(string? Texture = null, Color? Tint = null, float? Scale = null,
    float? Lifetime = null, int? SlashCount = null, int? LaunchCount = null, int? DefeatCount = null,
    int? CriticalBurst = null, int? HitSparks = null, int? CriticalSparks = null, int? AuraInterval = null,
    string? SmallPetal = null, string? LargePetal = null, string? Flower = null, string? Spark = null,
    string? CriticalSprite = null, int? SwingCount = null, int? AuraCount = null, float? AuraRadius = null);
public sealed record CrescentProfile(
    float? Speed = null,
    float? ForwardAcceleration = null,
    Vector2? Acceleration = null,
    int? Lifetime = null,
    float? DamageMultiplier = null,
    CrescentHitbox? Hitbox = null,
    int? Penetrate = null,
    int? HitCooldown = null,

    bool? TileCollision = null,
    bool? BloomOnHit = null,
    bool? BloomOnTile = null,
    float? BloomDamage = null,
    BloomProfile? Bloom = null,

    string? Texture = null,
    float? Opacity = null,
    string? Ribbon = null,
    string? EndParticle = null,
    int? EndParticleCount = null,
    float? EndParticleLifetime = null,
    SoundStyle? LaunchSound = null,

    float? ArcScale = null,
    float? StartScale = null,
    int? ExpandTicks = null,
    int? FadeInTicks = null,
    int? FadeOutTicks = null,

    Vector3? Light = null,
    Color? Tint = null,
    string? GlowTexture = null,
    Color? GlowTint = null,
    float? GlowIntensity = null,
    float? GlowScale = null,

    Color? TrailStartColor = null,
    Color? TrailEndColor = null,
    string? EdgeTrailTexture = null,
    Color? EdgeTrailColor = null,
    Vector2? EdgeTrailOffset = null,
    float? EdgeTrailWidth = null,
    int? EdgeTrailLength = null,
    string? EdgeSparkTexture = null,
    Color? EdgeSparkColor = null,
    Color? EdgeSparkCoreColor = null,
    float? EdgeSparkFadeInTicks = null,
    float? EdgeSparkScale = null,

    ShockwaveProfile? Shockwave = null,
    CrescentDustProfile? FlightDust = null
    

   
);

 public sealed record CrescentHitbox(
    float NoseOffset = 6f,       // Смещение переднего острия вдоль направления полёта
    float TailOffset = -13f,     // Смещение задних концов дуги
    float HalfWidth = 22f,       // Полуразмах дуги поперёк полёта (от центра до края крыла)
    float Thickness = 12f,       // Толщина линии столкновения
    bool ScaleWithArc = true,
    int TileHitboxSize = 20    // Умножать ли размеры на ArcScale (false = абсолютные пиксели)
    );

    public sealed record CrescentDustProfile(
    int DustType = 5,              // ID пыли Terraria (5 = DustID.Blood, 235 = DustID.LifeDrain, 60 = DustID.CrimsonTorch)
    int CountPerTick = 23,          // Сколько частиц спавнить за каждый тик полёта
    float Scale = 1.25f,           // Размер частиц
    float VelocityInherit = 0.25f, // Насколько сильно капли уносит вперёд за снарядом (0 = остаются висеть на месте)
    float SpreadSpeed = 2.4f,      // Разлёт капель в стороны от лезвия
    bool NoGravity = true, 
    bool ReverseFlow = false        // true = парят/оседают в воздухе, false = падают вниз как тяжёлые капли крови
);

    public sealed record ShockwaveProfile(
    string? Texture = null,      // Текстура волны (если null — берётся основная текстура Crescent)
    Color? Color = null,         // Цвет ударной волны (обязательный параметр для включения эффекта)
    float ForwardOffset = 14f,   // Смещение вперёд перед лезвием (умножается на текущий масштаб)
    Vector2? Scale = null,       // Деформация относительно основного слэша (X = толщина, Y = ширина дуги)
    float Opacity = 0.25f,       // Базовая непрозрачность
    bool Emission = true         // Использовать ли аддитивное свечение (EffectDrawing.Emission)
);

public sealed record BloomProfile(
    int? Radius = null,
    int? Lifetime = null,
    string? Texture = null,
    string? Spark = null,
    SoundStyle? Sound = null,
    Vector3? Light = null,
    Color? Tint = null,
    Color? GlowTint = null,
    float? Scale = null
);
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

    public sealed record SwingDustProfile(
    int PrimaryDustType,                 // Основная пыль (например, DustID.CrimsonTorch)
    int? SecondaryDustType = null,       // Дополнительная пыль (например, DustID.SomethingRed)
    int CountPerTick = 3,                // Сколько частиц срывается с лезвия за тик
    float Scale = 1.25f,
    float MinBladeRatio = 0.55f,         // Откуда вдоль клинка начинать спавн (0.55 = середина лезвия)
    float MaxBladeRatio = 1.05f,         // До кончика лезвия
    float TangentialSpeed = 4.0f,        // Скорость вылета по направлению взмаха
    bool PrimaryNoGravity = true,
    bool SecondaryNoGravity = false
);
public sealed record LaunchEffectProfile(
    string? FlashTexture = null,
    float PunchStrength = 0f,
    int PunchFrames = 10,
    float FlashOpacity = 1f,
    float FlashScale = 0f,
    int FlashDuration = 16,              // Общая длительность жизни креста в тиках
    Color? FlashColor = null,            // Основной кроваво-красный цвет лучей
    Color? FlashDarkColor = null,        // Тёмно-бордовый/чёрный оттенок подложки креста
    Color? FlashCoreColor = null,        // Яркая сердцевина
    int? DustType = null,
    int DustCount = 14,
    float DustSpeed = 6.5f,
    float DustScale = 1.4f,
    float TipSparkOpacity = 1f,
    float TipSparkScale = 1f
);
    
}
