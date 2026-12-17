#nullable enable
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed class VectorOfPerditionKeybinds : ModSystem
{
    public static ModKeybind? DashKey { get; private set; }

    public override void Load()
    {
        DashKey = KeybindLoader.RegisterKeybind(Mod, "Vector of Perdition Dash", "F");
    }

    public override void Unload()
    {
        DashKey = null;
    }

    public static string GetBoundKeyText()
    {
        if (DashKey is null) return "Unbound";
        var keys = DashKey.GetAssignedKeys();
        return keys.Count > 0 ? keys[0] : "Unbound";
    }
}