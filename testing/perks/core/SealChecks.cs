using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using helluvia01.Content.Mechanics.Perks;

internal static class SealChecks
{
    private static void Check(bool condition, string expectation)
    {
        if (!condition) throw new Exception(expectation);
    }

    public static void Run(Player player)
    {
        const string selected = "Cataclysmic";
        var seal = player.Seal;
        Check(seal.SealedPactId == selected && seal.IsSealed(selected), "Last selected pact should be sealed");
        Check(!seal.IsSealed("Diabolical"), "Only the latest selection is sealed");
        player.Perks.Stacks["Ascendant"] = 1;
        player.Perks.Stacks["Angelic"] = 1;
        Check(!seal.CanSeal("Heretic") && !seal.CanSeal("Ascendant") && !seal.CanSeal("Angelic"), "Only supported regular pacts are sealable");
        var tag = new TagCompound();
        seal.SaveData(tag);
        player.armor[3] = new Item();
        player.armor[13] = new Item(1);
        Check(!seal.HasEquippedSeal && !seal.IsSealed(selected), "Vanity cannot suppress a downside");
        player.SlotsUnlocked = false;
        player.armor[8] = new Item(1);
        Check(!seal.HasEquippedSeal, "Locked accessory slot does not count");
        var restored = new PactSealPlayer { Player = player };
        restored.LoadData(tag);
        Check(restored.SealedPactId == selected && !restored.IsSealed(selected), "Saved selection stays inactive without equip");
        player.SlotsUnlocked = true;
        Check(restored.IsSealed(selected), "Equip reactivates saved selection");
        restored.RequestToggleSeal(selected);
        Check(restored.SealedPactId == "", "Toggling same pact clears selection");

        Terraria.Main.netMode = NetmodeID.MultiplayerClient;
        Terraria.Main.player[0] = player;
        player.Perks.Stacks["Angelic"] = 100;
        player.Seal.SyncPlayer(-1, -1, true);
        player.Seal.RequestToggleSeal("Diabolical");
        Check(seal.SealedPactId == selected, "Toggle is not optimistic");
        var owner = new Player();
        var witness = Terraria.Main.player[1];
        Terraria.Main.player[0] = owner;
        Terraria.Main.netMode = NetmodeID.Server;
        Deliver(0, 0);
        Check(owner.Seal.SealedPactId == selected && owner.Perks.GetStacks("Profane") == 2, "Server restores character snapshot");
        Check(owner.Perks.GetStacks("Angelic") == 3, "Replicated ranks are capped without changing the owner save");
        Deliver(1, 0);
        Check(owner.Seal.SealedPactId == selected, "Server rejects unequipped request");
        owner.armor[3] = new Item(1);
        Deliver(1, 0);
        Check(owner.Seal.SealedPactId == "Diabolical", "Server accepts equipped owner toggle");
        Deliver(0, 0);
        Check(owner.Seal.SealedPactId == "Diabolical", "Server ignores repeated imports");
        Terraria.Main.netMode = NetmodeID.MultiplayerClient;
        Terraria.Main.myPlayer = 1;
        Terraria.Main.player[0] = witness;
        Deliver(2, 0);
        Deliver(4, 0);
        Check(witness.Seal.SealedPactId == "Diabolical" && witness.Perks.GetStacks("Profane") == 2, "Observer receives stacks and toggle");

        Terraria.Main.player[0] = player;
        Terraria.Main.myPlayer = 0;
        Check(player.Perks.GetStacks("Angelic") == 100, "Owner save was not overwritten");
        player.Perks.Stacks.Remove(selected);
        player.Seal.OnStacksChanged();
        Check(player.Seal.SealedPactId == "", "Unbinding final rank clears selection");
        player.Perks.Stacks["Profane"] = 1;
        player.Seal.PostUpdate();
        Terraria.Main.player[0] = owner;
        Terraria.Main.netMode = NetmodeID.Server;
        Deliver(5, 0);
        Check(owner.Perks.GetStacks("Profane") == 1 && owner.Perks.GetStacks(selected) == 0, "Bind/unbind updates replicate");
        Terraria.Main.player[0] = witness;
        Terraria.Main.netMode = NetmodeID.MultiplayerClient;
        Terraria.Main.myPlayer = 1;
        Deliver(6, 0);
        Check(witness.Perks.GetStacks("Profane") == 1 && witness.Perks.GetStacks(selected) == 0, "Observer receives post-join updates");
        witness.Seal.PlayerDisconnect();
        Check(witness.Perks.GetStacks("Profane") == 0 && witness.Seal.SealedPactId == "", "Disconnect removes remote state before slot reuse");
    }

    private static void Deliver(int packet, int sender)
    {
        using var reader = new BinaryReader(new MemoryStream(ModPacket.Sent[packet].Bytes));
        reader.ReadByte(); // Root mod packet identifier.
        PactSealPackets.Receive(reader, sender);
    }
}