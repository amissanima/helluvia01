#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

public sealed class CaelumSanctum : CustomBowWeapon, IRighteousnessGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/CaelumSanctum";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/CaelumSanctum_Glow";
    public const string GrandCrossCooldownKey = "CaelumSanctum_GrandCross";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public AlignmentPhase RequiredRighteousnessPhase => AlignmentPhase.Exalted;

    public string UnworthyRefusalText(Player player) =>
        "Caelum Sanctum demands Exalted Righteousness (+95).";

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
            CaelumSanctumProfile cfg = Profile.CaelumSanctum ?? new CaelumSanctumProfile();
            mult *= cfg.GrandCrossManaCost / MathF.Max(1f, Item.mana);
        }
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<CaelumSanctumHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            CaelumSanctumProfile cfg = Profile.CaelumSanctum ?? new CaelumSanctumProfile();
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.GrandCrossCooldownKey))
                return false;
        }

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<FaithDamageClass>(),
        ItemSize = new Point(106, 228),
        Scale = 0.40f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.CaelumSanctumGrace,

        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = false,
            GlowPulseIntensity = 1.0f
        },

        Damage = 135,
        Crit = 16,
        Knockback = 5.5f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 24),

        ShootSpeed = 28f,
        AmmoType = AmmoID.None,
        MuzzleForwardOffset = 24f,
        HoldoutOffset = new Vector2(-8f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<CaelumSanctumHoldout>(),

        PrimaryColor = new Color(228, 234, 244),
        DarkColor = new Color(128, 136, 152),
        AccentColor = new Color(246, 249, 255),
        CoreColor = Color.White,
        BladeLight = new Vector3(1.15f, 1.20f, 1.32f),

        CaelumSanctum = new CaelumSanctumProfile(
            MaxNeedleCrosses: 6,
            NeedleSpawnIntervalTicks: 6,
            ManaPerExtraNeedle: 5,
            MaxLinkedEnemies: 6,
            LinkDurationTicks: 600,
            NeedleLaunchSpeed: 42f,
            NeedleHomingRangePx: 1180f,
            EchoSearchRadiusPx: 950f,
            GrandCrossCooldownKey: GrandCrossCooldownKey,
            GrandCrossReadyLabel: "Grand Sanctuary Cross",
            GrandCrossCooldownTicks: 1200, // 20 секунд КД
            GrandCrossChargeTicks: 180,    // 3.0 секунды обязательного полного заряда
            RequireFullChargeToFire: true,
            GrandCrossManaCost: 36,
            SanctuaryRadiusPx: 700f,
            SanctuaryDurationTicks: 600,   // Ровно 10 секунд святой области
            SanctuaryDamageReduction: 0.30f,
            SanctuaryFaithDamageBonus: 0.30f,
            SeraphMarkDurationTicks: 3600,
            SeraphMarkMaxStacks: 5,
            SeraphMarkBonusPerStack: 0.10f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(232, 238, 248),
            DarkColor: new Color(28, 32, 42),
            HighlightColor: Color.White,
            AuraColor: new Color(180, 190, 208),
            OutlineColor: new Color(16, 18, 26),
            WaveSpeed: 3.4f,
            BobAmplitude: 0.55f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 440f,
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
                    return $"Faith Scaling — {src} × +{tier * 8}% (Tier {tier})";
                }, new Color(235, 242, 255)),
                TooltipEntry.Bullet("Inherits your highest damage modifier among [c/FFFFFF:Melee, Ranged, or Magic] (excluding Summon), multiplied by [c/D8F8E2:+8% per Righteousness level]."),

                TooltipEntry.Ability("LMB — Choir of Needle-Crosses", new Color(245, 248, 255)),
                TooltipEntry.Bullet("Hold to summon up to [c/FFFFFF:6 radiant white-silver needle-crosses] around you (consumes mana)."),
                TooltipEntry.Bullet("Release to pierce nearby foes with radiant exit-cross bursts, binding up to [c/FFFFFF:6 enemies] with a pulsing holy thread."),
                TooltipEntry.Bullet("Linked foes [c/E6F0FF:share all damage taken], and upon death birth a single echo cross that strikes the nearest survivor (max 1x)."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(GrandCrossCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF8C9E:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/D8F8E2:(Ready)]";
                    return $"RMB — Grand Sanctuary Cross (3.0s Full Charge) {state}";
                }, new Color(216, 228, 248)),
                TooltipEntry.Bullet("Must be [c/FFFFFF:fully charged for 3 seconds] to fire (releasing early cancels without firing; 20s cooldown)."),
                TooltipEntry.Bullet("[c/D8F8E2:On Tile Impact:] Embeds for [c/FFFFFF:10s], pulsing a [c/FFFFFF:700px sanctuary] granting [c/A8FFBE:-30% damage taken], [c/A8FFBE:+30% faith damage], and refreshes [c/FFFFFF:Holy Protection] once per zone."),
                TooltipEntry.Bullet("[c/FFE0A8:On Creature Hit:] Unleashes a blinding holy eruption and applies [c/FFFFFF:Seraph's Brand] ([c/FFD090:+10% damage taken] for 60s, stacks up to 5x)."),

                TooltipEntry.Quote(
                    "«Not a single thread of grace is wasted; every wound echoes through the choir.»"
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
        Vector2 baseAimDir = velocity.SafeNormalize(new Vector2(player.direction, 0f));
        bool isRmb = player.altFunctionUse == 2;

        if (player.whoAmI == Main.myPlayer)
        {
            Projectile.NewProjectile(
                source,
                GetPlayerVisualAnchor(player),
                baseAimDir,
                ModContent.ProjectileType<CaelumSanctumHoldout>(),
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
            .AddIngredient(ItemID.HallowedBar, 18)
            .AddIngredient(ItemID.SoulofLight, 20)
            .AddIngredient(ItemID.Ectoplasm, 12)
            .AddIngredient(ItemID.FallenStar, 15)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
