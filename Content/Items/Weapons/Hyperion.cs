#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Hyperion — Pre-Moon Lord (Vortex Pillar) призматический Ranged лук!
/// ЛКМ: Быстрые гиперзвуковые бирюзовые плазменные стрелы; каждая 3-я стрела — пробивное Тахионное Копьё (+25% урона).
/// ПКМ (3 заряда, КД 5с) — PRISM RELAY:
///      Удерживай ПКМ чтобы поставить Призма-Реле и нацелить его голографический телеграф (отпусти чтобы зафиксировать!).
///      Попадание стрелой ЛКМ в реле запускает хитскан-лазер по телеграфу (+100% урона = 2.0x);
///      если лазер попадает в ещё одно реле — добавляет ЕЩЁ +100% урона (3.0x / 4.0x!) и ГАРАНТИРОВАННЫЙ 100% КРИТ!
/// </summary>
public sealed class Hyperion : CustomBowWeapon, IHasItemCharges
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Hyperion";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Hyperion_Glow";
    public const string RelayPoolKey = "Hyperion_VortexRelay";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();
    public ItemChargesProfile? ChargesProfile => Profile.Charges;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = false;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        ItemChargesProfile? charges = Profile.Charges;
        if (player.altFunctionUse == 2)
        {
            if (charges != null && !player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges))
                return false;

            Item.useAmmo = AmmoID.None;
            Item.UseSound = null;
            return true;
        }

        Item.useAmmo = Profile.ResolveAmmoType();
        Item.UseSound = Profile.UseSound;
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(94, 228),
        Scale = 0.40f,
        ScreenEffectScale = 0.96f,
        AmbientVfx = BowAmbientVfxKind.HyperionVortexCore,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.96f
        },

        // Pre-Moon Lord (Vortex Pillar) чистый Ranged баланс
        Damage = 116,
        Crit = 16,
        Knockback = 4.6f,
        UseTicks = 12,
        AutoReuse = true,
        UseSound = SoundID.Item5 with { Pitch = 0.45f, Volume = 0.78f },
        Rarity = ItemRarityID.Cyan,
        Value = Item.sellPrice(gold: 20),

        ShootSpeed = 31f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 25,
        MuzzleForwardOffset = 24f,
        HoldoutOffset = new Vector2(-8f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<HyperionTachyonArrow>(),

        PrimaryColor = new Color(64, 242, 232),
        DarkColor = new Color(10, 44, 58),
        AccentColor = new Color(255, 224, 128),
        CoreColor = Color.White,
        BladeLight = new Vector3(0.45f, 1.25f, 1.28f),

        Charges = new ItemChargesProfile(
            MaxCharges: 3,
            RechargeTicks: 300, // 5.0 сек зарядка одного Призма-Реле!
            UseCooldownTicks: 18,
            PoolKey: RelayPoolKey,
            RechargeAllAtOnce: false,
            RefillOnEnterWorld: true,
            ReadyLabel: "PRISM RELAY",
            ReadyColor: new Color(86, 248, 242),
            ReadySound: SoundID.Item91 with { Pitch = 0.45f, Volume = 0.65f }
        ),

        Hyperion = new HyperionProfile(
            ArrowSpeed: 31f,
            TachyonEveryNShots: 3,
            TachyonDamageMult: 1.25f,
            MaxActiveRelays: 3,
            RelayDurationTicks: 720,
            RelayHitRadiusPx: 46f,
            MinRelaySpacingPx: 400f,
            LaserRangePx: 1680f,
            LaserHitWidthPx: 44f,
            FirstRelayDamageBonus: 1.00f,
            ChainRelayBonusPerHop: 1.00f,
            RelayRetriggerCooldownTicks: 10
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(76, 244, 236),
            DarkColor: new Color(8, 28, 38),
            HighlightColor: Color.White,
            AuraColor: new Color(36, 178, 198),
            OutlineColor: new Color(4, 16, 24),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.48f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 480f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            Entries: new[]
            {
                TooltipEntry.Ability("Prismatic Relay Warbow (Pre-Moon Lord) — Pure Ranged", new Color(96, 248, 242)),

                TooltipEntry.Ability("LMB — Tachyon Plasma Arrow", new Color(168, 252, 248)),
                TooltipEntry.Bullet("Rapidly fires hypersonic turquoise plasma arrows; every [c/FFE69A:3rd arrow] becomes a piercing [c/98F2FF:Tachyon Lance (+25% damage)]."),

                TooltipEntry.Ability("RMB — PRISM RELAY & HITSCAN CHAIN (3 Charges • 5.0s)", new Color(255, 226, 132)),
                TooltipEntry.Bullet("Press & hold RMB to place a [c/98F2FF:Prism Relay] and aim its holographic telegraph line (release to lock aim; min [c/FF8A9A:400px] between Relays, max 3 active, 12s)."),
                TooltipEntry.Bullet("Shooting a Relay with LMB fires an instant [c/FFE69A:hitscan laser (+100% LMB damage)] along its telegraph."),
                TooltipEntry.Bullet("Chaining a laser into another Relay adds [c/98FFB4:+100% more damage per Relay] and turns it into a [c/FFE69A:guaranteed 100% Crit] golden beam!"),

                TooltipEntry.Quote(
                    "«Align the prisms, pull the trigger once, and turn the sky into a mirror trap.»"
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

        Vector2 spawnWorld = Main.MouseWorld;
        HyperionProfile cfg = Profile.Hyperion ?? new HyperionProfile();
        float minDistSq = cfg.MinRelaySpacingPx * cfg.MinRelaySpacingPx;
        int relayType = ModContent.ProjectileType<HyperionVortexRelay>();

        // Строгая проверка минимального расстояния 400px между реле (без траты заряда!)
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != player.whoAmI || p.type != relayType)
                continue;
            if (Vector2.DistanceSquared(spawnWorld, p.Center) < minDistSq)
            {
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.45f, Volume = 0.85f }, spawnWorld);
                    EffectDrawing.SpawnHyperionTooCloseRing(p.Center, cfg.MinRelaySpacingPx);
                    CombatText.NewText(new Rectangle((int)spawnWorld.X - 24, (int)spawnWorld.Y - 24, 48, 48), new Color(255, 96, 108), "MIN 400px BETWEEN RELAYS!", dramatic: false);
                }
                return true;
            }
        }

        ItemChargesProfile? charges = Profile.Charges;
        if (charges != null && !player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
            return true;
        float initAngle = (spawnWorld - player.MountedCenter).SafeNormalize(new Vector2(player.direction, 0f)).ToRotation();

        Projectile.NewProjectile(
            source,
            spawnWorld,
            Vector2.Zero,
            ModContent.ProjectileType<HyperionVortexRelay>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: initAngle,
            ai1: 0f,
            ai2: Type
        );

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item91 with { Pitch = 0.25f, Volume = 0.85f }, spawnWorld);
            EffectDrawing.SpawnHyperionRelayDeploy(spawnWorld, initAngle);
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
        HyperionProfile cfg = Profile.Hyperion ?? new HyperionProfile();
        bool isTachyon = player.GetModPlayer<HyperionPlayer>().ConsumeShotAndIsTachyon(cfg.TachyonEveryNShots);
        isEmpoweredShot = isTachyon;
        ai0 = isTachyon ? 1f : 0f;

        if (isTachyon)
        {
            damage = Math.Max(1, (int)MathF.Round(damage * cfg.TachyonDamageMult));
            velocity *= 1.15f;
        }

        if (!Main.dedServ)
            EffectDrawing.SpawnHyperionMuzzle(position, velocity.ToRotation(), isTachyon);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.FragmentVortex, 16)
            .AddIngredient(ItemID.FragmentStardust, 8)
            .AddIngredient(ItemID.SpectreBar, 12)
            .AddTile(TileID.LunarCraftingStation)
            .Register();
    }
}
