#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    private const int WardIntermissionDuration = 300; // 5 сек между сферами триады

    private int _nextWardSlot; // 0 = Ruby, 1 = Black, 2 = White
    private int _activeWardSlot = -1;
    private int _wardIntermissionTicks;

    private ulong _voidSkyUntil;
    private ulong _ivorySkyUntil;
    private int _blackIndex = -1;
    private int _whiteIndex = -1;

    internal bool VoidSkyActive => Main.GameUpdateCount < _voidSkyUntil;
    internal bool IvorySkyActive => Main.GameUpdateCount < _ivorySkyUntil;

    internal MinaAmuletWardOrbProjectile? BlackWard => ResolveWardBySlot(_blackIndex, 1);
    internal MinaAmuletWardOrbProjectile? WhiteWard => ResolveWardBySlot(_whiteIndex, 2);

    private MinaAmuletWardOrbProjectile? ResolveWardBySlot(int projIndex, int slot)
    {
        if (projIndex < 0 || projIndex >= Main.maxProjectiles)
            return null;
        Projectile p = Main.projectile[projIndex];
        return p.active && (int)p.ai[0] == NPC.whoAmI && (int)p.ai[1] == slot
            ? p.ModProjectile as MinaAmuletWardOrbProjectile
            : null;
    }

    internal void OpenVoidSky(int index)
    {
        _voidSkyUntil = Main.GameUpdateCount + 2;
        _blackIndex = index;
    }

    internal void OpenIvorySky(int index)
    {
        _ivorySkyUntil = Main.GameUpdateCount + 2;
        _whiteIndex = index;
        RubySkyRevealed=true;
    }

    internal int GetWardBaseDamage() => GetScaledProjectileDamage(0.75f);

    internal bool AnyWardHolding =>
        RubyWard?.Holding == true || BlackWard?.BlackHolding == true || WhiteWard?.WhiteHolding == true;

    internal void TickTriadWardCoordinator()
    {
        if (_wardIntermissionTicks > 0)
            _wardIntermissionTicks--;

        if (_activeWardSlot >= 0)
        {
            bool stillActive = false;
            int wardType = ModContent.ProjectileType<MinaAmuletWardOrbProjectile>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.type == wardType && (int)p.ai[0] == NPC.whoAmI && (int)p.ai[1] == _activeWardSlot && p.ai[2] > 0f)
                {
                    stillActive = true;
                    break;
                }
            }
            if (!stillActive)
                _activeWardSlot = -1;
        }
    }

    internal void ResetTriadWardCoordinator()
    {
        _activeWardSlot = -1;
        _nextWardSlot = 0;
        _wardIntermissionTicks = 0;
        _voidSkyUntil = 0;
        _ivorySkyUntil = 0;
    }

    /// <summary>
    /// Моментально прерывает любую активную атаку сфер Триады (Красную, Чёрную или Белую),
    /// гасит все их небеса/конусы/звёзды и возвращает орбы на спокойную орбиту.
    /// </summary>
    internal void InterruptAllWards(int cooldownTicks = 240)
    {
        _activeWardSlot = -1;
        _wardIntermissionTicks = cooldownTicks;
        _starsUntil = 0;
        _voidSkyUntil = 0;
        _ivorySkyUntil = 0;
        _waitingForRuby = false;
        _gestureValid = false;
        _gestureHeld = false;

        int wardType = ModContent.ProjectileType<MinaAmuletWardOrbProjectile>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.type == wardType && (int)p.ai[0] == NPC.whoAmI &&
                p.ModProjectile is MinaAmuletWardOrbProjectile ward)
            {
                ward.ForceInterruptToOrbit(NPC.Center, cooldownTicks);
            }
        }
    }

    internal bool CanSendWard(int slot) =>
        CanSendRuby
        && _wardIntermissionTicks <= 0
        && (_activeWardSlot < 0 || _activeWardSlot == slot)
        && _nextWardSlot == slot;

    internal void ClaimWardSlot(int slot)
    {
        _activeWardSlot = slot;
    }

    internal void ReleaseWardSlot(int completedSlot)
    {
        _activeWardSlot = -1;
        _nextWardSlot = (completedSlot + 1) % 3;
        _wardIntermissionTicks = WardIntermissionDuration;
    }

    internal void DebugWard(int slot, string key, Player player)
    {
        int wardType = ModContent.ProjectileType<MinaAmuletWardOrbProjectile>();
        if (CountOwnedProjectiles(wardType) < 3)
        {
            ClearTransientAttackProjectiles(includeWards: true);
            SpawnAmuletWardOrbs();
        }

        _activeWardSlot = slot;
        _nextWardSlot = slot;
        _wardIntermissionTicks = 0;

        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.ModProjectile is not MinaAmuletWardOrbProjectile ward || (int)p.ai[0] != NPC.whoAmI)
                continue;

            int s = (int)p.ai[1];
            if (s != slot)
            {
                p.ai[2] = -600;
                p.netUpdate = true;
                continue;
            }

            if (slot == 0) ward.DebugStart(key, player);
            else if (slot == 1) ward.DebugStartBlack(key, player);
            else if (slot == 2) ward.DebugStartWhite(key, player);
        }
    }
}

