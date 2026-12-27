#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Tartarus Pyre — Pre-Hardmode (Post-Skeletron) Ranged лук с 1-м уровнем коррапта (AlignmentPhase.Tainted).
/// ЛКМ: Столб адского пламени со дна экрана; движется к меченой цели с наивысшим HP (+10% база, +5% за каждые 12% MS игрока),
///      и стреляет языками огня в остальных меченых (30% урона)!
/// ПКМ: Моментальный пламя-лазер, прошивающий насквозь всех врагов и стены, вешая метку на каждого!
/// </summary>
public sealed class TartarusPyre : CustomBowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/TartarusPyre";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/TartarusPyre_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 1-й уровень коррапта (Tainted): можно свободно носить и использовать — начисляет коррапт-поинты!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Tainted;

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
        Item.UseSound = null;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<TartarusPyreHoldout>()] > 0)
            return false;

        Item.useAmmo = player.altFunctionUse == 2 ? AmmoID.None : Profile.ResolveAmmoType();
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(68, 228),
        Scale = 0.39f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.TartarusPyreEmbers,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = false,
            GlowPulseIntensity = 1.0f
        },

        // Общий урон снижен на 20% (38 -> 30)
        Damage = 30,
        Crit = 12,
        Knockback = 5.0f,
        UseTicks = 24,
        AutoReuse = true,
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 4, silver: 50),

        ShootSpeed = 24f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 22f,
        HoldoutOffset = new Vector2(-8f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<TartarusPyreHoldout>(),

        PrimaryColor = new Color(238, 26, 48),
        DarkColor = new Color(8, 2, 6),
        AccentColor = new Color(255, 198, 122),
        CoreColor = new Color(255, 232, 198),
        BladeLight = new Vector3(1.05f, 0.18f, 0.24f),

        TartarusPyre = new TartarusPyreProfile(
            PillarChargeTicks: 84,
            PillarDurationTicks: 60,
            PillarTickInterval: 8,
            PillarWidthPx: 96f,
            PillarAboveCursorPx: 115f,
            PillarBelowScreenPx: 500f,
            PillarFirstHitDamageMult: 1.50f,
            PillarTickDamageMult: 0.56f,
            PillarTrackSpeedPx: 2.70f,
            PillarMoveSpeedStepMs: 0.12f,
            PillarMoveSpeedStepBonus: 0.05f,
            FlameTongueDamageRatio: 0.30f,
            FlameTongueMaxRangePx: 1480f,
            LaserChargeTicks: 120,
            LaserRangePx: 1180f,
            LaserHitWidthPx: 40f,
            LaserDamageMultiplier: 2.45f,
            MarkDurationTicks: 480
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(238, 32, 52),
            DarkColor: new Color(16, 4, 8),
            HighlightColor: new Color(255, 214, 152),
            AuraColor: new Color(168, 16, 36),
            OutlineColor: new Color(6, 2, 4),
            WaveSpeed: 4.4f,
            BobAmplitude: 0.55f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 465f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("LMB — Tartarus Pillar (1.4s Pentagram)", new Color(255, 76, 92)),
                TooltipEntry.Bullet("Erupts a towering [c/FF485E:crimson-black hellfire pillar] from below the screen; first contact is a [c/FFD480:100% Crit (+50% dmg)]."),
                TooltipEntry.Bullet("Drifts toward the [c/FFE69A:highest-HP branded target] (+5% pillar speed per +12% movement speed) and lashes [c/FF9852:flame tongues (30% dmg)] at all other branded foes!"),

                TooltipEntry.Ability("RMB — Infernal Brand Laser (2.0s Dual Pentagram)", new Color(255, 186, 108)),
                TooltipEntry.Bullet("Pierces [c/FFFFFF:all foes and walls], branding every enemy struck for [c/FFF2A8:8s]."),

                TooltipEntry.Quote(
                    "«Speak the first seal, and the underworld rises beneath their feet.»"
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
            Vector2 dir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));
            bool isRmb = player.altFunctionUse == 2;

            Projectile.NewProjectile(
                source,
                anchor,
                dir,
                ModContent.ProjectileType<TartarusPyreHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: isRmb ? 1f : 0f,
                ai1: 0f,
                ai2: Type
            );
        }

        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.HellstoneBar, 16)
            .AddIngredient(ItemID.Bone, 28)
            .AddIngredient(ItemID.Obsidian, 10)
            .AddIngredient(ItemID.FallenStar, 8)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
