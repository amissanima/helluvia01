#nullable enable
using System;
using System.IO;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

/// <summary>Gameplay world state, separate from the Codex preview's cosmetic ink.</summary>
public sealed class InkPoolState : ModSystem
{
    private static int _owner = -1;
    private static Vector2 _center;
    private static float _maxRadius;
    private static ulong _end;
    private static ulong _nextSpawn;
    private const int Duration = 420;
    private const int RespawnDelay = 90;

    internal static void TrySpawn(Player owner, float radius)
    {
        ulong now = Main.GameUpdateCount;
        if (Main.netMode == NetmodeID.MultiplayerClient || !owner.active || owner.dead || now < _nextSpawn)
            return;

        Vector2 center = owner.MountedCenter + new Vector2(Main.rand.NextFloat(-380f, 380f), Main.rand.NextFloat(-210f, 210f));
        SetPool(owner.whoAmI, center, radius, Duration);
        _nextSpawn = now + Duration + RespawnDelay;
        if (Main.netMode == NetmodeID.Server)
            PactSealPackets.SendInkPool();
    }

    internal static Player? FindOwner(Vector2 point)
    {
        if (!TryGetArea(out Vector2 center, out float radius) || Vector2.DistanceSquared(point, center) > radius * radius)
            return null;

        Player owner = Main.player[_owner];
        return owner.active && !owner.dead && owner.TryGetModPlayer(out PerkPlayer perks) &&
            perks.GetEffectiveStacks(nameof(InkBleedCovenantPerk)) > 0 ? owner : null;
    }

    internal static bool TryGetArea(out Vector2 center, out float radius)
    {
        center = _center;
        radius = 0f;
        ulong now = Main.GameUpdateCount;
        if ((uint)_owner >= Main.maxPlayers || now >= _end)
            return false;

        float age = 1f - (_end - now) / (float)Duration;
        float spread = 1f - MathF.Pow(1f - Math.Clamp(age / 0.18f, 0f, 1f), 3.2f);
        radius = _maxRadius * (0.18f + 0.82f * spread);
        return true;
    }

    private static void SetPool(int owner, Vector2 center, float radius, int remaining)
    {
        ulong now = Main.GameUpdateCount;
        bool samePool = _owner == owner && _center == center && _maxRadius == radius && _end > now;
        _owner = owner;
        _center = center;
        _maxRadius = radius;
        _end = now + (ulong)remaining;
        if (!Main.dedServ && !samePool)
            CovenantVisualSystem.SpawnWorldInkPool(center, radius, remaining);
    }

    public override void ClearWorld()
    {
        _owner = -1;
        _end = _nextSpawn = 0;
    }

    public override void NetSend(BinaryWriter writer) => WriteState(writer);
    public override void NetReceive(BinaryReader reader) => ReadState(reader);

    internal static void WriteState(BinaryWriter writer)
    {
        ulong now = Main.GameUpdateCount;
        bool active = (uint)_owner < Main.maxPlayers && _end > now;
        writer.Write(active);
        if (!active)
            return;

        writer.Write((byte)_owner);
        writer.Write(_center.X);
        writer.Write(_center.Y);
        writer.Write(_maxRadius);
        writer.Write((ushort)(_end - now));
    }

    internal static void ReadState(BinaryReader reader)
    {
        if (!reader.ReadBoolean())
        {
            _owner = -1;
            _end = 0;
            return;
        }

        int owner = reader.ReadByte();
        Vector2 center = new(reader.ReadSingle(), reader.ReadSingle());
        float radius = reader.ReadSingle();
        int remaining = reader.ReadUInt16();
        if (owner >= Main.maxPlayers || !float.IsFinite(center.X) || !float.IsFinite(center.Y) || !float.IsFinite(radius) ||
            radius < 40f || radius > 2048f || remaining is <= 0 or > Duration)
            return;

        SetPool(owner, center, radius, remaining);
    }
}
