#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Ionoclast — Post-Providence плазменный Ranged арбалет, требующий ману и болты!
/// ЛКМ (25 MP + болт): Длинный крупный плазменный болт со средним уроном для своего этапа.
/// ПКМ (50 MP, КД 2.0с): Запускает небольшую плазменную гранату по сильной навесной параболе недалеко от игрока.
/// Попадание ЛКМ-болта по маленькому хитбоксу гранаты вызывает колоссальный плазменный взрыв (5.20×, 100% КРИТ)!
/// </summary>
public sealed class Ionoclast : CustomCrossbowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Ionoclast";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Ionoclast_Glow";
    public const string GrenadeCooldownKey = "Ionoclast_PlasmaGrenade";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<IonoclastHoldout>()] > 0)
            return false;

        IonoclastProfile cfg = Profile.Ionoclast ?? new IonoclastProfile();

        if (player.altFunctionUse == 2)
        {
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.GrenadeCooldownKey))
                return false;
            if (!player.CheckMana(cfg.RmbManaCost, pay: false))
                return false;

            Item.useAmmo = AmmoID.None;
            Item.useTime = 9;
            Item.useAnimation = 9;
            return true;
        }

        if (!player.CheckMana(cfg.LmbManaCost, pay: false))
            return false;

        Item.useTime = Profile.UseTicks ?? 20;
        Item.useAnimation = Profile.UseTicks ?? 20;
        Item.useAmmo = Profile.ResolveAmmoType();
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(264, 174),
        Scale = 0.34f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.IonoclastPlasmaCore,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 1.0f
        },

        // Средний базовый урон для Post-Providence — главный ДПС-всплеск раскрывается через скиллшот-подрыв гранаты!
        Damage = 230,
        Crit = 14,
        Knockback = 6.5f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 26),

        ShootSpeed = 30f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 34f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(62, 232, 255),
        DarkColor = new Color(12, 8, 34),
        AccentColor = new Color(178, 72, 255),
        CoreColor = new Color(242, 252, 255),
        BladeLight = new Vector3(0.38f, 0.88f, 1.25f),

        Ionoclast = new IonoclastProfile(
            LmbDrawTicks: 22,
            LmbManaCost: 25,
            BoltSpeed: 30f,
            BoltPenetrate: 2,
            GrenadeCooldownKey: GrenadeCooldownKey,
            GrenadeReadyLabel: "Plasma Grenade",
            RmbCooldownTicks: 66,
            RmbManaCost: 50,
            GrenadeLaunchSpeed: 15.2f,
            GrenadeUpwardLoft: 7.0f,
            GrenadeGravityPerTick: 0.58f,
            GrenadeLifetimeTicks: 150,
            GrenadeSkillshotHitRadiusPx: 22f,
            SkillshotBlastRadiusPx: 440f,
            SkillshotDamageMultiplier: 5.20f,
            SkillshotArmorPenRatio: 0.35f,
            MinorFizzleRadiusPx: 120f,
            MinorFizzleDamageMult: 0.60f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(68, 232, 255),
            DarkColor: new Color(10, 8, 28),
            HighlightColor: new Color(238, 252, 255),
            AuraColor: new Color(164, 58, 248),
            OutlineColor: new Color(6, 4, 18),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.48f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 480f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            LightningCoreColor: new Color(102, 240, 255),
            Entries: new[]
            {
                TooltipEntry.Ability("Post-Providence Plasma Rail-Crossbow — Requires Bolts & Mana", new Color(118, 242, 255)),

                TooltipEntry.Ability("LMB — Superheated Plasma Lance Bolt (25 Mana)", new Color(92, 232, 255)),
                TooltipEntry.Bullet("Fires a long, massive [c/68ECFF:superheated plasma bolt] dealing solid piercing damage."),
                TooltipEntry.Bullet("Striking your own Plasma Grenade mid-air triggers a [c/FFE69A:catastrophic plasma detonation]!"),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(GrenadeCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/98FFB4:(READY — 1.1s CD • 50 Mana)]";
                    return $"RMB — Parabolic Plasma Grenade {state}";
                }, new Color(196, 118, 255)),
                TooltipEntry.Bullet("Lobs a compact [c/C878FF:unstable plasma grenade] in a steep short-range arc."),
                TooltipEntry.Bullet("[c/FFE69A:Skillshot Detonation]: Shoot its tight core with an LMB plasma bolt to trigger a [c/68ECFF:440px plasma supernova] for [c/98FFB4:520% damage], [c/FFE69A:100% Crit], and [c/98F2FF:35% armor pen]!"),

                TooltipEntry.Quote(
                    "«Toss the containment cell, thread the plasma bolt through its heart, and erase the horizon.»"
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

        IonoclastProfile cfg = Profile.Ionoclast ?? new IonoclastProfile();
        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        if (player.altFunctionUse == 2)
        {
            if (!player.CheckMana(cfg.RmbManaCost, pay: true))
                return false;
            player.manaRegenDelay = (int)player.maxRegenDelay;

            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
                player,
                Item,
                cfg.RmbCooldownTicks,
                cfg.GrenadeCooldownKey
            );
            player.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.GrenadeCooldownKey,
                resolvedCd,
                readyLabel: cfg.GrenadeReadyLabel,
                readyColor: new Color(128, 236, 255),
                readySound: SoundID.Item15 with { Pitch = 0.45f, Volume = 0.65f }
            );

            // Сильный навес-парабола недалеко от игрока (удобно ловить и взрывать ЛКМ-болтом!)
            Vector2 lobVel = aimDir * cfg.GrenadeLaunchSpeed + new Vector2(0f, -cfg.GrenadeUpwardLoft);
            Vector2 muzzle = anchor + aimDir * 28f;

            Projectile.NewProjectile(
                source,
                muzzle,
                lobVel,
                ModContent.ProjectileType<IonoclastPlasmaGrenade>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: Type
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item61 with { Pitch = 0.25f, Volume = 0.85f }, muzzle);
                SoundEngine.PlaySound(SoundID.Item91 with { Pitch = -0.15f, Volume = 0.65f }, muzzle);
                EffectDrawing.SpawnIonoclastMuzzle(muzzle, aimDir.ToRotation(), isGrenade: true);
            }
            return false;
        }

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<IonoclastHoldout>(),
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
        if (ModLoader.TryGetMod("CalamityMod", out Mod calamity)
            && calamity.TryFind("UelibloomBar", out ModItem uelibloom)
            && calamity.TryFind("DivineGeode", out ModItem divineGeode))
        {
            CreateRecipe()
                .AddIngredient(uelibloom.Type, 12)
                .AddIngredient(divineGeode.Type, 10)
                .AddIngredient(ItemID.LunarBar, 8)
                .AddTile(TileID.LunarCraftingStation)
                .Register();
            return;
        }

        CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 16)
            .AddIngredient(ItemID.FragmentVortex, 12)
            .AddIngredient(ItemID.FragmentSolar, 8)
            .AddIngredient(ItemID.Ectoplasm, 10)
            .AddTile(TileID.LunarCraftingStation)
            .Register();
    }
}
