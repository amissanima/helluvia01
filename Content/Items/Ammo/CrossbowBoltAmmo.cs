#nullable enable
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Ammo;

/// <summary>
/// Единая группа боеприпасов для всего под-класса арбалетов (все болты разделяют этот AmmoId).
/// </summary>
public static class CrossbowBoltAmmo
{
    public static int AmmoId => ModContent.ItemType<IronBolt>();
}
