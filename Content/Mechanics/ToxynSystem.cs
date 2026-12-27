#nullable enable
using System;
using helluvia01.Content.Buffs;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Параметры разгона TOXYN на игроке.
/// Будущие аксессуары, броня, перки и зелья модифицируют эти поля в UpdateAccessory / UpdateEquip / PostUpdateEquips!
/// </summary>
public sealed class ToxynPlayer : ModPlayer
{
    /// <summary>
    /// Основной модификатор урона TOXYN (Additive + Multiplicative + Flat).
    /// Пример для будущего аксессуара: player.GetModPlayer&lt;ToxynPlayer&gt;().ToxynDamage += 0.25f;
    /// </summary>
    public StatModifier ToxynDamage = StatModifier.Default;

    /// <summary>Ускорение темпа/мощности тиков TOXYN (1.0 = базово, 1.5 = +50% DPS).</summary>
    public float ToxynTickRateMultiplier = 1f;

    /// <summary>Множитель длительности накладываемого TOXYN.</summary>
    public float ToxynDurationMultiplier = 1f;

    /// <summary>Дополнительный потолок стаков TOXYN сверх базовых 10.</summary>
    public int BonusMaxStacks;

    /// <summary>Дополнительные стаки, накладываемые за каждое применение TOXYN.</summary>
    public int ExtraStacksPerApply;

    /// <summary>Шанс критического импульса TOXYN (0..100, в процентах; 0 = базово выкл., открывается аксессуарами).</summary>
    public float ToxynCritChance;

    /// <summary>Дополнительный плоский срез защиты врага за КАЖДЫЙ стак TOXYN.</summary>
    public float ToxynDefenseShredPerStack;

    /// <summary>Если true (от аксессуара/сета), убийство заражённого врага распыляет стаки TOXYN на соседей.</summary>
    public bool ToxynSpreadOnDeath;

    /// <summary>Радиус распыления TOXYN при смерти цели.</summary>
    public float ToxynSpreadRadiusPx = 280f;

    /// <summary>Множитель урона при детонации стаков TOXYN (для будущих оружий/аксессуаров).</summary>
    public float ToxynDetonateBonusMultiplier = 1f;

    /// <summary>Флаг, если сам игрок получил TOXYN (например в PvP).</summary>
    public bool AfflictedByToxyn;

    public int EffectiveMaxStacks => Math.Clamp(ToxynSystem.BaseMaxStacks + BonusMaxStacks, 1, 100);

    public override void ResetEffects()
    {
        ToxynDamage = StatModifier.Default;
        ToxynTickRateMultiplier = 1f;
        ToxynDurationMultiplier = 1f;
        BonusMaxStacks = 0;
        ExtraStacksPerApply = 0;
        ToxynCritChance = 0f;
        ToxynDefenseShredPerStack = 0f;
        ToxynSpreadOnDeath = false;
        ToxynSpreadRadiusPx = 280f;
        ToxynDetonateBonusMultiplier = 1f;
        AfflictedByToxyn = false;
    }

    public override void UpdateBadLifeRegen()
    {
        if (!AfflictedByToxyn)
            return;

        if (Player.lifeRegen > 0)
            Player.lifeRegen = 0;
        Player.lifeRegenTime = 0;
        Player.lifeRegen -= 16;
    }

    /// <summary>
    /// Считает итоговый множитель урона TOXYN от экипировки игрока:
    /// 100% от ToxynDamage + 35% от бонусов урона класса (или Generic), чтобы TOXYN всегда рос вместе с билдом.
    /// </summary>
    public float ComputePlayerToxynDamageMultiplier(DamageClass? sourceClass = null)
    {
        float toxynSpecific = Math.Max(0.25f, ToxynDamage.ApplyTo(1f));
        DamageClass cls = sourceClass ?? DamageClass.Generic;
        float classBonus = Math.Max(0f, Player.GetTotalDamage(cls).ApplyTo(1f) - 1f);
        float inheritedClassMult = 1f + classBonus * 0.35f;
        return toxynSpecific * inheritedClassMult;
    }
}

/// <summary>
/// Автоматическое масштабирование базовой силы TOXYN по прогрессии мира
/// (Vanilla + Calamity / Infernum / Ragnarok), чтобы дебафф мог оставаться главным источником урона на любом этапе игры.
/// Кэшируется раз в 60 тиков (нулевой оверхед на FPS).
/// </summary>
public static class ToxynProgression
{
    private static ulong _lastEvalTick;
    private static float _cachedScale = 1f;

