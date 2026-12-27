#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Vespera — Pre-Hardmode (Post-Skeletron / Dungeon) лунный витражный Ranged арбалет.
/// ПКМ (клик, система зарядов ItemChargeSystem — 6 зеркал макс.): ставит бессрочное готическое зеркало в курсор.
/// ПКМ (зажатие): мгновенно убирает все установленные зеркала!
/// ЛКМ (0.68с): лунный болт; при попадании в зеркало превращается в мгновенный луч лунного света,
///              рикошетящий цепочкой через все зеркала (+5% урона, +5% крита и +3% крит-урона за каждое зеркало!).
/// </summary>
public sealed class Vespera : CustomCrossbowWeapon, IRmbTapHoldHandler
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Vespera";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Vespera_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public int RmbHoldRecallTicks => 26;
    public Color HoldRingColor => new(156, 224, 255);

    public bool HasRecallableEntities(Player player) =>
        player.ownedProjectileCounts[ModContent.ProjectileType<VesperaMirrorProjectile>()] > 0;

    public void OnRmbTap(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return;

        ItemChargesProfile? charges = Profile.Charges;
        if (charges == null)
            return;

        var chargePlayer = player.GetModPlayer<ItemChargePlayer>();
        if (!chargePlayer.TryConsume(Item, charges))
            return;

        Vector2 placePos = Main.MouseWorld;
        float aimAngle = (placePos - GetPlayerVisualAnchor(player)).SafeNormalize(new Vector2(player.direction, 0f)).ToRotation();

        Projectile.NewProjectile(
            player.GetSource_ItemUse(Item),
            placePos,
            Vector2.Zero,
            ModContent.ProjectileType<VesperaMirrorProjectile>(),
            0,
            0f,
            player.whoAmI,
            ai0: 0f,
            ai1: aimAngle,
            ai2: Type
        );

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.30f, Volume = 0.80f }, placePos);
            EffectDrawing.SpawnVesperaMirrorReflect(placePos, aimAngle);
        }
    }

    public void OnRmbHoldRecall(Player player)
    {
        int mirrorType = ModContent.ProjectileType<VesperaMirrorProjectile>();
        int removed = 0;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != player.whoAmI || p.type != mirrorType)
                continue;

            if (!Main.dedServ)
                EffectDrawing.SpawnVesperaMirrorReflect(p.Center, 0f);
            p.Kill();
            removed++;
        }

        if (removed <= 0)
            return;

        if (Profile.Charges is { } charges)
        {
            var cp = player.GetModPlayer<ItemChargePlayer>();
            cp.RestoreCharges(Item, charges, removed);
            cp.SetCooldown(Item, charges, 36); // Лёгкий 0.6с кулдаун после массового сброса
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.15f, Volume = 0.85f }, player.Center);
            if (player.whoAmI == Main.myPlayer)
                CombatText.NewText(player.Hitbox, new Color(172, 232, 255), $"Mirrors Dismissed ({removed})", dramatic: false);
        }
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = false;
    }

    public override bool CanUseItem(Player player)
    {
        // ПКМ (клик и удержание) полностью обслуживается общим RmbHoldRecallPlayer!
        if (player.altFunctionUse == 2)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<VesperaHoldout>()] > 0)
            return false;

        Item.useAmmo = Profile.ResolveAmmoType();
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(208, 152),
        Scale = 0.40f,
        ScreenEffectScale = 0.90f,
        AmbientVfx = BowAmbientVfxKind.VesperaMoonlightGlass,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.94f
        },

        // Post-Skeletron / Dungeon Pre-Hardmode Ranged баланс
        Damage = 38,
        Crit = 10,
        Knockback = 4.4f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 3, silver: 80),

        ShootSpeed = 24f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 15,
        MuzzleForwardOffset = 28f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(82, 172, 255),
        DarkColor = new Color(10, 20, 52),
        AccentColor = new Color(172, 232, 255),
        CoreColor = new Color(244, 250, 255),
        BladeLight = new Vector3(0.34f, 0.68f, 1.12f),

        Charges = new ItemChargesProfile(
            MaxCharges: 6,
            RechargeTicks: 4 * 60,
            UseCooldownTicks: 15,
            PoolKey: "Vespera_CathedralMirrors",
            ReadyLabel: "Cathedral Mirror",
            ReadyColor: new Color(156, 224, 255),
            ReadySound: SoundID.Item29 with { Pitch = 0.45f, Volume = 0.55f }
        ),

        Vespera = new VesperaProfile(
            LmbDrawTicks: 41,
            BoltSpeed: 24f,
            MaxMirrors: 6,
            MirrorHitRadiusPx: 46f,
            MirrorTargetSearchPx: 1220f,
            DamageBonusPerMirror: 0.05f,
            CritChanceBonusPerMirror: 5,
            CritDamageBonusPerMirror: 0.03f,
            FinalBeamHitWidthPx: 30f,
            FullShatterRadiusPx: 185f,
            FullShatterDamageMult: 0.72f,
            FullShardCount: 6,
            FullShardDamageRatio: 0.38f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(96, 182, 255),
            DarkColor: new Color(10, 18, 42),
            HighlightColor: new Color(238, 248, 255),
            AuraColor: new Color(46, 114, 232),
            OutlineColor: new Color(6, 10, 24),
            WaveSpeed: 4.0f,
            BobAmplitude: 0.44f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 465f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Stained-Glass Cathedral Crossbow — Requires Bolts", new Color(156, 224, 255)),

                TooltipEntry.Ability("LMB — Moonlight Bolt & Mirror Cascade (0.68s Draw)", new Color(128, 204, 255)),
                TooltipEntry.Bullet("Shooting any mirror converts the bolt into an [c/DCEEFF:instant moonlight beam] chaining through [c/FFE69A:every placed mirror] into the nearest foe (Boss priority)."),
                TooltipEntry.Bullet("Each mirror ricochet grants [c/98FFB4:+5% damage], [c/98FFB4:+5% crit chance], and [c/98FFB4:+3% crit damage] (3+ mirrors trigger lunar shatter & 6 homing shards)."),

                TooltipEntry.Ability(p =>
                {
                    int active = p.ownedProjectileCounts[ModContent.ProjectileType<VesperaMirrorProjectile>()];
                    return $"RMB — Permanent Cathedral Mirrors [c/98FFB4:({active}/6 Active)]";
                }, new Color(172, 232, 255)),
                TooltipEntry.Bullet("[c/FFE69A:Tap RMB]: Deploys a permanent stained-glass mirror at your cursor (uses charges, up to [c/FFE69A:6 active])."),
                TooltipEntry.Bullet("[c/FFE69A:Hold RMB]: Dismisses all placed mirrors at once and restores their charges."),

                TooltipEntry.Quote(
                    "«Six panes of eternal moonlight — arrange the cathedral, then shatter the choir.»"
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
        if (player.whoAmI != Main.myPlayer || player.altFunctionUse == 2)
            return false;

        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<VesperaHoldout>(),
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
        CreateRecipe()
            .AddIngredient(ItemID.Bone, 24)
            .AddIngredient(ItemID.Sapphire, 6)
            .AddIngredient(ItemID.FallenStar, 8)
            .AddIngredient(ItemID.SilverBar, 10)
            .AddTile(TileID.Anvils)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.Bone, 24)
            .AddIngredient(ItemID.Sapphire, 6)
            .AddIngredient(ItemID.FallenStar, 8)
            .AddIngredient(ItemID.TungstenBar, 10)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
