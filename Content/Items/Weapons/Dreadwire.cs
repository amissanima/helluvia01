#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Dreadwire — прогрессирующий Ranged ловушечный арбалет 1-го ранга коррапта (AlignmentPhase.Tainted).
/// - Прогрессия мира автоматически усиливает урон, макс. число обычных ловушек (5 -> до 10) и длину нити (600 -> до 975px)!
/// - ЛКМ: Выпускает якорный болт, застревающий в тайлах и натягивающий тетиву с ближайшим свободным якорем;
/// - ПКМ (клик): Переключает ловушки между Обычными нитями и Взрывными (макс. 3, мощный +69% взрыв в 230px радиусе)!
/// - ПКМ (зажатие): Мгновенно удаляет все установленные ловушки и якоря!
/// </summary>
public sealed class Dreadwire : CustomCrossbowWeapon, ICorruptionGatedItem, IRmbTapHoldHandler
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Dreadwire";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Dreadwire_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Tainted;

    public int RmbHoldRecallTicks => 26;
    public Color HoldRingColor => new(255, 118, 52);

    public bool HasRecallableEntities(Player player) =>
        DreadwireAnchorBolt.CountOwnerAnyAnchors(player.whoAmI) > 0;

    public void OnRmbTap(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return;
        DreadwireProfile cfg = Profile.Dreadwire ?? new DreadwireProfile();
        player.GetModPlayer<DreadwirePlayer>().ToggleExplosiveMode(cfg);
    }

    public void OnRmbHoldRecall(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return;
        DreadwireAnchorBolt.ClearAllOwnerTraps(player);
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = false;
    }

    public override void ModifyWeaponDamage(Player player, ref StatModifier damage)
    {
        damage *= DreadwirePlayer.GetProgressionDamageMultiplier();
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<DreadwireHoldout>()] > 0)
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
        ScreenEffectScale = 0.90f,
        AmbientVfx = BowAmbientVfxKind.DreadwireShadowSpool,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.94f
        },

        Damage = 44,
        Crit = 8,
        Knockback = 4.4f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 4, silver: 60),

        ShootSpeed = 24f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 28f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(232, 22, 58),
        DarkColor = new Color(6, 2, 10),
        AccentColor = new Color(255, 132, 42),
        CoreColor = new Color(255, 224, 232),
        BladeLight = new Vector3(0.88f, 0.16f, 0.28f),

        Dreadwire = new DreadwireProfile(
            LmbDrawTicks: 30,
            AnchorBoltSpeed: 24f,
            MaxWireLengthPx: 600f,
            WireLengthPerStagePx: 75f,
            MaxActiveTraps: 5,
            ExtraTrapsPerStage: 1,
            MaxExplosiveTraps: 3,
            WireHitTickInterval: 14,
            WireDamageMult: 0.82f,
            ExplosiveWireBonusMult: 1.69f,
            ExplosiveBlastRadiusPx: 230f,
            DebuffDurationTicks: 360,
            BaseVulnerabilityPerTrap: 0.005f,
            MaxVulnerabilityPerTrap: 0.018f,
            FullBuildRangedBonusRef: 0.80f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(232, 34, 72),
            DarkColor: new Color(10, 3, 12),
            HighlightColor: new Color(255, 224, 232),
            AuraColor: new Color(148, 22, 86),
            OutlineColor: new Color(5, 1, 8),
            WaveSpeed: 4.2f,
            BobAmplitude: 0.44f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 485f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability(p =>
                {
                    DreadwireProfile cfg = new();
                    bool exp = p.TryGetModPlayer(out DreadwirePlayer dp) && dp.IsExplosiveMode;
                    float prog = DreadwirePlayer.GetProgressionDamageMultiplier();
                    int maxTraps = DreadwirePlayer.ResolveMaxTraps(cfg, exp);
                    int maxLen = (int)DreadwirePlayer.ResolveMaxWireLengthPx(cfg);
                    return $"Progression Trap Crossbow — ×{prog:0.00} Dmg • Max {maxTraps} Traps • {maxLen}px Span";
                }, new Color(255, 138, 162)),

                TooltipEntry.Ability(p =>
                {
                    DreadwireProfile cfg = new();
                    bool exp = p.TryGetModPlayer(out DreadwirePlayer dp) && dp.IsExplosiveMode;
                    int traps = DreadwireAnchorBolt.CountOwnerActiveTrapPairs(p.whoAmI);
                    int maxTraps = DreadwirePlayer.ResolveMaxTraps(cfg, exp);
                    float pct = DreadwireTrapNpc.ComputePerTrapBonus(p, cfg) * 100f;
                    return $"LMB — Anchor Bolt • [c/FFE69A:{traps}/{maxTraps} Traps] • [c/98FFB4:+{pct:0.00}% Vuln/Trap]";
                }, new Color(255, 98, 124)),
                TooltipEntry.Bullet("Pins into tiles and strings a [c/FF5A78:razor dark tripwire] to any unpaired anchor in range (scales with progression!). Traps persist until cleared or Dreadwire is dropped."),
                TooltipEntry.Bullet("Foes crossing a razor wire take heavy ticking damage and suffer [c/98FFB4:+0.5% to +1.8% incoming Ranged/Occult damage] per trap."),

                TooltipEntry.Ability(p =>
                {
                    bool exp = p.TryGetModPlayer(out DreadwirePlayer dp) && dp.IsExplosiveMode;
                    string mode = exp ? "[c/FF9838:EXPLOSIVE ON (MAX 3 • +69% BLAST)]" : "[c/FF6888:RAZOR WIRE]";
                    return $"RMB — Tap: Toggle Mode | Hold: Clear All • {mode}";
                }, new Color(255, 178, 86)),
                TooltipEntry.Bullet("[c/FFE69A:Tap RMB]: Switches traps to [c/FF9838:Explosive Tripwires] (max [c/FFE69A:3 active]): detonates in a [c/FFE69A:230px blast] for massive bonus damage!"),
                TooltipEntry.Bullet("[c/FFE69A:Hold RMB]: Instantly deletes all active traps and anchors."),

                TooltipEntry.Quote(
                    "«Rig the whole arena before the bell tolls — every wire remembers the weight of gods.»"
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
            ModContent.ProjectileType<DreadwireHoldout>(),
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
        if (ModLoader.TryGetMod("CalamityMod", out Mod calamity) && calamity.TryFind("PurifiedGel", out ModItem purifiedGel))
        {
            CreateRecipe()
                .AddIngredient<Arbalest>(1)
                .AddIngredient(purifiedGel.Type, 12)
                .AddIngredient(ItemID.Chain, 10)
                .AddIngredient(ItemID.Cobweb, 25)
                .AddTile(TileID.Anvils)
                .Register();
            return;
        }

        CreateRecipe()
            .AddIngredient<Arbalest>(1)
            .AddIngredient(ItemID.HellstoneBar, 12)
            .AddIngredient(ItemID.Chain, 10)
            .AddIngredient(ItemID.Bone, 15)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
