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
/// Pyroclast — Pre-Hardmode Ranged арбалет 1-го уровня коррапта (AlignmentPhase.Tainted), требующий ману и болты.
/// ЛКМ (1.45с заряд, 24 MP): Параболический магма-фаербол (400px), оставляющий на 2с зону горения (100% урона взрыва за 2с).
/// ПКМ (3.0с заряд, 105 MP, КД 10с): Тройной залп (200px, -25% урона), каждый взрыв также оставляет 2с зону горения!
/// </summary>
public sealed class Pyroclast : CustomCrossbowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Pyroclast";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Pyroclast_Glow";
    public const string VolleyCooldownKey = "Pyroclast_MagmaVolley";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Tainted;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<PyroclastHoldout>()] > 0)
            return false;

        PyroclastProfile cfg = Profile.Pyroclast ?? new PyroclastProfile();
        Item.useAmmo = Profile.ResolveAmmoType();

        if (player.altFunctionUse == 2)
        {
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.VolleyCooldownKey))
                return false;
            if (!player.CheckMana(cfg.RmbManaCost, pay: false))
                return false;
        }
        else
        {
            if (!player.CheckMana(cfg.LmbManaCost, pay: false))
                return false;
        }

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(208, 176),
        Scale = 0.40f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.PyroclastMagmaCore,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 1.0f
        },

        Damage = 54,
        Crit = 10,
        Knockback = 7.2f,
        UseTicks = 24,
        AutoReuse = true,
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 4, silver: 20),

        ShootSpeed = 16.5f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 0,
        MuzzleForwardOffset = 30f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(255, 96, 18),
        DarkColor = new Color(16, 4, 3),
        AccentColor = new Color(255, 224, 118),
        CoreColor = new Color(255, 246, 210),
        BladeLight = new Vector3(1.15f, 0.42f, 0.12f),

        Pyroclast = new PyroclastProfile(
            LmbChargeTicks: 87,
            LmbManaCost: 24,
            FireballLaunchSpeed: 16.5f,
            FireballGravity: 0.42f,
            FireballUpwardLoft: 3.2f,
            LmbExplosionRadiusPx: 400f,
            HellfireDebuffTicks: 360,
            VolleyCooldownKey: VolleyCooldownKey,
            VolleyReadyLabel: "Pyroclast Salvo",
            RmbChargeTicks: 180,
            RmbManaCost: 105,
            RmbCooldownTicks: 600,
            RmbVolleyCount: 3,
            RmbShotPauseTicks: 30,
            RmbExplosionRadiusPx: 200f,
            RmbDamageMultiplier: 0.75f,
            LingeringZoneDurationTicks: 120,
            LingeringZoneTickInterval: 12,
            LingeringZoneTotalDamageRatio: 1.00f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(255, 102, 22),
            DarkColor: new Color(18, 5, 3),
            HighlightColor: new Color(255, 232, 152),
            AuraColor: new Color(214, 42, 14),
            OutlineColor: new Color(8, 2, 2),
            WaveSpeed: 4.5f,
            BobAmplitude: 0.50f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 465f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Volcanic Mortar Crossbow — Requires Bolts & Mana (Tier 1 Corruption)", new Color(255, 156, 72)),

                TooltipEntry.Ability("LMB — Parabolic Magma Planet (1.45s Draw • 24 Mana)", new Color(255, 118, 42)),
                TooltipEntry.Bullet("Lobs a heavy molten orb that detonates in a [c/FF6842:400px blast] and leaves a [c/FFE69A:2.0s scorching caldera] dealing [c/98FFB4:100% of the blast's damage] over 2s."),
                TooltipEntry.Bullet("Inflicts [c/FF8C42:Hellfire Incineration] (heavy damage over time)."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(VolleyCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/FFE69A:(READY — 3.0s Charge • 105 Mana)]";
                    return $"RMB — Triple Pyroclast Salvo {state}";
                }, new Color(255, 206, 108)),
                TooltipEntry.Bullet("Charges for [c/FFF2A8:3.0s] ([c/98D8FF:105 Mana], [c/FFF2A8:10s cooldown]), firing [c/FFE69A:3 magma orbs] (0.5s apart, 200px blast, -25% dmg, each leaving a 2s burning zone)."),

                TooltipEntry.Quote(
                    "«A miniature sun forced through iron rails — watch the sky fall.»"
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
            ModContent.ProjectileType<PyroclastHoldout>(),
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
            .AddIngredient(ItemID.HellstoneBar, 16)
            .AddIngredient(ItemID.Obsidian, 12)
            .AddIngredient(ItemID.MeteoriteBar, 12)
            .AddIngredient(ItemID.FallenStar, 6)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
