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
/// Chronoclave — Late Hardmode (Post-Golem) часовой Ranged арбалет с Режимом Стазиса!
/// ЛКМ (0.58с): Крупный хроно-болт (+25%).
/// ПКМ: Мгновенно переключает Обычный режим <-> Режим Стазиса:
/// - В Стазисе выпущенные болты зависают в воздухе с прозрачным телеграфом (до 15 штук!),
///   каждую секунду (до 6с — макс. заряд!) меняют цвет, обрастают эффектами и получают +15% урона и +10% шанса крита;
/// - Каждый болт в стазисе даёт игроку пассивно +3% скорости бега (до +45%!);
/// - При снятии режима Стазиса на ПКМ все болты мгновенно размораживаются и летят по заданной траектории!
/// </summary>
public sealed class Chronoclave : CustomCrossbowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Chronoclave";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Chronoclave_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = false;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<ChronoclaveHoldout>()] > 0)
            return false;

        Item.useAmmo = Profile.ResolveAmmoType();
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(208, 134),
        Scale = 0.40f,
        ScreenEffectScale = 0.94f,
        AmbientVfx = BowAmbientVfxKind.ChronoclaveTimeHourglass,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.94f
        },

        Damage = 138,
        Crit = 14,
        Knockback = 5.8f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 14),

        ShootSpeed = 28f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 30f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(62, 238, 168),
        DarkColor = new Color(10, 28, 22),
        AccentColor = new Color(255, 214, 108),
        CoreColor = new Color(238, 255, 246),
        BladeLight = new Vector3(0.32f, 0.94f, 0.68f),

        Chronoclave = new ChronoclaveProfile(
            LmbDrawTicks: 35,
            BoltSpeed: 28f,
            MaxStasisBolts: 15,
            MaxStasisSeconds: 6,
            DamageBonusPerStasisSec: 0.15f,
            CritChancePerStasisSec: 10,
            MoveSpeedPerStasisBolt: 0.03f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(82, 238, 174),
            DarkColor: new Color(10, 24, 18),
            HighlightColor: new Color(255, 234, 152),
            AuraColor: new Color(36, 172, 118),
            OutlineColor: new Color(6, 14, 10),
            WaveSpeed: 4.3f,
            BobAmplitude: 0.45f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 465f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Temporal Stasis Crossbow — Requires Bolts", new Color(128, 246, 198)),

                TooltipEntry.Ability(p =>
                {
                    bool stasis = p.TryGetModPlayer(out ChronoclavePlayer cp) && cp.IsStasisMode;
                    int frozen = p.TryGetModPlayer(out ChronoclavePlayer c2) ? c2.ActiveStasisBoltCount : 0;
                    string modeTag = stasis ? "[c/FFE69A:STASIS ON]" : "[c/98FFB4:NORMAL]";
                    return $"RMB — Toggle Stasis Mode • {modeTag} [c/A8E8CC:({frozen}/15 Frozen • +{frozen * 3}% Speed)]";
                }, new Color(255, 218, 112)),
                TooltipEntry.Bullet("While [c/FFE69A:Stasis Mode] is active, fired LMB bolts freeze in mid-air with a trajectory telegraph (up to [c/FFE69A:15 bolts])."),
                TooltipEntry.Bullet("Every second in stasis (max charge at [c/FFF2A8:6s]) shifts color & aura, granting [c/98FFB4:+15% damage] and [c/98FFB4:+10% crit chance] per second (up to [c/FFE69A:+90% dmg / +60% crit])."),
                TooltipEntry.Bullet("Each frozen bolt passively grants [c/98FFB4:+3% movement speed] (up to +45%). Toggling Stasis OFF instantly unfreezes and launches all bolts along their locked trajectories!"),

                TooltipEntry.Quote(
                    "«Suspend fifteen heartbeats in amber, then let them all strike at once.»"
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
            ModContent.ProjectileType<ChronoclaveHoldout>(),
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
            .AddIngredient(ItemID.BeetleHusk, 10)
            .AddIngredient(ItemID.ChlorophyteBar, 12)
            .AddIngredient(ItemID.Cog, 15)
            .AddIngredient(ItemID.Ectoplasm, 8)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
