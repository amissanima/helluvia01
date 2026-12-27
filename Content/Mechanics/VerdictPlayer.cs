#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

public sealed class VerdictPlayer : ModPlayer
{
    private int _holyBolts;
    private int _regenTimer;
    private int _shieldBuffTicks; // 5.0 сек: +20% скорости бега и +30% ускорения регена святых болтов!
    private bool _shieldActive;
    private float _shieldAimAngle;
    private float _shieldLerp01; // 0 = болты за спиной, 1 = развёрнуты в щит перед игроком!
    private bool _suppressBoltLossThisHit;
    private int _shieldBlockCooldown;

    public int HolyBoltCount => _holyBolts;
    public bool IsFull5Bolts => _holyBolts >= 5;
    public bool IsShieldActive => _shieldActive;
    public float ShieldAimAngle => _shieldAimAngle;
    public float ShieldLerp01 => _shieldLerp01;
    public bool HasRadiantSurgeBuff => _shieldBuffTicks > 0;
    public int RadiantSurgeRemainingTicks => _shieldBuffTicks;

    public bool IsHoldingVerdict =>
        Player.active && !Player.dead && Player.HeldItem.type == ModContent.ItemType<Verdict>();

    private bool MeetsRighteousnessGate() =>
        Player.TryGetModPlayer(out RighteousnessPlayer rp)
        && rp.MeetsRighteousnessRank(AlignmentPhase.Consecrated);

    private VerdictProfile GetConfig() =>
        BowWeaponProfile.For(ModContent.ItemType<Verdict>())?.Verdict ?? new VerdictProfile();

    public override void PostUpdate()
    {
        VerdictProfile cfg = GetConfig();

        if (_shieldBuffTicks > 0)
            _shieldBuffTicks--;
        if (_shieldBlockCooldown > 0)
            _shieldBlockCooldown--;

        bool holdingValid = IsHoldingVerdict && MeetsRighteousnessGate();

        // 1. Пассивная генерация святых болтов за спиной каждые 2.0 сек (ускоряется на +30% под баффом щита!)
        if (holdingValid && !_shieldActive)
        {
            if (_holyBolts < cfg.MaxHolyBolts)
            {
                int reqTicks = _shieldBuffTicks > 0
                    ? Math.Max(20, (int)MathF.Round(cfg.BaseBoltRegenTicks / (1f + cfg.ShieldRegenSpeedBonus)))
                    : cfg.BaseBoltRegenTicks;

                _regenTimer++;
                if (_regenTimer >= reqTicks)
                {
                    _regenTimer = 0;
                    _holyBolts++;
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(
                            _holyBolts >= cfg.MaxHolyBolts
                                ? SoundID.MaxMana with { Pitch = 0.45f, Volume = 0.72f }
                                : SoundID.Item29 with { Pitch = 0.20f + _holyBolts * 0.08f, Volume = 0.55f },
                            Player.MountedCenter
                        );
                        EffectDrawing.SpawnVerdictBoltAppear(Player.MountedCenter);
                    }
                }
            }
            else
            {
                _regenTimer = 0;
            }
        }
        else if (!holdingValid)
        {
            _regenTimer = 0;
        }

        // 2. Удержание ПКМ — болты за спиной собираются в направленный щит перед игроком!
        bool rmbShieldWanted = holdingValid
            && _holyBolts > 0
            && _shieldBlockCooldown <= 0
            && !Player.CCed
            && !Player.noItems
            && Player.whoAmI == Main.myPlayer
            && Main.mouseRight
            && !Player.mouseInterface
            && !Main.mapFullscreen;

