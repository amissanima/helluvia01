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
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Matins — Pre-Hardmode (Post-Skeletron) святой серебряный арбалет 1-го ранга Праведности (AlignmentPhase.Devout, FaithDamageClass).
/// ЛКМ (1.2с заряд): Стреляет крупным серебряным святым крестом; при касании тайла спавнит 1 лунного мотылька (до 3, кружат в ~300px).
///      Попадание креста по мотыльку поглощает мотылька -> крест вспыхивает, резко ускоряется с потоком частиц назад
///      и при касании врага/тайла взрывается святым взрывом (100% КРИТ + 30% урона!).
///      Если сквозь мотылька пролетает вражеский снаряд — мотылёк погибает, но снаряд наносит игроку на 15% меньше урона!
/// ПКМ (КД 40с, 5.0с): Выпускает нежный широкий медленный святой луч, уходящий за верх экрана + 200px и плывущий горизонтально!
/// </summary>
public sealed class Matins : CustomCrossbowWeapon, IRighteousnessGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Matins";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Matins_Glow";
    public const string BeamCooldownKey = "Matins_GracefulBeam";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 1-й уровень святости: Devout!
    public AlignmentPhase RequiredRighteousnessPhase => AlignmentPhase.Devout;

    public string UnworthyRefusalText(Player player) =>
        "Matins requires Devout Righteousness (Tier 1).";

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<MatinsHoldout>()] > 0)
            return false;

        MatinsProfile cfg = Profile.Matins ?? new MatinsProfile();
        if (player.altFunctionUse == 2)
        {
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.BeamCooldownKey))
                return false;

            Item.useAmmo = AmmoID.None;
            return true;
        }

        Item.useAmmo = Profile.ResolveAmmoType();
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<FaithDamageClass>(),
        ItemSize = new Point(208, 138),
        Scale = 0.40f,
        ScreenEffectScale = 0.94f,
        AmbientVfx = BowAmbientVfxKind.MatinsMothLantern,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.94f
        },

        // Pre-Hardmode (Post-Skeletron / Dungeon) Faith баланс
        Damage = 48,
        Crit = 10,
        Knockback = 4.6f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 3, silver: 20),

        ShootSpeed = 19.5f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 30f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(224, 240, 255),
        DarkColor = new Color(24, 38, 62),
        AccentColor = new Color(148, 224, 255),
        CoreColor = Color.White,
        BladeLight = new Vector3(0.92f, 1.04f, 1.24f),

        Matins = new MatinsProfile(
            LmbDrawTicks: 72,
            CrossBaseSpeed: 19.5f,
            CrossBoostedSpeed: 38f,
            EmpoweredDamageMult: 1.30f,
            EmpoweredBlastRadiusPx: 195f,
            MaxActiveMoths: 3,
            MothOrbitRadiusPx: 300f,
            MothCatchRadiusPx: 38f,
            MothProjectileDamageCut: 0.15f,
            BeamCooldownKey: BeamCooldownKey,
            BeamReadyLabel: "MATINS RADIANCE",
            RmbCooldownTicks: 2400,
            BeamDurationTicks: 300,
            BeamDriftSpeedPx: 2.45f,
            BeamWidthPx: 168f,
            BeamAboveScreenPx: 200f,
            BeamTickInterval: 8,
            BeamTickDamageMult: 0.72f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(226, 242, 255),
            DarkColor: new Color(16, 24, 42),
            HighlightColor: Color.White,
            AuraColor: new Color(138, 214, 255),
            OutlineColor: new Color(10, 16, 30),
            WaveSpeed: 3.8f,
            BobAmplitude: 0.44f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 475f,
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
                    return $"Lunar Moth Faith Crossbow — {src} × +{tier * 8}% (Requires Devout • Tier 1)";
                }, new Color(224, 242, 255)),

                TooltipEntry.Ability(p =>
                {
                    int moths = p.ownedProjectileCounts[ModContent.ProjectileType<MatinsLunarMoth>()];
                    return $"LMB — Silver Holy Cross & Lunar Moths (1.2s Charge • [c/98F2FF:{moths}/3 Moths])";
                }, new Color(242, 250, 255)),
                TooltipEntry.Bullet("Fires a large silver holy cross; hitting a tile summons a [c/98F2FF:Lunar Moth] orbiting you at [c/FFF2A8:~300px] (max 3)."),
                TooltipEntry.Bullet("Striking a moth consumes it, super-accelerating the cross to detonate in a [c/FFE69A:guaranteed 100% Crit +30% damage holy blast]! Enemy projectiles crossing a moth destroy it to deal [c/98FFB4:15% less damage] to you."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(BeamCooldownKey);
                    string state = rem > 0 ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]" : "[c/98FFB4:(READY — 5.0s • 40s CD)]";
                    return $"RMB — Graceful Dawn Radiance {state}";
                }, new Color(165, 228, 255)),
                TooltipEntry.Bullet("Unleashes a wide, serene [c/FFFFFF:curtain of holy light] rising [c/98F2FF:200px above the screen] and drifting slowly horizontally in the direction fired for [c/FFF2A8:5.0s]."),

                TooltipEntry.Quote(
                    "«Three pale moths keep watch before dawn — break their wings for radiance, or let them soften the blow.»"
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

        MatinsProfile cfg = Profile.Matins ?? new MatinsProfile();
        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        if (player.altFunctionUse == 2)
        {
            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(player, Item, cfg.RmbCooldownTicks, cfg.BeamCooldownKey);
            player.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.BeamCooldownKey,
                resolvedCd,
                readyLabel: cfg.BeamReadyLabel,
                readyColor: new Color(216, 240, 255),
                readySound: SoundID.Item29 with { Pitch = 0.45f, Volume = 0.72f }
            );

            float dirSign = aimDir.X >= 0f ? 1f : -1f;
            Vector2 beamSpawn = player.Bottom + new Vector2(dirSign * 64f, 0f);

            Projectile.NewProjectile(
                source,
                beamSpawn,
                Vector2.Zero,
                ModContent.ProjectileType<MatinsGracefulBeam>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: dirSign,
                ai1: 0f,
                ai2: Type
            );
            return false;
        }

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<MatinsHoldout>(),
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
            .AddIngredient(ItemID.Bone, 24)
            .AddIngredient(ItemID.SilverBar, 12)
            .AddIngredient(ItemID.FallenStar, 8)
            .AddIngredient(ItemID.DemoniteBar, 8)
            .AddTile(TileID.Anvils)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.Bone, 24)
            .AddIngredient(ItemID.TungstenBar, 12)
            .AddIngredient(ItemID.FallenStar, 8)
            .AddIngredient(ItemID.CrimtaneBar, 8)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