    public static float GetWorldScale()
    {
        if (_lastEvalTick != 0 && Main.GameUpdateCount - _lastEvalTick < 60)
            return _cachedScale;

        _lastEvalTick = Main.GameUpdateCount;
        float scale = 1.00f;

        // Pre-Hardmode
        if (NPC.downedBoss1 || CalamityBossDowned("desertscourge"))
            scale = MathF.Max(scale, 1.30f);
        if (NPC.downedBoss2 || CalamityBossDowned("hivemind") || CalamityBossDowned("perforator"))
            scale = MathF.Max(scale, 1.75f);
        if (NPC.downedQueenBee || NPC.downedBoss3 || CalamityBossDowned("slimegod"))
            scale = MathF.Max(scale, 2.30f);

        // Hardmode
        if (Main.hardMode)
            scale = MathF.Max(scale, 3.60f);
        if (NPC.downedMechBossAny)
            scale = MathF.Max(scale, 5.10f);
        if (NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3)
            scale = MathF.Max(scale, 6.90f);
        if (NPC.downedPlantBoss)
            scale = MathF.Max(scale, 9.40f);
        if (NPC.downedGolemBoss)
            scale = MathF.Max(scale, 12.8f);
        if (NPC.downedAncientCultist || NPC.downedEmpressOfLight || NPC.downedFishron)
            scale = MathF.Max(scale, 17.5f);
        if (NPC.downedMoonlord)
            scale = MathF.Max(scale, 26.5f);

        // Post-Moon Lord (Calamity / Infernum)
        if (CalamityBossDowned("providence"))
            scale = MathF.Max(scale, 41.0f);
        if (CalamityBossDowned("polterghast"))
            scale = MathF.Max(scale, 58.0f);
        if (CalamityBossDowned("devourerofgods"))
            scale = MathF.Max(scale, 84.0f);
        if (CalamityBossDowned("yharon"))
            scale = MathF.Max(scale, 120.0f);
        if (CalamityBossDowned("supremecalamitas") || CalamityBossDowned("exomechs"))
            scale = MathF.Max(scale, 168.0f);

        _cachedScale = scale;
        return scale;
    }

