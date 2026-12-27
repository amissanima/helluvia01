#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Duskfang — Pre-EoW Ranged лук 1-го уровня коррапта (AlignmentPhase.Tainted), требующий ману (меньше TenebrisHarpoon).
/// ЛКМ (4 MP): Стрельба тёмными стрелами с лёгким доворотом к врагам + 20% шанс выпустить ещё 2 стрелы по бокам.
/// ПКМ (36 MP, КД 7с): Механика TenebrisHarpoon (телеграф -> рывок к точке нажатия -> выстрел гарпуном),
///                     но со строгим ограничением 200px и слегка более спокойным рывком!
/// </summary>
public sealed class Duskfang : CustomBowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Duskfang";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Duskfang_Glow";
    public const string DashCooldownKey = "Duskfang_ShadowDash";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 1-й уровень коррапта (Tainted): можно свободно носить, начисляет очки коррапта!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Tainted;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<DuskfangRmbHoldout>()] > 0)
            return false;

        DuskfangProfile cfg = Profile.Duskfang ?? new DuskfangProfile();
        if (player.altFunctionUse == 2)
        {
            if (player.GetModPlayer<TenebrisHarpoonDashPlayer>().IsDashing)
                return false;
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.DashCooldownKey))
                return false;
            if (!player.CheckMana(cfg.RmbManaCost, pay: false))
                return false;

            Item.useAmmo = AmmoID.None;
            Item.UseSound = null;
            Item.noUseGraphic = true;
        }
        else
        {
            if (!player.CheckMana(cfg.LmbManaCost, pay: false))
                return false;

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
        ItemSize = new Point(72, 224),
        Scale = 0.37f,
        ScreenEffectScale = 0.72f,
        AmbientVfx = BowAmbientVfxKind.DuskfangShadowMist,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.85f
        },

        // Pre-EoW (ранний пре-хардмод) Ranged баланс
        Damage = 19,
        Crit = 6,
        Knockback = 2.8f,
        UseTicks = 21,
        AutoReuse = true,
        UseSound = SoundID.Item5 with { Pitch = -0.10f, Volume = 0.78f },
        Rarity = ItemRarityID.Blue,
        Value = Item.sellPrice(silver: 85),

        ShootSpeed = 11.8f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 15,
        MuzzleForwardOffset = 20f,
        HoldoutOffset = new Vector2(-7f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<DuskfangShadowArrow>(),

        PrimaryColor = new Color(78, 212, 224),
        DarkColor = new Color(6, 9, 20),
        AccentColor = new Color(46, 92, 186),
        CoreColor = new Color(220, 248, 255),
        BladeLight = new Vector3(0.24f, 0.62f, 0.78f),

        Duskfang = new DuskfangProfile(
            LmbManaCost: 4,
            LmbHomingRangePx: 480f,
            LmbHomingLerp: 0.075f,
            BonusSideArrowsChance: 0.20f,
            BonusSideArrowsSpreadRad: 0.145f,
            DashCooldownKey: DashCooldownKey,
            DashReadyLabel: "Shadow Fang Dash",
            RmbCooldownTicks: 420,
            RmbManaCost: 36,
            MaxDashDistancePx: 270f,
            DashAvgSpeedPxPerTick: 36f,
            DashEaseInPower: 2.15f,
            HarpoonSpeed: 30f,
            HarpoonDamageMultiplier: 2.10f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(86, 216, 232),
            DarkColor: new Color(8, 12, 24),
            HighlightColor: new Color(224, 248, 255),
            AuraColor: new Color(36, 86, 172),
            OutlineColor: new Color(4, 6, 14),
            WaveSpeed: 4.0f,
            BobAmplitude: 0.42f,
            EmberCount: 10,
            ShowDivider: true,
            DividerWidth: 445f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Shadow Hunter Bow — Uses Arrows & Light Mana (Tier 1 Corruption)", new Color(118, 226, 242)),

                TooltipEntry.Ability("LMB — Guiding Shadow Volley (4 Mana)", new Color(138, 214, 255)),
                TooltipEntry.Bullet("Fires darkened arrows that [c/98F2FF:gently curve toward nearby enemies]."),
                TooltipEntry.Bullet("[c/FFE69A:20% chance] on each shot to unleash [c/98F2FF:2 additional side arrows]."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(DashCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/98FFB4:(READY — 36 Mana)]";
                    return $"RMB — Shadow Fang Dash {state}";
                }, new Color(96, 188, 255)),
                TooltipEntry.Bullet("Hold to anchor a tether within [c/FFE69A:270px] and aim a telegraph laser."),
                TooltipEntry.Bullet("Release to dash smoothly to the anchor and launch a piercing [c/98F2FF:shadow harpoon] ([c/FFF2A8:7s cooldown])."),

                TooltipEntry.Quote(
                    "«A hunter's first bargain with the dark — short leash, sharp fangs.»"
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

        DuskfangProfile cfg = Profile.Duskfang ?? new DuskfangProfile();
        Vector2 rawTarget = Main.MouseWorld;
        Vector2 delta = rawTarget - player.Center;
        float distSq = delta.LengthSquared();
        if (distSq > cfg.MaxDashDistancePx * cfg.MaxDashDistancePx && distSq > 1f)
            rawTarget = player.Center + delta * (cfg.MaxDashDistancePx / MathF.Sqrt(distSq));

        Projectile.NewProjectile(
            source,
            GetPlayerVisualAnchor(player),
            aimDir,
            ModContent.ProjectileType<DuskfangRmbHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: rawTarget.X,
            ai1: rawTarget.Y,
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
        DuskfangProfile cfg = Profile.Duskfang ?? new DuskfangProfile();
        if (player.whoAmI == Main.myPlayer)
        {
            player.CheckMana(cfg.LmbManaCost, pay: true);
            player.manaRegenDelay = (int)player.maxRegenDelay;
        }

        // 20% шанс выпустить ещё 2 стрелы по бокам!
        bool procFan = Main.rand.NextFloat() < cfg.BonusSideArrowsChance;
        isEmpoweredShot = procFan;

        if (procFan)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                int sideDmg = Math.Max(1, (int)MathF.Round(damage * 0.85f));
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 sideVel = velocity.RotatedBy(s * cfg.BonusSideArrowsSpreadRad);
                    Projectile.NewProjectile(
                        player.GetSource_ItemUse(Item),
                        position,
                        sideVel,
                        type,
                        sideDmg,
                        knockback * 0.85f,
                        player.whoAmI,
                        ai0: 1f,
                        ai1: 0f,
                        ai2: Type
                    );
                }
            }

        }

        // Небольшой аккуратный эффект выстрела на каждом ЛКМ (и чуть ярче при 20% тройном проке!)
        if (!Main.dedServ)
            EffectDrawing.SpawnDuskfangShotVfx(position, velocity.ToRotation(), procFan);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.GoldBar, 10)
            .AddIngredient(ItemID.FallenStar, 5)
            .AddIngredient(ItemID.Lens, 3)
            .AddIngredient(ItemID.Cobweb, 15)
            .AddTile(TileID.Anvils)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.PlatinumBar, 10)
            .AddIngredient(ItemID.FallenStar, 5)
            .AddIngredient(ItemID.Lens, 3)
            .AddIngredient(ItemID.Cobweb, 15)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
