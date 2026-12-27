#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Perks;

namespace helluvia01.Content.Mechanics.Righteousness;

public sealed class RighteousnessPlayer : ModPlayer
{
    private const float SyncEpsilon = 0.25f;

    private float _value;
    private int _driftTimer;
    private int _occultActivityTicks;
    private int _tier1CorruptActivityTicks;
    private float _tier1CorruptRatePeak;
    private int _tier1UseImpulseCooldown;
    private int _devourCooldownTicks;
    private float _lastSyncedValue;

    private readonly HashSet<string> _unlockedAngelicRewards = new(StringComparer.Ordinal);

    public float Value => _value;
    public AlignmentPhase Phase => RighteousnessConfig.EvaluatePhase(_value);
    public float LastDriftPerInterval { get; private set; }

    public float CorruptionRatio => _value < 0f ? Math.Clamp(-_value / 100f, 0f, 1f) : 0f;
    public float RighteousnessRatio => _value > 0f ? Math.Clamp(_value / 100f, 0f, 1f) : 0f;

    public bool IsCorrupted => Phase < AlignmentPhase.Unmarked;
    public bool IsRighteous => Phase > AlignmentPhase.Unmarked;

    public bool HasPortalSanctuaryPass { get; private set; }
    public int TotalSanctuaryOfferings { get; private set; }
    public IReadOnlyCollection<string> UnlockedAngelicRewards => _unlockedAngelicRewards;

    public bool CanEnterSanctuary =>
        Phase >= RighteousnessConfig.DirectSanctuaryAccessPhase || HasPortalSanctuaryPass;

    public float PriceMultiplier => IsCorrupted
        ? MathHelper.Lerp(1f, RighteousnessConfig.MaxCorruptPriceMultiplier, CorruptionRatio)
        : MathHelper.Lerp(1f, RighteousnessConfig.MinRighteousPriceMultiplier, RighteousnessRatio);

    public float PotionHealMultiplier => IsCorrupted
        ? MathHelper.Lerp(1f, 1f - RighteousnessConfig.MaxCorruptHealPenalty, CorruptionRatio)
        : MathHelper.Lerp(1f, 1f + RighteousnessConfig.MaxRighteousHealBonus, RighteousnessRatio);

    public float DistortionMultiplier => IsRighteous
        ? MathHelper.Lerp(1f, 1f - RighteousnessConfig.MaxRighteousDistortionCut, RighteousnessRatio)
        : 1f;

    public float OccultDamageBonus => Phase switch
    {
        AlignmentPhase.Apostate => RighteousnessConfig.ApostateOccultDamageBonus,
        AlignmentPhase.Anathema => RighteousnessConfig.AnathemaOccultDamageBonus,
        _ => 0f
    };

    public bool MeetsCorruptionRank(AlignmentPhase requiredCorruptPhase)
    {
        if (requiredCorruptPhase >= AlignmentPhase.Unmarked)
            return true;

        return Phase <= requiredCorruptPhase;
    }

    public bool MeetsRighteousnessRank(AlignmentPhase requiredRighteousPhase)
    {
        if (requiredRighteousPhase <= AlignmentPhase.Unmarked)
            return true;

        return Phase >= requiredRighteousPhase;
    }

    public void NotifyOccultWeaponActivity()
    {
        _occultActivityTicks = RighteousnessConfig.OccultWeaponActivityWindowTicks;
    }

    /// <summary>
    /// Фиксирует ношение или активное использование вещи 1-го уровня коррапта (AlignmentPhase.Tainted),
    /// начисляющей коррапт-поинты вместо блокировки/убийства игрока.
    /// </summary>
    public void NotifyTier1CorruptItemActivity(float rateMultiplier = 1f, bool applyUseImpulse = false)
    {
        float mult = Math.Clamp(rateMultiplier, 0.25f, 3.0f);
        _tier1CorruptActivityTicks = Math.Max(_tier1CorruptActivityTicks, RighteousnessConfig.OccultWeaponActivityWindowTicks);
        _tier1CorruptRatePeak = MathF.Max(_tier1CorruptRatePeak, mult);

        if (applyUseImpulse && _tier1UseImpulseCooldown <= 0)
        {
            _tier1UseImpulseCooldown = 90; // Не чаще раза в 1.5 сек при активной стрельбе/ударах
            bool isAuthority = Main.netMode == NetmodeID.SinglePlayer ||
                               (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer);
            if (isAuthority)
                ModifyRighteousness(RighteousnessConfig.Tier1CorruptUseImpulse * mult, sync: true);
        }
    }

