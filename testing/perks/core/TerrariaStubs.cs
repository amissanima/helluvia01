using System;
using System.Collections.Generic;
using System.IO;
using helluvia01.Content.Mechanics.Perks;
using Terraria.ModLoader;

namespace Terraria
{
    public sealed class Item(int type = 0)
    {
        public int type = type;
        public bool IsAir => type == 0;
    }

    public sealed class Player
    {
        public bool active = true, dead, SlotsUnlocked = true;
        public int whoAmI;
        public readonly Item[] armor = Array.ConvertAll(new int[20], _ => new Item());
        internal readonly PactSealPlayer Seal;
        internal readonly PerkPlayer Perks = new();

        public Player() => Seal = new PactSealPlayer { Player = this };
        public bool IsItemSlotUnlockedAndUsable(int index) => index < 8 || SlotsUnlocked;
        public T GetModPlayer<T>() where T : ModPlayer => typeof(T) == typeof(PactSealPlayer) ? (T)(ModPlayer)Seal : (T)(ModPlayer)Perks;
        public bool TryGetModPlayer<T>(out T player) where T : ModPlayer { player = GetModPlayer<T>(); return true; }
    }

    public static class Main
    {
        public const int maxPlayers = 2;
        public static int netMode, myPlayer;
        public static Player[] player = [new Player(), new Player { whoAmI = 1 }];
        public readonly struct CurrentPlayerOverride(Player player) : IDisposable { public void Dispose() => _ = player; }
    }

    public static class Netplay
    {
        public static readonly Client[] Clients = [new Client(), new Client()];
        public sealed class Client { public int State = 10; }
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
        public Terraria.Player Player { get; internal set; } = null!;
        public virtual void SaveData(IO.TagCompound tag) { }
        public virtual void LoadData(IO.TagCompound tag) { }
        public virtual void SyncPlayer(int toWho, int fromWho, bool newPlayer) { }
        public virtual void PostUpdate() { }
        public virtual void PlayerDisconnect() { }
    }

    public sealed class ModItem { public int Type => 1; }
    public static class ModContent
    {
        public static bool TryFind<T>(string mod, string item, out ModItem found) { found = new ModItem(); return true; }
        public static T GetInstance<T>() where T : new() => new T();
        public static IEnumerable<T> GetContent<T>() => Array.Empty<T>();
    }

    public sealed class AccessorySlotLoader { public bool ModdedIsSpecificItemSlotUnlockedAndUsable(int index, Terraria.Player player, bool vanity) => true; }
    public static class LoaderManager { public static T Get<T>() where T : new() => new T(); }
    public sealed class ModAccessorySlot { public int Type => 0; public Terraria.Item FunctionalItem => new(); }

    public sealed class ModPacket() : BinaryWriter(new MemoryStream())
    {
        public static List<(byte[] Bytes, int To, int From)> Sent = new();
        public void Send(int to = -1, int from = -1) => Sent.Add((((MemoryStream)BaseStream).ToArray(), to, from));
    }
}

namespace Terraria.ModLoader.IO
{
    public sealed class TagCompound : Dictionary<string, object>
    {
        public string GetString(string key) => TryGetValue(key, out object? value) ? (string)value : "";
    }
}

namespace helluvia01
{
    internal enum ModPacketType { PactSeal = 6 }
    public sealed class helluvia01 { public ModPacket GetPacket() => new(); }
}

namespace helluvia01.Content.Mechanics.Perks
{
    internal static class InkPoolState
    {
        internal static void WriteState(BinaryWriter writer) => throw new NotSupportedException();
        internal static void ReadState(BinaryReader reader) => throw new NotSupportedException();
    }

    public enum PerkRarity { Profane, Cataclysmic, Diabolical, Ascendant, Angelic }
    public sealed record PerkDefinition(string Name, PerkRarity Rarity, int MaxStacks = 3);
    public static class PerkRegistry
    {
        private static readonly Dictionary<string, PerkDefinition> Definitions = new();
        static PerkRegistry() { foreach (var rarity in Enum.GetValues<PerkRarity>()) Definitions.Add(rarity.ToString(), new(rarity.ToString(), rarity)); }
        public static bool TryGet(string id, out PerkDefinition? perk) => Definitions.TryGetValue(id, out perk);
    }
    public sealed class PerkPlayer : ModPlayer
    {
        internal readonly Dictionary<string, int> Stacks = new();
        public IReadOnlyDictionary<string, int> ActiveStacks => Stacks;
        public int GetStacks(string id) => Stacks.GetValueOrDefault(id);
        public int GetEffectiveStacks(string id) => GetStacks(id);
        internal void ApplySyncedStacks(Dictionary<string, int> snapshot)
        {
            Stacks.Clear();
            foreach (var pair in snapshot) Stacks.Add(pair.Key, pair.Value);
        }
    }
}