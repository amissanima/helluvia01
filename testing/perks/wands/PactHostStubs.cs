// Terraria-host stand-ins; the pact definitions, compiler, seal and stat pipeline are production code.
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Perks;
using Terraria.ModLoader;

namespace Microsoft.Xna.Framework { public struct Color { public Color(int r, int g, int b) { } } }

namespace helluvia01.Content.Mechanics.TinkerWands.Projectiles
{
    class BasicNoitaProjectile { }
    class BouncingBurstProjectile { }
    class LuminousDrillProjectile { }
    class CircleOfVigourProjectile { }
    class OmegaSawbladeProjectile { }
    class BlackHoleProjectile { }
}

namespace Terraria
{
    public sealed class Item(int id = 0, ModItem modItem = null)
    {
        public int type = id;
        public bool IsAir => type == 0;
        public ModItem ModItem => modItem;
    }

    public sealed class Player
    {
        public bool active = true, dead;
        public int whoAmI;
        public Item[] inventory = [new()];
        public Item[] armor = Array.ConvertAll(new int[20], _ => new Item());
        public PerkPlayer Perks = new();
        public PactSealPlayer Seal;
        public Player() => Seal = new() { Player = this };
        public bool IsItemSlotUnlockedAndUsable(int _) => true;
        public T GetModPlayer<T>() where T : ModPlayer => Perks as T ?? Seal as T;
        public bool TryGetModPlayer<T>(out T player) where T : ModPlayer
        {
            player = GetModPlayer<T>();
            return player != null;
        }
    }

    public static class Main
    {
        public static int netMode, myPlayer;
        public static bool hardMode;
        public readonly struct CurrentPlayerOverride(Player player) : IDisposable { public void Dispose() => _ = player; }
    }

    public static class NPC
    {
        public static bool downedBoss1, downedMechBossAny, downedPlantBoss, downedMoonlord;
    }
}

namespace Terraria.ID
{
    public static class NetmodeID { public const int SinglePlayer = 0, MultiplayerClient = 1, Server = 2; }
}

namespace Terraria.ModLoader
{
    public abstract class ModPlayer
    {
        public Terraria.Player Player { get; set; }
        public virtual void SaveData(IO.TagCompound tag) { }
        public virtual void LoadData(IO.TagCompound tag) { }
        public virtual void SyncPlayer(int toWho, int fromWho, bool newPlayer) { }
        public virtual void PostUpdate() { }
        public virtual void PlayerDisconnect() { }
    }

    public class ModItem { public int Type => 1; }
    public sealed class Mod { public string Name => "helluvia01"; }
    public static class ModContent
    {
        public static int ProjectileType<T>() => throw new NotSupportedException();
        public static bool TryFind<T>(string mod, string name, out ModItem item) { item = new(); return true; }
        public static IEnumerable<T> GetContent<T>() => Array.Empty<T>();
    }
    public static class LoaderManager { public static T Get<T>() where T : new() => new(); }
    public sealed class ModAccessorySlot { public int Type => 0; public Terraria.Item FunctionalItem => new(); }
    public sealed class AccessorySlotLoader { public bool ModdedIsSpecificItemSlotUnlockedAndUsable(int idx, Terraria.Player player, bool vanity) => true; }
}

namespace Terraria.ModLoader.IO
{
    public sealed class TagCompound : Dictionary<string, object>
    {
        public string GetString(string key) => TryGetValue(key, out var value) ? (string)value : "";
    }
}

namespace helluvia01.Content.Mechanics.TinkerWands.Items { public class NoitaWandBase : ModItem { } }

namespace helluvia01.Content.Mechanics.Perks
{
    public enum PerkRarity { Profane, Ascendant, Cataclysmic, Angelic, Diabolical }
    public abstract class PerkDefinition
    {
        public string Name => GetType().Name;
        public Mod Mod { get; } = new();
        public abstract string DisplayName { get; }
        public abstract string IconTexture { get; }
        public abstract PerkRarity Rarity { get; }
        public abstract IReadOnlyList<string> BoonLines { get; }
        public abstract IReadOnlyList<string> TollLines { get; }
        public abstract string FlavorQuote { get; }
        public abstract bool IsUnlocked(Terraria.Player player);
    }

    public sealed class PerkPlayer : ModPlayer
    {
        public Dictionary<string, int> Stacks { get; } = new();
        public int GetStacks(string id) => Stacks.GetValueOrDefault(id);
        public int GetEffectiveStacks(string id) => GetStacks(id);
        internal void ApplySyncedStacks(Dictionary<string, int> stacks)
        {
            Stacks.Clear();
            foreach (var (id, count) in stacks) Stacks.Add(id, count);
        }
    }

    internal static class PerkRegistry
    {
        public static Dictionary<string, PerkDefinition> Registered { get; } = new();
        public static bool TryGet(string id, out PerkDefinition perk) => Registered.TryGetValue(id, out perk);
    }

    internal static class PactSealPackets
    {
        public const int MaxIdLength = 96;
        public static void SendToggle(string _) => throw new NotSupportedException();
        public static void SendState(PactSealPlayer _, int to = -1, int ignore = -1) => throw new NotSupportedException();
        public static void SendCharacter(PactSealPlayer _) => throw new NotSupportedException();
        public static void SendUpdatedStacks(PactSealPlayer _) => throw new NotSupportedException();
    }
}
