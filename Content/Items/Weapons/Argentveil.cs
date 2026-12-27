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
/// Argentveil — Pre-Mech / Early Hardmode грациозный серебряный Ranged лук с гравюрами!
/// ЛКМ: Очень быстрый сквозной стальной/серебряный снаряд; при попадании раскалывается на 2 осколка,
///      рикошетящих слегка назад и падающих вниз (50% урона).
/// ПКМ (доступен после 8с ношения лука в руках, КД 1.7с): Грациозный серебряный дэш (быстрее и длиннее стандартного Calamity-дэша) —
///      проходит сквозь врагов без контактного урона, сквозь прожектайлы с сохранением урона (+доп. фантом);
///      спавнит фантома с луком на старте дэша (и на конце, если прошёл сквозь врага) с +35% урона игрока!
/// </summary>
public sealed class Argentveil : CustomBowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Argentveil";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Argentveil_Glow";
    public const string DashCooldownKey = "Argentveil_PhantomDash";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => false;

    public override bool CanUseItem(Player player)
    {
        ArgentveilProfile cfg = Profile.Argentveil ?? new ArgentveilProfile();
        ArgentveilDashPlayer adp = player.GetModPlayer<ArgentveilDashPlayer>();

        // ПКМ-дэш перехватывается напрямую в ArgentveilDashPlayer.PostUpdate (работает даже во время зажатого ЛКМ!)
        if (player.altFunctionUse == 2)
            return false;

        Item.useAmmo = Profile.ResolveAmmoType();
        Item.UseSound = Profile.UseSound;
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(66, 226),
        Scale = 0.39f,
        ScreenEffectScale = 0.92f,
        AmbientVfx = BowAmbientVfxKind.ArgentveilSilverFiligree,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.94f
        },

        // Pre-Mech (Early Hardmode) Ranged баланс: быстрый, чистый ЛКМ скромный, зато спам ПКМ+фантомов даёт топ ДПС!
        Damage = 57,
        Crit = 10,
        Knockback = 3.2f,
        UseTicks = 13,
        AutoReuse = true,
        UseSound = SoundID.Item5 with { Pitch = 0.42f, Volume = 0.72f },
        Rarity = ItemRarityID.LightRed,
        Value = Item.sellPrice(gold: 6, silver: 20),

        ShootSpeed = 27f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 22f,
        HoldoutOffset = new Vector2(-8f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<ArgentveilSilverArrow>(),

        PrimaryColor = new Color(216, 234, 255),
        DarkColor = new Color(24, 34, 58),
        AccentColor = new Color(142, 192, 255),
        CoreColor = Color.White,
        BladeLight = new Vector3(0.75f, 0.88f, 1.12f),

        Argentveil = new ArgentveilProfile(
            ArrowSpeed: 27f,
            ShardDamageRatio: 0.50f,
            EquipWarmupTicks: 480,
            DashCooldownKey: DashCooldownKey,
            DashReadyLabel: "ARGENTVEIL DASH",
            DashCooldownTicks: 101,
            DashSpeedPxPerTick: 24.5f,
            DashDurationTicks: 12,
            PhantomDamageMult: 1.35f,
            PhantomSearchRadiusPx: 1450f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(218, 234, 255),
            DarkColor: new Color(16, 22, 38),
            HighlightColor: Color.White,
            AuraColor: new Color(128, 178, 245),
            OutlineColor: new Color(10, 14, 26),
            WaveSpeed: 4.0f,
            BobAmplitude: 0.44f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 470f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Engraved Silver Piercing Warbow — Pure Ranged", new Color(216, 236, 255)),

                TooltipEntry.Ability("LMB — Piercing Silverlight Bolt", new Color(238, 246, 255)),
                TooltipEntry.Bullet("Rapidly fires hyper-fast silver arrows that [c/98F2FF:pierce straight through all enemies]."),
                TooltipEntry.Bullet("On hit, shatters into [c/FFE69A:2 silver shards] that ricochet slightly backward and fall downward for [c/FFE69A:50% damage]."),

                TooltipEntry.Ability(p =>
                {
                    ArgentveilDashPlayer adp = p.GetModPlayer<ArgentveilDashPlayer>();
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(DashCooldownKey);
                    string state = !adp.IsDashUnlocked
                        ? $"[c/9EB4D8:(Hold {8f * (1f - adp.WarmupProgress01):0.0}s to Awaken)]"
                        : (rem > 0 ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]" : "[c/98FFB4:(READY — 1.7s CD)]");
                    return $"RMB — Graceful Phantom Dash {state}";
                }, new Color(156, 212, 255)),
                TooltipEntry.Bullet("Unlocks after holding Argentveil for [c/FFF2A8:8s]. Performs a swift, extended silver dash that passes [c/98FFB4:through enemies without contact damage] (projectile damage still applies, spawning an extra phantom!)."),
                TooltipEntry.Bullet("Leaves a [c/FFFFFF:silver bow phantom (+35% player damage)] at dash start — and spawns a [c/FFE69A:second phantom at dash end] if you dashed through an enemy!"),

                TooltipEntry.Quote(
                    "«Step through the blade like moonlight through silver lace — and let your echo loose the killing shaft.»"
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

        ArgentveilProfile cfg = Profile.Argentveil ?? new ArgentveilProfile();
        int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(player, Item, cfg.DashCooldownTicks, cfg.DashCooldownKey);
        player.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
            cfg.DashCooldownKey,
            resolvedCd,
            readyLabel: cfg.DashReadyLabel,
            readyColor: new Color(214, 236, 255),
            readySound: SoundID.Item29 with { Pitch = 0.65f, Volume = 0.55f }
        );

        player.GetModPlayer<ArgentveilDashPlayer>().StartGracefulDash(damage, knockback, cfg);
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
        ai0 = 0f;
        if (!Main.dedServ)
            EffectDrawing.SpawnArgentveilMuzzle(position, velocity.ToRotation(), isPhantom: false);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.CobaltBar, 12)
            .AddIngredient(ItemID.SoulofFlight, 10)
            .AddIngredient(ItemID.CrystalShard, 12)
            .AddIngredient(ItemID.SilverBar, 10)
            .AddTile(TileID.MythrilAnvil)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.PalladiumBar, 12)
            .AddIngredient(ItemID.SoulofFlight, 10)
            .AddIngredient(ItemID.CrystalShard, 12)
            .AddIngredient(ItemID.TungstenBar, 10)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