    private static bool CalamityBossDowned(string bossKey)
    {
        Mod? cal = MeleeCrossMod.CalamityMod;
        if (cal == null)
            return false;

        try
        {
            return cal.Call("GetBossDowned", bossKey) is true;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>
/// Публичный фасад системы TOXYN: наложение стаков, чтение и детонация для оружий и аксессуаров.
/// </summary>
public static class ToxynSystem
{
    public const int BaseMaxStacks = 10;
    public const float BaseOneStackDps = 7.5f;         // Pre-Boss 1 стак = 7.5 DPS; 10 стаков = ~44.6 DPS (до скейла игрока!)
    public const float AdditionalStackStep = 0.55f;    // +55% базы за каждый дополнительный стак

    public static readonly Color DarkVenom = new(14, 34, 18);
    public static readonly Color EmeraldToxyn = new(42, 224, 114);
    public static readonly Color AcidLime = new(176, 255, 96);
    public static readonly Color HotCore = new(242, 255, 214);

    /// <summary>
    /// Накладывает стаки TOXYN на цель, автоматически подтягивая все бонусы ToxynPlayer и скейл прогрессии.
    /// </summary>
    public static void ApplyToxyn(
        NPC target,
        Player? owner,
        int stacks = 1,
        int durationTicks = 5 * 60,
        float weaponPotency = 1.0f,
        DamageClass? sourceClass = null)
    {
        if (!target.active || target.friendly || target.dontTakeDamage || target.life <= 0)
            return;

        int maxStacks = BaseMaxStacks;
        int addStacks = Math.Max(1, stacks);
        int finalDuration = Math.Max(60, durationTicks);
        float playerDamageMult = 1f;
        float tickRateMult = 1f;
        float critChance = 0f;
        float defShredPerStack = 0f;
        bool spreadOnDeath = false;
        float spreadRadius = 280f;
        int ownerIdx = -1;

        if (owner != null && owner.active)
        {
            ownerIdx = owner.whoAmI;
            ToxynPlayer tp = owner.GetModPlayer<ToxynPlayer>();
            maxStacks = tp.EffectiveMaxStacks;
            addStacks = Math.Max(1, stacks + tp.ExtraStacksPerApply);
            finalDuration = Math.Max(60, (int)MathF.Round(durationTicks * Math.Clamp(tp.ToxynDurationMultiplier, 0.25f, 5f)));
            playerDamageMult = tp.ComputePlayerToxynDamageMultiplier(sourceClass);
            tickRateMult = Math.Clamp(tp.ToxynTickRateMultiplier, 0.25f, 6f);
            critChance = Math.Clamp(tp.ToxynCritChance, 0f, 100f);
            defShredPerStack = Math.Max(0f, tp.ToxynDefenseShredPerStack);
            spreadOnDeath = tp.ToxynSpreadOnDeath;
            spreadRadius = tp.ToxynSpreadRadiusPx;
        }

        target.AddBuff(ModContent.BuffType<ToxynDebuff>(), finalDuration);

        if (target.TryGetGlobalNPC(out ToxynGlobalNPC g))
        {
            g.RegisterApplication(
                ownerIdx: ownerIdx,
                addStacks: addStacks,
                maxStacks: maxStacks,
                weaponPotency: Math.Max(0.25f, weaponPotency),
                playerDamageMult: playerDamageMult,
                tickRateMult: tickRateMult,
                critChance: critChance,
                defShredPerStack: defShredPerStack,
                spreadOnDeath: spreadOnDeath,
                spreadRadius: spreadRadius
            );
        }
    }

    public static int GetStacks(NPC target)
    {
        return target.active && target.HasBuff<ToxynDebuff>() && target.TryGetGlobalNPC(out ToxynGlobalNPC g)
            ? g.Stacks
            : 0;
    }

    /// <summary>
    /// Детонирует накопленные стаки TOXYN (готовый API для будущих оружий и аксессуаров).
    /// Возвращает нанесённый урон.
    /// </summary>
    public static int DetonateToxyn(
        NPC target,
        Player owner,
        float consumeRatio = 1.0f,
        float bonusMultiplier = 1.0f)
    {
        if (!target.active || target.friendly || target.dontTakeDamage || target.life <= 0)
            return 0;

        if (!target.HasBuff<ToxynDebuff>() || !target.TryGetGlobalNPC(out ToxynGlobalNPC g) || g.Stacks <= 0)
            return 0;

        ToxynPlayer tp = owner.GetModPlayer<ToxynPlayer>();
        float dps = g.ComputeCurrentDps();
        int burstDamage = Math.Max(1, (int)MathF.Round(dps * 2.25f * bonusMultiplier * tp.ToxynDetonateBonusMultiplier));

        if (owner.whoAmI == Main.myPlayer)
        {
            bool crit = tp.ToxynCritChance > 0f && Main.rand.NextFloat(100f) < tp.ToxynCritChance;
            int hitDir = target.Center.X >= owner.Center.X ? 1 : -1;
            owner.ApplyDamageToNPC(target, burstDamage, 2.5f, hitDir, crit, DamageClass.Generic);
        }

        g.ConsumeStacks(consumeRatio, target);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.30f, Volume = 0.72f }, target.Center);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 20, 9f, 34f, EmeraldToxyn, AcidLime, 0.89f, 8, 17, 1.30f);
            ParticleSystem.SpawnBurst(EffectDrawing.BramblethornLeafShardParticle, target.Center, 14, 4f, 15f, 0.75f, 1.45f);
        }

        return burstDamage;
    }
}

