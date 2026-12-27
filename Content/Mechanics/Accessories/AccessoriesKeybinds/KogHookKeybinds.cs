#nullable enable
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed class KogHookKeybinds : ModSystem
{
    public static ModKeybind? HookKey { get; private set; }

    public override void Load()
    {
        HookKey = KeybindLoader.RegisterKeybind(Mod, "Kinetic Hook (Hold)", "C");
    }

    public override void Unload()
    {
        HookKey = null;
    }

    public static string GetBoundKeyText()
    {
        if (HookKey is null) return "Unbound";
        var keys = HookKey.GetAssignedKeys();
        return keys.Count > 0 ? keys[0] : "Unbound";
    }
}