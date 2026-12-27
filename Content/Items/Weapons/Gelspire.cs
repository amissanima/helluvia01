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
/// Gelspire — не-оккультный Post-Slime God (Pre-WoF) Ranged арбалет.
/// ЛКМ (0.90с): Упругий гель-болт, рикошетящий до 6 раз (+22% урона за каждый отскок!) с приоритетом наведения на мобов.
/// ПКМ (1.20с, КД 21с): Гель-Призма (6с) в курсор или на врага — расщепляет пролетающие ЛКМ-болты на 3 заряженных болта!
/// </summary>
public sealed class Gelspire : CustomCrossbowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Gelspire";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Gelspire_Glow";
    public const string PrismCooldownKey = "Gelspire_Prism";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<GelspireHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            GelspireProfile cfg = Profile.Gelspire ?? new GelspireProfile();
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.PrismCooldownKey))
                return false;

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
        ItemSize = new Point(208, 140),
        Scale = 0.39f,
        ScreenEffectScale = 0.90f,
        AmbientVfx = BowAmbientVfxKind.GelspireGelVials,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.90f
        },

        Damage = 44,
        Crit = 10,
        Knockback = 4.6f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 4, silver: 50),

        ShootSpeed = 24f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 15,
        MuzzleForwardOffset = 28f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(248, 42, 114),
        DarkColor = new Color(26, 8, 44),
        AccentColor = new Color(178, 62, 255),
        CoreColor = new Color(255, 236, 252),
        BladeLight = new Vector3(0.85f, 0.25f, 0.95f),

        Gelspire = new GelspireProfile(
            LmbDrawTicks: 54,
            BoltBaseSpeed: 24f,
            MaxBounces: 6,
            DamageBonusPerBounce: 0.22f,
            SpeedMultPerBounce: 1.08f,
            BounceHomingRadiusPx: 560f,
            PrismCooldownKey: PrismCooldownKey,
            PrismReadyLabel: "Gel Prism",
            PrismCooldownTicks: 1260,
            PrismDrawTicks: 72,
            PrismDurationTicks: 360,
            PrismSplitRadiusPx: 56f,
            PrismSplitBoltCount: 3,
            PrismSplitDamageRatio: 0.85f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(245, 58, 134),
            DarkColor: new Color(18, 6, 30),
            HighlightColor: new Color(255, 236, 252),
            AuraColor: new Color(162, 42, 235),
            OutlineColor: new Color(10, 4, 18),
            WaveSpeed: 4.2f,
            BobAmplitude: 0.45f,
            EmberCount: 12,
            ShowDivider: true,
            DividerWidth: 450f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Purified-Gel Kinetic Crossbow — Requires Bolts", new Color(255, 138, 198)),

                TooltipEntry.Ability("LMB — Elastic Ricochet Bolt (0.90s Draw)", new Color(255, 98, 152)),
                TooltipEntry.Bullet("Fires a pressurized gel bolt that ricochets up to [c/FFF2A8:6 times] off tiles and foes, aggressively prioritizing mobs."),
                TooltipEntry.Bullet("Each bounce speeds up the bolt and grants [c/98FFB4:+22% damage] (up to [c/FFE69A:+132%] on the 6th bounce)."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(PrismCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/98FFB4:(READY — 1.20s Shot)]";
                    return $"RMB — Gel Prism {state}";
                }, new Color(204, 128, 255)),
                TooltipEntry.Bullet("Deploys a hovering gel prism at your cursor or pinned onto a foe for [c/FFF2A8:6s] ([c/FFF2A8:21s cooldown])."),
                TooltipEntry.Bullet("Shooting LMB bolts through the prism splits them into [c/FFE69A:3 charged ricochet bolts] aimed at nearby mobs."),

                TooltipEntry.Quote(
                    "«Two vials of purified bounce — every wall is just another barrel.»"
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
            ModContent.ProjectileType<GelspireHoldout>(),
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
        if (ModLoader.TryGetMod("CalamityMod", out Mod calamity) && calamity.TryFind("PurifiedGel", out ModItem purifiedGel))
        {
            CreateRecipe()
                .AddIngredient<Arbalest>(1)
                .AddIngredient(purifiedGel.Type, 14)
                .AddIngredient(ItemID.PinkGel, 12)
                .AddTile(TileID.Anvils)
                .Register();
            return;
        }

        CreateRecipe()
            .AddIngredient<Arbalest>(1)
            .AddIngredient(ItemID.PinkGel, 20)
            .AddIngredient(ItemID.HellstoneBar, 12)
            .AddIngredient(ItemID.Bone, 15)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
