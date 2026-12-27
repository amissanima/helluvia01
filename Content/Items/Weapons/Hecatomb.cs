#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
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
/// Hecatomb — Post-Ceaseless Void оккультный теневой великий лук 4-го ранга коррапта (AlignmentPhase.Anathema).
/// ЛКМ — выпускает мощное тёмное крест-копьё, стартующее медленно в плотных плавающих тенях,
/// затем мгновенно срывающееся в сверхзвуковой рывок и взрывающееся веером копий во все стороны!
/// ПКМ — «DARK LEGION» (1.5с заряд, КД 14с): вдоль всей высоты стены плавающей тени за спиной игрока
/// материализуются 9 теневых клонов, каждый выпускает по 6 копий в секунду в сторону игрока,
/// накрывая весь экран плотным теневым залпом!
/// </summary>
public sealed class Hecatomb : CustomBowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Hecatomb";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Hecatomb_Glow";
    public const string LegionCooldownKey = "Hecatomb_DarkLegion";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 4-й уровень коррапта: Anathema!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Anathema;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was swallowed whole by the Dark Legion of Hecatomb.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnHecatombSpearExplosion(pos, 0f, 240f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.48f, 0.88f, 0.16f, Item, Profile.ScreenEffectScale);
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<HecatombLegionHoldout>()] > 0)
            return false;

        HecatombProfile cfg = Profile.Hecatomb ?? new HecatombProfile();

        if (player.altFunctionUse == 2)
        {
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.LegionCooldownKey))
                return false;
            if (player.ownedProjectileCounts[ModContent.ProjectileType<HecatombLegionWall>()] > 0)
                return false;

            Item.useAmmo = AmmoID.None;
            Item.channel = true;
            Item.noUseGraphic = true;
            Item.UseSound = null;
        }
        else
        {
            Item.useAmmo = Profile.ResolveAmmoType();
            Item.channel = false;
            Item.noUseGraphic = false;
            Item.UseSound = null;
        }

        return base.CanUseItem(player);
    }

    public override void HoldItem(Player player)
    {
        base.HoldItem(player);
        if (Main.dedServ || !player.active || player.dead)
            return;

        if (Main.GameUpdateCount % 6 == 0)
        {
            Vector2 pos = GetPlayerVisualAnchor(player) + Main.rand.NextVector2Circular(26f, 34f);
            ParticleSystem.Spawn(
                Main.rand.NextBool(3) ? EffectDrawing.HecatombCrimsonAshParticle : EffectDrawing.HecatombShadowInkParticle,
                pos,
                new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(-2.6f, -0.6f)),
                scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                lifetimeOverride: 18
            );
        }
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(98, 240),
        Scale = 0.44f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.HecatombAbyssLegion,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 1.0f
        },

        // Post-Ceaseless Void (Calamity / Infernum Sentinel Tier) Occult Greatbow
        Damage = 595,
        Crit = 22,
        Knockback = 7.5f,
        UseTicks = 28,
        AutoReuse = true,
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 42),

        ShootSpeed = 24f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 28f,
        HoldoutOffset = new Vector2(-8f, 0f),

        PrimaryColor = new Color(238, 18, 56),
        DarkColor = new Color(4, 1, 8),
        AccentColor = new Color(138, 28, 226),
        CoreColor = new Color(255, 224, 232),
        BladeLight = new Vector3(0.95f, 0.14f, 0.34f),

        Hecatomb = new HecatombProfile(
            SpearInitialSpeed: 2.1f,
            SpearMaxSpeed: 29.0f,
            SpearSlowHoldTicks: 28,
            SpearAccelRampTicks: 24,
            SpearDirectDamageMult: 1.25f,
            SpearBlastRadiusPx: 155f,
            SpearBlastDamageMult: 0.85f,
            FragmentCount: 8,
            FragmentSpeed: 16.5f,
            FragmentDamageMult: 0.42f,
            FragmentLifeTicks: 34,
            ArmorPenRatio: 0.30f,
            LegionCooldownKey: LegionCooldownKey,
            LegionReadyLabel: "DARK LEGION",
            LegionCooldownTicks: 840,
            LegionChargeTicks: 90,
            LegionDurationTicks: 150,
            LegionCloneCount: 9,
            LegionFireIntervalTicks: 10,
            LegionWallBackOffsetPx: 360f,
            LegionBoltSpeed: 24.5f,
            LegionBoltDamageMult: 0.34f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(238, 20, 58),
            DarkColor: new Color(6, 1, 10),
            HighlightColor: new Color(255, 228, 236),
            AuraColor: new Color(132, 24, 218),
            OutlineColor: new Color(3, 0, 5),
            WaveSpeed: 5.2f,
            BobAmplitude: 0.62f,
            EmberCount: 22,
            ShowDivider: true,
            DividerWidth: 495f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            LightningCoreColor: new Color(255, 82, 118),
            Entries: new[]
            {
                TooltipEntry.Ability("Post-Ceaseless Void Abyssal Shadow Greatbow — Corrupt IV (Anathema)", new Color(255, 76, 112)),

                TooltipEntry.Ability("LMB — Accelerating Dark Cross-Spear", new Color(235, 118, 255)),
                TooltipEntry.Bullet("Looses a heavy [c/D468FF:dark cross-spear] shrouded in flowing shadow that creeps slowly, then violently [c/FF5278:snaps to hypersonic speed]."),
                TooltipEntry.Bullet("Detonates on impact in a [c/FF88A4:radial burst of 8 dark cross-spears] tearing outward in every direction (30% armor penetration)."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(LegionCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/98FFB4:(READY — 1.5s Charge • 14s CD)]";
                    return $"RMB — DARK LEGION {state}";
                }, new Color(255, 64, 96)),
                TooltipEntry.Bullet("Channels for [c/FFF2A8:1.5s] to tear open a [c/B45AFF:full-screen wall of flowing abyssal shadow] behind your back."),
                TooltipEntry.Bullet("Manifests [c/FF5A7E:9 shadow clones] spanning the entire wall height — each firing [c/FFE29C:6 dark spears per second] toward your side, blanketing the entire screen!"),

                TooltipEntry.Quote(
                    "«Stand before the abyss, and the shadow behind you becomes an army.»"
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

        HecatombProfile cfg = Profile.Hecatomb ?? new HecatombProfile();
        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        if (player.altFunctionUse == 2)
        {
            Projectile.NewProjectile(
                source,
                anchor,
                aimDir,
                ModContent.ProjectileType<HecatombLegionHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: Type
            );
            return false;
        }

        Vector2 muzzle = anchor + aimDir * Profile.MuzzleForwardOffset;
        int spearDmg = Math.Max(1, (int)MathF.Round(damage * cfg.SpearDirectDamageMult));

        Projectile.NewProjectile(
            source,
            muzzle,
            aimDir * cfg.SpearInitialSpeed,
            ModContent.ProjectileType<HecatombCrossSpear>(),
            spearDmg,
            knockback,
            player.whoAmI,
            ai0: damage, // reference base weapon damage for AoE & radial fragments
            ai1: 0f,
            ai2: Type
        );

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.35f, Volume = 0.88f }, muzzle);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f, Volume = 0.65f }, muzzle);
            EffectDrawing.SpawnHecatombSpearMuzzle(muzzle, aimDir.ToRotation());
        }

        return false;
    }

    public override void AddRecipes()
    {
        if (ModLoader.TryGetMod("CalamityMod", out Mod calamity)
            && calamity.TryFind("DarkPlasma", out ModItem darkPlasma))
        {
            Recipe r = CreateRecipe()
                .AddIngredient(darkPlasma.Type, 12)
                .AddIngredient(ItemID.LunarBar, 12);

            if (calamity.TryFind("UelibloomBar", out ModItem uelibloom))
                r.AddIngredient(uelibloom.Type, 10);
            else
                r.AddIngredient(ItemID.FragmentNebula, 10);

            if (calamity.TryFind("DivineGeode", out ModItem geode))
                r.AddIngredient(geode.Type, 8);
            else
                r.AddIngredient(ItemID.DarkShard, 3);

            r.AddTile(TileID.LunarCraftingStation).Register();
            return;
        }

        CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 16)
            .AddIngredient(ItemID.FragmentNebula, 14)
            .AddIngredient(ItemID.FragmentVortex, 14)
            .AddIngredient(ItemID.DarkShard, 4)
            .AddTile(TileID.LunarCraftingStation)
            .Register();
    }
}
