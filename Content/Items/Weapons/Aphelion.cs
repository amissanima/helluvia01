#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Aphelion — Endgame (Post-Moon Lord) космический пульсар-арбалет 3-го ранга коррапта (AlignmentPhase.Apostate).
/// ЛКМ (0.65с -> 0.36с от Спина, 14 MP): Орбитальный рельсовый болт — выходит на орбиту цели на 3.5с (до 5 спутников),
///                                        прорезая её на каждом обороте и накачивая +12% Спина Пульсара!
/// ПКМ (1.2с заряд, КД 18с, 140 MP): APHELION: Gamma-Ray Burst — втягивает все орбитальные спутники в ядро
///                                   и пробивает экран управляемым 2200px джетом пульсара на 1.8с
///                                   (100% КРИТ и Коллапс Звезды на 100% Спине)!
/// </summary>
public sealed class Aphelion : CustomCrossbowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Aphelion";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Aphelion_Glow";
    public const string GammaCooldownKey = "Aphelion_GammaRayBurst";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 3-й уровень коррапта: Apostate!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Apostate;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was atomized by the relativistic pulsar jet of Aphelion.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnAphelionStarCollapse(pos, 260f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.45f, 0.85f, 0.14f, Item, Profile.ScreenEffectScale);
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<AphelionHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<AphelionGammaJetProjectile>()] > 0)
            return false;

        AphelionProfile cfg = Profile.Aphelion ?? new AphelionProfile();

        if (player.altFunctionUse == 2)
        {
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.GammaCooldownKey))
                return false;
            if (!player.CheckMana(cfg.GammaManaCost, pay: false))
                return false;

            Item.useAmmo = AmmoID.None;
        }
        else
        {
            if (!player.CheckMana(cfg.LmbManaCost, pay: false))
                return false;

            Item.useAmmo = Profile.ResolveAmmoType();
        }

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(208, 134),
        Scale = 0.42f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.AphelionPulsarCore,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 1.0f
        },

        // Post-Moon Lord Endgame Occult баланс (Calamity / Infernum ready)
        Damage = 295,
        Crit = 16,
        Knockback = 7.0f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 28),

        ShootSpeed = 32f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 25,
        MuzzleForwardOffset = 30f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(82, 234, 255),
        DarkColor = new Color(6, 4, 18),
        AccentColor = new Color(228, 74, 255),
        CoreColor = Color.White,
        BladeLight = new Vector3(0.42f, 0.95f, 1.25f),

        Aphelion = new AphelionProfile(
            BaseLmbDrawTicks: 156,
            MinLmbDrawTicks: 156,
            LmbManaCost: 14,
            BoltSpeed: 32f,
            MaxOrbitalSatellites: 5,
            MaxOrbitalPerTarget: 1,
            OrbitDurationTicks: 273,
            OrbitCooldownReductionTicks: 120,
            SpinGainPerOrbitPass: 12f,
            OrbitPassDamageMult: 0.72f,
            GammaCooldownKey: GammaCooldownKey,
            GammaReadyLabel: "APHELION BURST",
            GammaCooldownTicks: 1560,
            GammaChargeTicks: 72,
            GammaManaCost: 140,
            GammaBeamDurationTicks: 108,
            GammaBeamLengthPx: 2200f,
            GammaBeamHitInterval: 6,
            GammaBaseTickDamageMult: 0.85f,
            GammaBonusPerSatellite: 0.22f,
            GammaSpinMaxBonus: 0.55f,
            FinaleCollapseRadiusPx: 420f,
            FinaleCollapseDamageMult: 3.20f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(96, 236, 255),
            DarkColor: new Color(8, 4, 20),
            HighlightColor: new Color(255, 232, 152),
            AuraColor: new Color(214, 58, 245),
            OutlineColor: new Color(4, 2, 12),
            WaveSpeed: 5.0f,
            BobAmplitude: 0.52f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 470f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            Entries: new[]
            {
                TooltipEntry.Ability("Relativistic Pulsar Rail-Arbalest — Bolts & Mana • Apostate (Tier 3 Corruption)", new Color(138, 240, 255)),

                TooltipEntry.Ability(p =>
                {
                    int spin = p.TryGetModPlayer(out AphelionPulsarPlayer app) ? (int)System.MathF.Round(app.PulsarSpin) : 0;
                    int sats = p.TryGetModPlayer(out AphelionPulsarPlayer a2) ? a2.CountActiveSatellites() : 0;
                    string sTag = spin >= 100 ? "[c/FFE69A:MAX SPIN 100%]" : $"[c/98F2FF:Spin {spin}%]";
                    return $"LMB — Orbital Rail-Bolt (14 Mana • {sTag} • {sats}/5 Satellites)";
                }, new Color(236, 134, 255)),
                TooltipEntry.Bullet("On hitting a foe, bolts enter an [c/E698FF:elliptical orbit for 4.55s] ([c/FFE69A:max 1 per target]), slicing through on every pass."),
                TooltipEntry.Bullet("Heavy [c/FFF2A8:2.6s draw]; every [c/98FFB4:2nd orbital damage tick] reduces RMB cooldown by [c/98FFB4:2.0s] and builds [c/98F2FF:+12% Pulsar Spin]."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(GammaCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/FFE69A:(READY — 1.2s Charge • 140 Mana)]";
                    return $"RMB — APHELION: Gamma-Ray Burst {state}";
                }, new Color(255, 224, 134)),
                TooltipEntry.Bullet("Recalls all active orbital satellites into the core ([c/FFF2A8:26s cooldown]), unleashing a [c/98F2FF:2200px steerable pulsar jet] for [c/FFF2A8:1.8s]."),
                TooltipEntry.Bullet("Scales massively with Spin & recalled satellites; at [c/FFE69A:100% Spin], guarantees [c/FFE69A:100% Crit] and triggers a [c/E698FF:Supernova Star-Collapse]."),

                TooltipEntry.Quote(
                    "«Orbit, accelerate, collapse — a dead star aimed down twin rails.»"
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
            ModContent.ProjectileType<AphelionHoldout>(),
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
        CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 18)
            .AddIngredient(ItemID.FragmentVortex, 10)
            .AddIngredient(ItemID.FragmentNebula, 10)
            .AddIngredient(ItemID.FragmentStardust, 10)
            .AddTile(TileID.LunarCraftingStation)
            .Register();
    }
}