/// <summary>
/// Состояние и обработка дебаффа TOXYN на каждом NPC.
/// </summary>
public sealed class ToxynGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    public bool HasToxyn;
    public int Stacks { get; private set; }
    public int MaxStacks { get; private set; } = ToxynSystem.BaseMaxStacks;

    private int _ownerIdx = -1;
    private float _weaponPotency = 1f;
    private float _playerDamageMult = 1f;
    private float _tickRateMult = 1f;
    private float _critChance;
    private float _defShredPerStack;
    private bool _spreadOnDeath;
    private float _spreadRadius = 280f;
    private int _critPulseTimer;
    private int _vfxTimer;

    internal void RegisterApplication(
        int ownerIdx,
        int addStacks,
        int maxStacks,
        float weaponPotency,
        float playerDamageMult,
        float tickRateMult,
        float critChance,
        float defShredPerStack,
        bool spreadOnDeath,
        float spreadRadius)
    {
        HasToxyn = true;
        MaxStacks = Math.Max(MaxStacks, maxStacks);
        Stacks = Math.Clamp(Stacks + addStacks, 1, MaxStacks);
        _ownerIdx = ownerIdx;
        _weaponPotency = MathF.Max(_weaponPotency, weaponPotency);
        _playerDamageMult = MathF.Max(_playerDamageMult, playerDamageMult);
        _tickRateMult = MathF.Max(_tickRateMult, tickRateMult);
        _critChance = MathF.Max(_critChance, critChance);
        _defShredPerStack = MathF.Max(_defShredPerStack, defShredPerStack);
        _spreadOnDeath |= spreadOnDeath;
        _spreadRadius = MathF.Max(_spreadRadius, spreadRadius);
    }

    internal void ConsumeStacks(float ratio, NPC npc)
    {
        int remove = Math.Max(1, (int)MathF.Ceiling(Stacks * Math.Clamp(ratio, 0f, 1f)));
        Stacks = Math.Max(0, Stacks - remove);
        if (Stacks <= 0)
        {
            int idx = npc.FindBuffIndex(ModContent.BuffType<ToxynDebuff>());
            if (idx >= 0)
                npc.DelBuff(idx);
            ClearState();
        }
    }

    private void ClearState()
    {
        Stacks = 0;
        MaxStacks = ToxynSystem.BaseMaxStacks;
        _ownerIdx = -1;
        _weaponPotency = 1f;
        _playerDamageMult = 1f;
        _tickRateMult = 1f;
        _critChance = 0f;
        _defShredPerStack = 0f;
        _spreadOnDeath = false;
        _spreadRadius = 280f;
        _critPulseTimer = 0;
    }

    public float ComputeCurrentDps()
    {
        if (Stacks <= 0)
            return 0f;

        float stackFactor = 1f + (Stacks - 1) * ToxynSystem.AdditionalStackStep;
        float worldScale = ToxynProgression.GetWorldScale();
        return ToxynSystem.BaseOneStackDps
            * stackFactor
            * worldScale
            * _weaponPotency
            * _playerDamageMult
            * _tickRateMult;
    }

    public override void ResetEffects(NPC npc)
    {
        if (!HasToxyn && !npc.HasBuff<ToxynDebuff>())
            ClearState();

        HasToxyn = false;
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (!HasToxyn || Stacks <= 0)
            return;

        // Базовая лёгкая коррозия (-1 защита за 3 стака, минимум -1) + бонус от будущих аксессуаров
        float baseShred = Math.Max(1f, Stacks / 3f);
        float totalShred = baseShred + Stacks * _defShredPerStack;
        modifiers.Defense.Flat -= totalShred;
    }

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (!HasToxyn || Stacks <= 0)
            return;

        if (npc.lifeRegen > 0)
            npc.lifeRegen = 0;

        float dps = ComputeCurrentDps();
        int regenLoss = Math.Max(8, (int)MathF.Round(dps * 2f));
        npc.lifeRegen -= regenLoss;

        int popup = Math.Max(4, (int)MathF.Round(dps * 0.25f));
        if (damage < popup)
            damage = popup;
    }

    public override void PostAI(NPC npc)
    {
        if (!HasToxyn || Stacks <= 0)
            return;

        // Крит-импульсы TOXYN (разблокируются будущими аксессуарами с ToxynCritChance > 0)
        if (_critChance > 0f && _ownerIdx >= 0 && _ownerIdx < Main.maxPlayers)
        {
            _critPulseTimer++;
            if (_critPulseTimer >= 45)
            {
                _critPulseTimer = 0;
                Player owner = Main.player[_ownerIdx];
                if (owner.active && !owner.dead && owner.whoAmI == Main.myPlayer
                    && Main.rand.NextFloat(100f) < _critChance)
                {
                    int critBurst = Math.Max(1, (int)MathF.Round(ComputeCurrentDps() * 0.85f));
                    owner.ApplyDamageToNPC(npc, critBurst, 0f, 0, crit: true, DamageClass.Generic);

                    if (!Main.dedServ)
                    {
                        EffectDrawing.SpawnParallaxNeedleWave(
                            npc.Center, 10, 6f, 20f, ToxynSystem.EmeraldToxyn, ToxynSystem.AcidLime, 0.89f, 7, 14, 0.95f
                        );
                    }
                }
            }
        }

        // Частицы ParticleSystem (без ванильного Dust!)
        if (!Main.dedServ)
        {
            _vfxTimer++;
            int emitEvery = Stacks >= 8 ? 3 : (Stacks >= 4 ? 5 : 8);
            if (_vfxTimer >= emitEvery)
            {
                _vfxTimer = 0;
                Vector2 pos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.BramblethornSporeNeedleParticle : EffectDrawing.BramblethornLeafShardParticle,
                    pos,
                    new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), Main.rand.NextFloat(-3.4f, -1.2f)),
                    scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                    lifetimeOverride: 15
                );
            }
        }
    }

    public override void OnKill(NPC npc)
    {
        if (!_spreadOnDeath || Stacks <= 1 || _ownerIdx < 0 || _ownerIdx >= Main.maxPlayers)
            return;

        Player owner = Main.player[_ownerIdx];
        if (!owner.active)
            return;

        int spreadStacks = Math.Max(1, Stacks / 2);
        float radSq = _spreadRadius * _spreadRadius;
        bool spreadAny = false;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC other = Main.npc[i];
            if (!other.active || other.whoAmI == npc.whoAmI || other.friendly || other.dontTakeDamage || other.life <= 0)
                continue;
            if (Vector2.DistanceSquared(npc.Center, other.Center) > radSq)
                continue;

            ToxynSystem.ApplyToxyn(other, owner, stacks: spreadStacks, durationTicks: 5 * 60, weaponPotency: _weaponPotency);
            spreadAny = true;
        }

        if (spreadAny && !Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(npc.Center, 16, 8f, 28f, ToxynSystem.EmeraldToxyn, ToxynSystem.AcidLime, 0.89f, 8, 16, 1.15f);
            ParticleSystem.SpawnBurst(EffectDrawing.BramblethornLeafShardParticle, npc.Center, 12, 3.5f, 13f, 0.70f, 1.35f);
        }
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (!HasToxyn || Stacks <= 0)
            return;

        float ratio = Math.Clamp(Stacks / (float)Math.Max(1, MaxStacks), 0f, 1f);
        drawColor = Color.Lerp(drawColor, new Color(116, 255, 132), 0.16f + 0.24f * ratio);

        if (!Main.dedServ)
            Lighting.AddLight(npc.Center, new Vector3(0.18f, 0.72f, 0.30f) * (0.45f + 0.55f * ratio));
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || !HasToxyn || Stacks <= 0)
            return;

        float ratio = Math.Clamp(Stacks / (float)Math.Max(1, MaxStacks), 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        // На высоких стаках (>= 5) — мягкий токсичный вихрь вокруг цели
        if (Stacks >= 5)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                spriteBatch,
                EffectDrawing.SoftShockwaveRing,
                npc.Center,
                radiusPx: Math.Clamp(Math.Max(npc.width, npc.height) * 0.65f, 26f, 88f),
                spinZ: time * 3.2f,
                pitchX: 1.18f,
                yawY: 0f,
                rollAfterZ: 0f,
                tint: ToxynSystem.EmeraldToxyn * (0.45f * ratio),
                additive: true
            );
        }

        // Компактный, читаемый счётчик стаков TOXYN над целью ("×N")
        string label = $"×{Stacks}";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 textSize = font.MeasureString(label);
        Vector2 badgePos = npc.Top - screenPos + new Vector2(0f, -18f);
        float scale = Stacks >= MaxStacks ? 0.86f : 0.76f;
        Vector2 origin = textSize * 0.5f;

        Color textCol = Color.Lerp(ToxynSystem.EmeraldToxyn, ToxynSystem.AcidLime, ratio);
        if (Stacks >= MaxStacks)
            textCol = Color.Lerp(ToxynSystem.AcidLime, ToxynSystem.HotCore, 0.5f + 0.5f * MathF.Sin(time * 10f));

        // Тёмная 4-сторонняя обводка + яркий токсичный шрифт
        Color outline = new(8, 18, 10, 225);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(-1.5f, 0f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(1.5f, 0f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(0f, -1.5f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(0f, 1.5f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos, textCol, 0f, origin, scale, SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Переиспользуемый слой IMeleeSwingLayer для MeleeWeaponProfile.VfxLayers:
/// накладывает TOXYN при попадании (с поддержкой бонусных стаков на финишере комбо).
/// </summary>
public sealed record ApplyToxynOnHitLayer(
    int Stacks = 1,
    int DurationTicks = 5 * 60,
    float Potency = 1.0f,
    int FinisherBonusStacks = 1
) : IMeleeSwingLayer
{
    public void OnHit(in MeleeSwingContext ctx, NPC target, NPC.HitInfo hit, int damageDone)
    {
        int count = Stacks + (ctx.IsFinisher ? FinisherBonusStacks : 0);
        float pot = ctx.IsFinisher ? Potency * 1.12f : Potency;
        ToxynSystem.ApplyToxyn(
            target: target,
            owner: ctx.Owner,
            stacks: count,
            durationTicks: DurationTicks,
            weaponPotency: pot,
            sourceClass: DamageClass.Melee
        );
    }
}