        _shieldActive = rmbShieldWanted;
        if (_shieldActive)
        {
            Vector2 toCursor = Main.MouseWorld - Player.MountedCenter;
            if (toCursor.LengthSquared() > 4f)
                _shieldAimAngle = toCursor.ToRotation();
            Player.ChangeDir(_shieldAimAngle.ToRotationVector2().X >= 0f ? 1 : -1);
            _shieldLerp01 = MathF.Min(1f, _shieldLerp01 + 0.22f);

            // Перехватываем вражеские снаряды, влетающие в направленный щит!
            CheckHostileProjectileShieldIntercept(cfg);
        }
        else
        {
            _shieldLerp01 = MathF.Max(0f, _shieldLerp01 - 0.16f);
        }
    }

    private void CheckHostileProjectileShieldIntercept(VerdictProfile cfg)
    {
        if (Player.whoAmI != Main.myPlayer || !_shieldActive || _holyBolts <= 0)
            return;

        Vector2 center = Player.MountedCenter;
        float outerR = cfg.ShieldRadiusPx + 24f;
        float outerRSq = outerR * outerR;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile proj = Main.projectile[i];
            if (!proj.active || !proj.hostile || proj.damage <= 0)
                continue;

            Vector2 toProj = proj.Center - center;
            float distSq = toProj.LengthSquared();
            if (distSq > outerRSq || distSq < 4f)
                continue;

            float projAng = toProj.ToRotation();
            if (MathF.Abs(MathHelper.WrapAngle(projAng - _shieldAimAngle)) > cfg.ShieldHalfArcRad)
                continue;

            TriggerShieldBlockAndShatter(proj, cfg);
            return;
        }
    }

    private void TriggerShieldBlockAndShatter(Projectile blockedProj, VerdictProfile cfg)
    {
        Vector2 shieldPos = Player.MountedCenter + _shieldAimAngle.ToRotationVector2() * cfg.ShieldRadiusPx;

        // 1. Уменьшаем урон снаряда на 70% (оставляем 30% урона!) и уничтожаем сам снаряд
        int rawDamage = Math.Max(1, blockedProj.damage * (Main.expertMode ? 2 : 1));
        int reducedDamage = Math.Max(1, (int)MathF.Round(rawDamage * (1f - cfg.ShieldDamageReduction)));

        blockedProj.Kill();

        // Сжигаем болты щита на взрыв осколков и ставим краткий запрет на повторный блок
        _holyBolts = 0;
        _regenTimer = 0;
        _shieldActive = false;
        _shieldLerp01 = 0f;
        _shieldBlockCooldown = 20;

        // Баффы на 5 сек: +20% скорости и +30% скорости восстановления святых болтов!
        _shieldBuffTicks = Math.Max(_shieldBuffTicks, cfg.ShieldBuffDurationTicks);

        // Применяем сниженный на 70% урон без двойного штрафа -2 болтов!
        if (!Player.immune)
        {
            _suppressBoltLossThisHit = true;
            try
            {
                int hitDir = blockedProj.Center.X >= Player.Center.X ? -1 : 1;
                Player.Hurt(
                    PlayerDeathReason.ByProjectile(Player.whoAmI, blockedProj.whoAmI),
                    reducedDamage,
                    hitDir,
                    dodgeable: true,
                    armorPenetration: 0f
                );
            }
            finally
            {
                _suppressBoltLossThisHit = false;
            }
        }

        // 2. Щит взрывается на святые осколки, нанося 3x обычного выстрела ВСЕМ врагам в поле видимости!
        int normalShotDmg = Math.Max(1, Player.GetWeaponDamage(Player.HeldItem));
        int shatterDmg = Math.Max(1, (int)MathF.Round(normalShotDmg * cfg.ShieldShatterDamageMult));
        int critChance = (int)Player.GetTotalCritChance(DamageClass.Ranged);

        Rectangle viewRect = new(
            (int)Main.screenPosition.X - 64,
            (int)Main.screenPosition.Y - 64,
            Main.screenWidth + 128,
            Main.screenHeight + 128
        );

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!viewRect.Intersects(npc.Hitbox))
                continue;

            bool crit = Main.rand.Next(100) < critChance;
            int hitDir = npc.Center.X >= Player.Center.X ? 1 : -1;
            Player.ApplyDamageToNPC(npc, shatterDmg, 6.5f, hitDir, crit, DamageClass.Ranged);

            if (!Main.dedServ)
                EffectDrawing.SpawnVerdictShardStrikeOnEnemy(shieldPos, npc.Center);
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = 0.25f, Volume = 1.0f }, shieldPos);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.40f, Volume = 0.90f }, shieldPos);
            EffectDrawing.SpawnVerdictShieldShatter(shieldPos, _shieldAimAngle);

            if (Player.whoAmI == Main.myPlayer)
            {
                CombatText.NewText(Player.Hitbox, new Color(255, 238, 148), "VERDICT SHATTER! (-70% DMG)", dramatic: true);
                WeaponScreenEffectSystem.TriggerImpactFrame(Player, shieldPos, ticks: 2, withDesaturate: false, item: Player.HeldItem, weaponBaseScale: 0.94f);
                WeaponScreenEffectSystem.TriggerFisheye(Player, shieldPos, -0.30f, 0.78f, 0.16f, Player.HeldItem, 0.94f);
                WeaponScreenEffectSystem.AddCameraPunch(Player, shieldPos, -_shieldAimAngle.ToRotationVector2(), 7.8f, 11f, 9, 1300f, "VerdictShatter", Player.HeldItem, 0.94f);
            }
        }
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (_suppressBoltLossThisHit || _holyBolts <= 0)
            return;

        // Получаемый урон тратит 2 святых болта!
        VerdictProfile cfg = GetConfig();
        int lost = Math.Min(_holyBolts, cfg.BoltsLostOnDamage);
        _holyBolts -= lost;
        _regenTimer = 0;

        if (lost > 0 && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.25f, Volume = 0.72f }, Player.MountedCenter);
            EffectDrawing.SpawnVerdictBoltsLost(Player.MountedCenter);
            if (Player.whoAmI == Main.myPlayer)
                CombatText.NewText(Player.Hitbox, new Color(255, 198, 118), $"-{lost} Holy Bolts", dramatic: false);
        }
    }

    public override void PostUpdateRunSpeeds()
    {
        if (_shieldBuffTicks <= 0)
            return;

        VerdictProfile cfg = GetConfig();
        float bonus = cfg.ShieldSpeedBuffBonus; // +20% скорости на 5 сек!
        Player.moveSpeed += bonus;
        Player.maxRunSpeed *= 1f + bonus;
        Player.runAcceleration *= 1f + bonus;
    }

    public override void UpdateDead()
    {
        _holyBolts = 0;
        _regenTimer = 0;
        _shieldBuffTicks = 0;
        _shieldActive = false;
        _shieldLerp01 = 0f;
    }

    public override void OnEnterWorld()
    {
        _holyBolts = 0;
        _regenTimer = 0;
        _shieldBuffTicks = 0;
        _shieldActive = false;
        _shieldLerp01 = 0f;
    }
}
