#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Tenebris Harpoon — Post-Golem лук (DamageClass.Ranged), расходующий ману.
/// ЛКМ: Удерживай, чтобы открыть красивый 2.5D параллакс-портал в точке нажатия ЛКМ;
///      из портала хлещет плотная струя сверхбыстрых стрел разного разброса, а сам портал
///      плавно поворачивается за курсором игрока (даже если остался далеко за экраном!).
/// ПКМ: При нажатии фиксирует телеграф-лазер от точки нажатия в сторону курсора; при отпускании
///      игрок делает супер-резкий рывок В ЭТУ ЗОНУ НАЖАТИЯ (букет эффектов MinaBoss) и выстреливает
///      оттуда гигантским тёмным гарпуном с абсурдно длинными шипами строго по траектории телеграфа!
/// </summary>
public sealed class TenebrisHarpoon : CustomBowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/TenebrisHarpoon";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/TenebrisHarpoon_Glow";
    public const string DashHarpoonCooldownKey = "TenebrisHarpoon_DashHarpoon";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.channel = true;
        Item.noUseGraphic = true;
        Item.useAmmo = AmmoID.None;
        Item.mana = 12;
        Item.UseSound = null;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
        {
            TenebrisHarpoonProfile cfg = Profile.TenebrisHarpoon ?? new TenebrisHarpoonProfile();
            mult *= cfg.DashHarpoonManaCost / MathF.Max(1f, Item.mana);
        }
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<TenebrisHarpoonHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            TenebrisHarpoonProfile cfg = Profile.TenebrisHarpoon ?? new TenebrisHarpoonProfile();
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.DashHarpoonCooldownKey))
                return false;
        }

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(164, 228),
        Scale = 0.39f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.TenebrisHarpoonAbyss,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 1.0f
        },

        // Post-Golem Ranged баланс
        Damage = 148,
        Crit = 16,
        Knockback = 6.5f,
        UseTicks = 22,
        AutoReuse = true,
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 22),

        ShootSpeed = 30f,
        AmmoType = AmmoID.None,
        MuzzleForwardOffset = 24f,
        HoldoutOffset = new Vector2(-10f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<TenebrisHarpoonHoldout>(),

        PrimaryColor = new Color(54, 152, 255),
        DarkColor = new Color(4, 8, 22),
        AccentColor = new Color(148, 232, 255),
        CoreColor = new Color(242, 250, 255),
        BladeLight = new Vector3(0.32f, 0.78f, 1.45f),

        TenebrisHarpoon = new TenebrisHarpoonProfile(
            PortalOpenDelayTicks: 84,
            PortalFireIntervalTicks: 3,
            PortalArrowsPerBurst: 2,
            PortalBaseManaPerSecond: 18f,
            PortalManaGrowthPerSecond: 0.03f,
            PortalArrowSpeed: 30f,
            PortalArrowDamageRatio: 0.58f,
            DashHarpoonCooldownKey: DashHarpoonCooldownKey,
            DashHarpoonReadyLabel: "Abyssal Harpoon",
            DashHarpoonCooldownTicks: 180,
            DashHarpoonManaCost: 90,
            MaxDashDistancePx: 1200f,
            DashAvgSpeedPxPerTick: 96f,
            DashEaseInPower: 2.75f,
            HarpoonSpeed: 46f,
            HarpoonDamageMultiplier: 3.25f,
            HarpoonBarbLengthPx: 345f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(68, 168, 255),
            DarkColor: new Color(8, 14, 34),
            HighlightColor: new Color(235, 248, 255),
            AuraColor: new Color(34, 98, 224),
            OutlineColor: new Color(4, 6, 18),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.55f,
            EmberCount: 15,
            ShowDivider: true,
            DividerWidth: 440f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            LightningCoreColor: new Color(148, 232, 255),
            Entries: new[]
            {
                TooltipEntry.Ability("LMB — Abyssal 2.5D Rift Barrage", new Color(115, 214, 255)),
                TooltipEntry.Bullet("Hold for [c/FFF2A8:1.4s] to tear open a [c/78D6FF:2.5D parallax abyssal portal] where you clicked (mana drain rises by [c/FF8C9E:+3% per second])."),
                TooltipEntry.Bullet("Unleashes a dense, varied-spread torrent of [c/A8ECFF:ultra-fast arrows] while the portal continuously swivels toward your cursor — even from far off-screen."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(DashHarpoonCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/A8ECFF:(Ready)]";
                    return $"RMB — Void-Rupture Harpoon {state}";
                }, new Color(156, 232, 255)),
                TooltipEntry.Bullet("Hold to anchor a [c/78D6FF:laser telegraph] from where you pressed RMB toward your cursor."),
                TooltipEntry.Bullet("Costs heavy mana ([c/80D4FF:90 MP], [c/FFF2A8:3s cooldown]). Release to [c/FFFFFF:ease-in snap-dash into the anchor point] and fire a colossal [c/78D6FF:dark-energy harpoon] down the laser path."),

                TooltipEntry.Quote(
                    "«Tear a gate wherever your gaze falls; step through the void and drag the deep behind you.»"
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
        if (player.whoAmI == Main.myPlayer)
        {
            Vector2 anchor = GetPlayerVisualAnchor(player);
            Vector2 pressWorld = Main.MouseWorld;
            Vector2 dir = (pressWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));
            bool isRmb = player.altFunctionUse == 2;

            Projectile.NewProjectile(
                source,
                anchor,
                dir,
                ModContent.ProjectileType<TenebrisHarpoonHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: pressWorld.X,
                ai1: pressWorld.Y,
                ai2: isRmb ? -Type : Type
            );
        }

        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.ShroomiteBar, 14)
            .AddIngredient(ItemID.BeetleHusk, 8)
            .AddIngredient(ItemID.Ectoplasm, 10)
            .AddIngredient(ItemID.SoulofNight, 12)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
