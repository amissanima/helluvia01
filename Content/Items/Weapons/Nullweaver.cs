#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Nullweaver — Early Hardmode оккультный лук 2-го уровня коррапта (AlignmentPhase.Heretic).
/// Очень высокая скорость атаки!
/// ЛКМ: Стреляет тёмными иглами-стрелами; каждый 10-й выстрел взрывает цель, нанося 100% КРИТ-урон.
/// ПКМ: Призывает оккультный портал на месте курсора на 8с (150 маны, КД 11с с момента закрытия);
///      влетевшие ЛКМ-стрелы поглощаются и открывают мини-порталы у всех врагов на экране (кроме сегментов червей),
///      выстреливая наводящимися без промаха иглами!
/// </summary>
public sealed class Nullweaver : CustomBowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Nullweaver";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Nullweaver_Glow";
    public const string PortalCooldownKey = "Nullweaver_OccultPortal";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 2-й уровень коррапта: Heretic (-69 .. -40)!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Heretic;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was unraveled into void needles by Nullweaver.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnNullweaverCritExplosion(pos, 0f, 180f);
        EffectDrawing.SpawnParallaxNeedleWave(pos, 30, 12f, 36f, new Color(176, 56, 255), new Color(245, 24, 68), 0.90f, 12, 22, 1.45f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.45f, 0.85f, 0.14f, Item, Profile.ScreenEffectScale);
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
        {
            NullweaverProfile cfg = Profile.Nullweaver ?? new NullweaverProfile();
            if (player.ownedProjectileCounts[ModContent.ProjectileType<NullweaverPortalProjectile>()] > 0)
                return false;
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.PortalCooldownKey))
                return false;
            if (!player.CheckMana(cfg.PortalManaCost, pay: false))
                return false;

            Item.useAmmo = AmmoID.None;
            Item.UseSound = null;
        }
        else
        {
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
        ItemSize = new Point(84, 224),
        Scale = 0.39f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.NullweaverVoidRift,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 1.0f
        },

        // Early Hardmode (Pre-Mech) сверхбыстрый оккультный лук
        Damage = 52,
        Crit = 10,
        Knockback = 3.2f,
        UseTicks = 10, // 6 выстрелов в секунду!
        AutoReuse = true,
        UseSound = SoundID.Item5 with { Pitch = 0.32f, Volume = 0.65f },
        Rarity = ItemRarityID.LightRed,
        Value = Item.sellPrice(gold: 6, silver: 50),

        ShootSpeed = 24f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 25,
        MuzzleForwardOffset = 22f,
        HoldoutOffset = new Vector2(-8f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<NullweaverNeedleArrow>(),

        PrimaryColor = new Color(176, 56, 255),
        DarkColor = new Color(6, 0, 12),
        AccentColor = new Color(245, 24, 68),
        CoreColor = new Color(255, 224, 248),
        BladeLight = new Vector3(0.75f, 0.20f, 1.15f),

        Nullweaver = new NullweaverProfile(
            CritDetonationEveryNShots: 10,
            CritExplosionRadiusPx: 155f,
            CritExplosionDamageMult: 1.65f,
            PortalCooldownKey: PortalCooldownKey,
            PortalReadyLabel: "Void Refraction Portal",
            PortalManaCost: 150,
            PortalDurationTicks: 480,
            PortalCooldownAfterCloseTicks: 660,
            PortalAbsorbRadiusPx: 74f,
            RefractedDamageMult: 0.585f,
            MaxRefractedTargetsPerArrow: 12
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(188, 72, 255),
            DarkColor: new Color(10, 3, 18),
            HighlightColor: new Color(255, 224, 248),
            AuraColor: new Color(132, 22, 198),
            OutlineColor: new Color(5, 0, 10),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.50f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 455f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Occult Warbow — Requires Heretic (Tier 2 Corruption)", new Color(204, 118, 255)),

                TooltipEntry.Ability(p =>
                {
                    int c = p.TryGetModPlayer(out NullweaverPlayer nwp) ? nwp.ShotCount : 0;
                    string ready = c >= 9 ? "[c/FF6880:(NEXT SHOT: 100% CRIT BLAST!)]" : $"[c/E2C4FF:({c}/10)]";
                    return $"LMB — Rapid Void Needles {ready}";
                }, new Color(216, 134, 255)),
                TooltipEntry.Bullet("Rapidly fires razor [c/D49EFF:dark needle-arrows]; every [c/FF6880:10th shot] detonates the target in a [c/FFE69A:guaranteed 100% Crit explosion]."),

                TooltipEntry.Ability(p =>
                {
                    bool open = p.ownedProjectileCounts[ModContent.ProjectileType<NullweaverPortalProjectile>()] > 0;
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(PortalCooldownKey);
                    string state = open
                        ? "[c/C898FF:(PORTAL ACTIVE)]"
                        : (rem > 0 ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]" : "[c/98FFB4:(READY — 150 Mana)]");
                    return $"RMB — Void Refraction Portal {state}";
                }, new Color(255, 102, 146)),
                TooltipEntry.Bullet("Summons an occult portal at your cursor for [c/FFF2A8:8s] ([c/98D8FF:150 Mana], [c/FFF2A8:11s cooldown after closing])."),
                TooltipEntry.Bullet("Shooting LMB arrows into the portal absorbs them, opening mini-portals near [c/E2C4FF:every enemy on screen] (excluding worm segments) to fire [c/FF6880:never-missing homing needles]."),

                TooltipEntry.Quote(
                    "«Aim into the rift, and every shadow in sight becomes a bullseye.»"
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
        NullweaverProfile cfg = Profile.Nullweaver ?? new NullweaverProfile();
        if (player.whoAmI != Main.myPlayer)
            return true;

        if (!player.CheckMana(cfg.PortalManaCost, pay: true))
            return true;
        player.manaRegenDelay = (int)player.maxRegenDelay;

        Projectile.NewProjectile(
            source,
            Main.MouseWorld,
            Vector2.Zero,
            ModContent.ProjectileType<NullweaverPortalProjectile>(),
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
        NullweaverProfile cfg = Profile.Nullweaver ?? new NullweaverProfile();
        bool isTenth = player.GetModPlayer<NullweaverPlayer>().ConsumeShotAndCheckCrit(cfg.CritDetonationEveryNShots);
        ai0 = isTenth ? 1f : 0f;
        isEmpoweredShot = isTenth;

        if (!Main.dedServ)
            EffectDrawing.SpawnNullweaverMuzzleShot(position, velocity.ToRotation(), isTenth);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.CobaltBar, 12)
            .AddIngredient(ItemID.SoulofNight, 12)
            .AddIngredient(ItemID.DarkShard, 2)
            .AddIngredient(ItemID.CrystalShard, 10)
            .AddTile(TileID.MythrilAnvil)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.PalladiumBar, 12)
            .AddIngredient(ItemID.SoulofNight, 12)
            .AddIngredient(ItemID.DarkShard, 2)
            .AddIngredient(ItemID.CrystalShard, 10)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
