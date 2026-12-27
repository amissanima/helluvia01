#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Eschaton — ультимативный Post-DoG End-Game арбалет (Post-Devourer of Gods / Pre-Yharon, DamageClass.Ranged).
/// ЛКМ — "Event Horizon Rail-Cataclysm": 0.95с заряд -> пробивной рельсовый разлом реальности +
///       релятивистский сингулярный болт -> схлопывание в Двойную Сверхновую!
/// ПКМ — "DIES IRAE: Judgment of the Final Horizon" (КД 35с): 3-актовый кинематограф-апокалипсис —
///       Затмение и Гаргантюа -> канонада 7 небесных разломов -> Коллапс Вселенной и Сверхновая Судного Дня!
/// </summary>
public sealed class Eschaton : CustomCrossbowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Eschaton";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Eschaton_Glow";
    public const string DiesIraeCooldownKey = "Eschaton_DiesIrae";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<EschatonHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            EschatonProfile cfg = Profile.Eschaton ?? new EschatonProfile();
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.DiesIraeCooldownKey))
                return false;
            if (player.ownedProjectileCounts[ModContent.ProjectileType<EschatonDiesIrae>()] > 0)
                return false;

            // ПКМ не требует болтов для активации Судного Дня
            Item.useAmmo = AmmoID.None;
        }
        else
        {
            Item.useAmmo = Profile.ResolveAmmoType();
        }

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(220, 164),
        Scale = 0.42f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.EschatonSingularity,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 1.0f
        },

        // Post-DoG / Pre-Yharon Calamity & Infernum ультимативный баланс
        Damage = 1380,
        Crit = 28,
        Knockback = 10.5f,
        UseTicks = 24,
        AutoReuse = true,
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(platinum: 4),

        ShootSpeed = 34f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 32f,
        HoldoutOffset = new Vector2(-10f, 2f),

        PrimaryColor = new Color(245, 28, 56),
        DarkColor = new Color(6, 1, 5),
        AccentColor = new Color(255, 212, 108),
        CoreColor = new Color(255, 250, 236),
        BladeLight = new Vector3(1.45f, 0.38f, 0.28f),

        Eschaton = new EschatonProfile(
            LmbDrawTicks: 57,
            LmbRailRangePx: 1520f,
            LmbRailHitWidthPx: 68f,
            LmbRailDamageMult: 1.15f,
            LmbBoltSpeed: 34f,
            LmbBoltDamageMult: 1.55f,
            LmbSupernovaRadiusPx: 350f,
            LmbSupernovaDamageMult: 1.85f,
            DiesIraeCooldownKey: DiesIraeCooldownKey,
            DiesIraeReadyLabel: "DIES IRAE",
            DiesIraeCooldownTicks: 2100,
            DiesIraeTotalTicks: 330,
            DiesIraePullRadiusPx: 620f,
            DiesIraeRiftStrikeRadiusPx: 660f,
            DiesIraeRiftDamageMult: 1.70f,
            DiesIraeFinaleRadiusPx: 960f,
            DiesIraeFinaleDamageMult: 7.50f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(248, 36, 62),
            DarkColor: new Color(12, 2, 8),
            HighlightColor: new Color(255, 236, 172),
            AuraColor: new Color(196, 18, 42),
            OutlineColor: new Color(4, 0, 4),
            WaveSpeed: 5.4f,
            BobAmplitude: 0.65f,
            EmberCount: 22,
            ShowDivider: true,
            DividerWidth: 465f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            LightningCoreColor: new Color(255, 218, 120),
            Entries: new[]
            {
                TooltipEntry.Ability("Cosmic Apocalypse Crossbow (Post-DoG) — Requires Bolts", new Color(255, 212, 120)),
                TooltipEntry.Bullet("Fires any [c/FFD88A:Crossbow Bolts] (best paired with [c/FF5A6E:Singularity Bolts])."),

                TooltipEntry.Ability("LMB — Event Horizon Rail-Cataclysm (0.95s Draw)", new Color(255, 86, 102)),
                TooltipEntry.Bullet("Charges dual 3D runic gyroscopes and an accretion vortex, then tears a [c/FF6878:full-screen relativistic rail-rift] piercing every foe."),
                TooltipEntry.Bullet("Launches a cataclysmic singularity bolt that collapses on impact into a [c/FFD88A:350px Double Supernova]."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(DiesIraeCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/FFE69A:(READY)]";
                    return $"RMB — DIES IRAE: Judgment of the Final Horizon {state}";
                }, new Color(255, 224, 132)),
                TooltipEntry.Bullet("[c/FF6878:Act I:] Plunges the sky into eclipse and manifests a massive relativistic [c/FFD88A:Gargantua Black Hole] at your cursor."),
                TooltipEntry.Bullet("[c/FF6878:Act II:] Tears open [c/FFFFFF:7 Celestial Rifts] that hammer the horizon with converging Judgment Beams."),
                TooltipEntry.Bullet("[c/FF6878:Act III:] Collapses the universe into a [c/FFFFFF:10-tick Monochrome Impact] and detonates a [c/FFD88A:960px Doomsday Supernova] (guaranteed Crit, 35s cooldown)."),

                TooltipEntry.Quote(
                    "«When the final bolt is loosed, neither sky nor star survives the recoil.»"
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

        EschatonProfile cfg = Profile.Eschaton ?? new EschatonProfile();

        if (player.altFunctionUse == 2)
        {
            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
                player,
                Item,
                cfg.DiesIraeCooldownTicks,
                cfg.DiesIraeCooldownKey
            );
            player.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.DiesIraeCooldownKey,
                resolvedCd,
                readyLabel: cfg.DiesIraeReadyLabel,
                readyColor: new Color(255, 220, 128),
                readySound: SoundID.Item122 with { Pitch = -0.25f, Volume = 0.85f }
            );

            Projectile.NewProjectile(
                source,
                Main.MouseWorld,
                Vector2.Zero,
                ModContent.ProjectileType<EschatonDiesIrae>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: Type
            );
            return false;
        }

        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<EschatonHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: 0f,
            ai1: 0f,
            ai2: Type
        );
        return false;
    }

    public override void AddRecipes()
    {
        if (ModLoader.TryGetMod("CalamityMod", out Mod cal)
            && cal.TryFind("CosmiliteBar", out ModItem cosmiliteBar)
            && cal.TryFind("AscendantSpiritEssence", out ModItem ascEssence)
            && cal.TryFind("CosmicAnvil", out ModTile cosmicAnvil))
        {
            if (cal.TryFind("NightmareFuel", out ModItem nightmareFuel))
            {
                CreateRecipe()
                    .AddIngredient<Arbalest>(1)
                    .AddIngredient(cosmiliteBar.Type, 18)
                    .AddIngredient(ascEssence.Type, 6)
                    .AddIngredient(nightmareFuel.Type, 12)
                    .AddIngredient(ItemID.LunarBar, 10)
                    .AddTile(cosmicAnvil.Type)
                    .Register();
            }

            if (cal.TryFind("EndothermicEnergy", out ModItem endoEnergy))
            {
                CreateRecipe()
                    .AddIngredient<Arbalest>(1)
                    .AddIngredient(cosmiliteBar.Type, 18)
                    .AddIngredient(ascEssence.Type, 6)
                    .AddIngredient(endoEnergy.Type, 12)
                    .AddIngredient(ItemID.LunarBar, 10)
                    .AddTile(cosmicAnvil.Type)
                    .Register();
                return;
            }
        }

        // Fallback без CalamityMod: усиленный Post-ML рецепт
        CreateRecipe()
            .AddIngredient<Arbalest>(1)
            .AddIngredient(ItemID.LunarBar, 24)
            .AddIngredient(ItemID.FragmentSolar, 18)
            .AddIngredient(ItemID.FragmentVortex, 18)
            .AddIngredient(ItemID.FragmentNebula, 18)
            .AddIngredient(ItemID.FragmentStardust, 18)
            .AddTile(TileID.LunarCraftingStation)
            .Register();
    }
}
