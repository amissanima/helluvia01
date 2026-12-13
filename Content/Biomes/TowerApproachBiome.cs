#nullable enable
using helluvia01.Content.Mechanics.Tower.Runtime;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Biomes;

public sealed class TowerApproachBiome : ModBiome
{
    public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;

    public override bool IsBiomeActive(Player player)
    {
        if (TowerRunSystem.IsInTowerSubworld)
            return true;

        Rectangle monument = TowerRunSystem.TowerMonumentBounds;
        if (monument.IsEmpty)
            return false;

        Point tilePos = player.Center.ToTileCoordinates();
        Rectangle approachZone = new(monument.X - 75, monument.Y - 20, monument.Width + 150, monument.Height + 60);
        return approachZone.Contains(tilePos);
    }
}