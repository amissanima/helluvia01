#nullable enable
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
/// Aetherion — Pre-Providence (Post-Moon Lord) процедурный энергетический Ranged лук с маной!
/// Сам лук является нестабильным дрожащим воплощением чистой энергии (кастомный шейдер AetherionEnergyBow.fx).
/// ЛКМ (1.4с призыв + зарядка, 100 MP): Призывает дрожащий энергетический лук и выпускает разрушительную стрелу —
///      при взрыве энергия бьёт вперёд, а всё вокруг визуально улетает НАЗАД от мощнейшей ударной волны!
/// ПКМ (КД 60с): Ставит на месте дрожащий синий плазменный крест (компактная область на 10с):
///      внутри области +20% скорости бега, +30% макс. маны, +25% скорости регена маны и 20% mana efficiency!
/// </summary>
public sealed class Aetherion : CustomBowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Aetherion";
    public const string CrossCooldownKey = "Aetherion_PlasmaCross";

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
        Item.noUseGraphic = true;
        Item.UseSound = null;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<AetherionHoldout>()] > 0)
            return false;

        AetherionProfile cfg = Profile.Aetherion ?? new AetherionProfile();

        if (player.altFunctionUse == 2)
        {
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.CrossCooldownKey))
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
        BladeGlowTexture = AssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(96, 224),
        Scale = 0.40f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.AetherionUnstableCore,
        // Без статичного лука в покое — процедурный энергетический лук материализуется при выстреле!
        BowIdleStance = null,

        Damage = 290,
        Crit = 18,
        Knockback = 8.0f,
        UseTicks = 24,
        AutoReuse = true,
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 22),

        ShootSpeed = 36f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 26f,
        HoldoutOffset = new Vector2(-8f, 0f),

        PrimaryColor = new Color(56, 212, 255),
        DarkColor = new Color(6, 18, 54),
        AccentColor = new Color(118, 246, 255),
        CoreColor = new Color(242, 252, 255),
        BladeLight = new Vector3(0.32f, 0.85f, 1.35f),

        Aetherion = new AetherionProfile(
            SummonAndChargeTicks: 84,
            LmbManaCost: 100,
            ArrowSpeed: 36f,
            ArrowDirectDamageMult: 1.65f,
            BlastDamageMult: 1.45f,
            BlastRadiusPx: 360f,
            ForwardConeLengthPx: 460f,
            ForwardConeWidthPx: 140f,
            ArmorPenRatio: 0.30f,
            CrossCooldownKey: CrossCooldownKey,
            CrossReadyLabel: "Aether Cross",
            CrossCooldownTicks: 3600,
            CrossDurationTicks: 600,
            CrossAuraRadiusPx: 235f,
            CrossMoveSpeedBonus: 0.20f,
            CrossBonusManaRatio: 0.30f,
            CrossManaRegenBonus: 0.25f,
            CrossManaEfficiency: 0.20f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(68, 218, 255),
            DarkColor: new Color(6, 16, 44),
            HighlightColor: new Color(238, 252, 255),
            AuraColor: new Color(36, 132, 248),
            OutlineColor: new Color(4, 10, 28),
            WaveSpeed: 5.0f,
            BobAmplitude: 0.50f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 485f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            LightningCoreColor: new Color(128, 244, 255),
            Entries: new[]
            {
                TooltipEntry.Ability("Pre-Providence Unstable Energy Manifestation — Ranged & Mana", new Color(128, 242, 255)),

                TooltipEntry.Ability("LMB — Summon Energy Bow & Shockwave Arrow (1.4s • 100 Mana)", new Color(96, 224, 255)),
                TooltipEntry.Bullet("Materializes an [c/68ECFF:unstable trembling bow of pure energy] over [c/FFF2A8:1.4s], loosing a devastating energy lance-arrow."),
                TooltipEntry.Bullet("Detonates with a [c/FFE69A:directional forward punch (100% Crit)] whose violent shockwave violently tears everything [c/98F2FF:backward away from the blast]!"),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(CrossCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/98FFB4:(READY — 10s Zone • 60s CD)]";
                    return $"RMB — Trembling Blue Plasma Cross {state}";
                }, new Color(118, 204, 255)),
                TooltipEntry.Bullet("Manifests a [c/68D4FF:trembling blue plasma cross] at your position for [c/FFF2A8:10s], forming a compact sanctuary zone."),
                TooltipEntry.Bullet("Inside the zone: [c/98FFB4:+20% move speed], [c/98FFB4:+30% max mana], [c/98FFB4:+25% mana regen], and [c/FFE69A:20% mana efficiency]!"),

                TooltipEntry.Quote(
                    "«No wood, no sinew — only caged lightning bent into the memory of a bow.»"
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

        AetherionProfile cfg = Profile.Aetherion ?? new AetherionProfile();

        if (player.altFunctionUse == 2)
        {
            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
                player,
                Item,
                cfg.CrossCooldownTicks,
                cfg.CrossCooldownKey
            );
            player.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.CrossCooldownKey,
                resolvedCd,
                readyLabel: cfg.CrossReadyLabel,
                readyColor: new Color(96, 224, 255),
                readySound: SoundID.Item29 with { Pitch = 0.25f, Volume = 0.85f }
            );

            // Удаляем предыдущий крест владельца, если вдруг активен
            int crossType = ModContent.ProjectileType<AetherionPlasmaCross>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == crossType)
                    p.Kill();
            }

            Vector2 crossPos = player.MountedCenter;
            Projectile.NewProjectile(
                source,
                crossPos,
                Vector2.Zero,
                crossType,
                0,
                0f,
                player.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: Type
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.15f, Volume = 0.95f }, crossPos);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.35f, Volume = 0.72f }, crossPos);
                EffectDrawing.SpawnAetherionCrossManifest(crossPos, cfg.CrossAuraRadiusPx);
            }
            return false;
        }

        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<AetherionHoldout>(),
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
            && calamity.TryFind("UnholyEssence", out ModItem unholyEssence))
        {
            CreateRecipe()
                .AddIngredient(ItemID.LunarBar, 14)
                .AddIngredient(unholyEssence.Type, 16)
                .AddIngredient(ItemID.FragmentVortex, 10)
                .AddIngredient(ItemID.FragmentNebula, 10)
                .AddTile(TileID.LunarCraftingStation)
                .Register();
            return;
        }

        CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 16)
            .AddIngredient(ItemID.FragmentVortex, 12)
            .AddIngredient(ItemID.FragmentNebula, 12)
            .AddIngredient(ItemID.FragmentStardust, 10)
            .AddTile(TileID.LunarCraftingStation)
            .Register();
    }
}
