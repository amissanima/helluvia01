#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Covenant — Pre-Moon Lord святой соборный арбалет 4-го ранга Праведности (AlignmentPhase.Exalted, FaithDamageClass).
/// Механика 3 концентрических кругов с вращающимися Белыми Зонами усиления (сходятся по прямой линии раз в 1 оборот!):
/// - Круг 1 (после 1-го попадания): белый крест, +50% скорости, +50% урона, пробивание;
/// - Круг 2 (после попадания с усиленной зоны 1-го): большой святой крест, +150% урона, 100% КРИТ, -30% скорости;
/// - Круг 3 (после попадания с усиленной зоны 2-го): 100% хоминг!
/// ЛКМ (0.5с заряд): Дробь из 6 святых крестов (кучные в начале -> широкий разброс к концу полёта).
/// ПКМ (2.2с заряд, КД 7с, 200 маны): Огромный святой крест, который также получает все баффы кругов!
/// </summary>
public sealed class Covenant : CustomCrossbowWeapon, IRighteousnessGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Covenant";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Covenant_Glow";
    public const string RmbCooldownKey = "Covenant_ColossalCross";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 4-й уровень святости: Exalted!
    public AlignmentPhase RequiredRighteousnessPhase => AlignmentPhase.Exalted;

    public string UnworthyRefusalText(Player player) =>
        "Covenant demands Exalted Righteousness (Tier 4).";

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<CovenantHoldout>()] > 0)
            return false;

        CovenantProfile cfg = Profile.Covenant ?? new CovenantProfile();
        int baseUse = Profile.UseTicks ?? 20;
        Item.useTime = baseUse;
        Item.useAnimation = baseUse;
        Item.noUseGraphic = true;

        if (player.altFunctionUse == 2)
        {
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.RmbCooldownKey))
                return false;
            if (!player.CheckMana(cfg.RmbManaCost, pay: false))
                return false;

            Item.useAmmo = AmmoID.None;
            return true;
        }

        Item.useAmmo = Profile.ResolveAmmoType();
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<FaithDamageClass>(),
        ItemSize = new Point(216, 196),
        Scale = 0.41f,
        ScreenEffectScale = 0.98f,
        AmbientVfx = BowAmbientVfxKind.CovenantSolarAstrolabe,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.98f
        },

        // Pre-Moon Lord (Solar/Stardust Pillars) Faith T4 баланс
        Damage = 154,
        Crit = 16,
        Knockback = 6.2f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Cyan,
        Value = Item.sellPrice(gold: 23),

        ShootSpeed = 23f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 25,
        MuzzleForwardOffset = 30f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(255, 228, 122),
        DarkColor = new Color(74, 48, 10),
        AccentColor = new Color(255, 244, 188),
        CoreColor = Color.White,
        BladeLight = new Vector3(1.28f, 1.08f, 0.52f),

        Covenant = new CovenantProfile(
            LmbDrawTicks: 30,
            LmbShotgunCount: 6,
            LmbBaseSpeed: 23f,
            LmbShotgunDamageRatio: 0.44f,
            RmbCooldownKey: RmbCooldownKey,
            RmbReadyLabel: "COLOSSAL CROSS",
            RmbChargeTicks: 132,
            RmbCooldownTicks: 420,
            RmbManaCost: 200,
            RmbBaseSpeed: 21f,
            RmbDamageMult: 4.25f,
            Circle1RadiusPx: 74f,
            Circle2RadiusPx: 112f,
            Circle3RadiusPx: 150f,
            BaseCycleRatePerTick: 0.0042f,
            Circle1SpeedMult: 1.50f,
            Circle1DamageMult: 1.50f,
            Circle2SpeedMult: 0.70f,
            Circle2DamageMult: 2.50f,
            Circle3HomingRangePx: 1450f,
            CircleKeepOutOfCombatTicks: 900
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(255, 232, 132),
            DarkColor: new Color(26, 20, 8),
            HighlightColor: Color.White,
            AuraColor: new Color(242, 178, 52),
            OutlineColor: new Color(16, 12, 6),
            WaveSpeed: 4.0f,
            BobAmplitude: 0.48f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 485f,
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
                    int circles = p.TryGetModPlayer(out CovenantAstrolabePlayer cap) ? cap.UnlockedCircles : 0;
                    return $"Trinity Circle Crossbow — {src} × +{tier * 8}% • Exalted (Circles: {circles}/3)";
                }, new Color(255, 236, 156)),
                TooltipEntry.Bullet("Unlock up to [c/FFFFFF:3 concentric circles] with rotating [c/FFFFFF:White Enhancement Zones] that align into a straight line rotating [c/FFF2A8:Right → Down → Left → Up] each cycle!"),
                TooltipEntry.Bullet("[c/FFE69A:Circle I]: White Holy Cross, [c/98FFB4:+50% speed, +50% damage, piercing]. [c/FFE69A:Circle II]: Large Cross, [c/98FFB4:+150% damage, 100% Crit], -30% speed. [c/FFE69A:Circle III]: [c/98F2FF:100% homing]."),

                TooltipEntry.Ability("LMB — Holy Cross Shotgun (0.5s Charge)", new Color(255, 244, 188)),
                TooltipEntry.Bullet("Fires a cluster of [c/FFE69A:6 holy crosses] — tight near you to thread the White Zones, fanning into a wide spread at range."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(RmbCooldownKey);
                    string state = rem > 0 ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]" : "[c/98FFB4:(READY — 200 Mana • 7.0s CD)]";
                    return $"RMB — Colossal Holy Cross (2.2s Charge) {state}";
                }, new Color(255, 224, 118)),
                TooltipEntry.Bullet("Fires a [c/FFFFFF:colossal holy cross] that also gains every single Circle White Zone enhancement!"),

                TooltipEntry.Quote(
                    "«Thread the three white gates when they align, and heaven's own cross will find its mark.»"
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

        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));
        bool isRmb = player.altFunctionUse == 2;

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<CovenantHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: isRmb ? 1f : 0f,
            ai1: 0f,
            ai2: Type
        );
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.FragmentSolar, 14)
            .AddIngredient(ItemID.FragmentStardust, 10)
            .AddIngredient(ItemID.HallowedBar, 12)
            .AddIngredient(ItemID.LightShard, 2)
            .AddTile(TileID.LunarCraftingStation)
            .Register();
    }
}