    public void ModifyRighteousness(float delta, bool sync = true)
    {
        if (!float.IsFinite(delta) || MathF.Abs(delta) < 0.0001f)
            return;

        AlignmentPhase oldPhase = Phase;
        _value = Math.Clamp(_value + delta, RighteousnessConfig.MinValue, RighteousnessConfig.MaxValue);
        AlignmentPhase newPhase = Phase;

        if (newPhase != oldPhase)
            OnPhaseChanged(oldPhase, newPhase);

        if (sync && Main.netMode != NetmodeID.SinglePlayer &&
            (newPhase != oldPhase || MathF.Abs(_value - _lastSyncedValue) >= SyncEpsilon))
        {
            _lastSyncedValue = _value;
            RighteousnessPackets.SendState(Player, this);
        }
    }

    public void GrantPortalSanctuaryPass()
    {
        if (HasPortalSanctuaryPass)
            return;

        HasPortalSanctuaryPass = true;
        if (Main.netMode != NetmodeID.SinglePlayer)
            RighteousnessPackets.SendState(Player, this);
    }

    public bool TrySubmitSanctuaryOffering(Item item, string? rewardUnlockId = null)
    {
        if (item.IsAir || item.ModItem is not ISanctuaryOfferingItem offering)
            return false;

        item.stack--;
        if (item.stack <= 0)
            item.TurnToAir();

        TotalSanctuaryOfferings++;
        if (!string.IsNullOrWhiteSpace(rewardUnlockId))
            _unlockedAngelicRewards.Add(rewardUnlockId);

        ModifyRighteousness(MathF.Abs(offering.RighteousnessGain), sync: true);
        return true;
    }

    public bool HasUnlockedAngelicReward(string rewardId) => _unlockedAngelicRewards.Contains(rewardId);

