using System;
using System.Collections.Generic;
using System.IO;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;

namespace helluvia01.Content.Mechanics.TinkerWands.Projectiles;

// One length-delimited record so unknown versions cannot consume another GlobalProjectile's data.
internal static class WandShotWire
{
    internal const int Nodes = 48, Depth = 7, FrameBytes = 2048, MaxDamage = 1000000;
    private const int PactShift = 19;
    private const int KnownFlags = 0x7ffff | ((int)WandPactMark.All << PactShift);
    internal static float Finite(float value, float min, float max) => float.IsFinite(value) ? Math.Clamp(value, min, max) : min;

    // Snapshot at the muzzle. Every descendant uses its already scaled damage thereafter.
    internal static CompiledShot Snapshot(CompiledShot s, Func<int, float> damage, ref int remaining, int depth = 0, int crit = 0)
    {
        if (s == null || remaining <= 0 || depth >= Depth || SpellRegistry.Get(s.SpellId)?.GetProjectileType == null) return null;
        remaining--;
        var children = new List<CompiledShot>();
        if (s.TriggerPayload != null)
            for (int i = 0; i < Math.Min(Nodes, s.TriggerPayload.Count) && remaining > 0; i++)
            {
                var child = Snapshot(s.TriggerPayload[i], damage, ref remaining, depth + 1, crit);
                if (child != null) children.Add(child);
            }
        return s with
        {
            Damage = s.Damage <= 0 ? 0 : (int)Finite(damage(s.Damage), 1, MaxDamage),
            Speed = Finite(s.Speed, 0, 96),
            LifetimeTicks = Math.Clamp(s.LifetimeTicks, 1, 3600),
            SpreadDegrees = Finite(s.SpreadDegrees, 0, 180),
            BurstCount = Math.Clamp(s.BurstCount, 1, 16),
            DamageFieldStacks = Math.Clamp(s.DamageFieldStacks, 0, 8),
            VisualOverloadTier = Math.Clamp(s.VisualOverloadTier, 0, 8),
            CritChanceBonus = Math.Clamp(s.CritChanceBonus + crit, 0, 1300),
            CritOnWetBonus = Math.Clamp(s.CritOnWetBonus, 0, 1300),
            PactMarks = s.PactMarks & WandPactMark.All,
            TriggerPayload = children
        };
    }

    internal static void Write(BinaryWriter w, CompiledShot s, ref int remaining, int depth = 0, int crit = 0)
    {
        if (--remaining < 0 || depth >= Depth || s.TriggerPayload.Count > Nodes) throw new InvalidDataException();
        w.Write((byte)s.SpellId); w.Write(s.Damage); w.Write(s.Speed); w.Write((ushort)s.LifetimeTicks); w.Write(s.SpreadDegrees);
        w.Write((byte)s.BurstCount); w.Write((ushort)s.CritChanceBonus); w.Write((ushort)s.CritOnWetBonus);
        w.Write((byte)s.DamageFieldStacks); w.Write((byte)s.VisualOverloadTier);
        int flags = 0;
        if (s.IsNolla) flags |= 1 << 0;
        if (s.IsAccelerating) flags |= 1 << 1;
        if (s.IsHeavyVisual) flags |= 1 << 2;
        if (s.IsHoming) flags |= 1 << 3;
        if (s.IsPiercing) flags |= 1 << 4;
        if (s.HasOrbitLarpa) flags |= 1 << 5;
        if (s.IsLarpaCopy) flags |= 1 << 6;
        if (s.SpawnAtCursor) flags |= 1 << 7;
        if (s.ScalesDamageWithSpeed) flags |= 1 << 8;
        if (s.IsPingPong) flags |= 1 << 9;
        if (s.IsSpiralArc) flags |= 1 << 10;
        if (s.IsPhasing) flags |= 1 << 11;
        if (s.IsBoomerang) flags |= 1 << 12;
        if (s.HasChaosLarpa) flags |= 1 << 13;
        if (s.IsExplosive) flags |= 1 << 14;
        if (s.FriendlyFire) flags |= 1 << 15;
        if (s.IsMatterEater) flags |= 1 << 16;
        if (s.AppliesWet) flags |= 1 << 17;
        if (s.IsBloodToPower) flags |= 1 << 18;
        // Visual attribution fits in previously unused flag bits; the resolved numbers are already on the wire.
        flags |= (int)(s.PactMarks & WandPactMark.All) << PactShift;
        w.Write(flags); w.Write((byte)s.TriggerPayload.Count);
        foreach (var child in s.TriggerPayload) Write(w, child, ref remaining, depth + 1);
    }

    internal static CompiledShot Read(BinaryReader r, ref int remaining, int depth = 0)
    {
        if (--remaining < 0 || depth >= Depth) throw new InvalidDataException();
        var id = (SpellId)r.ReadByte(); int damage = r.ReadInt32(); float speed = r.ReadSingle(); int life = r.ReadUInt16(); float spread = r.ReadSingle();
        int burst = r.ReadByte(), crit = r.ReadUInt16(), wetCrit = r.ReadUInt16(), field = r.ReadByte(), tier = r.ReadByte(), flags = r.ReadInt32(), count = r.ReadByte();
        if (SpellRegistry.Get(id)?.GetProjectileType == null || damage is < 0 or > MaxDamage || !float.IsFinite(speed) || speed is < 0 or > 96 ||
            !float.IsFinite(spread) || spread is < 0 or > 180 || life is < 1 or > 3600 || burst is < 1 or > 16 || crit > 1300 || wetCrit > 1300 ||
            field > 8 || tier > 8 || (flags & ~KnownFlags) != 0 || count > remaining) throw new InvalidDataException();
        var children = new List<CompiledShot>(count);
        for (int i = 0; i < count; i++) children.Add(Read(r, ref remaining, depth + 1));
        return new CompiledShot
        {
            SpellId = id,
            Damage = damage,
            Speed = speed,
            LifetimeTicks = life,
            SpreadDegrees = spread,
            BurstCount = burst,
            CritChanceBonus = crit,
            CritOnWetBonus = wetCrit,
            DamageFieldStacks = field,
            VisualOverloadTier = tier,
            TriggerPayload = children,
            IsNolla = (flags & (1 << 0)) != 0,
            IsAccelerating = (flags & (1 << 1)) != 0,
            IsHeavyVisual = (flags & (1 << 2)) != 0,
            IsHoming = (flags & (1 << 3)) != 0,
            IsPiercing = (flags & (1 << 4)) != 0,
            HasOrbitLarpa = (flags & (1 << 5)) != 0,
            IsLarpaCopy = (flags & (1 << 6)) != 0,
            SpawnAtCursor = (flags & (1 << 7)) != 0,
            ScalesDamageWithSpeed = (flags & (1 << 8)) != 0,
            IsPingPong = (flags & (1 << 9)) != 0,
            IsSpiralArc = (flags & (1 << 10)) != 0,
            IsPhasing = (flags & (1 << 11)) != 0,
            IsBoomerang = (flags & (1 << 12)) != 0,
            HasChaosLarpa = (flags & (1 << 13)) != 0,
            IsExplosive = (flags & (1 << 14)) != 0,
            FriendlyFire = (flags & (1 << 15)) != 0,
            IsMatterEater = (flags & (1 << 16)) != 0,
            AppliesWet = (flags & (1 << 17)) != 0,
            IsBloodToPower = (flags & (1 << 18)) != 0,
            PactMarks = (WandPactMark)(flags >> PactShift),
        };
    }
}
