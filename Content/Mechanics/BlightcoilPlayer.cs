#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет био-алхимической шкалой Инъекции, подсвеченной уязвимой точкой на боссе
/// и переработанной Blood Injection арбалета Blightcoil:
/// - Попадания в подсвеченное место на боссе/крупном враге заполняют шкалу (0..100%);
/// - ПКМ при 100% запускает Blood Injection:
///   * В простое заряд тратится на 50% медленнее (0.50× — хватает до 24с!);
///   * При атаке точечным лазером заряд тратится ускоренно (2.00×)!
///   * Каждую секунду сжирает 3% max HP (не убивает при 1 HP); по окончании ВСЁ сожранное HP возвращается!
///   * +40% к скорости передвижения!
/// </summary>
public sealed class BlightcoilPlayer : ModPlayer
{
    private float _injectionGauge; // 0..100
    private float _injectionCharge; // 0..cfg.InjectionDurationTicks
    private float _injectionMaxCharge = 720f;
    private int _attackingDrainTimer;
    private int _hpDrainTickTimer;
    private int _drainedHpTotal;
    private bool _nextSweepUpToDown;

    private int _weakspotNpcIndex = -1;
    private Vector2 _weakspotLocalOffset;
    private float _weakspotSeed;

    public float InjectionGauge => _injectionGauge;
    public float InjectionGauge01 => Math.Clamp(_injectionGauge / 100f, 0f, 1f);
    public bool IsInjectionReady => _injectionGauge >= 99.9f && !IsInjectionActive;
    public bool IsInjectionActive => _injectionCharge > 0f;
    public int InjectionRemainingTicks => (int)MathF.Ceiling(_injectionCharge);
    public float InjectionRemaining01 => Math.Clamp(_injectionCharge / MathF.Max(1f, _injectionMaxCharge), 0f, 1f);
    public bool IsAttackingDuringInjection => _attackingDrainTimer > 0;
    public int DrainedHpStored => _drainedHpTotal;

    public bool IsHoldingBlightcoil =>
        Player.active && !Player.dead && Player.HeldItem.type == ModContent.ItemType<Blightcoil>();

    public void NotifyLaserAttacking(int ticks = 3)
    {
        if (IsInjectionActive)
            _attackingDrainTimer = Math.Max(_attackingDrainTimer, ticks);
    }

    public bool ConsumeNextSweepDirectionIsUpToDown()
    {
        bool val = _nextSweepUpToDown;
        _nextSweepUpToDown = !_nextSweepUpToDown;
        return val;
    }

    public bool TryGetActiveWeakspot(out NPC? host, out Vector2 worldPos)
    {
        if (_weakspotNpcIndex >= 0 && _weakspotNpcIndex < Main.maxNPCs)
        {
            NPC n = Main.npc[_weakspotNpcIndex];
            if (n.active && !n.friendly && !n.dontTakeDamage && n.life > 0)
            {
                host = n;
                worldPos = n.Center + _weakspotLocalOffset;
                return true;
            }
        }
        host = null;
        worldPos = Vector2.Zero;
        return false;
    }

