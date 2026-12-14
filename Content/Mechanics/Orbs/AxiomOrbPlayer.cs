#nullable enable
using System;
using System.IO;
using System.Numerics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Mechanics.Orbs;

/// <summary>
/// Глобальное хранилище скрытых Сфер Истинных Аксиом (Axiom Orbs) на уровне персонажа.
/// Не занимает слоты инвентаря и считывается боссами, кодексами и мировыми системами.
/// </summary>
public sealed class AxiomOrbPlayer : ModPlayer
{
    public const int MaxSupportedOrbs = 33;

    // Битовая маска открытых Сфер (поддержка до 64 уникальных Сфер в будущем)
    public ulong CollectedOrbMask { get; private set; }

    // Общее число уникальных открытых Сфер
    public int OrbCount => BitOperations.PopCount(CollectedOrbMask);

    // Временный флаг подавления пассивок пактов при срабатывании Hex (Neutralized)
    public bool IsHexNeutralized { get; set; }

    // Флаг активного эффекта Arcane Graze (при наличии Diabolical-перков в бою с Мастером)
    public int ArcaneGrazeTimer { get; set; }
    public float ArcaneGrazeBonusDamage { get; set; }

    public bool HasOrb(int orbId)
    {
        if (orbId < 0 || orbId >= 64)
            return false;

        return (CollectedOrbMask & (1UL << orbId)) != 0;
    }

    public bool UnlockOrb(int orbId)
    {
        if (orbId < 0 || orbId >= 64)
            return false;

        ulong bit = 1UL << orbId;
        if ((CollectedOrbMask & bit) != 0)
            return false;

        CollectedOrbMask |= bit;

        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            SyncOrbMask();

        return true;
    }

    /// <summary>
    /// Устанавливает заданное количество Сфер (используется для отладки и тестирования порогов).
    /// </summary>
    public void SetDebugOrbCount(int count)
    {
        int clamped = Math.Clamp(count, 0, MaxSupportedOrbs);
        CollectedOrbMask = clamped == 0 ? 0UL : (1UL << clamped) - 1UL;

        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            SyncOrbMask();
    }

    public override void ResetEffects()
    {
        IsHexNeutralized = false;

        if (ArcaneGrazeTimer > 0)
            ArcaneGrazeTimer--;
        else
            ArcaneGrazeBonusDamage = 0f;
    }

    public override void ModifyWeaponDamage(Item item, ref StatModifier damage)
    {
        if (ArcaneGrazeTimer > 0 && ArcaneGrazeBonusDamage > 0f)
            damage += ArcaneGrazeBonusDamage;
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        ConsumeGrazeCharge();
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        ConsumeGrazeCharge();
    }

    private void ConsumeGrazeCharge()
    {
        if (ArcaneGrazeTimer > 0)
        {
            ArcaneGrazeTimer = 0;
            ArcaneGrazeBonusDamage = 0f;
        }
    }

    public override void SaveData(TagCompound tag)
    {
        tag["CollectedOrbMask"] = unchecked((long)CollectedOrbMask);
    }

    public override void LoadData(TagCompound tag)
    {
        if (tag.ContainsKey("CollectedOrbMask"))
            CollectedOrbMask = unchecked((ulong)tag.GetLong("CollectedOrbMask"));
    }

    public override void CopyClientState(ModPlayer targetCopy)
    {
        if (targetCopy is AxiomOrbPlayer clone)
            clone.CollectedOrbMask = CollectedOrbMask;
    }

    public override void SendClientChanges(ModPlayer clientPlayer)
    {
        if (clientPlayer is AxiomOrbPlayer clone && clone.CollectedOrbMask != CollectedOrbMask)
            SyncOrbMask();
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)OrbNetMessageType.SyncOrbMask);
        packet.Write((byte)Player.whoAmI);
        packet.Write(CollectedOrbMask);
        packet.Send(toWho, fromWho);
    }

    private void SyncOrbMask()
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)OrbNetMessageType.SyncOrbMask);
        packet.Write((byte)Player.whoAmI);
        packet.Write(CollectedOrbMask);
        packet.Send();
    }

    public static void HandlePacket(BinaryReader reader, int whoAmI)
    {
        byte playerIndex = reader.ReadByte();
        ulong mask = reader.ReadUInt64();

        if (playerIndex < Main.maxPlayers && Main.player[playerIndex].active)
        {
            var orbPlayer = Main.player[playerIndex].GetModPlayer<AxiomOrbPlayer>();
            orbPlayer.CollectedOrbMask = mask;

            if (Main.netMode == NetmodeID.Server)
                orbPlayer.SyncPlayer(-1, whoAmI, false);
        }
    }
}

public enum OrbNetMessageType : byte
{
    SyncOrbMask = 1
}

/// <summary>
/// Чат-команда для быстрого тестирования скейла боссов от количества Сфер: /axiomorbs 0..11
/// </summary>
public sealed class AxiomOrbDebugCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "axiomorbs";
    public override string Usage => "/axiomorbs <0-33>";
    public override string Description => "Sets the current character's Axiom Orb count for testing.";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (args.Length == 0 || !int.TryParse(args[0], out int count))
        {
            caller.Reply("Usage: /axiomorbs <0-33>");
            return;
        }

        var orbPlayer = caller.Player.GetModPlayer<AxiomOrbPlayer>();
        orbPlayer.SetDebugOrbCount(count);
        caller.Reply($"Axiom Orbs bound to vessel: {orbPlayer.OrbCount}");
    }
}