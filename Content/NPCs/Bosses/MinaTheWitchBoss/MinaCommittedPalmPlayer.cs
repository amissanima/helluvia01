#nullable enable
using System;
using System.IO;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using MonoMod.RuntimeDetour;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed class MinaCommittedPalmPlayer : ModPlayer
{
    private const int Slot = ImmunityCooldownID.Bosses;
    private static ulong _nextStrike;
    private readonly Dictionary<int, DashWindow> _windows = new();

    private sealed class DashWindow(MinaTheWitchBoss boss, ulong sequence)
    {
        internal readonly MinaTheWitchBoss Boss = boss;
        internal readonly ulong Sequence = sequence;
        internal int Remaining = MinaTheWitchBoss.PalmPursuitTicks;
        internal bool Evaded;
        internal bool ResultReceived;
        internal float Angle;
    }

    private Hook? _immunityHook;
    [ThreadStatic] private static Player? _piercingPlayer;
    [ThreadStatic] private static PlayerDeathReason? _piercingSource;
    private delegate bool CheckImmunity(Player player, PlayerDeathReason source, int slot, bool dodgeable);

    public override void Load()
    {
        if (!Main.dedServ)
            _immunityHook = new Hook(typeof(PlayerLoader).GetMethod(nameof(PlayerLoader.ImmuneTo))!,
                (Func<CheckImmunity, Player, PlayerDeathReason, int, bool, bool>)CheckPalmImmunity);
    }

    public override void Unload() => _immunityHook?.Dispose();

    private static bool CheckPalmImmunity(CheckImmunity orig, Player player, PlayerDeathReason source, int slot, bool dodgeable)
    {
        // Hurt calls ImmuneTo even with dodgeable:false. Skip it only for this exact hit,
        // not other hits dispatched by a mod hook or the separate dash counter.
        if (ReferenceEquals(player, _piercingPlayer) && ReferenceEquals(source, _piercingSource) && slot == Slot && !dodgeable)
            return false;
        return orig(player, source, slot, dodgeable);
    }

    public override void OnEnterWorld() => _windows.Clear();

    internal static ulong Begin(MinaTheWitchBoss boss, Player victim)
    {
        // The attack authority issues a key at real launch, never during the red tell.
        ulong sequence = ++_nextStrike;
        if (Main.netMode == NetmodeID.SinglePlayer)
            victim.GetModPlayer<MinaCommittedPalmPlayer>().Open(boss, sequence);
        else
            Send(boss, victim, global::helluvia01.ModPacketType.MinaPalmLaunch, sequence);
        return sequence;
    }

    internal static void Resolve(MinaTheWitchBoss boss, Player victim, ulong sequence, float angle)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            victim.GetModPlayer<MinaCommittedPalmPlayer>().AcceptImpact(boss, sequence, angle);
        else
            Send(boss, victim, global::helluvia01.ModPacketType.MinaCommittedPalm, sequence, angle);
    }

    private static void Send(MinaTheWitchBoss boss, Player victim, global::helluvia01.ModPacketType kind,
        ulong sequence, float? angle = null)
    {
        var packet = boss.Mod.GetPacket();
        packet.Write((byte)kind);
        packet.Write(sequence);
        packet.Write((short)boss.NPC.whoAmI);
        packet.Write((byte)victim.whoAmI);
        if (angle is float direction) packet.Write(direction);
        packet.Send(victim.whoAmI);
    }

    internal static void Receive(BinaryReader reader, bool launch)
    {
        // Only the server opens/resolves the timed window. There is no client dodge packet:
        // like the existing hurt path, the owner is where Terraria observes dash/hurt hooks.
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        ulong sequence = reader.ReadUInt64();
        int npc = reader.ReadInt16();
        int victim = reader.ReadByte();
        if (sequence == 0 || victim != Main.myPlayer || (uint)npc >= Main.maxNPCs ||
            !Main.npc[npc].active || Main.npc[npc].ModNPC is not MinaTheWitchBoss boss) return;
        var owner = Main.LocalPlayer.GetModPlayer<MinaCommittedPalmPlayer>();
        if (launch)
            owner.Open(boss, sequence);
        else
        {
            float angle = reader.ReadSingle();
            if (float.IsFinite(angle) && MathF.Abs(angle) <= MathHelper.Pi)
                owner.AcceptImpact(boss, sequence, angle);
        }
    }

    private void Open(MinaTheWitchBoss boss, ulong sequence)
    {
        int slot = boss.NPC.whoAmI;
        if (_windows.TryGetValue(slot, out var previous) && sequence <= previous.Sequence) return;
        _windows[slot] = new DashWindow(boss, sequence);
    }

    private void AcceptImpact(MinaTheWitchBoss boss, ulong sequence, float angle)
    {
        if (!_windows.TryGetValue(boss.NPC.whoAmI, out var window) || window.Sequence != sequence ||
            !ReferenceEquals(boss, window.Boss) || window.ResultReceived) return;
        window.ResultReceived = true;
        window.Angle = angle;
        if (window.Remaining == 0 && !window.Evaded)
            Apply(boss, angle);
        // A burst can deliver launch + impact before all six owner updates have run.
        // Hold this result until those updates finish, not until a network round trip.
    }

    internal bool ObserveDash(bool started)
    {
        bool usedForPalm = false;
        foreach (var entry in _windows)
        {
            DashWindow window = entry.Value;
            if (window.Remaining == 0) continue;
            NPC npc = Main.npc[entry.Key];
            if (!npc.active || !ReferenceEquals(npc.ModNPC, window.Boss))
            {
                window.Remaining = 0;
                window.ResultReceived = true;
                continue;
            }
            if (started && !Player.dead)
                window.Evaded = usedForPalm = true;
            if (--window.Remaining == 0 && window.ResultReceived && !window.Evaded)
                Apply(window.Boss, window.Angle);
        }
        return usedForPalm;
    }

    private void Apply(MinaTheWitchBoss boss, float angle)
    {
        if (!Player.active || Player.dead || Player.creativeGodMode) return;

        Vector2 direction = angle.ToRotationVector2();
        PlayerDeathReason source = PlayerDeathReason.ByNPC(boss.NPC.whoAmI);
        int cooldown = Player.hurtCooldowns[Slot];
        double damage;
        var previousPlayer = _piercingPlayer;
        var previousSource = _piercingSource;
        try
        {
            _piercingPlayer = Player;
            _piercingSource = source;
            // The Bosses slot ignores general immunity and checks just its own slot.
            // Preserve unrelated slots and the general immunity flag/timer without touching them.
            Player.hurtCooldowns[Slot] = 0;
            damage = Player.Hurt(source, Main.DamageVar(MinaBalanceProfile.Default.BasePalmStrikeDamage, -Player.luck),
                direction.X >= 0f ? 1 : -1, cooldownCounter: Slot, dodgeable: false);
        }
        finally
        {
            _piercingPlayer = previousPlayer;
            _piercingSource = previousSource;
            if (!Player.dead)
                Player.hurtCooldowns[Slot] = Math.Max(cooldown, Player.hurtCooldowns[Slot]);
        }
        if (damage <= 0) return;
        ScreenPostProcessSystem.MinaImpact(false);
        boss.TriggerThroughPierceEruption(Player, direction, confirmedDashHit: true);
    }
}