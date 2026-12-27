#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет динамическим скейлингом арбалета Exsanguine от роста персонажа, потерянного HP
/// и механикой мгновенного ПКМ с расходом 20% Max HP / мгновенной отменой i-frames!
/// </summary>
public sealed class ExsanguinePlayer : ModPlayer
{
    private int _rmbCooldownTicks;

    public bool CanUseRmbNow => _rmbCooldownTicks <= 0;
    public void StartRmbCooldown(int ticks) => _rmbCooldownTicks = Math.Max(_rmbCooldownTicks, ticks);

    /// <summary>
    /// Нормализованный фактор потерянного HP: 0.0 при 100% HP -> 1.0 при <= 10% HP!
    /// </summary>
    public static float GetMissingHpFactor(Player? player)
    {
        if (player == null || !player.active || player.statLifeMax2 <= 0)
            return 0f;

        float hpRatio = Math.Clamp(player.statLife / (float)player.statLifeMax2, 0f, 1f);
        return Math.Clamp((1f - hpRatio) / 0.90f, 0f, 1f);
    }

    public static bool IsAtLethalThreshold(Player? player, ExsanguineProfile cfg)
    {
        if (player == null || !player.active || player.statLifeMax2 <= 0)
            return false;
        return (player.statLife / (float)player.statLifeMax2) <= cfg.LowHpCritThreshold;
    }

    /// <summary>
    /// Множитель роста мира + прогрессии (актуальность Exsanguine на любой стадии игры!).
    /// </summary>
    public static float GetWorldProgressionMultiplier()
    {
        float m = 1.00f;
        if (Main.hardMode) m = 1.55f;
        if (NPC.downedMechBossAny) m = 2.05f;
        if (NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3) m = 2.45f;
        if (NPC.downedPlantBoss) m = 3.05f;
        if (NPC.downedGolemBoss) m = 3.75f;
        if (NPC.downedTowerSolar || NPC.downedTowerVortex || NPC.downedTowerNebula || NPC.downedTowerStardust) m = 4.60f;
        if (NPC.downedMoonlord) m = 6.40f;
        return m;
    }

    /// <summary>
    /// Общий множитель роста персонажа (от statLifeMax2^1.30 и стадий мира) — применён поверх базы 34!
    /// </summary>
    public static float GetCharacterGrowthMultiplier(Player? player)
    {
        float maxHp = player != null && player.active ? MathF.Max(100f, player.statLifeMax2) : 200f;
        float hpGrowth = MathF.Pow(maxHp / 200f, 1.30f);
        return MathF.Max(0.85f, hpGrowth) * GetWorldProgressionMultiplier();
    }

    /// <summary>
    /// Экспоненциальный множитель урона от потерянного HP:
    /// 100% HP -> 0.60x | 50% HP -> ~1.88x | 25% HP -> ~4.18x | <= 10% HP -> 6.00x!
    /// </summary>
    public static float GetLowHpDamageMultiplier(Player? player, ExsanguineProfile cfg)
    {
        float m = GetMissingHpFactor(player);
        return cfg.FullHpDamageMult + cfg.LowHpBonusMult * MathF.Pow(m, cfg.MissingHpCurvePower);
    }

    /// <summary>
    /// Длительность зарядки ЛКМ: 0.55с при 100% HP -> 3.50с (210 тиков) при <= 10% HP!
    /// </summary>
    public static int GetChargeTicksForPlayer(Player? player, ExsanguineProfile cfg, BowWeaponProfile? profile = null)
    {
        float m = GetMissingHpFactor(player);
        int baseTicks = Math.Clamp((int)MathF.Round(MathHelper.Lerp(cfg.MinChargeTicks, cfg.MaxChargeTicks, m)), 20, 240);
        BowWeaponProfile? resolvedProfile = profile ?? BowWeaponProfile.For(ModContent.ItemType<Exsanguine>());
        return BowChargeSpeedSystem.ResolveChargeTicks(player, baseTicks, resolvedProfile, isRmb: false, minTicksOverride: 10);
    }

    /// <summary>
    /// Расплата ПКМ: тратит 20% Max HP (БЕЗ i-frames);
    /// если у игрока активны i-frames -> они СПАСАЮТ от потери 20% HP, но МГНОВЕННО ОТМЕНЯЮТСЯ!
    /// </summary>
    public bool PayBloodCostOrConsumeIFrames(ExsanguineProfile cfg)
    {
        // 1. Проверяем активные i-frames!
        bool hasIFrames = Player.immune && Player.immuneTime > 0;
        if (hasIFrames)
        {
            Player.immune = false;
            Player.immuneTime = 0;
            for (int i = 0; i < Player.hurtCooldowns.Length; i++)
                Player.hurtCooldowns[i] = 0;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.25f, Volume = 0.92f }, Player.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.35f, Volume = 0.80f }, Player.MountedCenter);
                EffectDrawing.SpawnExsanguineIFrameShatter(Player.MountedCenter);
                if (Player.whoAmI == Main.myPlayer)
                    CombatText.NewText(Player.Hitbox, new Color(255, 226, 232), "I-FRAMES SHATTERED!", dramatic: true);
            }
            return true;
        }

        // 2. Нет i-frames -> истинная трата 20% Max HP БЕЗ выдачи i-frames!
        int cost = Math.Max(1, (int)MathF.Round(Player.statLifeMax2 * cfg.RmbMaxHpCostRatio));
        Player.statLife -= cost;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.NPCHit1 with { Pitch = -0.35f, Volume = 0.85f }, Player.MountedCenter);
            EffectDrawing.SpawnExsanguineBloodDrain(Player.MountedCenter);
            if (Player.whoAmI == Main.myPlayer)
                CombatText.NewText(Player.Hitbox, new Color(255, 48, 64), $"-{cost}", dramatic: false);
        }

        if (Player.statLife <= 0)
        {
            Player.statLife = 0;
            Player.KillMe(
                PlayerDeathReason.ByCustomReason($"{Player.name} bled dry firing Exsanguine."),
                cost,
                0,
                pvp: false
            );
            return false;
        }

        return true;
    }

    public override void ResetEffects()
    {
        if (_rmbCooldownTicks > 0)
            _rmbCooldownTicks--;
    }

    public override void UpdateDead() => _rmbCooldownTicks = 0;
    public override void OnEnterWorld() => _rmbCooldownTicks = 0;
}