    public bool TryEnforceCorruptionGate(Item item, bool isActiveUse = false)
    {
        if (item.ModItem is not ICorruptionGatedItem gated)
            return true;

        // ВАЖНОЕ ПРАВИЛО: вещи с корраптом 1-го уровня (Tainted) можно свободно носить и использовать!
        // Вместо пожирания они начисляют игроку коррапт-поинты.
        if (RighteousnessConfig.IsWearableCorruptionGate(gated.RequiredCorruptionPhase))
        {
            NotifyTier1CorruptItemActivity(gated.Tier1CorruptionRateMultiplier, applyUseImpulse: isActiveUse);
            return true;
        }

        if (MeetsCorruptionRank(gated.RequiredCorruptionPhase))
            return true;

        if (_devourCooldownTicks > 0 || Player.dead || !Player.active)
            return false;

        _devourCooldownTicks = 60;
        gated.OnDevourPlayer(Player);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.55f, Volume = 1.0f }, Player.Center);
            if (Main.myPlayer == Player.whoAmI)
            {
                ScreenPostProcessSystem.TriggerFisheye(Player.MountedCenter, strength: -0.65f, radius: 1.0f, decay: 0.10f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    new Color(195, 10, 32),
                    peakAlpha: 0.55f,
                    fadeInTicks: 1,
                    fadeOutTicks: 24,
                    worldCenter: Player.MountedCenter
                );
            }
        }

        string requiredName = RighteousnessConfig.GetPhaseDisplayName(gated.RequiredCorruptionPhase);
        string reasonText = gated.DevourDeathReason(Player)
            ?? $"{Player.name} was devoured by {item.Name} (requires {requiredName}).";

        if (Main.netMode != NetmodeID.MultiplayerClient || Player.whoAmI == Main.myPlayer)
        {
            Player.immune = false;
            Player.immuneTime = 0;
            Player.KillMe(
                PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral(reasonText)),
                Math.Max(9999, Player.statLifeMax2 * 10),
                0
            );
        }

        return false;
    }

    public override void OnEnterWorld()
    {
        _driftTimer = 0;
        _occultActivityTicks = 0;
        _tier1CorruptActivityTicks = 0;
        _tier1CorruptRatePeak = 0f;
        _tier1UseImpulseCooldown = 0;
        _devourCooldownTicks = 0;
        LastDriftPerInterval = 0f;
        _lastSyncedValue = _value;
    }

    public override void PostUpdate()
    {
        if (_occultActivityTicks > 0)
            _occultActivityTicks--;

        if (_tier1CorruptActivityTicks > 0)
        {
            _tier1CorruptActivityTicks--;
            if (_tier1CorruptActivityTicks == 0)
                _tier1CorruptRatePeak = 0f;
        }

        if (_tier1UseImpulseCooldown > 0)
            _tier1UseImpulseCooldown--;

        if (_devourCooldownTicks > 0)
            _devourCooldownTicks--;

        if (!Player.active || Player.dead)
            return;

        bool isAuthority = Main.netMode == NetmodeID.SinglePlayer ||
                           (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer);

        if (isAuthority)
        {
            _driftTimer++;
            if (_driftTimer >= RighteousnessConfig.DriftIntervalTicks)
            {
                _driftTimer = 0;
                float delta = ComputeCurrentIntervalDelta();
                LastDriftPerInterval = delta;
                ModifyRighteousness(delta, sync: true);
            }
        }

        if (!Main.dedServ && Main.myPlayer == Player.whoAmI && Phase <= AlignmentPhase.Heretic)
        {
            float intensity = Phase switch
            {
                AlignmentPhase.Heretic => 0.30f,
                AlignmentPhase.Apostate => 0.60f,
                AlignmentPhase.Anathema => 1.00f,
                _ => 0f
            };

            var corruptionDistortion = new ScreenDistortionProfile(
                Desaturate: 0.07f * intensity,
                BlindspotIntensity: 0.12f * intensity,
                EdgeDepth: 0.14f * intensity
            );
            corruptionDistortion.SubmitTo(Player.MountedCenter);
        }
    }

    private float ComputeCurrentIntervalDelta()
    {
        float total = 0f;

        if (Player.TryGetModPlayer(out PerkPlayer perkPlayer))
        {
            foreach (var pair in perkPlayer.ActiveStacks)
            {
                if (pair.Value <= 0 || !PerkRegistry.TryGet(pair.Key, out PerkDefinition? perk) || perk == null)
                    continue;

                total += perk.GetRighteousnessDelta(Player, pair.Value);
            }
        }

        if (_occultActivityTicks > 0)
            total += RighteousnessConfig.ActiveOccultWeaponDelta;

        // Считаем все надетые (броня + аксессуары) и удерживаемые в руке вещи 1-го уровня коррапта (Tainted)
        float tier1Weight = 0f;
        int equipSlots = Math.Min(10, Player.armor.Length);
        for (int i = 0; i < equipSlots; i++)
        {
            Item eq = Player.armor[i];
            if (eq != null && !eq.IsAir && eq.ModItem is ICorruptionGatedItem g
                && RighteousnessConfig.IsWearableCorruptionGate(g.RequiredCorruptionPhase))
            {
                tier1Weight += Math.Clamp(g.Tier1CorruptionRateMultiplier, 0.25f, 3.0f);
            }
        }

        if (Player.HeldItem is { IsAir: false, ModItem: ICorruptionGatedItem heldG }
            && RighteousnessConfig.IsWearableCorruptionGate(heldG.RequiredCorruptionPhase))
        {
            tier1Weight += Math.Clamp(heldG.Tier1CorruptionRateMultiplier, 0.25f, 3.0f);
        }
        else if (_tier1CorruptActivityTicks > 0)
        {
            tier1Weight += MathF.Max(1f, _tier1CorruptRatePeak);
        }

        if (tier1Weight > 0f)
        {
            float tier1Delta = MathF.Max(
                RighteousnessConfig.MaxTier1CorruptIntervalDelta,
                RighteousnessConfig.Tier1CorruptItemDelta * tier1Weight
            );
            total += tier1Delta;
        }

        return total;
    }

    private void OnPhaseChanged(AlignmentPhase oldPhase, AlignmentPhase newPhase)
    {
        if (Main.dedServ || Main.myPlayer != Player.whoAmI)
            return;

        string title = RighteousnessConfig.GetPhaseDisplayName(newPhase);
        Color col = RighteousnessConfig.GetPhaseColor(newPhase);
        bool movedTowardCorruption = newPhase < oldPhase;

        CombatText.NewText(
            Player.Hitbox,
            col,
            movedTowardCorruption ? $"Corruption: {title}" : $"Righteousness: {title}",
            dramatic: Math.Abs((int)newPhase) >= 3
        );

        if (newPhase == AlignmentPhase.Anathema)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.45f, Volume = 0.85f }, Player.Center);
            ScreenPostProcessSystem.RequestSoftScreenFlash(col, 0.25f, 2, 22, Player.MountedCenter);
        }
        else if (newPhase == AlignmentPhase.Exalted)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.30f, Volume = 0.80f }, Player.Center);
            ScreenPostProcessSystem.RequestSoftScreenFlash(col, 0.22f, 2, 22, Player.MountedCenter);
        }
    }

    public override void GetHealLife(Item item, bool quickHeal, ref int healValue)
    {
        if (healValue <= 0)
            return;

        healValue = Math.Max(1, (int)MathF.Round(healValue * PotionHealMultiplier));
    }

    public override void ModifyWeaponDamage(Item item, ref StatModifier damage)
    {
        float bonus = OccultDamageBonus;
        if (bonus > 0f && item.DamageType.CountsAsClass(ModContent.GetInstance<OccultDamageClass>()))
            damage += bonus;
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!target.friendly && item.DamageType.CountsAsClass(ModContent.GetInstance<OccultDamageClass>()))
            NotifyOccultWeaponActivity();
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!target.friendly && proj.DamageType.CountsAsClass(ModContent.GetInstance<OccultDamageClass>()))
            NotifyOccultWeaponActivity();
    }

    public override void SaveData(TagCompound tag)
    {
        tag["RighteousnessValue"] = _value;
        tag["PortalSanctuaryPass"] = HasPortalSanctuaryPass;
        tag["TotalSanctuaryOfferings"] = TotalSanctuaryOfferings;
        if (_unlockedAngelicRewards.Count > 0)
            tag["UnlockedAngelicRewards"] = new List<string>(_unlockedAngelicRewards);
    }

    public override void LoadData(TagCompound tag)
    {
        _value = Math.Clamp(tag.GetFloat("RighteousnessValue"), RighteousnessConfig.MinValue, RighteousnessConfig.MaxValue);
        HasPortalSanctuaryPass = tag.GetBool("PortalSanctuaryPass");
        TotalSanctuaryOfferings = tag.GetInt("TotalSanctuaryOfferings");
        _unlockedAngelicRewards.Clear();

        if (tag.ContainsKey("UnlockedAngelicRewards"))
        {
            foreach (string id in tag.GetList<string>("UnlockedAngelicRewards"))
                _unlockedAngelicRewards.Add(id);
        }

        _lastSyncedValue = _value;
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        RighteousnessPackets.SendState(Player, this, toWho, fromWho);
    }

    public override void CopyClientState(ModPlayer targetCopy)
    {
        if (targetCopy is not RighteousnessPlayer clone)
            return;

        clone._value = _value;
        clone.HasPortalSanctuaryPass = HasPortalSanctuaryPass;
        clone.TotalSanctuaryOfferings = TotalSanctuaryOfferings;
    }

    public override void SendClientChanges(ModPlayer clientPlayer)
    {
        if (clientPlayer is not RighteousnessPlayer prev)
            return;

        if (MathF.Abs(prev._value - _value) >= SyncEpsilon ||
            prev.HasPortalSanctuaryPass != HasPortalSanctuaryPass ||
            prev.TotalSanctuaryOfferings != TotalSanctuaryOfferings)
        {
            RighteousnessPackets.SendState(Player, this);
        }
    }

    internal void ApplyNetworkState(float value, bool portalPass, int offerings)
    {
        _value = Math.Clamp(value, RighteousnessConfig.MinValue, RighteousnessConfig.MaxValue);
        HasPortalSanctuaryPass = portalPass;
        TotalSanctuaryOfferings = Math.Max(0, offerings);
        _lastSyncedValue = _value;
    }
}

internal static class RighteousnessPackets
{
    internal static void SendState(Player player, RighteousnessPlayer state, int toWho = -1, int ignoreClient = -1)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            return;

        ModPacket packet = ModContent.GetInstance<global::helluvia01.helluvia01>().GetPacket();
        packet.Write((byte)ModPacketType.Righteousness);
        packet.Write((byte)player.whoAmI);
        packet.Write(state.Value);
        packet.Write(state.HasPortalSanctuaryPass);
        packet.Write(state.TotalSanctuaryOfferings);
        packet.Send(toWho, ignoreClient);
    }

    internal static void Receive(BinaryReader reader, int sender)
    {
        byte playerIndex = reader.ReadByte();
        float value = reader.ReadSingle();
        bool portalPass = reader.ReadBoolean();
        int offerings = reader.ReadInt32();

        if (playerIndex >= Main.maxPlayers)
            return;

        Player target = Main.player[playerIndex];
        if (!target.active || !target.TryGetModPlayer(out RighteousnessPlayer rp))
            return;

        rp.ApplyNetworkState(value, portalPass, offerings);

        if (Main.netMode == NetmodeID.Server)
            SendState(target, rp, toWho: -1, ignoreClient: sender);
    }
}
