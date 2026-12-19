#nullable enable
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Mechanics.Perks;

public sealed class PactSealPlayer : ModPlayer
{
    private const string SaveKey = "SealedPactId";
    private string _selectedPact = string.Empty;
    private bool _sentCharacter;
    private bool _stacksDirty;
    internal bool ReceivedCharacter { get; set; }

    /// <summary>The selected pact, or an empty string. Selection persists while unequipped.</summary>
    public string SealedPactId => OwnsSealablePact(_selectedPact, out _) ? _selectedPact : string.Empty;

    /// <summary>Tests current functional accessory slots, not inventory, vanity or inactive loadouts.</summary>
    public bool HasEquippedSeal
    {
        get
        {
            if (!Player.active || Player.dead || !ModContent.TryFind<ModItem>("helluvia01", "PalladiumSeal", out var seal))
                return false;

            int type = seal.Type;
            for (int i = 3; i < 10; i++)
            {
                if (Player.armor[i].type == type && !Player.armor[i].IsAir && Player.IsItemSlotUnlockedAndUsable(i))
                    return true;
            }

            using var current = new Main.CurrentPlayerOverride(Player);
            var loader = LoaderManager.Get<AccessorySlotLoader>();
            foreach (var slot in ModContent.GetContent<ModAccessorySlot>())
            {
                Item item = slot.FunctionalItem;
                if (item.type == type && !item.IsAir && loader.ModdedIsSpecificItemSlotUnlockedAndUsable(slot.Type, Player, vanity: false))
                    return true;
            }
            return false;
        }
    }

    public bool CanSeal(string id) => OwnsSealablePact(id, out _) && HasEquippedSeal;

    public bool IsSealed(string id) => _selectedPact == id && CanSeal(id);

    /// <summary>Requests a selection change from a local character. The server commits multiplayer changes.</summary>
    public void RequestToggleSeal(string id)
    {
        if (Main.netMode == NetmodeID.Server || Main.myPlayer != Player.whoAmI || !CanSeal(id))
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            SendCharacterChanges();
            PactSealPackets.SendToggle(id);
        }
        else
        {
            TryToggle(id);
        }
    }

    private bool OwnsSealablePact(string id, out float remaining)
    {
        remaining = 1f;
        if (string.IsNullOrEmpty(id) || id.Length > PactSealPackets.MaxIdLength ||
            !Player.TryGetModPlayer(out PerkPlayer perks) || perks.GetStacks(id) <= 0 ||
            !PerkRegistry.TryGet(id, out var perk) || perk == null)
            return false;

        remaining = perk.Rarity switch
        {
            PerkRarity.Profane => 0f,
            PerkRarity.Cataclysmic => 0.4f,
            PerkRarity.Diabolical => 0.6f,
            _ => 1f
        };
        return remaining < 1f;
    }

    internal float RemainingDownside(string id) =>
        _selectedPact == id && OwnsSealablePact(id, out float remaining) && HasEquippedSeal ? remaining : 1f;

    internal bool TryToggle(string id)
    {
        if (!CanSeal(id))
            return false;
        _selectedPact = _selectedPact == id ? string.Empty : id;
        return true;
    }

    // Initial character import may restore an unequipped selection. It is inert until the slot is functional.
    internal void ApplySelection(string id) => _selectedPact = OwnsSealablePact(id, out _) ? id : string.Empty;

    internal void OnStacksChanged()
    {
        ApplySelection(_selectedPact);
        if (Main.netMode == NetmodeID.MultiplayerClient && Main.myPlayer == Player.whoAmI)
            _stacksDirty = true;
        else if (Main.netMode == NetmodeID.Server && Player.active)
            PactSealPackets.SendState(this, ignore: Player.whoAmI);
    }

    public override void SaveData(TagCompound tag)
    {
        if (SealedPactId is { Length: > 0 } id)
            tag[SaveKey] = id;
    }

    public override void LoadData(TagCompound tag)
    {
        // ModPlayer load ordering is not guaranteed: validate against stacks when the ID is queried.
        string id = tag.GetString(SaveKey) ?? string.Empty;
        _selectedPact = id.Length <= PactSealPackets.MaxIdLength ? id : string.Empty;
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (Main.netMode == NetmodeID.Server)
            PactSealPackets.SendState(this, toWho, fromWho);
        else if (Main.netMode == NetmodeID.MultiplayerClient && newPlayer && Main.myPlayer == Player.whoAmI)
        {
            PactSealPackets.SendCharacter(this);
            _sentCharacter = true;
            _stacksDirty = false;
        }
    }

    public override void PostUpdate() => SendCharacterChanges();

    public override void PlayerDisconnect()
    {
        // This hook runs for remote players, not the client character that owns the save.
        ReceivedCharacter = false;
        _selectedPact = string.Empty;
        Player.GetModPlayer<PerkPlayer>().ApplySyncedStacks(new());
    }

    private void SendCharacterChanges()
    {
        if (!_sentCharacter || !_stacksDirty || Main.netMode != NetmodeID.MultiplayerClient || Main.myPlayer != Player.whoAmI)
            return;
        _stacksDirty = false;
        PactSealPackets.SendUpdatedStacks(this);
    }
}