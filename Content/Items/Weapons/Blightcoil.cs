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
/// Blightcoil — Early Hardmode био-алхимический арбалет-инъектор (общий урон +300%!).
/// ЛКМ: попадания в подсвеченную точку на боссе заполняют шкалу Инъекции!
/// ПКМ (при 100%): запускает Blood Injection:
/// - Заряд тратится на 50% медленнее в простое (до 24с), но ускоренно при атаке!
/// - Сжирает 3% max HP/с (в конце ВСЁ HP возвращается!) + даёт +40% скорости бега!
/// - Во время Blood Injection ЛКМ заменяется на точечный мощнейший Occult-лазер вперёд (натягивается 0.2с),
///   бьющий строго по 1 цели с огромным уроном (+115%, 35% пробития брони)!
/// </summary>
public sealed class Blightcoil : CustomCrossbowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Blightcoil";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Blightcoil_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<BlightcoilHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<BlightcoilBloodLaser>()] > 0)
            return false;

        BlightcoilPlayer bp = player.GetModPlayer<BlightcoilPlayer>();

        if (player.altFunctionUse == 2)
        {
            if (!bp.IsInjectionReady)
                return false;

            Item.useAmmo = AmmoID.None;
            return true;
        }

        Item.useAmmo = bp.IsInjectionActive ? AmmoID.None : Profile.ResolveAmmoType();
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(208, 136),
        Scale = 0.40f,
        ScreenEffectScale = 0.94f,
        AmbientVfx = BowAmbientVfxKind.BlightcoilIchorVials,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.92f
        },

        // Общий урон увеличен на +300% (44 * 4 = 176)!
        Damage = 176,
        Crit = 8,
        Knockback = 4.6f,
        UseTicks = 18,
        AutoReuse = true,
        Rarity = ItemRarityID.LightRed,
        Value = Item.sellPrice(gold: 6, silver: 80),

        ShootSpeed = 25f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 28f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(215, 16, 46),
        DarkColor = new Color(14, 1, 5),
        AccentColor = new Color(255, 118, 138),
        CoreColor = new Color(255, 214, 222),
        BladeLight = new Vector3(0.85f, 0.12f, 0.24f),

        Blightcoil = new BlightcoilProfile(
            LmbDrawTicks: 108,
            BoltSpeed: 25f,
            WeakspotHitRadiusPx: 44f,
            GaugeGainPerWeakspot: 25f,
            InjectionDurationTicks: 720,
            InjectionIdleDrainRate: 0.50f,
            InjectionAttackDrainRate: 2.00f,
            HpDrainPerSecondRatio: 0.03f,
            InjectionMoveSpeedBonus: 0.40f,
            LaserDamageBonus: 1.15f,
            LaserChargeTicks: 12,
            LaserSweepTicks: 22,
            LaserTickInterval: 5,
            LaserLengthPx: 1120f,
            LaserHitWidthPx: 28f,
            LaserArmorPenRatio: 0.35f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(224, 24, 58),
            DarkColor: new Color(14, 2, 6),
            HighlightColor: new Color(255, 218, 224),
            AuraColor: new Color(156, 12, 34),
            OutlineColor: new Color(6, 0, 4),
            WaveSpeed: 4.5f,
            BobAmplitude: 0.46f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 480f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Bio-Alchemical Injector Crossbow — Requires Bolts", new Color(255, 102, 126)),

                TooltipEntry.Ability(p =>
                {
                    int pct = p.TryGetModPlayer(out BlightcoilPlayer bp) ? (int)System.MathF.Round(bp.InjectionGauge) : 0;
                    string tag = bp != null && bp.IsInjectionActive
                        ? $"[c/FF526C:(INJECTION ACTIVE: {(int)System.MathF.Round(bp.InjectionRemaining01 * 100f)}%)]"
                        : (pct >= 100 ? "[c/FFE69A:(100% READY — PRESS RMB!)]" : $"[c/FF98A8:(Gauge: {pct}%)]");
                    return $"LMB — Weakspot Syringe Bolt {tag}";
                }, new Color(255, 134, 148)),
                TooltipEntry.Bullet("Hitting the [c/FF526C:highlighted weakspot] on a boss/foe charges the [c/FFE69A:Injection Gauge] (+25% per hit)."),

                TooltipEntry.Ability("RMB — BLOOD INJECTION (Single-Target Laser Overdrive)", new Color(245, 42, 74)),
                TooltipEntry.Bullet("Charge drains [c/98FFB4:50% slower while idle], but drains [c/FF98A8:faster while attacking]! Grants [c/98FFB4:+40% movement speed]."),
                TooltipEntry.Bullet("Drains [c/FF768A:3% max HP/sec] while active — [c/98FFB4:all drained HP is refunded] when Injection ends!"),
                TooltipEntry.Bullet("Replaces LMB with a [c/FFE69A:0.2s charged pinpoint crimson laser] aimed forward: strikes [c/FFFFFF:1 target] for massive [c/FF8A98:Occult Damage] ([c/98FFB4:+115% damage], [c/98F2FF:35% armor pen])."),

                TooltipEntry.Quote(
                    "«Tap the vein four times, open the valve, and bore straight through the heart.»"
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

        BlightcoilProfile cfg = Profile.Blightcoil ?? new BlightcoilProfile();
        BlightcoilPlayer bp = player.GetModPlayer<BlightcoilPlayer>();

        if (player.altFunctionUse == 2)
        {
            bp.TryActivateInjection(cfg);
            return false;
        }

        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        if (bp.IsInjectionActive)
        {
            Projectile.NewProjectile(
                source,
                anchor,
                aimDir,
                ModContent.ProjectileType<BlightcoilBloodLaser>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: Type
            );
            return false;
        }

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<BlightcoilHoldout>(),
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
            .AddIngredient(ItemID.Ichor, 15)
            .AddIngredient(ItemID.SoulofNight, 10)
            .AddIngredient(ItemID.MythrilBar, 10)
            .AddIngredient(ItemID.Bottle, 6)
            .AddTile(TileID.MythrilAnvil)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.CursedFlame, 15)
            .AddIngredient(ItemID.SoulofNight, 10)
            .AddIngredient(ItemID.OrichalcumBar, 10)
            .AddIngredient(ItemID.Bottle, 6)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
