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
using helluvia01.Content.UI;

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
    public HeavySwingProfile? HeavySwing { get; init; }
    public AwakeningProfile? Awakening { get; init; }
    public TooltipProfile? Tooltip { get; init; }
    
    // Основной форс пламени (SpawnFlash)
    public float FlashStretchX { get; init; } = 2.55f;      // Начальное вытягивание пламени вперёд
    public float FlashStretchY { get; init; } = 0.95f;      // Начальная ширина пламени
    public float FlashCoreScale { get; init; } = 0.80f;     // Размер внутреннего белого ядра
    public float FlashIntensity { get; init; } = 1.35f;     // Яркость Additive-пересвета
    public int FlashLifeTicks { get; init; } = 7;           // Длительность жизни вспышки (в тиках)

    // Звёздный / анаморфный блик (Lens Flare)
    public bool EnableMuzzleFlare { get; init; } = true;    // Вкл/выкл лучей блика
    public float FlareCrossLength { get; init; } = 52f;     // Длина поперечной световой иглы (px)
    public float FlareForwardLength { get; init; } = 68f;   // Длина продольного луча вперёд (px)
    public float FlareThickness { get; init; } = 5.5f;      // Толщина лучей блика (px)

    // Кольцо ударной волны (Shockwave Ring)
    public bool EnableMuzzleShockwave { get; init; } = true;// Вкл/выкл кольца
    public float ShockwaveStartRadius { get; init; } = 14f; // Стартовый радиус кольца (px)
    public float ShockwaveExpandRadius { get; init; } = 38f;// Насколько кольцо расширяется (px)
    public float ShockwaveAspectX { get; init; } = 0.38f;   // Сжатие овала в перспективе (0.2 — узкий, 1.0 — круг)
    public float ShockwaveTravelDistance { get; init; } = 30f;// Сдвиг кольца вперёд от дула (px)
    public float ShockwaveThickness { get; init; } = 3.6f;  // Толщина линии кольца (px)
    public int ShockwaveLifeTicks { get; init; } = 8;       // Время жизни кольца и блика (в тиках)
    
    public string? BladeGlowTexture { get; init; } // Текстура свечения лезвия и граней (того же размера, что и спрайт оружия)
    internal static MeleeWeaponProfile? For(int type) => type >= Terraria.ID.ItemID.Count && type < ItemLoader.ItemCount
        ? (ItemLoader.GetItem(type) as CustomMeleeWeapon)?.Profile : null;
}
public sealed record AwakeningProfile(
    int HitsRequired = 5,                // Сколько попаданий нужно для полного пробуждения
    int DecayDelayTicks = 240,           // Через сколько тиков без ударов заряд начинает спадать (240 = 4 сек)
    Color? BladeGlowColor = null,  
    float BladeGlowIntensity = 1.0f,     // Сила свечения glow-маски (0 = выкл, 1.0 = стандарт, > 1.0 = сверхъяркое) // Цвет пульсирующей ауры на лезвии
    Color? BladeDarkColor = null,        // Тёмный багрово-чёрный контур на лезвии
    SoundStyle? AwakenSound = null,      // Звук в момент полного пробуждения
    int PlayerAfterimageCount = 9,       // Кол-во призрачных копий игрока при пробуждении (0 = выкл)
    Color? PlayerAfterimageColor = null, // Оттенок копий игрока
    float PlayerAfterimageOpacity = 0.45f
);
public sealed record HeavySwingProfile(
    int AfterimageCount = 4,             // Количество призрачных силуэтов топора на пике скорости (0 = выкл)
    float AfterimageStep = 0.032f,       // Отставание каждого силуэта по прогрессу анимации
    Color? AfterimageColor = null,       // Цвет силуэтов (по умолчанию тёмно-кровавый)
    float AfterimageOpacity = 0.45f,
    bool WindupGlow = true,              // Наливание клинка алым свечением при замахе
    Color? WindupColor = null,
    int HitstopTicks = 3,                // Заморозка клинка на N тиков при попадании в моба (0 = выкл)
    float HitstopShake = 2.6f            // Микро-тряска камеры при попадании самим топором
);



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
    CrescentDustProfile? FlightDust = null,
    CrescentDeathFlashProfile? DeathFlash = null,
    ImpactSlash? ImpactSlash = null


   
);
    public sealed record ImpactSlash(
        string Texture,
        float Length = 145f,          // Базовая длина разреза в пикселях
        float Width = 34f,            // Максимальная ширина раскрытия в центре
        int Duration = 16,            // Длительность анимации (раскрытие + закрытие) в тиках
        float AngleJitter = 0.45f,    // Случайный разброс угла (±рад), чтобы удары ложились крест-накрест
        Color? DarkColor = null,      // Тёмная бордово-чёрная основа разреза
        Color? Color = null,          // Основной кроваво-красный поток
        Color? CoreColor = null       // Яркая алая сердцевина
    );

    public sealed record CrescentDeathFlashProfile(
    string Texture,                      // Путь к текстуре (например, Art + "Star" или Art + "CrimsonCross")
    float Scale = 1.0f,                  // Максимальный размер вспышки (нормализован под ~110 px при 1.0f)
    float Opacity = 1.0f,                // Общая прозрачность (0..1)
    int Duration = 18,                   // Длительность жизни в тиках
    Color? Color = null,                 // Основной цвет (Emission)
    Color? DarkColor = null,             // Тёмная контрастная подложка (Surface — чтобы было видно днём)
    Color? CoreColor = null,             // Яркая сердцевина
    float RotationSpeed = 0f,            // Лёгкое доворачивание во время исчезновения (0 = без вращения)
    bool InheritProjectileAngle = true   // Повернуть по направлению полёта Crescent или поставить ровно (0f)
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
public enum SwingCurve
{
    Standard,   // Обычный SmoothStep (для лёгких мечей и катан)
    HeavyAxe    // Тяжёлый замах -> взрывной разгон в пике -> вязкое затухание
}

public sealed record MeleeStroke(float? Ready = null, float? Drawn = null, float? Follow = null, float? Rest = null,
    float? WindupEnd = null, float? CutEnd = null, bool? ContactDamage = null, float? ActionTime = null,
    int? ParticleCount = null, IReadOnlyList<BladeArc?>? Arcs = null, TrailSettings? TipTrail = null,
    SwingCurve Curve = SwingCurve.Standard,
    float ReachExtend = 0f,       // Выдвижение топора вперёд в пике удара (пиксели)
    float PerspectiveTilt = 0f,   // 0..1 — 2.5D-перспективное сжатие для горизонтального разворота
    float FullSpinTurns = 0f)     // Полные обороты при замахе (например, 1f для прокрута 360°)
{
    internal float Start => Math.Clamp(WindupEnd ?? .22f, .001f, .998f);
    internal float End => Math.Clamp(CutEnd ?? .73f, Start + .001f, .999f);

    public float AngleAt(float t)
    {
        // Если задан полный оборот (FullSpinTurns), добавляем его к стартовому углу Ready,
        // чтобы клинок плавно провернулся и без рывка вошёл в пик удара Drawn
        float spinOffset = FullSpinTurns * MathHelper.TwoPi;
        float readyAngle = (Ready ?? .18f) - spinOffset;
        float drawnAngle = Drawn ?? 1.5f;
        float followAngle = Follow ?? -1.47f;
        float restAngle = Rest ?? -.65f;

        if (Curve == SwingCurve.HeavyAxe)
        {
            if (t < Start)
            {
                float u = Math.Clamp(t / Start, 0f, 1f);
                // При прокруте делаем более плавное ускорение разгона, при обычном замахе — зависание вверху
                float windup = FullSpinTurns != 0f
                    ? MathHelper.SmoothStep(0f, 1f, u)
                    : 1f - MathF.Pow(1f - u, 2.6f);
                return MathHelper.Lerp(readyAngle, drawnAngle, windup);
            }
            if (t < End)
            {
                float u = Math.Clamp((t - Start) / (End - Start), 0f, 1f);
                float accel = u < 0.55f
                    ? 0.55f * MathF.Pow(u / 0.55f, 2.35f)
                    : 1f - 0.45f * MathF.Pow((1f - u) / 0.45f, 2.1f);
                return MathHelper.Lerp(drawnAngle, followAngle, accel);
            }
            else
            {
                float u = Math.Clamp((t - End) / (1f - End), 0f, 1f);
                float followThrough = 1f - MathF.Pow(1f - u, 3f);
                return MathHelper.Lerp(followAngle, restAngle, followThrough);
            }
        }

        if (t < Start)
            return MathHelper.SmoothStep(readyAngle, drawnAngle, t / Start);
        if (t < End)
            return MathHelper.SmoothStep(drawnAngle, followAngle, (t - Start) / (End - Start));
        return MathHelper.SmoothStep(followAngle, restAngle, (t - End) / (1f - End));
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
    
