#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет прогрессией и режимом взрывных ловушек арбалета Dreadwire:
/// - Скейл урона, количества обычных ловушек (5..10) и макс. длины нити (600..975px) от мировой прогрессии;
/// - Максимум взрывных ловушек строго ограничен 3 штуками;
/// - Клик ПКМ (через IRmbTapHoldHandler) переключает режим, а зажатие ПКМ удаляет все ловушки!
/// </summary>
public sealed class DreadwirePlayer : ModPlayer
{
    private bool _isExplosiveMode;

    public bool IsExplosiveMode => _isExplosiveMode;

    public bool IsHoldingDreadwire =>
        Player.active && !Player.dead && Player.HeldItem.type == ModContent.ItemType<Dreadwire>();

    public static int GetProgressionStage()
    {
        int stage = 0;
        if (Main.hardMode) stage = 1;
        if (NPC.downedMechBossAny) stage = 2;
        if (NPC.downedPlantBoss) stage = 3;
        if (NPC.downedGolemBoss) stage = 4;
        if (NPC.downedTowerSolar || NPC.downedTowerVortex || NPC.downedTowerNebula || NPC.downedTowerStardust || NPC.downedMoonlord) stage = 5;
        return stage;
    }

    public static float GetProgressionDamageMultiplier()
    {
        float m = 1.00f;
        if (Main.hardMode) m = 1.55f;
        if (NPC.downedMechBossAny) m = 2.15f;
        if (NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3) m = 2.65f;
        if (NPC.downedPlantBoss) m = 3.30f;
        if (NPC.downedGolemBoss) m = 4.10f;
        if (NPC.downedTowerSolar || NPC.downedTowerVortex || NPC.downedTowerNebula || NPC.downedTowerStardust) m = 5.15f;
        if (NPC.downedMoonlord) m = 6.90f;
        return m;
    }

    public static int ResolveMaxTraps(DreadwireProfile cfg, bool isExplosive = false)
    {
        if (isExplosive)
            return Math.Max(1, cfg.MaxExplosiveTraps); // Строго до 3 взрывных ловушек!
        return Math.Clamp(cfg.MaxActiveTraps + GetProgressionStage() * cfg.ExtraTrapsPerStage, 3, 12);
    }

    public static float ResolveMaxWireLengthPx(DreadwireProfile cfg) =>
        cfg.MaxWireLengthPx + GetProgressionStage() * cfg.WireLengthPerStagePx;

    public void ToggleExplosiveMode(DreadwireProfile cfg)
    {
        _isExplosiveMode = !_isExplosiveMode;

        // При переходе в режим взрывных ловушек обрезаем лишние ловушки сверх капа 3!
        if (_isExplosiveMode)
            DreadwireAnchorBolt.TrimTrapsToCap(Player.whoAmI, ResolveMaxTraps(cfg, isExplosive: true));

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(
                _isExplosiveMode
                    ? SoundID.Item74 with { Pitch = 0.25f, Volume = 0.78f }
                    : SoundID.Item35 with { Pitch = -0.15f, Volume = 0.72f },
                Player.Center
            );
            SoundEngine.PlaySound(SoundID.Tink with { Pitch = _isExplosiveMode ? 0.35f : -0.20f, Volume = 0.65f }, Player.Center);
            EffectDrawing.SpawnDreadwireModeToggleRing(Player.MountedCenter, _isExplosiveMode);

            if (Player.whoAmI == Main.myPlayer)
            {
                CombatText.NewText(
                    Player.Hitbox,
                    _isExplosiveMode ? new Color(255, 136, 48) : new Color(242, 48, 92),
                    _isExplosiveMode ? $"EXPLOSIVE TRAPS (MAX {cfg.MaxExplosiveTraps})" : "RAZOR WIRE TRAPS",
                    dramatic: false
                );
            }
        }
    }

    public override void OnEnterWorld()
    {
        _isExplosiveMode = false;
    }
}

/// <summary>
/// Дебафф растяжек арбалета Dreadwire на NPC:
/// Увеличивает входящий Ranged и Occult урон по врагу на 0.5%..1.8% за каждую активную ловушку.
/// </summary>
public sealed class DreadwireTrapNpc : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private const int MaxSlots = 10;
    private readonly int[] _trapIds = new int[MaxSlots];
    private readonly int[] _trapTimers = new int[MaxSlots];
    private readonly float[] _trapBonus = new float[MaxSlots];

    public float TotalVulnerabilityBonus
    {
        get
        {
            float sum = 0f;
            for (int i = 0; i < MaxSlots; i++)
                if (_trapTimers[i] > 0) sum += _trapBonus[i];
            return MathF.Min(sum, 0.24f);
        }
    }

    public static float ComputePerTrapBonus(Player owner, DreadwireProfile cfg)
    {
        var rangedMod = owner.GetTotalDamage(DamageClass.Ranged);
        float totalMult = rangedMod.Additive * rangedMod.Multiplicative;
        float bonusRanged = MathF.Max(0f, totalMult - 1f);
        float extraRange = cfg.MaxVulnerabilityPerTrap - cfg.BaseVulnerabilityPerTrap;
        float scaled = bonusRanged * (extraRange / MathF.Max(0.10f, cfg.FullBuildRangedBonusRef));
        return Math.Clamp(cfg.BaseVulnerabilityPerTrap + scaled, cfg.BaseVulnerabilityPerTrap, cfg.MaxVulnerabilityPerTrap);
    }

    public void ApplyTrapDebuff(int trapPairId, int durationTicks, float perTrapBonus)
    {
        int freeSlot = -1;
        int oldestSlot = 0;
        int lowestTimer = int.MaxValue;

        for (int i = 0; i < MaxSlots; i++)
        {
            if (_trapTimers[i] > 0 && _trapIds[i] == trapPairId)
            {
                _trapTimers[i] = Math.Max(_trapTimers[i], durationTicks);
                _trapBonus[i] = MathF.Max(_trapBonus[i], perTrapBonus);
                return;
            }
            if (_trapTimers[i] <= 0 && freeSlot < 0)
                freeSlot = i;
            if (_trapTimers[i] < lowestTimer)
            {
                lowestTimer = _trapTimers[i];
                oldestSlot = i;
            }
        }

        int slot = freeSlot >= 0 ? freeSlot : oldestSlot;
        _trapIds[slot] = trapPairId;
        _trapTimers[slot] = durationTicks;
        _trapBonus[slot] = perTrapBonus;
    }

    public override void ResetEffects(NPC npc)
    {
        for (int i = 0; i < MaxSlots; i++)
            if (_trapTimers[i] > 0) _trapTimers[i]--;
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        float vuln = TotalVulnerabilityBonus;
        if (vuln <= 0.0001f)
            return;

        if (modifiers.DamageType.CountsAsClass(DamageClass.Ranged)
            || modifiers.DamageType.CountsAsClass(ModContent.GetInstance<OccultDamageClass>()))
        {
            modifiers.FinalDamage *= 1f + vuln;
        }
    }
}
