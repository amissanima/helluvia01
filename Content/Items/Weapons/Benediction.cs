#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Benediction — Post-Plantera святой соборный лук-дирижёр (FaithDamageClass, требует 3-й ранг Праведности — AlignmentPhase.Sanctified!).
/// - Стрелы больше не взаимодействуют с врагами: вокруг цели на высокой скорости крутятся 3 ангельские сферы-колокола (Белая, Лазурная, Золотая).
/// - ЛКМ (50 MP): Белоснежный прицел-крест мгновенно активирует сферу по клику для составления 4 священных комбинаций:
///   1) Атакующая (W-W-A-G-W): колоссальный Faith-урон по области 440px (100% КРИТ)!
///   2) Защитная (A-W-A-W-A): игроку и союзникам +15% DR и +40% брони на 20с!
///   3) Проворная (W-W-W-A-G-W): игроку и союзникам +15% скорострельности, +25% бега, +40% flight time, улучшенный рывок и -15% КД рывка на 20с!
///   4) Веры (A-A-W-A-G-G): игроку и союзникам +25% хила/маны с банок, +6 HP/с, +12 MP/с, банки HP на 10% быстрее на 20с!
/// - ПКМ (200 MP, КД 30с): останавливает вращение сфер на 8.0 сек!
/// </summary>
public sealed class Benediction : CustomBowWeapon, IRighteousnessGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Benediction";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Benediction_Glow";
    public const string FreezeCooldownKey = "Benediction_ChimeStasis";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // Требует 3-й уровень святости (Sanctified)!
    public AlignmentPhase RequiredRighteousnessPhase => AlignmentPhase.Sanctified;

    public string UnworthyRefusalText(Player player) =>
        "Benediction demands Sanctified Righteousness (Tier 3).";

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = false;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.channel = false;
        Item.autoReuse = false; // Чёткий одиночный клик по сферам без случайного двойного списания 50 маны!
        Item.noUseGraphic = false;
        Item.UseSound = null;
        Item.useAmmo = AmmoID.None;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        BenedictionProfile cfg = Profile.Benediction ?? new BenedictionProfile();
        Item.useAmmo = AmmoID.None;

        if (player.altFunctionUse == 2)
        {
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.FreezeCooldownKey))
                return false;
            if (!player.CheckMana(cfg.RmbManaCost, pay: false))
                return false;
            return true;
        }

        if (!player.CheckMana(cfg.LmbManaCost, pay: false))
            return false;

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<FaithDamageClass>(),
        ItemSize = new Point(96, 228),
        Scale = 0.40f,
        ScreenEffectScale = 0.98f,
        AmbientVfx = BowAmbientVfxKind.BenedictionChoirSunburst,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.98f
        },

        // Post-Plantera Faith баланс
        Damage = 96,
        Crit = 16,
        Knockback = 5.5f,
        UseTicks = 12,
        AutoReuse = false,
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 14),

        ShootSpeed = 16f,
        AmmoType = AmmoID.None,
        MuzzleForwardOffset = 24f,
        HoldoutOffset = new Vector2(-8f, 0f),

        PrimaryColor = new Color(255, 228, 128),
        DarkColor = new Color(58, 38, 10),
        AccentColor = new Color(118, 214, 255),
        CoreColor = Color.White,
        BladeLight = new Vector3(1.12f, 0.98f, 0.56f),

        Benediction = new BenedictionProfile(
            LmbManaCost: 50,
            BellOrbitRadPerTick: 0.072f,
            BellClickRadiusPx: 44f,
            FreezeCooldownKey: FreezeCooldownKey,
            FreezeReadyLabel: "CHIME STASIS",
            RmbManaCost: 200,
            RmbCooldownTicks: 1800,
            RmbFreezeDurationTicks: 480,
            AttackComboRadiusPx: 440f,
            AttackComboDamageMult: 14.5f,
            BuffDurationTicks: 1200,
            AllyBuffRadiusPx: 2400f,
            DefenseDrBonus: 0.15f,
            DefenseArmorMult: 1.40f,
            AgileAttackSpeedBonus: 0.15f,
            AgileMoveSpeedBonus: 0.25f,
            AgileFlightTimeBonus: 0.40f,
            AgileDashSpeedMult: 1.24f,
            AgileDashCooldownReduction: 0.15f,
            FaithPotionBonus: 0.25f,
            FaithHpRegenPerSec: 6,
            FaithManaRegenPerSec: 12,
            FaithPotionSicknessSpeedup: 0.10f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(255, 232, 138),
            DarkColor: new Color(22, 18, 10),
            HighlightColor: Color.White,
            AuraColor: new Color(118, 206, 255),
            OutlineColor: new Color(14, 12, 8),
            WaveSpeed: 3.8f,
            BobAmplitude: 0.46f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 490f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability(p =>
                {
                    int tier = FaithDamagePlayer.GetPositiveRighteousnessLevel(p);
                    FaithDamagePlayer.GetBestNonSummonDamageModifier(p, 100f, out string src);
                    return $"Angelic Choir Conductor — {src} × +{tier * 8}% (Requires Sanctified • Tier 3)";
                }, new Color(255, 236, 156)),
                TooltipEntry.Bullet("Manifests [c/FFFFFF:White], [c/78D6FF:Azure], and [c/FFE27A:Gold] angelic bell-spheres orbiting rapidly around your foe. [c/FFFFFF:LMB (50 Mana)] clicks spheres directly with a snow-white cross reticle!"),

                TooltipEntry.Ability("Sacred Choir Combinations (Player & Allies • 20s)", new Color(255, 244, 188)),
                TooltipEntry.Bullet("[c/FFE27A:Judgment]: [c/FFFFFF:W]→[c/FFFFFF:W]→[c/78D6FF:A]→[c/FFE27A:G]→[c/FFFFFF:W] — Colossal 100% Crit Faith blast around the target (440px)."),
                TooltipEntry.Bullet("[c/78D6FF:Aegis]: [c/78D6FF:A]→[c/FFFFFF:W]→[c/78D6FF:A]→[c/FFFFFF:W]→[c/78D6FF:A] — [c/98FFB4:+15% DR & +40% Defense]."),
                TooltipEntry.Bullet("[c/FFFFFF:Zephyr]: [c/FFFFFF:W]→[c/FFFFFF:W]→[c/FFFFFF:W]→[c/78D6FF:A]→[c/FFE27A:G]→[c/FFFFFF:W] — [c/98FFB4:+15% Atk Spd, +25% Speed, +40% Flight, stronger Dash & -15% Dash CD]."),
                TooltipEntry.Bullet("[c/FFE27A:Sanctuary]: [c/78D6FF:A]→[c/78D6FF:A]→[c/FFFFFF:W]→[c/78D6FF:A]→[c/FFE27A:G]→[c/FFE27A:G] — [c/98FFB4:+25% Potion HP/MP, +6 HP/s, +12 MP/s, 10% faster HP Potions]."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(FreezeCooldownKey);
                    string state = rem > 0 ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]" : "[c/98FFB4:(READY — 200 Mana • 30s CD)]";
                    return $"RMB — Chime Stasis {state}";
                }, new Color(138, 224, 255)),
                TooltipEntry.Bullet("Freezes the rotation of all 3 angelic bell-spheres for [c/FFF2A8:8.0s]."),

                TooltipEntry.Quote(
                    "«Strike the spheres in sacred order, and heaven itself bends to your cadence.»"
                )
            }
        )
    };

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        if (player.whoAmI != Main.myPlayer)
            return false;

        BenedictionProfile cfg = Profile.Benediction ?? new BenedictionProfile();
        BenedictionPlayer bp = player.GetModPlayer<BenedictionPlayer>();

        if (player.altFunctionUse == 2)
        {
            if (!player.CheckMana(cfg.RmbManaCost, pay: true))
                return false;
            player.manaRegenDelay = (int)player.maxRegenDelay;

            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(player, Item, cfg.RmbCooldownTicks, cfg.FreezeCooldownKey);
            player.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.FreezeCooldownKey,
                resolvedCd,
                readyLabel: cfg.FreezeReadyLabel,
                readyColor: new Color(156, 232, 255),
                readySound: SoundID.Item35 with { Pitch = 0.40f, Volume = 0.78f }
            );

            bp.TriggerTimeFreeze(cfg);
            return false;
        }

        if (!player.CheckMana(cfg.LmbManaCost, pay: true))
            return false;
        player.manaRegenDelay = (int)player.maxRegenDelay;

        bp.HandleLmbClickAtCursor(damage, knockback, cfg);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.Ectoplasm, 14)
            .AddIngredient(ItemID.HallowedBar, 12)
            .AddIngredient(ItemID.SoulofLight, 10)
            .AddIngredient(ItemID.LightShard, 2)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
