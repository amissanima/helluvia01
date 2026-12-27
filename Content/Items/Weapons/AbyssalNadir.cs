#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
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

public sealed class AbyssalNadir : CustomBowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/AbyssalNadir";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/AbyssalNadir_Glow";
    public const string FlightCooldownKey = "AbyssalNadir_ArrowFlight";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Heretic;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was dragged into the Abyssal Nadir.";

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
            glowColor: new Color(16, 2, 10),
            coreColor: new Color(235, 18, 50),
            drag: 0.90f,
            minLife: 14,
            maxLife: 24,
            lengthScale: 1.45f
        );
        ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, pos, 24, 3f, 12f, 1.1f, 2.0f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, strength: -0.50f, radius: 0.85f, decay: 0.14f, item: Item, weaponBaseScale: Profile.ScreenEffectScale);
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.GetModPlayer<AbyssalNadirFlightPlayer>().IsFlyingAsArrow)
            return false;

        if (player.altFunctionUse == 2)
        {
            NadirArrowFlightProfile? alt = Profile.ArrowFlightAlt;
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
        ItemSize = new Point(61, 228),
        Scale = 0.39f,
        ScreenEffectScale = 1.0f,

        // Урон увеличен на +30% (92 -> 120)!
        Damage = 120,
        Crit = 16,
        Knockback = 4.5f,
        UseTicks = 13,
        AutoReuse = true,
        Rarity = ItemRarityID.Lime,
        Value = Item.sellPrice(gold: 16),

        ShootSpeed = 20f,
        CustomAmmoType = static () => ModContent.ItemType<NadirRiftArrow>(),
        AmmoSaveChance = 25,
        MuzzleForwardOffset = 26f,
        HoldoutOffset = new Vector2(-8f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<AbyssalNadirDepthLance>(),

        UseSound = SoundID.Item102 with { Pitch = -0.28f, PitchVariance = 0.14f, Volume = 0.72f },

        PrimaryColor = new Color(228, 16, 46),
        DarkColor = new Color(4, 0, 7),
        AccentColor = new Color(155, 14, 42),
        CoreColor = new Color(255, 206, 218),
        BladeLight = new Vector3(1.10f, 0.10f, 0.22f),

        Recoil = new BowRecoilProfile(
            BackwardNeedleCount: 14,
            NeedleMinSpeed: 12f,
            NeedleMaxSpeed: 32f,
            NeedleDrag: 0.89f,
            NeedleMinLife: 8,
            NeedleMaxLife: 15,
            NeedleLengthScale: 1.25f,
            NeedleConeSpread: 0.78f,
            CoreNeedleCount: 6,
            ShockwaveRadiusPx: 68f,
            ShockwaveDurationTicks: 12,
            BackwardParticleCount: 9,
            CameraPunchStrength: 1.9f,
            CameraPunchFrames: 6,
            PlayerVelocityKick: 0f,
            FisheyeStrength: 0f,
            PixelSortStrength: 0f,
            EmitFromMuzzle: true,
            EmitForward: true,
            DarkNeedles: true
        ),

        BowIdleStance = BowIdleStancePresets.ArcaneLowCradle,
        AmbientVfx = BowAmbientVfxKind.AbyssalNadirCrossFlares,

        DepthVolley = new DepthVolleyProfile(
            FlightTicksMin: 56,
            FlightTicksMax: 66,
            StartDepthZMin: 6.8f,
            StartDepthZMax: 10.2f,
            BehindPlayerDistMinPx: 260f,
            BehindPlayerDistMaxPx: 580f,
            BehindVerticalSpanPx: 390f,
            ArcBulgeMinPx: 340f,
            ArcBulgeMaxPx: 600f,
            TargetAssistRadiusPx: 410f,
            ImpactSplashRadiusPx: 152f,
            ParallaxStrength: 0.46f
        ),

        ArrowFlightAlt = new NadirArrowFlightProfile(
            CooldownKey: FlightCooldownKey,
            ReadyLabel: "Abyssal Flight",
            BaseCooldownTicks: 1200,
            MaxRangePx: 1080f,
            MinRangePx: 120f,
            MinFlightTicks: 24,
            MaxFlightTicks: 36,
            ArcHeightMinPx: 150f,
            ArcHeightMaxPx: 310f,
            DamageReductionRatio: 0.30f,
            ArrivalBlastRadiusPx: 220f,
            ArrivalDamageMultiplier: 1.85f,
            PathDamageMultiplier: 1.25f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(224, 18, 48),
            DarkColor: new Color(10, 2, 8),
            HighlightColor: new Color(255, 206, 218),
            AuraColor: new Color(156, 12, 38),
            OutlineColor: new Color(4, 0, 5),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.55f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 420f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            LightningCoreColor: new Color(245, 58, 86),
            Entries: new[]
            {
                TooltipEntry.Ability("LMB — Horizon Depth Barrage", new Color(248, 52, 82)),
                TooltipEntry.Bullet("Requires [c/FF6882:Nadir Rift Arrows] as spatial anchors."),
                TooltipEntry.Bullet("Rapidly summons sharpened black-crimson lances from [c/E02048:deep Z-space] along sweeping ballistic parabolas toward the foe nearest your cursor."),
                TooltipEntry.Bullet("Impacts erupt with razor crossflares, radial black flames, and 360° black needles."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(FlightCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF4E68:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/FFD480:(Ready)]";
                    return $"RMB — Black Arrow Ascent {state}";
                }, new Color(235, 92, 118)),
                TooltipEntry.Bullet("Become a [c/E02850:black abyssal arrow] and arc along a parabola to your cursor, taking [c/78FF96:30% less damage] mid-flight (20s base cooldown)."),
                TooltipEntry.Bullet("Tears an occult rupture at both departure and arrival points."),

                TooltipEntry.Quote(
                    "«Become the shaft, and the abyss itself will bend the path.»"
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
        NadirArrowFlightProfile? alt = Profile.ArrowFlightAlt;
        if (alt == null)
            return false;

        OccultCooldownPlayer cdPlayer = player.GetModPlayer<OccultCooldownPlayer>();
        if (!cdPlayer.IsReady(alt.CooldownKey))
            return true;

        Vector2 cursorWorld = player.whoAmI == Main.myPlayer
            ? Main.MouseWorld
            : GetPlayerVisualAnchor(player) + aimDir * 520f;

        AbyssalNadirFlightPlayer flightPlayer = player.GetModPlayer<AbyssalNadirFlightPlayer>();
        if (!flightPlayer.TryStartFlight(cursorWorld, alt, damage, knockback, Profile.ScreenEffectScale))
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
            readyColor: new Color(245, 72, 98),
            readySound: SoundID.Item122 with { Pitch = 0.25f, Volume = 0.60f }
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
        isEmpoweredShot = false;
        DepthVolleyProfile cfg = Profile.DepthVolley ?? new DepthVolleyProfile();

        Vector2 cursorWorld = player.whoAmI == Main.myPlayer
            ? Main.MouseWorld
            : position + velocity.SafeNormalize(Vector2.UnitX) * 420f;

        NPC? target = FindClosestEnemyToCursor(cursorWorld, cfg.TargetAssistRadiusPx);
        Vector2 impactPoint = target != null ? target.Center : cursorWorld;

        position = impactPoint;
        ai0 = target != null ? target.whoAmI + 1 : 0f;
        ai1 = target != null ? target.type : 0f;

        Vector2 playerAnchor = GetPlayerVisualAnchor(player);
        Vector2 toTargetDir = (impactPoint - playerAnchor).SafeNormalize(new Vector2(player.direction, 0f));
        velocity = toTargetDir * Main.rand.NextFloat(0.75f, 1.35f);
    }

    private static NPC? FindClosestEnemyToCursor(Vector2 cursorWorld, float radiusPx)
    {
        NPC? best = null;
        float bestDistSq = radiusPx * radiusPx;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0 || !npc.CanBeChasedBy())
                continue;

            Vector2 closest = Vector2.Clamp(cursorWorld, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
            float dSq = Vector2.DistanceSquared(cursorWorld, closest);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = npc;
            }
        }

        return best;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.HallowedBar, 12)
            .AddIngredient(ItemID.ChlorophyteBar, 10)
            .AddIngredient(ItemID.SoulofNight, 14)
            .AddIngredient(ItemID.SoulofFright, 6)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
