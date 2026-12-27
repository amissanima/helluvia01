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
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Nocturne — Mid-Hardmode оккультный арбалет 3-го ранга коррапта (AlignmentPhase.Apostate), требующий ману!
/// Пассивно: по экрану вокруг игрока летают чёрно-бордовые светлячки тьмы.
/// ЛКМ (1.2с заряд, 14 MP): Заряженный тьмой крест-выстрел; при попадании в светлячка моментально разворачивается
///      в ближайшего врага (приоритет боссам) и летит на безумной скорости (с непрерывным swept-хитбоксом)!
/// ПКМ (100 MP, КД 15с, 3.0с): Создаёт под игроком детализированный столб чёрного пламени, сжигающий всё под собой,
///      позволяя плавно двигаться без фрикшена и асселерейта на -40% скорости!
/// </summary>
public sealed class Nocturne : CustomCrossbowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Nocturne";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Nocturne_Glow";
    public const string PillarCooldownKey = "Nocturne_BlackFlamePillar";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 3-й уровень коррапта: Apostate!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Apostate;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was consumed by the shadow fireflies and black pyre of Nocturne.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;
        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnNocturnePillarBurst(pos);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.42f, 0.82f, 0.15f, Item, Profile.ScreenEffectScale);
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<NocturneHoldout>()] > 0)
            return false;

        NocturneProfile cfg = Profile.Nocturne ?? new NocturneProfile();

        if (player.altFunctionUse == 2)
        {
            if (player.ownedProjectileCounts[ModContent.ProjectileType<NocturneBlackFlamePillar>()] > 0)
                return false;
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.PillarCooldownKey))
                return false;
            if (!player.CheckMana(cfg.RmbManaCost, pay: false))
                return false;

            Item.useAmmo = AmmoID.None;
            return true;
        }

        if (!player.CheckMana(cfg.LmbManaCost, pay: false))
            return false;

        Item.useAmmo = Profile.ResolveAmmoType();
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(208, 154),
        Scale = 0.40f,
        ScreenEffectScale = 0.96f,
        AmbientVfx = BowAmbientVfxKind.NocturneFireflyLantern,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.96f
        },

        // Mid-Hardmode (Post-Mechs / Pre-Plantera) Occult T3 баланс
        Damage = 104,
        Crit = 14,
        Knockback = 5.6f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.LightPurple,
        Value = Item.sellPrice(gold: 10, silver: 50),

        ShootSpeed = 22f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 28f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(196, 16, 48),
        DarkColor = new Color(6, 0, 5),
        AccentColor = new Color(255, 118, 146),
        CoreColor = new Color(255, 212, 220),
        BladeLight = new Vector3(0.88f, 0.12f, 0.26f),

        Nocturne = new NocturneProfile(
            LmbChargeTicks: 72,
            LmbManaCost: 14,
            CrossBaseSpeed: 22f,
            CrossHypersonicSpeed: 72f,
            CrossRedirectDamageMult: 1.45f,
            MaxFirefliesOnScreen: 6,
            FireflyCatchRadiusPx: 46f,
            PillarCooldownKey: PillarCooldownKey,
            PillarReadyLabel: "Abyssal Pyre",
            RmbCooldownTicks: 900,
            RmbManaCost: 100,
            PillarDurationTicks: 180,
            PillarMoveSpeedFactor: 0.60f,
            PillarWidthPx: 132f,
            PillarDepthPx: 780f,
            PillarTickInterval: 6,
            PillarTickDamageMult: 0.78f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(208, 22, 58),
            DarkColor: new Color(8, 1, 6),
            HighlightColor: new Color(255, 216, 224),
            AuraColor: new Color(148, 12, 34),
            OutlineColor: new Color(4, 0, 4),
            WaveSpeed: 4.4f,
            BobAmplitude: 0.48f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 465f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Occult Lantern Crossbow — Bolts & Mana • Apostate (Tier 3 Corruption)", new Color(255, 102, 134)),
                TooltipEntry.Bullet("While held, [c/FF6880:black-burgundy shadow fireflies] drift across your screen."),

                TooltipEntry.Ability("LMB — Dark Cross & Firefly Ricochet (1.2s Charge • 14 Mana)", new Color(255, 128, 152)),
                TooltipEntry.Bullet("Fires a darkness-charged cross; striking any [c/FF6880:shadow firefly] snaps the cross straight into the nearest foe (Boss priority) at [c/FFE69A:hypersonic speed] for a guaranteed Crit!"),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(PillarCooldownKey);
                    string tag = rem > 0 ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]" : "[c/98FFB4:(READY — 100 Mana • 15s CD)]";
                    return $"RMB — Abyssal Black Flame Pillar {tag}";
                }, new Color(245, 58, 92)),
                TooltipEntry.Bullet("Ignites a massive [c/FF526C:black flame pillar] beneath you for [c/FFF2A8:3.0s], incinerating everything below while letting you float smoothly with [c/FFE69A:zero friction/acceleration at -40% speed]."),

                TooltipEntry.Quote(
                    "«Follow the dark moths to the slaughter — and burn the earth beneath your heels.»"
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

        NocturneProfile cfg = Profile.Nocturne ?? new NocturneProfile();

        if (player.altFunctionUse == 2)
        {
            if (!player.CheckMana(cfg.RmbManaCost, pay: true))
                return false;
            player.manaRegenDelay = (int)player.maxRegenDelay;

            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(player, Item, cfg.RmbCooldownTicks, cfg.PillarCooldownKey);
            player.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.PillarCooldownKey,
                resolvedCd,
                readyLabel: cfg.PillarReadyLabel,
                readyColor: new Color(245, 72, 102),
                readySound: SoundID.Item74 with { Pitch = -0.15f, Volume = 0.78f }
            );

            Projectile.NewProjectile(
                source,
                player.Bottom,
                Vector2.Zero,
                ModContent.ProjectileType<NocturneBlackFlamePillar>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: Type
            );
            return false;
        }

        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<NocturneHoldout>(),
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
            .AddIngredient(ItemID.HallowedBar, 12)
            .AddIngredient(ItemID.SoulofNight, 12)
            .AddIngredient(ItemID.SoulofFright, 6)
            .AddIngredient(ItemID.DarkShard, 2)
            .AddIngredient(ItemID.Glass, 12)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
