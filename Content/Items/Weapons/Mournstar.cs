#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Mournstar — Pre-Moon Lord хардкорный математический оккультный лук 4-го ранга коррапта (AlignmentPhase.Anathema).
/// - Каждая цель получает уравнение N -> T (11..60) и точный двоичный минимум ходов K_min(T)!
/// - ЛКМ (Красная стрела): +1 (урон самой стрелы лишь 30% -> без решения уравнения лук бесполезен!).
/// - ПКМ клик (Фиолетовая стрела): ×2 (ставит 2, если 0; урон самой стрелы 30%). Перебор N > T -> сброс серии!
/// - ПКМ удержание (~0.35с): Детонация!
///   * Q.E.D. PERFECT PROOF (N == T за K <= K_min ходов): колоссальный урон (6.2x..11x базы + 100% КРИТ + 50% пробитие +
///     все свойства делимости T + рост серии Q.E.D. до ×5 = +175% сверху -> сильнейший лук Pre-ML!);
///   * Ошибка (N != T, N > T или >= +2 лишних ходов): слабый срыв на 30% и сброс серии в 0!
/// </summary>
public sealed class Mournstar : CustomBowWeapon, ICorruptionGatedItem, IRmbTapHoldHandler
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Mournstar";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Mournstar_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 4-й уровень коррапта: Anathema!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Anathema;

    public string DevourDeathReason(Player player) =>
        $"{player.name} failed the proof of Mournstar and was divided by zero.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ) return;
        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnMournstarArithmeticDetonation(pos, 60, true, true, true, false, true, 280f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.45f, 0.88f, 0.14f, Item, Profile.ScreenEffectScale);
    }

    public int RmbHoldRecallTicks => Profile.Mournstar?.HoldDetonateTicks ?? 21;
    public Color HoldRingColor => new(255, 224, 128);
    public bool HasRecallableEntities(Player player) => MournstarGravityGlobalNPC.HasAnyEquationForPlayer(player.whoAmI);

    private bool CheckCorruptionGatePass(Player player)
    {
        int prevAlt = player.altFunctionUse;
        player.altFunctionUse = 0;
        try
        {
            return ItemLoader.CanUseItem(Item, player);
        }
        finally
        {
            player.altFunctionUse = prevAlt;
        }
    }

    public void OnRmbTap(Player player)
    {
        if (player.whoAmI != Main.myPlayer || !player.active || player.dead)
            return;

        MournstarPrimePlayer mpp = player.GetModPlayer<MournstarPrimePlayer>();
        if (!mpp.CanFireRmbTapNow)
            return;
        if (!CheckCorruptionGatePass(player))
            return;

        MournstarProfile cfg = Profile.Mournstar ?? new MournstarProfile();
        mpp.StartRmbTapCooldown(Profile.UseTicks ?? 13);

        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));
        Vector2 muzzle = anchor + aimDir * 24f;
        player.ChangeDir(aimDir.X >= 0f ? 1 : -1);

        int fullDmg = Math.Max(1, player.GetWeaponDamage(Item));
        float kb = player.GetWeaponKnockback(Item);
        if (player.PickAmmo(Item, out _, out _, out int pDmg, out float pKb, out _, dontConsume: false))
        {
            fullDmg = Math.Max(1, pDmg);
            kb = pKb;
        }

        // Сама стрела наносит лишь 30% урона — вся мощь в идеальном Доказательстве Q.E.D.!
        int weakArrowDmg = Math.Max(1, (int)MathF.Round(fullDmg * cfg.ArrowSpamDamageRatio));

        Projectile.NewProjectile(
            player.GetSource_ItemUse(Item),
            muzzle,
            aimDir * cfg.ArrowSpeed,
            ModContent.ProjectileType<MournstarDyingStarSpike>(),
            weakArrowDmg,
            kb,
            player.whoAmI,
            ai0: 1f, // 1 = Фиолетовая стрела (×2)!
            ai1: fullDmg,
            ai2: Type
        );

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.10f, Volume = 0.85f }, muzzle);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.25f, Volume = 0.55f }, muzzle);
            EffectDrawing.SpawnMournstarMuzzle(muzzle, aimDir.ToRotation(), isPurpleMultiply: true);
        }
    }

    public void OnRmbHoldRecall(Player player)
    {
        if (player.whoAmI != Main.myPlayer || !player.active || player.dead)
            return;
        if (!CheckCorruptionGatePass(player))
            return;

        MournstarProfile cfg = Profile.Mournstar ?? new MournstarProfile();
        int fullDmg = Math.Max(1, player.GetWeaponDamage(Item));
        float kb = player.GetWeaponKnockback(Item);
        MournstarGravityGlobalNPC.DetonateAllEquationsForPlayer(player, Item, fullDmg, kb, cfg);
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = false;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
            return false;

        Item.useAmmo = Profile.ResolveAmmoType();
        Item.UseSound = Profile.UseSound;
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(96, 232),
        Scale = 0.41f,
        ScreenEffectScale = 0.98f,
        AmbientVfx = BowAmbientVfxKind.MournstarSingularityCore,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.98f
        },

        // Сильнейший лук Pre-Moon Lord при идеальных Q.E.D. Доказательствах и абсолютно слабый при спаме!
        Damage = 152,
        Crit = 16,
        Knockback = 5.6f,
        UseTicks = 13,
        AutoReuse = true,
        UseSound = SoundID.Item5 with { Pitch = -0.25f, Volume = 0.85f },
        Rarity = ItemRarityID.Cyan,
        Value = Item.sellPrice(gold: 24),

        ShootSpeed = 31f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 25,
        MuzzleForwardOffset = 24f,
        HoldoutOffset = new Vector2(-8f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<MournstarDyingStarSpike>(),

        PrimaryColor = new Color(242, 22, 68),
        DarkColor = new Color(5, 0, 8),
        AccentColor = new Color(176, 42, 252),
        CoreColor = new Color(255, 224, 238),
        BladeLight = new Vector3(1.15f, 0.16f, 0.52f),

        Mournstar = new MournstarProfile(
            ArrowSpeed: 31f,
            TargetMin: 11,
            TargetMax: 60,
            EquationDurationTicks: 960,
            HoldDetonateTicks: 21,
            ArrowSpamDamageRatio: 0.30f,
            WrongOrOverloadDamageRatio: 0.30f,
            ProofBaseMultiplier: 6.20f,
            ProofBonusPerTargetValue: 0.08f,
            ProofArmorPenRatio: 0.50f,
            ExtraStepPenalty: 0.40f,
            MaxProofStreak: 5,
            StreakBonusPerStack: 0.35f,
            EvenBlastRadiusPx: 360f,
            EvenDefenseReduction: 0.20f,
            EvenDebuffTicks: 300,
            Div5DamageBonus: 0.40f,
            PrimeDelayedEchoRatio: 0.55f,
            PrimeArmorPenRatio: 0.70f,
            PrimeSpeedBuffBonus: 0.25f,
            PrimeSpeedBuffTicks: 240,
            EchoSpearDamageRatio: 0.78f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(242, 28, 72),
            DarkColor: new Color(8, 1, 12),
            HighlightColor: new Color(255, 234, 152),
            AuraColor: new Color(172, 34, 245),
            OutlineColor: new Color(4, 0, 6),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.52f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 500f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability(p =>
                {
                    int st = p.TryGetModPlayer(out MournstarPrimePlayer mpp) ? mpp.ProofStreak : 0;
                    return $"Theorem of the Dying Star — Anathema (Q.E.D. Streak: ×{st}/5)";
                }, new Color(255, 86, 122)),
                TooltipEntry.Bullet("Arrows deal only [c/FF6878:30% damage] on hit. First hit assigns a [c/FFE69A:Target Number T (11–60)] & exact binary minimum steps [c/FFFFFF:K_min]."),
                TooltipEntry.Bullet("[c/FF526C:LMB (Red)]: [c/FFE69A:+1]  •  [c/C86BFF:Tap RMB (Purple)]: [c/FFE69A:×2] (sets 2 from 0). Exceeding T overflows & resets your Streak!"),

                TooltipEntry.Ability("Hold RMB (~0.35s) — DETONATE EQUATION (Q.E.D. PROOF)", new Color(255, 224, 128)),
                TooltipEntry.Bullet("[c/FFE69A:Perfect Proof (N = T in ≤ K_min steps)]: Devastating [c/98FFB4:6.2×–11× burst], [c/FFFFFF:100% Crit], [c/98F2FF:50% armor pen], +1 Streak (up to [c/FFE69A:+175% damage]) & all divisor effects of T!"),
                TooltipEntry.Bullet("[c/C86BFF:÷2]: 360px AoE & -20% def  •  [c/98F2FF:÷3]: 6 homing void spears  •  [c/FFE69A:÷5]: +40% dmg  •  [c/FFFFFF:★Prime]: double +55% pulse (70% pen) & +25% speed!"),
                TooltipEntry.Bullet("[c/FF6878:Failure Penalty]: Wrong number, overflow, or +2 wasted steps deals [c/FF6878:30% damage] & resets Streak to 0!"),

                TooltipEntry.Quote(
                    "«Solve the binary path under fire — perfection shatters gods, sloppy arithmetic shatters nothing.»"
                )
            }
        )
    };

    protected override void OnBeforeSpawnArrow(
        Player player,
        ref Vector2 position,
        ref Vector2 velocity,
        ref int type,
        ref int damage,
        ref float knockback,
        ref float ai0,
        ref float ai1,
        out bool isEmpoweredShot)
    {
        MournstarProfile cfg = Profile.Mournstar ?? new MournstarProfile();
        isEmpoweredShot = false;
        ai0 = 0f;     // 0 = Красная стрела (+1)!
        ai1 = damage; // Сохраняем полный базовый урон для формулы Перегрузки
        damage = Math.Max(1, (int)MathF.Round(damage * cfg.ArrowSpamDamageRatio)); // Сама стрела лишь 30%!

        if (!Main.dedServ)
            EffectDrawing.SpawnMournstarMuzzle(position, velocity.ToRotation(), isPurpleMultiply: false);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.FragmentNebula, 14)
            .AddIngredient(ItemID.FragmentSolar, 10)
            .AddIngredient(ItemID.Ectoplasm, 10)
            .AddIngredient(ItemID.DarkShard, 2)
            .AddTile(TileID.LunarCraftingStation)
            .Register();
    }
}
