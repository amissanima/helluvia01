#nullable enable
using System;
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
/// Umbral Eclipse — Pre-Hardmode оккультный лук 3-го уровня коррапта (AlignmentPhase.Apostate).
/// Использует особые тёмные стрелы (UmbralArrow).
/// ЛКМ: Выпускает тёмную 3D-комету (медленный старт -> быстрое ускорение, лёгкий homing, взрыв 150px).
/// ПКМ: За 4 сек заряжает мощный полуплазменный тёмно-сине-чёрный меч с алым ядром и чёрными лучами отдачи за спину,
///      частым PixelSort, заметным BW на 100%, огромной дальностью и тикающим уроном (+до 23% получаемого урона игроком);
///      при отпускании игрок взрывается тёмной энергией!
/// </summary>
public sealed class UmbralEclipse : CustomBowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/UmbralEclipse";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/UmbralEclipse_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 3-й уровень коррапта: Apostate (-94 .. -70)!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Apostate;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was swallowed whole by the Umbral Eclipse.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnUmbralReleaseBurst(pos, 0f, 1.0f);
        EffectDrawing.SpawnParallaxNeedleWave(pos, 36, 12f, 34f, new Color(12, 22, 82), new Color(238, 18, 48), 0.90f, 12, 24, 1.55f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.52f, 0.88f, 0.14f, Item, Profile.ScreenEffectScale);
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<UmbralEclipseHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            Item.noUseGraphic = true;
            Item.useAmmo = AmmoID.None;
            Item.UseSound = null;
        }
        else
        {
            Item.noUseGraphic = false;
            Item.useAmmo = Profile.ResolveAmmoType();
            Item.UseSound = Profile.UseSound;
        }

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(100, 224),
        Scale = 0.38f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.UmbralEclipseDarkness,
        BowIdleStance = BowIdleStancePresets.ArcaneLowCradle,

        Damage = 42,
        Crit = 14,
        Knockback = 5.0f,
        UseTicks = 26,
        AutoReuse = true,
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 5),

        ShootSpeed = 6.2f,
        CustomAmmoType = static () => ModContent.ItemType<UmbralArrow>(),
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 22f,
        HoldoutOffset = new Vector2(-8f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<UmbralEclipseComet>(),

        UseSound = SoundID.Item102 with { Pitch = -0.35f, Volume = 0.80f },

        PrimaryColor = new Color(224, 20, 52),
        DarkColor = new Color(6, 8, 26),
        AccentColor = new Color(26, 48, 138),
        CoreColor = new Color(255, 168, 184),
        BladeLight = new Vector3(0.95f, 0.14f, 0.34f),

        Recoil = new BowRecoilProfile(
            BackwardNeedleCount: 12,
            NeedleMinSpeed: 10f,
            NeedleMaxSpeed: 28f,
            NeedleDrag: 0.89f,
            NeedleMinLife: 8,
            NeedleMaxLife: 15,
            NeedleLengthScale: 1.18f,
            NeedleConeSpread: 0.82f,
            CoreNeedleCount: 5,
            ShockwaveRadiusPx: 62f,
            ShockwaveDurationTicks: 12,
            BackwardParticleCount: 8,
            CameraPunchStrength: 2.8f,
            CameraPunchFrames: 7,
            PlayerVelocityKick: 0.75f,
            FisheyeStrength: 0.08f,
            PixelSortStrength: 0f,
            EmitFromMuzzle: true,
            EmitForward: true,
            DarkNeedles: true
        ),

        UmbralEclipse = new UmbralEclipseProfile(
            CometInitialSpeed: 6.2f,
            CometMaxSpeed: 36.0f,
            CometAccelRate: 1.118f,
            CometHomingRangePx: 560f,
            CometHomingLerp: 0.085f,
            CometMaxRicochets: 1,
            CometRicochetHomingRangePx: 680f,
            CometRicochetHomingLerp: 0.145f,
            CometBlastRadiusPx: 150f,
            BladeFullChargeTicks: 240,
            BladeMinLengthPx: 162f,
            BladeMaxLengthPx: 564f,
            BladeHitWidthPx: 44f,
            BladeTickInterval: 7,
            BladeMinDamageMult: 0.60f, // -14% RMB damage!
            BladeMaxDamageMult: 2.28f, // -14% RMB damage!
            MaxIncomingDamageVulnerability: 0.23f,
            CloseRangeDamageMult: 1.20f, // +20% ДПС в упор!
            MaxRangeDamageMult: 0.85f,   // -15% ДПС на максимальной дистанции!
            CometCloseDistPx: 120f,
            CometMaxDistPx: 720f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(224, 24, 56),
            DarkColor: new Color(8, 10, 26),
            HighlightColor: new Color(255, 178, 192),
            AuraColor: new Color(28, 48, 136),
            OutlineColor: new Color(4, 2, 8),
            WaveSpeed: 4.5f,
            BobAmplitude: 0.55f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 430f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            LightningCoreColor: new Color(242, 48, 78),
            Entries: new[]
            {
                TooltipEntry.Ability("LMB — Umbral 3D Comet", new Color(248, 62, 92)),
                TooltipEntry.Bullet("Requires [c/98B4FF:Umbral Arrows]."),
                TooltipEntry.Bullet("Fires a dark-indigo 3D comet that launches slowly, rapidly accelerates with homing, ricochets sideways into another foe (or loops back to the same target), and detonates in a [c/FF6882:150px] blast on each hit."),

                TooltipEntry.Ability("RMB — Eclipse Plasma Greatsword (4.0s Charge)", new Color(138, 168, 255)),
                TooltipEntry.Bullet("Hold to manifest an unstable [c/7E9CFF:pure pitch-black semi-plasma blade] with a burning crimson core directly from the bow."),
                TooltipEntry.Bullet("Deals heavy, rapid ticking damage at extreme reach ([c/FF6882:up to 564px]); all attacks scale from [c/98FFB4:+20% DPS at point-blank] down to [c/FF8C9E:-15% DPS at max range]."),
                TooltipEntry.Bullet("[c/FF8C9E:Price:] Sustaining the blade increases damage you take by up to [c/FF526C:+23%]. Releasing erupts dark energy around you."),

                TooltipEntry.Quote(
                    "«Draw the bow past its breaking point, and the darkness refuses to leave your hands.»"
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
        if (player.whoAmI == Main.myPlayer)
        {
            Projectile.NewProjectile(
                source,
                GetPlayerVisualAnchor(player),
                aimDir,
                ModContent.ProjectileType<UmbralEclipseHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: Type
            );
        }

        return true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.HellstoneBar, 14)
            .AddIngredient(ItemID.DemoniteBar, 12)
            .AddIngredient(ItemID.ShadowScale, 10)
            .AddIngredient(ItemID.Bone, 20)
            .AddTile(TileID.Anvils)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.HellstoneBar, 14)
            .AddIngredient(ItemID.CrimtaneBar, 12)
            .AddIngredient(ItemID.TissueSample, 10)
            .AddIngredient(ItemID.Bone, 20)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
