#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Sightbreaker — Post-Eater of Worlds тактический Ranged лук.
/// ЛКМ: Быстрый баллистический снаряд.
/// Пассивка: Во время боя на экране у врагов появляются до 4 мишеней (с отступом от краёв экрана).
///           Каждая мишень срабатывает ровно 1 раз: стрела усиливается, рикошетит в ближайшую цель (приоритет боссы)
///           и взрывается по области 150px на 50% урона!
/// ПКМ (1.0с подготовка, КД 16с, 100 маны): Одновременно выстреливает во все мишени на экране игрока!
/// </summary>
public sealed class Sightbreaker : CustomBowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Sightbreaker";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Sightbreaker_Glow";
    public const string VolleyCooldownKey = "Sightbreaker_MultiLockVolley";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<SightbreakerRmbHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            SightbreakerProfile cfg = Profile.Sightbreaker ?? new SightbreakerProfile();
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.VolleyCooldownKey))
                return false;
            if (!player.CheckMana(cfg.RmbManaCost, pay: false))
                return false;
            if (player.GetModPlayer<SightbreakerTargetPlayer>().CountTargetsOnScreen() <= 0)
                return false;

            Item.useAmmo = AmmoID.None;
            Item.UseSound = null;
            Item.noUseGraphic = true;
        }
        else
        {
            Item.useAmmo = Profile.ResolveAmmoType();
            Item.UseSound = Profile.UseSound;
            Item.noUseGraphic = false;
        }

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(80, 224),
        Scale = 0.38f,
        ScreenEffectScale = 0.85f,
        AmbientVfx = BowAmbientVfxKind.SightbreakerOpticLens,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.90f
        },

        // Post-Eater of Worlds / Post-BoC Pre-Hardmode Ranged баланс
        Damage = 29,
        Crit = 8,
        Knockback = 4.0f,
        UseTicks = 24,
        AutoReuse = true,
        UseSound = SoundID.Item5 with { Pitch = 0.12f, Volume = 0.82f },
        Rarity = ItemRarityID.Green,
        Value = Item.sellPrice(gold: 1, silver: 80),

        ShootSpeed = 23f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 15,
        MuzzleForwardOffset = 20f,
        HoldoutOffset = new Vector2(-8f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<SightbreakerArrow>(),

        PrimaryColor = new Color(255, 182, 58),
        DarkColor = new Color(20, 8, 8),
        AccentColor = new Color(242, 46, 32),
        CoreColor = new Color(255, 246, 218),
        BladeLight = new Vector3(0.95f, 0.56f, 0.16f),

        Sightbreaker = new SightbreakerProfile(
            BallisticSpeed: 23f,
            BallisticGravity: 0.22f,
            MaxTargetsOnScreen: 4,
            TargetSpawnIntervalTicks: 68,
            TargetLifetimeTicks: 600,
            ScreenEdgeMarginX: 150f,
            ScreenEdgeMarginY: 120f,
            TargetHitRadiusPx: 42f,
            EmpoweredDamageMult: 1.55f,
            RicochetSearchRadiusPx: 1150f,
            ExplosionRadiusPx: 150f,
            ExplosionDamageRatio: 0.50f,
            VolleyCooldownKey: VolleyCooldownKey,
            VolleyReadyLabel: "Sightbreaker Volley",
            RmbPrepTicks: 60,
            RmbCooldownTicks: 960,
            RmbManaCost: 100
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(255, 176, 56),
            DarkColor: new Color(18, 8, 10),
            HighlightColor: new Color(255, 244, 210),
            AuraColor: new Color(224, 48, 32),
            OutlineColor: new Color(10, 4, 6),
            WaveSpeed: 4.2f,
            BobAmplitude: 0.44f,
            EmberCount: 12,
            ShowDivider: true,
            DividerWidth: 455f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Tactical Marksman Bow — Combat Targets", new Color(255, 198, 98)),

                TooltipEntry.Ability("LMB — High-Velocity Ballistic Arrow", new Color(255, 146, 72)),
                TooltipEntry.Bullet("Fires a fast ballistic arrow. During combat, up to [c/FFE69A:4 tactical targets] appear near enemies inside the screen."),
                TooltipEntry.Bullet("Hitting a target consumes it (1 shot), [c/98FFB4:empowering the arrow] to ricochet into the nearest foe ([c/FF8A72:Boss priority]) and detonate in a [c/FFE69A:150px blast (50% damage)]."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(VolleyCooldownKey);
                    int tCount = p.TryGetModPlayer(out SightbreakerTargetPlayer stp) ? stp.CountTargetsOnScreen() : 0;
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : (tCount > 0 ? $"[c/98FFB4:(READY — {tCount} Targets • 100 Mana)]" : "[c/B8B8C8:(NO TARGETS)]");
                    return $"RMB — Simultaneous Target Volley {state}";
                }, new Color(255, 108, 76)),
                TooltipEntry.Bullet("Prepares for [c/FFF2A8:1.0s] ([c/98D8FF:100 Mana], [c/FFF2A8:16s cooldown]), then fires simultaneously at [c/FFE69A:every active target on screen]."),

                TooltipEntry.Quote(
                    "«Four reticles, one breath — every angle leads straight to the heart.»"
                )
            }
        )
    };

    protected override bool TryShootAlternate(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 muzzleWorld,
        Vector2 aimDir,
        int damage,
        float knockback)
    {
        if (player.whoAmI != Main.myPlayer)
            return true;

        Projectile.NewProjectile(
            source,
            GetPlayerVisualAnchor(player),
            aimDir,
            ModContent.ProjectileType<SightbreakerRmbHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: 0f,
            ai1: 0f,
            ai2: Type
        );
        return true;
    }

    protected override void OnBeforeSpawnArrow(
        Player player,
        ref Vector2 position,
        ref Vector2 velocity,
        ref int type,
        ref int damage,
        ref float knockback,
        ref float ai0,
        ref float ai1,
        out bool isEmpoweredShot)
    {
        isEmpoweredShot = false;
        if (!Main.dedServ)
            EffectDrawing.SpawnSightbreakerLmbShot(position, velocity.ToRotation());
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.DemoniteBar, 12)
            .AddIngredient(ItemID.ShadowScale, 10)
            .AddIngredient(ItemID.FallenStar, 5)
            .AddIngredient(ItemID.Lens, 3)
            .AddTile(TileID.Anvils)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.CrimtaneBar, 12)
            .AddIngredient(ItemID.TissueSample, 10)
            .AddIngredient(ItemID.FallenStar, 5)
            .AddIngredient(ItemID.Lens, 3)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