    public bool CheckAndConsumeWeakspotHit(NPC hitNpc, Vector2 impactWorld, BlightcoilProfile cfg)
    {
        if (IsInjectionActive || !TryGetActiveWeakspot(out NPC? target, out Vector2 spotWorld) || target == null || target.whoAmI != hitNpc.whoAmI)
            return false;

        float r = cfg.WeakspotHitRadiusPx;
        if (Vector2.DistanceSquared(impactWorld, spotWorld) > r * r)
            return false;

        _injectionGauge = MathF.Min(100f, _injectionGauge + cfg.GaugeGainPerWeakspot);
        RollWeakspotOffsetOn(hitNpc);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.NPCHit13 with { Pitch = 0.25f + 0.35f * InjectionGauge01, Volume = 0.85f }, spotWorld);
            EffectDrawing.SpawnBlightcoilWeakspotPop(spotWorld);
            if (Player.whoAmI == Main.myPlayer)
            {
                string txt = _injectionGauge >= 99.9f ? "INJECTION READY! (RMB)" : $"Injection {(int)MathF.Round(_injectionGauge)}%";
                CombatText.NewText(hitNpc.Hitbox, new Color(255, 76, 108), txt, dramatic: _injectionGauge >= 99.9f);
            }
        }
        return true;
    }

    public bool TryActivateInjection(BlightcoilProfile cfg)
    {
        if (!IsInjectionReady)
            return false;

        _injectionGauge = 0f;
        _injectionMaxCharge = Math.Max(60, cfg.InjectionDurationTicks);
        _injectionCharge = _injectionMaxCharge;
        _attackingDrainTimer = 0;
        _hpDrainTickTimer = 60;
        _drainedHpTotal = 0;
        _nextSweepUpToDown = false;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = 0.96f }, Player.Center);
            SoundEngine.PlaySound(SoundID.NPCHit13 with { Pitch = -0.20f, Volume = 0.90f }, Player.Center);
            EffectDrawing.SpawnBlightcoilInjectionBurst(Player.MountedCenter, isFinishHeal: false);
            if (Player.whoAmI == Main.myPlayer)
            {
                CombatText.NewText(Player.Hitbox, new Color(245, 36, 72), "BLOOD INJECTION!", dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(Player, Player.Center, -0.32f, 0.80f, 0.16f, Player.HeldItem, 0.95f);
                WeaponScreenEffectSystem.AddCameraPunch(Player, Player.Center, Vector2.Zero, 7.2f, 11f, 8, 1200f, "BlightInject", Player.HeldItem, 0.95f);
            }
        }
        return true;
    }

    private void FinishInjectionAndRefundHp()
    {
        int refund = _drainedHpTotal;
        _drainedHpTotal = 0;
        _attackingDrainTimer = 0;

        if (refund > 0 && Player.active && !Player.dead)
        {
            Player.statLife = Math.Min(Player.statLifeMax2, Player.statLife + refund);
            if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
                Player.HealEffect(refund, broadcast: true);
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.15f, Volume = 0.85f }, Player.Center);
            EffectDrawing.SpawnBlightcoilInjectionBurst(Player.MountedCenter, isFinishHeal: true);
        }
    }

    private void RollWeakspotOffsetOn(NPC npc)
    {
        _weakspotSeed = Main.rand.NextFloat(1f, 999f);
        float rx = Math.Clamp(npc.width * 0.32f, 10f, 72f);
        float ry = Math.Clamp(npc.height * 0.32f, 10f, 72f);
        Vector2 next;
        for (int tries = 0; tries < 5; tries++)
        {
            next = new Vector2(Main.rand.NextFloat(-rx, rx), Main.rand.NextFloat(-ry, ry));
            if (Vector2.DistanceSquared(next, _weakspotLocalOffset) > 28f * 28f || tries == 4)
            {
                _weakspotLocalOffset = next;
                return;
            }
        }
    }

    private void UpdateWeakspotTarget()
    {
        if (!IsHoldingBlightcoil || IsInjectionActive)
        {
            _weakspotNpcIndex = -1;
            return;
        }

        if (_weakspotNpcIndex >= 0 && _weakspotNpcIndex < Main.maxNPCs)
        {
            NPC cur = Main.npc[_weakspotNpcIndex];
            if (cur.active && !cur.friendly && !cur.dontTakeDamage && cur.life > 0
                && Vector2.DistanceSquared(Player.Center, cur.Center) <= 1650f * 1650f)
            {
                return;
            }
        }

        NPC? best = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(Player.Center, 1600f);
        if (best != null)
        {
            _weakspotNpcIndex = best.whoAmI;
            RollWeakspotOffsetOn(best);
        }
        else
        {
            _weakspotNpcIndex = -1;
        }
    }

    public override void PostUpdate()
    {
        UpdateWeakspotTarget();

        if (_injectionCharge <= 0f)
            return;

        BlightcoilProfile cfg = BowWeaponProfile.For(ModContent.ItemType<Blightcoil>())?.Blightcoil ?? new BlightcoilProfile();

        bool attacking = _attackingDrainTimer > 0;
        if (_attackingDrainTimer > 0)
            _attackingDrainTimer--;

        float drainRate = attacking ? cfg.InjectionAttackDrainRate : cfg.InjectionIdleDrainRate;
        _injectionCharge = MathF.Max(0f, _injectionCharge - drainRate);

        _hpDrainTickTimer--;
        if (_hpDrainTickTimer <= 0)
        {
            _hpDrainTickTimer = 60;
            int drain = Math.Max(1, (int)MathF.Round(Player.statLifeMax2 * cfg.HpDrainPerSecondRatio));
            int actualDrain = Math.Min(drain, Math.Max(0, Player.statLife - 1));
            if (actualDrain > 0)
            {
                Player.statLife -= actualDrain;
                _drainedHpTotal += actualDrain;
                if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
                    CombatText.NewText(Player.Hitbox, new Color(186, 18, 44), $"-{actualDrain}", dramatic: false);
            }
        }

        if (!Main.dedServ && Main.GameUpdateCount % 4 == 0)
        {
            ParticleSystem.Spawn(
                EffectDrawing.BlightcoilBloodDropParticle,
                Player.MountedCenter + Main.rand.NextVector2Circular(18f, 24f),
                new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-1.8f, 0.8f)),
                scaleMult: Main.rand.NextFloat(0.60f, 1.15f),
                lifetimeOverride: 16
            );
        }

        if (_injectionCharge <= 0f)
            FinishInjectionAndRefundHp();
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!IsInjectionActive)
            return;

        BlightcoilProfile cfg = BowWeaponProfile.For(ModContent.ItemType<Blightcoil>())?.Blightcoil ?? new BlightcoilProfile();
        float bonus = cfg.InjectionMoveSpeedBonus;
        Player.moveSpeed += bonus;
        Player.maxRunSpeed *= 1f + bonus;
        Player.runAcceleration *= 1f + bonus;
    }

    public override void UpdateDead()
    {
        _injectionCharge = 0f;
        _attackingDrainTimer = 0;
        _drainedHpTotal = 0;
        _hpDrainTickTimer = 0;
        _weakspotNpcIndex = -1;
    }

    public override void OnEnterWorld()
    {
        _injectionGauge = 0f;
        _injectionCharge = 0f;
        _attackingDrainTimer = 0;
        _drainedHpTotal = 0;
        _hpDrainTickTimer = 0;
        _weakspotNpcIndex = -1;
    }
}
