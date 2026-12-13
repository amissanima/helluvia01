#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using helluvia01.Content.Projectiles;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed class GlassHeartPlayer : ModPlayer
{
    private enum HitPlan { None, Split, Overflow, Lethal }
    private DeferredDamageLedger ledger = null!;
    private HitPlan plan;
    private int proposedDebt;
    private bool eligibleLethal, clearRescueImmunity, bossDefeated;
    private int quietTicks;
    public bool Broken { get; private set; }
    public int LastImmediate { get; private set; }
    public int LastDeferred { get; private set; }
    public int LastReleased { get; private set; }
    public bool LastRescue { get; private set; }
    public int LastHitTicks { get; private set; }
    public int ShardTicks { get; private set; }
    public int Pending => ledger?.Pending ?? 0;
    public int Capacity => DeferredDamageLedger.Capacity(Player.statLifeMax2, Config.Damage.CapacityPercentOfMaxLife);
    public int Free => Broken ? 0 : Math.Max(0, Capacity - Pending);
    public bool RescueReady => !Broken && DeferredDamageLedger.CanRescue(Capacity, Pending, Config.Damage.RescueMinimumFreePercent);
    public bool Equipped => Player.GetModPlayer<AccessoryPlayer>().Get<GlassHeartProfile>() != null;
    private static GlassHeartProfile Config => GlassHeartProfile.Default;
    private bool OwnsLife => Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer;
    public bool CanDefer => OwnsLife && Main.netMode == NetmodeID.SinglePlayer && Equipped && !Broken
        && GlassHeartCompatibility.AllowsDeferral(Player);

    public override void Initialize() => ledger = new DeferredDamageLedger();
    private void ResetProposal() { plan = HitPlan.None; proposedDebt = 0; eligibleLethal = false; }
    private void Combat() => quietTicks = 0;
    private static bool IsEnemySource(PlayerDeathReason? reason) => reason != null &&
        reason.TryGetCausingEntity(out Entity source) &&
        (source is NPC || source is Projectile { hostile: true, friendly: false });

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        ResetProposal();
        if (!CanDefer || Player.dead) return;
        modifiers.ModifyHurtInfo += (ref Player.HurtInfo info) =>
        {
            if (info.Cancelled || info.PvP || !info.Dodgeable || !CanDefer || !IsEnemySource(info.DamageSource)) return;
            // A hit already lethal before deferral can only be saved by the separate PreKill rescue.
            if (info.Damage >= Player.statLife) { plan = HitPlan.Lethal; return; }
            int debt = DeferredDamageLedger.Split(info.Damage, Config.Damage.DeferredPercent);
            if (debt <= 0) return;
            if (DeferredDamageLedger.Overflows(Capacity, Pending, debt))
            {
                plan = HitPlan.Overflow;
                // Full original hit + all old debt. The new deferred share is already in original damage.
                info.Damage = (int)Math.Min(int.MaxValue, (long)info.Damage + Pending);
                return;
            }
            plan = HitPlan.Split;
            proposedDebt = debt;
            info.Damage -= debt;
        };
    }
    public override void OnHurt(Player.HurtInfo info)
    {
        if (!OwnsLife) return;
        if (IsEnemySource(info.DamageSource)) Combat();
        HitPlan committed = plan;
        plan = HitPlan.None;
        eligibleLethal = committed == HitPlan.Lethal && !info.PvP && IsEnemySource(info.DamageSource);
        if (committed == HitPlan.Split && proposedDebt > 0)
        {
            ledger.Add(proposedDebt);
            LastImmediate = info.Damage; LastDeferred = proposedDebt; LastReleased = 0; LastRescue = false;
            LastHitTicks = Config.Visual.LastHitDisplayTicks;
            ShardTicks = Config.Visual.ShardLifetime;
        }
        else if (committed == HitPlan.Overflow)
        {
            LastImmediate = info.Damage; LastDeferred = 0; LastReleased = Pending; LastRescue = false;
            Shatter();
        }
        proposedDebt = 0;
    }
    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound,
        ref bool genGore, ref PlayerDeathReason damageSource)
    {
        // The actual lethal event must be an eligible hostile hit.
        // No rescue for overload, PvP, hazards, self-sacrifice or unrelated death hooks.
        bool hostileLethal = eligibleLethal && IsEnemySource(damageSource);
        eligibleLethal = false;
        if (!pvp && hostileLethal && CanDefer && RescueReady)
        {
            LastReleased = Pending; LastRescue = true; LastDeferred = 0;
            Shatter(); // The emergency rescue explicitly forgives outstanding debt once.
            Player.statLife = 1;
            clearRescueImmunity = true;
            ClearImmunity();
            ResetProposal();
            return false;
        }
        return true;
    }
    private void ClearImmunity()
    {
        Player.immune = false; Player.immuneTime = 0;
        Array.Clear(Player.hurtCooldowns, 0, Player.hurtCooldowns.Length);
    }
    public override void PostHurt(Player.HurtInfo info)
    {
        if (clearRescueImmunity) { ClearImmunity(); clearRescueImmunity = false; }
        ResetProposal();
    }
    private void Shatter()
    {
        if (Broken) return;
        Broken = true; ledger.Clear(); Combat();
        LastHitTicks = Config.Visual.LastHitDisplayTicks;
        ShardTicks = Config.Visual.ShardLifetime;
        if (Main.netMode != NetmodeID.SinglePlayer) return;
        var cfg = Config.Damage;
        int count = Math.Clamp(cfg.ShardCount, 1, 32);
        int damage = Math.Clamp((int)(Capacity * cfg.ShardDamagePerCapacity), 1, Math.Max(1, cfg.ShardMaxDamage));
        for (int i = 0; i < count; i++)
        {
            float angle = MathHelper.TwoPi * i / count - MathHelper.PiOver2;
            Vector2 velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * cfg.ShardSpeed;
            Projectile.NewProjectile(Player.GetSource_Misc("GlassHeartShatter"), Player.MountedCenter +
                new Vector2(-Player.direction * Config.Visual.HeartOffsetX, Config.Visual.HeartOffsetY * Player.gravDir),
                velocity, ModContent.ProjectileType<GlassHeartShard>(), damage, 0f, Player.whoAmI);
        }
    }
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    { if (OwnsLife && damageDone > 0 && !target.friendly) Combat(); }
    internal static bool IsBoss(NPC npc) => npc.boss ||
        (uint)npc.type < NPCID.Sets.ShouldBeCountedAsBoss.Length && NPCID.Sets.ShouldBeCountedAsBoss[npc.type];
    private static bool AnyBoss()
    {
        foreach (NPC npc in Main.ActiveNPCs) if (IsBoss(npc)) return true;
        return false;
    }
    internal void NotifyBossDefeated() { if (OwnsLife && (Broken || Pending > 0)) bossDefeated = true; }
    public override void PostUpdate()
    {
        if (!OwnsLife || Player.dead) return;
        ResetProposal();
        if (clearRescueImmunity) { ClearImmunity(); clearRescueImmunity = false; }
        if (LastHitTicks > 0) LastHitTicks--;
        if (ShardTicks > 0) ShardTicks--;
        // A live boss prevents both reformation and forgiveness of stored damage.
        if (!(Broken || Pending > 0)) return;
        if (AnyBoss())
        {
            quietTicks = 0;
            bossDefeated = false;
            return;
        }
        if (quietTicks < Config.Damage.OutOfCombatTicks) quietTicks++;
        if (bossDefeated || quietTicks >= Config.Damage.OutOfCombatTicks)
        {
            if (Broken || Pending > 0)
            {
                Broken = false;
                ledger.Clear(); // Successful disengagement: absorbed damage is forgiven, not repaid.
                LastImmediate = LastDeferred = LastReleased = LastHitTicks = 0;
                LastRescue = false;
                ShardTicks = Config.Visual.ShardLifetime;
            }
            bossDefeated = false;
        }
    }
    public override void UpdateDead()
    {
        if (Pending > 0) { Broken = true; Combat(); }
        ledger?.Clear(); ResetProposal(); clearRescueImmunity = false;
        LastImmediate = LastDeferred = LastReleased = LastHitTicks = ShardTicks = 0; LastRescue = false;
    }
    public override void SaveData(TagCompound tag)
    {
        if (Pending > 0) tag["GlassHeartPendingV3"] = Pending;
        if (Broken) tag["GlassHeartBrokenV3"] = true;
        if (Broken || Pending > 0) tag["GlassHeartQuietV3"] = quietTicks;
    }
    public override void LoadData(TagCompound tag)
    {
        ledger ??= new DeferredDamageLedger();
        Broken = tag.GetBool("GlassHeartBrokenV3") || tag.GetBool("GlassHeartBrokenV2");
        quietTicks = Math.Clamp(tag.ContainsKey("GlassHeartQuietV3") ? tag.GetInt("GlassHeartQuietV3") : tag.GetInt("GlassHeartQuietV2"), 0, Config.Damage.OutOfCombatTicks);
        if (tag.ContainsKey("GlassHeartPendingV3"))
            ledger.Restore(tag.GetInt("GlassHeartPendingV3"));
        else if (tag.ContainsKey("GlassHeartPendingV2"))
            ledger.Restore(tag.GetInt("GlassHeartPendingV2"));
        else if (tag.ContainsKey("GlassHeartDebtV1"))
        {
            long sum = 0;
            foreach (int n in tag.GetIntArray("GlassHeartDebtV1")) sum = Math.Min(int.MaxValue, sum + Math.Max(0, n));
            ledger.Add((int)sum);
        }
    }
}

public sealed class GlassHeartBossDeath : GlobalNPC
{
    public override void OnKill(NPC npc)
    {
        if (GlassHeartPlayer.IsBoss(npc) && Main.netMode == NetmodeID.SinglePlayer)
            Main.LocalPlayer.GetModPlayer<GlassHeartPlayer>().NotifyBossDefeated();
    }
}
