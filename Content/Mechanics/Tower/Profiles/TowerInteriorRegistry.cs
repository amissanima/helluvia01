#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.GothicDecor;
using Microsoft.Xna.Framework;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

public static class TowerInteriorRegistry
{
    private static readonly Dictionary<string, TowerInteriorProfile> _byId = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<TowerInteriorProfile> _all = new();

    public static IReadOnlyList<TowerInteriorProfile> All => _all;

    static TowerInteriorRegistry()
    {
        Register(GothicTowerDecorCatalog.CreateFullGothicPreset(
            id: "OpulentCathedral",
            displayName: "SOVEREIGN CRIMSON CATHEDRAL",
            baseStoneWall: WallID.ObsidianBrick,
            panelAccentWall: WallID.TitanstoneBlock,
            trimFriezeWall: WallID.RedBrick,
            stainedGlassWall: WallID.RedStainedGlass,
            secondaryGlassWall: WallID.PurpleStainedGlass,
            traceryLatticeWall: WallID.IronFence,
            godRayIntensity: 0.24f,
            ambientGlow: new Color(240, 32, 62)
        ));

        Register(GothicTowerDecorCatalog.CreateFullGothicPreset(
            id: "AbyssalReliquary",
            displayName: "VAULT OF FORBIDDEN RELICS",
            baseStoneWall: WallID.ObsidianBrick,
            panelAccentWall: WallID.TitanstoneBlock,
            trimFriezeWall: WallID.GoldBrick,
            stainedGlassWall: WallID.PurpleStainedGlass,
            secondaryGlassWall: WallID.RedStainedGlass,
            traceryLatticeWall: WallID.MetalFence,
            godRayIntensity: 0.22f,
            ambientGlow: new Color(195, 45, 220)
        ));

        Register(GothicTowerDecorCatalog.CreateFullGothicPreset(
            id: "SeraphicApse",
            displayName: "GILDED SERAPHIC APSE",
            baseStoneWall: WallID.TitanstoneBlock,
            panelAccentWall: WallID.ObsidianBrick,
            trimFriezeWall: WallID.GoldBrick,
            stainedGlassWall: WallID.RainbowStainedGlass,
            secondaryGlassWall: WallID.YellowStainedGlass,
            traceryLatticeWall: WallID.IronFence,
            godRayIntensity: 0.24f,
            ambientGlow: new Color(255, 200, 75)
        ));

        Register(GothicTowerDecorCatalog.CreateFullGothicPreset(
            id: "AshenSanctuary",
            displayName: "ASHEN CLOISTER",
            baseStoneWall: WallID.ObsidianBrick,
            panelAccentWall: WallID.ObsidianBrick,
            trimFriezeWall: WallID.RedBrick,
            stainedGlassWall: WallID.RedStainedGlass,
            secondaryGlassWall: WallID.RedStainedGlass,
            traceryLatticeWall: WallID.IronFence,
            godRayIntensity: 0.20f,
            ambientGlow: new Color(210, 28, 48),
            densityScale: 0.78f
        ));
    }

    public static void Register(TowerInteriorProfile profile)
    {
        _byId[profile.Id] = profile;
        int idx = _all.FindIndex(p => string.Equals(p.Id, profile.Id, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
            _all[idx] = profile;
        else
            _all.Add(profile);
    }

    public static TowerInteriorProfile GetOrDefault(string id) =>
        _byId.TryGetValue(id, out var profile) ? profile : _all[0];
}
