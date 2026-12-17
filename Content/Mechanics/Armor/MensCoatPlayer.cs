#nullable enable
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Mechanics.Armor;

// Register actual visible body slots, not armor inventory indices. Vanity replacement is respected.
public sealed class MensCoatRegistry : ModSystem
{
    private static readonly Dictionary<int, MensCoatVisualProfile> Profiles = new();
    public override void PostSetupContent()
    {
        if (Main.dedServ) return;
        foreach (ModItem item in Mod.GetContent<ModItem>())
        {
            if (item is not IHasMensCoat coat) continue;
            int slot = EquipLoader.GetEquipSlot(item.Mod, item.Name, EquipType.Body);
            if (slot >= 0) Profiles[slot] = coat.CoatVisual;
        }
    }
    internal static MensCoatVisualProfile? Visible(Player player) =>
        Profiles.TryGetValue(player.body, out var profile) ? profile : null;
    public override void Unload() => Profiles.Clear();
}

public sealed class MensCoatPlayer : ModPlayer
{
    internal WardrobeCapeCloth? Cloth { get; private set; }
    internal MensCoatVisualProfile? ActiveProfile { get; private set; }
    public override void PostUpdate()
    {
        if (Main.dedServ) return;
        var profile = MensCoatRegistry.Visible(Player);
        if (profile == null || Player.dead || Player.invis || Player.ghost)
        { Cloth = null; ActiveProfile = null; return; }
        if (!ReferenceEquals(profile, ActiveProfile)) { Cloth = null; ActiveProfile = profile; }
        Cloth ??= new WardrobeCapeCloth();
        Cloth.Update(Player, profile.Cloth);
    }
    public override void UpdateDead() { Cloth = null; ActiveProfile = null; }
}
