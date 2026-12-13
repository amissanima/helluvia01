#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

/// Профиль шейдерного и примитивного декора (EffectDrawing), подключаемый к интерьеру этажа.
public sealed record TowerVfxProfile
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }

    // --- Парящие кристаллы с HD-молниями в ближайшие тайлы ---
    public bool EnableCrystalConduits { get; init; } = false;
    public int MaxCrystalClusters { get; init; } = 4;
    public float CrystalScale { get; init; } = 1.05f;
    public float CrystalLightningOpacity { get; init; } = 0.85f;

    // --- Демонические пентаграммы с радиальными лучами и искажением пространства ---
    public bool EnablePentagramSanctuaries { get; init; } = false;
    public int MaxPentagrams { get; init; } = 4;
    public float PentagramRadiusPx { get; init; } = 54f;
    public float PentagramRayIntensity { get; init; } = 0.72f;
    public float PentagramDistortionStrength { get; init; } = 0.22f;

    // --- Объёмные лучи и свечение, бьющие из витражных окон ---
    public bool EnableWindowGodRays { get; init; } = false;
    public float WindowRayIntensity { get; init; } = 0.68f;
    public float WindowRayLengthPx { get; init; } = 210f;

    // --- Пространственные разломы Бездны вдоль стен ---
    public bool EnableAbyssalRiftMirrors { get; init; } = false;
    public int MaxRiftMirrors { get; init; } = 3;

    // --- Столпы багрово-чёрного пламени вдоль нефа ---
    public bool EnableInfernalPillars { get; init; } = false;

    // --- Цветовая палитра шейдерных эффектов ---
    public Color PrimaryColor { get; init; } = new(235, 24, 58);
    public Color AccentColor { get; init; } = new(255, 200, 80);
    public Color CoreColor { get; init; } = new(255, 225, 232);
}

public static class TowerVfxRegistry
{
    private static readonly Dictionary<string, TowerVfxProfile> _byId = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<TowerVfxProfile> _all = new();

    public static IReadOnlyList<TowerVfxProfile> All => _all;

    static TowerVfxRegistry()
    {
        // 1. Парящие багровые кристаллы на ярусах, испускающие HD-молнии в ближайшие стены и платформы
        Register(new TowerVfxProfile
        {
            Id = "CrystallineLightningConduits",
            DisplayName = "CRYSTALLINE ARC CONDUITS",
            EnableCrystalConduits = true,
            MaxCrystalClusters = 5,
            CrystalScale = 1.15f,
            CrystalLightningOpacity = 0.88f,
            EnableWindowGodRays = true,
            WindowRayIntensity = 0.36f,
            WindowRayLengthPx = 160f,
            PrimaryColor = new Color(240, 24, 58),
            AccentColor = new Color(255, 195, 75),
            CoreColor = new Color(255, 230, 235)
        });

        // 2. Демонические пентаграммы с радиальными лучами и локальным искажением пространства
        Register(new TowerVfxProfile
        {
            Id = "OccultHexSanctuaries",
            DisplayName = "OCCULT HEX SANCTUARIES",
            EnablePentagramSanctuaries = true,
            MaxPentagrams = 5,
            PentagramRadiusPx = 58f,
            PentagramRayIntensity = 0.82f,
            PentagramDistortionStrength = 0.26f,
            PrimaryColor = new Color(235, 22, 54),
            AccentColor = new Color(255, 185, 65),
            CoreColor = new Color(255, 215, 225)
        });

        // 3. Яркие объёмные лучи и мягкое свечение из церковных витражных окон
        Register(new TowerVfxProfile
        {
            Id = "CathedralWindowGodRays",
            DisplayName = "SANCTIFIED STAINED RAYS",
            EnableWindowGodRays = true,
            WindowRayIntensity = 0.78f,
            WindowRayLengthPx = 240f,
            EnableInfernalPillars = true,
            PrimaryColor = new Color(245, 34, 68),
            AccentColor = new Color(255, 210, 95),
            CoreColor = new Color(255, 235, 225)
        });

        // 4. Пространственные зеркала-разломы Бездны вдоль стен башни
        Register(new TowerVfxProfile
        {
            Id = "AbyssalRiftMirrors",
            DisplayName = "ABYSSAL RIFT MIRRORS",
            EnableAbyssalRiftMirrors = true,
            MaxRiftMirrors = 4,
            EnablePentagramSanctuaries = true,
            MaxPentagrams = 3,
            PentagramRadiusPx = 46f,
            PentagramRayIntensity = 0.55f,
            PentagramDistortionStrength = 0.24f,
            PrimaryColor = new Color(215, 20, 65),
            AccentColor = new Color(165, 45, 225),
            CoreColor = new Color(255, 215, 235)
        });

        // 5. Ультимативный комбинированный пресет: кристаллы с молниями + пентаграммы + лучи из окон
        Register(new TowerVfxProfile
        {
            Id = "SovereignAstralConfluence",
            DisplayName = "SOVEREIGN ASTRAL CONFLUENCE",
            EnableCrystalConduits = true,
            MaxCrystalClusters = 4,
            CrystalScale = 1.05f,
            CrystalLightningOpacity = 0.80f,
            EnablePentagramSanctuaries = true,
            MaxPentagrams = 3,
            PentagramRadiusPx = 50f,
            PentagramRayIntensity = 0.70f,
            PentagramDistortionStrength = 0.22f,
            EnableWindowGodRays = true,
            WindowRayIntensity = 0.62f,
            WindowRayLengthPx = 200f,
            PrimaryColor = new Color(240, 26, 62),
            AccentColor = new Color(255, 205, 80),
            CoreColor = new Color(255, 230, 238)
        });
    }

    public static void Register(TowerVfxProfile profile)
    {
        _byId[profile.Id] = profile;
        int idx = _all.FindIndex(p => string.Equals(p.Id, profile.Id, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
            _all[idx] = profile;
        else
            _all.Add(profile);
    }

    public static bool TryGet(string id, out TowerVfxProfile? profile) =>
        _byId.TryGetValue(id, out profile);

    public static TowerVfxProfile GetOrDefault(string id) =>
        _byId.TryGetValue(id, out var profile) ? profile : _all[0];
}