#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

public sealed class CrimsonRevenant : CustomBowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/CrimsonRevenant";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/CrimsonRevenant_Glow";
    public const string ChainCooldownKey = "CrimsonRevenant_ChainLightning";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Heretic;

    public string DevourDeathReason(Player player) =>
        $"{player.name}'s blood was claimed by the Crimson Revenant.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnParallaxNeedleWave(
            pos,
            count: 34,
            minSpeed: 10f,
            maxSpeed: 28f,
            glowColor: new Color(235, 18, 46),
            coreColor: new Color(255, 210, 140),
            drag: 0.90f,
            minLife: 14,
            maxLife: 24,
            lengthScale: 1.4f
        );
        ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, pos, 18, 3f, 11f, 1.1f, 1.8f);
        ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, pos, 10, 2f, 8f, 1.3f, 2.2f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, strength: -0.55f, radius: 0.9f, decay: 0.14f, item: Item, weaponBaseScale: Profile.ScreenEffectScale);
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
            ChainLightningAltProfile? alt = Profile.ChainLightningAlt;
            if (alt == null)
                return false;

            return player.GetModPlayer<OccultCooldownPlayer>().IsReady(alt.CooldownKey);
        }

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(92, 204),
        Scale = 0.42f,
        ScreenEffectScale = 1.0f,

        Damage = 122,
        Crit = 14,
        Knockback = 6.5f,
        UseTicks = 28,
        AutoReuse = true,
        Rarity = ItemRarityID.Pink,
        Value = Item.sellPrice(gold: 12),

        IsInstantBeam = true,
        BeamRangePx = 880f,           // -30% ренджа (не улетает за экран)
        BeamVisualScale = 0.85f,      // -15% визуального размера луча
        BeamDurationTicks = 22,
        EmpoweredBeamDurationTicks = 28,
        BeamHitWidthPx = 32f,
        EmpoweredBeamHitWidthPx = 46f,

        ShootSpeed = 24f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 22f,
        HoldoutOffset = new Vector2(-10f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<CrimsonRevenantBolt>(),

        UseSound = SoundID.Item72 with { Pitch = -0.36f, Volume = 0.95f },
        EmpoweredShootSound = SoundID.Item122 with { Pitch = -0.18f, Volume = 0.90f },

        PrimaryColor = new Color(238, 18, 48),
        DarkColor = new Color(8, 1, 6),
        AccentColor = new Color(255, 182, 68),
        CoreColor = new Color(255, 234, 240),
        BladeLight = new Vector3(1.25f, 0.14f, 0.24f),

        Recoil = new BowRecoilProfile(
            BackwardNeedleCount: 28,
            NeedleMinSpeed: 15f,
            NeedleMaxSpeed: 42f,
            NeedleDrag: 0.90f,
            NeedleMinLife: 10,
            NeedleMaxLife: 21,
            NeedleLengthScale: 1.45f,
            NeedleConeSpread: 0.96f,
            CoreNeedleCount: 12,
            ShockwaveRadiusPx: 108f,
            ShockwaveDurationTicks: 16,
            BackwardParticleCount: 18,
            CameraPunchStrength: 6.2f,
            CameraPunchFrames: 11,
            PlayerVelocityKick: 2.25f,
            FisheyeStrength: 0.16f,
            PixelSortStrength: 0.30f
        ),

        RevenantMark = new RevenantMarkProfile(
            StacksBeforeHoming: 2,
            MarkDurationTicks: 360,
            HomingSearchRadiusPx: 1180f,
            EmpoweredDamageMultiplier: 1.45f,
            KillExplosionRadiusPx: 400f,
            KillExplosionDamageMultiplier: 2.0f,
            MarkPrimaryColor: new Color(238, 20, 50),
            MarkAccentColor: new Color(255, 186, 72),
            MarkCoreColor: new Color(255, 238, 242)
        ),

        ChainLightningAlt = new ChainLightningAltProfile(
            CooldownKey: ChainCooldownKey,
            ReadyLabel: "Revenant Chain",
            BaseCooldownTicks: 300,
            DamageMultiplier: 0.70f,
            MaxChains: 5,
            FirstTargetSearchRadiusPx: 780f,
            ChainJumpRadiusPx: 420f,
            DurationTicks: 22
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(235, 26, 54),
            DarkColor: new Color(22, 4, 10),
            HighlightColor: new Color(255, 214, 138),
            AuraColor: new Color(196, 18, 42),
            OutlineColor: new Color(14, 2, 6),
            WaveSpeed: 4.0f,
            BobAmplitude: 0.65f,
            EmberCount: 12,
            ShowDivider: true,
            DividerWidth: 410f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            LightningCoreColor: new Color(255, 186, 74),
            Entries: new[]
            {
                TooltipEntry.Ability("LMB — Blood-Forged Beam", new Color(255, 72, 92)),
                TooltipEntry.Bullet("Converts arrows into a near-instant, tapered crimson energy lance laced with [c/C82846:black lightning]."),
                TooltipEntry.Bullet("Violent recoil blasts [c/FF6478:parallax needles] and a crimson shockwave behind you."),

                TooltipEntry.Ability("Revenant's Sentence", new Color(255, 198, 92)),
                TooltipEntry.Bullet("Each hit brands the target with a stack ([c/FFD078:2 stacks] prime the mark)."),
                TooltipEntry.Bullet("Once primed, your next beam [c/FF4864:automatically locks on] with 100% accuracy, consuming the stacks for an empowered strike."),
                TooltipEntry.Bullet("Slaying a target with the 3rd-stack empowered beam detonates them for [c/FF3B52:200% of damage dealt] to all enemies within [c/FFD078:400px]."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(ChainCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF5268:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/FFD480:(Ready)]";
                    return $"RMB — Crimson Chain Lightning {state}";
                }, new Color(255, 146, 98)),
                TooltipEntry.Bullet("Unleashes homing [c/FF4864:chain lightning] across up to 5 foes for [c/FFD078:70% damage] (5s base cooldown, scales with occult cooldown perks)."),

                TooltipEntry.Quote(
                    "«Two scars to bind the name. The third never misses.»"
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
        ChainLightningAltProfile? alt = Profile.ChainLightningAlt;
        if (alt == null)
            return false;

        OccultCooldownPlayer cdPlayer = player.GetModPlayer<OccultCooldownPlayer>();
        if (!cdPlayer.IsReady(alt.CooldownKey))
            return true;

        int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
            player,
            Item,
            alt.BaseCooldownTicks,
            alt.CooldownKey
        );
        cdPlayer.StartCooldown(
            alt.CooldownKey,
            resolvedCd,
            readyLabel: alt.ReadyLabel,
            readyColor: new Color(255, 186, 82),
            readySound: SoundID.Item122 with { Pitch = 0.45f, Volume = 0.55f }
        );

        int chainDamage = Math.Max(1, (int)MathF.Round(damage * alt.DamageMultiplier));

        if (player.whoAmI == Main.myPlayer)
        {
            Vector2 cursorWorld = Main.MouseWorld;
            Projectile.NewProjectile(
                source,
                muzzleWorld,
                aimDir,
                ModContent.ProjectileType<CrimsonRevenantChainLightning>(),
                chainDamage,
                knockback * 0.65f,
                player.whoAmI,
                ai0: cursorWorld.X,
                ai1: cursorWorld.Y,
                ai2: Type
            );
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.12f, Volume = 0.92f }, muzzleWorld);
            SoundEngine.PlaySound(SoundID.Item93 with { Pitch = -0.15f, Volume = 0.78f }, muzzleWorld);
            EffectDrawing.SpawnParallaxNeedleWave(
                GetPlayerVisualAnchor(player),
                count: 16,
                minSpeed: 10f,
                maxSpeed: 28f,
                glowColor: Profile.PrimaryColor,
                coreColor: Profile.AccentColor,
                drag: 0.90f,
                minLife: 9,
                maxLife: 17,
                lengthScale: 1.2f,
                coneAngle: (-aimDir).ToRotation(),
                coneSpread: 1.05f
            );
        }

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
        RevenantMarkProfile? markCfg = Profile.RevenantMark;
        if (markCfg == null)
            return;

        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = velocity.SafeNormalize(new Vector2(player.direction, 0f));

        if (CrimsonRevenantMarkGlobalNPC.TryFindPrimedTarget(
            player,
            anchor,
            aimDir,
            markCfg.HomingSearchRadiusPx,
            markCfg.StacksBeforeHoming,
            out NPC? primedTarget) && primedTarget != null)
        {
            Vector2 lockDir = (primedTarget.Center - anchor).SafeNormalize(aimDir);
            velocity = lockDir;
            position = GetBowMuzzleWorld(player, lockDir);

            ai0 = primedTarget.whoAmI + 1;
            ai1 = primedTarget.type;
            damage = Math.Max(1, (int)MathF.Round(damage * markCfg.EmpoweredDamageMultiplier));
            knockback *= 1.35f;
            isEmpoweredShot = true;
        }
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.HallowedBar, 14)
            .AddIngredient(ItemID.SoulofFright, 8)
            .AddIngredient(ItemID.SoulofSight, 8)
            .AddIngredient(ItemID.SoulofMight, 8)
            .AddIngredient(ItemID.Ichor, 12)
            .AddTile(TileID.MythrilAnvil)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.HallowedBar, 14)
            .AddIngredient(ItemID.SoulofFright, 8)
            .AddIngredient(ItemID.SoulofSight, 8)
            .AddIngredient(ItemID.SoulofMight, 8)
            .AddIngredient(ItemID.CursedFlame, 12)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
