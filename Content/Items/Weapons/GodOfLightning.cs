#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// God of Lightning — эндгейм/пост-плантера стрелковый лук (DamageClass.Ranged).
/// ЛКМ: 2-секундное натяжение с нарастающей тряской и мимолётным PixelSort -> параллаксная сине-белая молния,
/// магнитящаяся к цели и поражающая всех врагов в радиусе 800px цепной молнией (60% урона) с AAA-взрывом.
/// ПКМ: 3D-кольцо цепной молнии вокруг игрока на 12с (-5с за удар по игроку): каждые 40 тиков бьёт врагов <300px,
/// даёт -30% входящего урона, +25% скорости бега, полностью восстанавливает и увеличивает время полёта на +50%.
/// </summary>
public sealed class GodOfLightning : CustomBowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/GodOfLightning";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/GodOfLightning_Glow";
    public const string StormRingCooldownKey = "GodOfLightning_StormRing";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.channel = true;
        Item.noUseGraphic = true; // Во время натяжения лук и тетива рисуются через GodOfLightningHoldout
        Item.UseSound = null;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
        {
            StormRingAuraProfile? aura = Profile.StormRingAlt;
            if (aura == null)
                return false;

            if (player.GetModPlayer<GodOfLightningStormPlayer>().IsActive)
                return false;

            return player.GetModPlayer<OccultCooldownPlayer>().IsReady(aura.CooldownKey);
        }

        // Не запускаем второй холд-аут, пока текущий натягивается
        if (player.ownedProjectileCounts[ModContent.ProjectileType<GodOfLightningHoldout>()] > 0)
            return false;

        return base.CanUseItem(player);
    }

    public override bool CanConsumeAmmo(Item ammo, Player player)
    {
        // Стрелу тратим не на ПКМ, а на старте натяжения ЛКМ
        if (player.altFunctionUse == 2)
            return false;

        return base.CanConsumeAmmo(ammo, player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(88, 224),
        Scale = 0.40f,
        ScreenEffectScale = 1.0f,

        AmbientVfx = BowAmbientVfxKind.GodOfLightningSparks,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 1.0f
        },

        Damage = 185,
        Crit = 18,
        Knockback = 7.0f,
        UseTicks = 24,
        AutoReuse = true,
        Rarity = ItemRarityID.Cyan,
        Value = Item.sellPrice(gold: 20),

        ShootSpeed = 24f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 24f,
        HoldoutOffset = new Vector2(-8f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<GodOfLightningHoldout>(),

        PrimaryColor = new Color(64, 178, 255),
        DarkColor = new Color(6, 16, 44),
        AccentColor = new Color(156, 232, 255),
        CoreColor = new Color(246, 252, 255),
        BladeLight = new Vector3(0.45f, 0.95f, 1.65f),

        LightningCharge = new LightningBowChargeProfile(
            FullChargeTicks: 120,            // Ровно 2 секунды натяжения
            MaxStrikeRangePx: 1350f,
            MagnetRadiusPx: 360f,
            ChainRadiusPx: 800f,
            ChainDamageRatio: 0.60f,
            FullChargeDamageMultiplier: 2.65f,
            MaxChargeShakeStrength: 3.2f,
            ChargePixelSortIntervalTicks: 26,
            StrikeDurationTicks: 34
        ),

        StormRingAlt = new StormRingAuraProfile(
            CooldownKey: StormRingCooldownKey,
            ReadyLabel: "Storm Ring",
            BaseCooldownTicks: 1440,
            BaseDurationTicks: 720,          // 12 секунд
            HitDurationPenaltyTicks: 300,    // -5 секунд за каждое попадание по игроку
            ZapIntervalTicks: 40,            // Каждые 40 тиков
            ZapRadiusPx: 300f,               // Враги ближе 300px
            ZapDamageMultiplier: 0.65f,
            DamageReductionRatio: 0.30f,     // -30% получаемого урона
            RunSpeedBonus: 0.25f,            // +25% скорости бега
            WingFlightBonus: 0.50f           // +50% макс. flightTime + полное восстановление
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(74, 194, 255),
            DarkColor: new Color(8, 20, 48),
            HighlightColor: new Color(242, 252, 255),
            AuraColor: new Color(46, 138, 255),
            OutlineColor: new Color(6, 12, 28),
            WaveSpeed: 5.4f,
            BobAmplitude: 0.60f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 430f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            LightningCoreColor: new Color(210, 245, 255),
            Entries: new[]
            {
                TooltipEntry.Ability("LMB — Tempest Draw (2.0s Charge)", new Color(115, 224, 255)),
                TooltipEntry.Bullet("Hold to draw a volatile storm lance over [c/A8ECFF:2 seconds] as lightning tears the air."),
                TooltipEntry.Bullet("Release at full charge to call a volumetric [c/78D6FF:blue-white parallax lightning strike] magnetized to the nearest foe, chaining to all enemies within [c/FFF2A8:800px] for [c/A8ECFF:60% damage]."),

                TooltipEntry.Ability(p =>
                {
                    var sp = p.GetModPlayer<GodOfLightningStormPlayer>();
                    if (sp.IsActive)
                        return $"RMB — Sovereign Storm Ring [c/78FFBE:(Active: {sp.RemainingTicks / 60f:0.0}s)]";

                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(StormRingCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/B0F0FF:(Ready)]";
                    return $"RMB — Sovereign Storm Ring {state}";
                }, new Color(156, 236, 255)),
                TooltipEntry.Bullet("Surrounds you in a [c/78D6FF:3D chain-lightning ring] for [c/FFF2A8:12s], zapping enemies within [c/A8ECFF:300px] every 40 ticks."),
                TooltipEntry.Bullet("Grants [c/78FF96:-30% damage taken], [c/78FF96:+25% run speed], restores flight time, and increases max flight time by [c/78FF96:+50%]."),
                TooltipEntry.Bullet("[c/FF8C9E:Toll:] Taking a hit drains [c/FF6878:5 seconds] of remaining Storm Ring duration."),

                TooltipEntry.Quote(
                    "«The sky does not aim. It simply remembers where the ground stood.»"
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
        StormRingAuraProfile? aura = Profile.StormRingAlt;
        if (aura == null)
            return false;

        GodOfLightningStormPlayer stormPlayer = player.GetModPlayer<GodOfLightningStormPlayer>();
        OccultCooldownPlayer cdPlayer = player.GetModPlayer<OccultCooldownPlayer>();
        if (stormPlayer.IsActive || !cdPlayer.IsReady(aura.CooldownKey))
            return true;

        int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
            player,
            Item,
            aura.BaseCooldownTicks,
            aura.CooldownKey
        );
        cdPlayer.StartCooldown(
            aura.CooldownKey,
            resolvedCd,
            readyLabel: aura.ReadyLabel,
            readyColor: new Color(128, 228, 255),
            readySound: SoundID.Item122 with { Pitch = 0.55f, Volume = 0.65f }
        );

        stormPlayer.Activate(aura, damage, knockback, Profile.ScreenEffectScale);
        return true;
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        Vector2 baseAimDir = velocity.SafeNormalize(new Vector2(player.direction, 0f));
        Vector2 baseMuzzle = GetBowMuzzleWorld(player, baseAimDir);

        if (player.altFunctionUse == 2 && TryShootAlternate(player, source, baseMuzzle, baseAimDir, damage, knockback))
            return false;

        if (player.whoAmI == Main.myPlayer)
        {
            Projectile.NewProjectile(
                source,
                GetPlayerVisualAnchor(player),
                baseAimDir,
                ModContent.ProjectileType<GodOfLightningHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: Type
            );
        }

        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.HallowedBar, 14)
            .AddIngredient(ItemID.Ectoplasm, 10)
            .AddIngredient(ItemID.SoulofFlight, 15)
            .AddIngredient(ItemID.SoulofSight, 10)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
