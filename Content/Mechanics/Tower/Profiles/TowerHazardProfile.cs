#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

public enum TowerHazardMechanicType
{
    DetonatingHexSeal,
    PhantomCirclingBlades,
    VolumetricJudgementRays,
    VolumetricCrimsonFog,
    AbyssalGravityWell,
    BloodTitheTether,
    SpireLightningStorm
}

/// Профиль модификатора/дебафа/ивента этажа башни (расширяется регистрацией новых профилей).
public sealed record TowerHazardProfile
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required TowerHazardMechanicType Mechanic { get; init; }

    // --- Базовые тайминги и урон ---
    public int TriggerIntervalTicks { get; init; } = 240;
    public int TelegraphTicks { get; init; } = 180; // 3.0 сек для пентаграммы
    public float BaseDamagePercent { get; init; } = 0.22f;
    public float RadiusPx { get; init; } = 135f;
    public int MaxActiveInstances { get; init; } = 4;

    // --- Параметры тумана и затемнения ---
    public bool RandomizeFogTier { get; init; } = false;
    public float MinFogIntensity { get; init; } = 0.30f;
    public float MaxFogIntensity { get; init; } = 0.85f;

    // --- Палитра EffectDrawing ---
    public Color PrimaryColor { get; init; } = new(235, 24, 58);
    public Color AccentColor { get; init; } = new(255, 200, 80);
    public Color CoreColor { get; init; } = new(255, 225, 232);
}

public static class TowerHazardRegistry
{
    private static readonly Dictionary<string, TowerHazardProfile> _byId = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<TowerHazardProfile> _all = new();

    public static IReadOnlyList<TowerHazardProfile> All => _all;

    static TowerHazardRegistry()
    {
        // 1. Пентаграмма возле игрока, детонирующая через 3 секунды
        Register(new TowerHazardProfile
        {
            Id = "DetonatingHexSeals",
            DisplayName = "SIGIL OF DELAYED RUIN",
            Mechanic = TowerHazardMechanicType.DetonatingHexSeal,
            TriggerIntervalTicks = 210,
            TelegraphTicks = 180, // Ровно 3 секунды до детонации
            BaseDamagePercent = 0.26f,
            RadiusPx = 148f,
            MaxActiveInstances = 3,
            PrimaryColor = new Color(240, 24, 56),
            AccentColor = new Color(255, 195, 75),
            CoreColor = Color.White
        });

        // 2. Вращающиеся призрачные мечи, патрулирующие этаж и периодически пикирующие прямо в игрока
        Register(new TowerHazardProfile
        {
            Id = "PhantomCirclingBlades",
            DisplayName = "PHANTOM GUILLOTINE SWORDS",
            Mechanic = TowerHazardMechanicType.PhantomCirclingBlades,
            TriggerIntervalTicks = 175,
            TelegraphTicks = 55,
            BaseDamagePercent = 0.20f,
            RadiusPx = 38f,
            MaxActiveInstances = 5,
            PrimaryColor = new Color(235, 28, 62),
            AccentColor = new Color(255, 110, 130),
            CoreColor = new Color(255, 235, 240)
        });

        // 3. Полноэкранные объёмные лучи (с небес и сбоку) с прицелом на игрока
        Register(new TowerHazardProfile
        {
            Id = "VolumetricJudgementRays",
            DisplayName = "SERAPHIC JUDGEMENT BEAMS",
            Mechanic = TowerHazardMechanicType.VolumetricJudgementRays,
            TriggerIntervalTicks = 250,
            TelegraphTicks = 90,
            BaseDamagePercent = 0.28f,
            RadiusPx = 44f,
            MaxActiveInstances = 2,
            PrimaryColor = new Color(245, 32, 66),
            AccentColor = new Color(255, 215, 95),
            CoreColor = Color.White
        });

        // 4. Багрово-чёрный объёмный туман (Weak / Medium / Strong зависит от случайности при входе на этаж)
        Register(new TowerHazardProfile
        {
            Id = "VolumetricCrimsonFog",
            DisplayName = "SHROUD OF CRIMSON MIASMA",
            Mechanic = TowerHazardMechanicType.VolumetricCrimsonFog,
            RandomizeFogTier = true,
            MinFogIntensity = 0.32f,
            MaxFogIntensity = 0.88f,
            PrimaryColor = new Color(175, 16, 42),
            AccentColor = new Color(18, 3, 8),
            CoreColor = new Color(235, 28, 58)
        });

        // 5. Разлом притяжения Бездны (дополнительный пресет)
        Register(new TowerHazardProfile
        {
            Id = "AbyssalGravityWell",
            DisplayName = "ABYSSAL SINGULARITY",
            Mechanic = TowerHazardMechanicType.AbyssalGravityWell,
            TriggerIntervalTicks = 340,
            TelegraphTicks = 220,
            BaseDamagePercent = 0.16f,
            RadiusPx = 320f,
            MaxActiveInstances = 2,
            PrimaryColor = new Color(195, 20, 62),
            AccentColor = new Color(130, 35, 210),
            CoreColor = new Color(255, 210, 230)
        });

        // 6. Кровавая привязь (дополнительный пресет)
        Register(new TowerHazardProfile
        {
            Id = "BloodTitheTether",
            DisplayName = "CRIMSON TITHE LEASH",
            Mechanic = TowerHazardMechanicType.BloodTitheTether,
            TriggerIntervalTicks = 120,
            TelegraphTicks = 60,
            BaseDamagePercent = 0.14f,
            RadiusPx = 520f,
            MaxActiveInstances = 1,
            PrimaryColor = new Color(235, 22, 54),
            AccentColor = new Color(255, 180, 70),
            CoreColor = new Color(255, 225, 230)
        });

        // 7. Каскады HD-молний между ярусами (дополнительный пресет)
        Register(new TowerHazardProfile
        {
            Id = "SpireLightningStorm",
            DisplayName = "SPIRE ARC DISCHARGE",
            Mechanic = TowerHazardMechanicType.SpireLightningStorm,
            TriggerIntervalTicks = 190,
            TelegraphTicks = 75,
            BaseDamagePercent = 0.22f,
            RadiusPx = 28f,
            MaxActiveInstances = 3,
            PrimaryColor = new Color(240, 26, 62),
            AccentColor = new Color(255, 205, 85),
            CoreColor = Color.White
        });
    }

    public static void Register(TowerHazardProfile profile)
    {
        _byId[profile.Id] = profile;
        int idx = _all.FindIndex(p => string.Equals(p.Id, profile.Id, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
            _all[idx] = profile;
        else
            _all.Add(profile);
    }

    public static bool TryGet(string id, out TowerHazardProfile? profile) =>
        _byId.TryGetValue(id, out profile);

    public static TowerHazardProfile GetOrDefault(string id) =>
        _byId.TryGetValue(id, out var profile) ? profile : _all[0];
}