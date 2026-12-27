#nullable enable
using System;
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
/// Voltstride — Post-Mechs тактический грозовой Ranged арбалет!
/// ЛКМ: Быстрый выстрел электрическим болтом с хорошим хомингом.
/// ПКМ (КД 4с): В зависимости от зажатых WASD делает резкий рывок на ~200px в эту сторону
///              и одновременно выстреливает мощным болтом с энергией молнии БЕЗ хоминга (+50% урона) в курсор!
/// </summary>
public sealed class Voltstride : CustomCrossbowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Voltstride";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Voltstride_Glow";
    public const string DashCooldownKey = "Voltstride_StormDash";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<VoltstrideHoldout>()] > 0)
            return false;

        VoltstrideProfile cfg = Profile.Voltstride ?? new VoltstrideProfile();
        if (player.altFunctionUse == 2)
        {
            if (player.GetModPlayer<VoltstrideDashPlayer>().IsDashing)
                return false;
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.DashCooldownKey))
                return false;
            if (!player.CheckMana(cfg.RmbManaCost, pay: false))
                return false;

            Item.useAmmo = AmmoID.None;
            return true;
        }

        Item.useAmmo = Profile.ResolveAmmoType();
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(208, 144),
        Scale = 0.40f,
        ScreenEffectScale = 0.92f,
        AmbientVfx = BowAmbientVfxKind.VoltstrideDynamoArcs,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.94f
        },

        // Post-Mechs (Hallowed tier) Ranged баланс
        Damage = 78,
        Crit = 12,
        Knockback = 5.4f,
        UseTicks = 18,
        AutoReuse = true,
        Rarity = ItemRarityID.Pink,
        Value = Item.sellPrice(gold: 9, silver: 20),

        ShootSpeed = 24f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 28f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(78, 224, 255),
        DarkColor = new Color(10, 26, 56),
        AccentColor = new Color(255, 210, 108),
        CoreColor = Color.White,
        BladeLight = new Vector3(0.32f, 0.96f, 1.25f),

        Voltstride = new VoltstrideProfile(
            LmbDrawTicks: 24,
            LmbBoltSpeed: 24f,
            LmbHomingRangePx: 620f,
            LmbHomingLerp: 0.115f,
            DashCooldownKey: DashCooldownKey,
            DashReadyLabel: "Voltstride Dash",
            RmbCooldownTicks: 180,
            RmbManaCost: 60,
            DashDistancePx: 200f,
            DashDurationTicks: 8,
            StormBoltSpeed: 32f,
            StormBoltDamageMult: 1.50f,
            StormBoltShockRadiusPx: 140f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(82, 226, 255),
            DarkColor: new Color(8, 20, 44),
            HighlightColor: Color.White,
            AuraColor: new Color(32, 134, 245),
            OutlineColor: new Color(4, 10, 24),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.44f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 460f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            Entries: new[]
            {
                TooltipEntry.Ability("High-Voltage Tactical Crossbow — Requires Bolts", new Color(118, 234, 255)),

                TooltipEntry.Ability("LMB — Seeking Arc Bolt", new Color(152, 240, 255)),
                TooltipEntry.Bullet("Fires a swift electric bolt with [c/98FFB4:strong smooth homing] toward nearby foes."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(DashCooldownKey);
                    string tag = rem > 0 ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]" : "[c/98FFB4:(READY — 60 Mana • 3.0s CD)]";
                    return $"RMB — WASD Storm Dash & Overcharged Bolt {tag}";
                }, new Color(255, 224, 118)),
                TooltipEntry.Bullet("Sharply dashes [c/FFE69A:~200px] in your held [c/98F2FF:WASD direction] while firing a high-velocity [c/FFE69A:non-homing lightning bolt (+50% damage)] straight toward your cursor!"),

                TooltipEntry.Quote(
                    "«Sidestep the storm, and answer with pure voltage.»"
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

        VoltstrideProfile cfg = Profile.Voltstride ?? new VoltstrideProfile();
        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        if (player.altFunctionUse == 2)
        {
            if (!player.CheckMana(cfg.RmbManaCost, pay: true))
                return false;
            player.manaRegenDelay = (int)player.maxRegenDelay;

            // 1. КД 3.0с через общую OccultWeaponCooldownSystem
            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(player, Item, cfg.RmbCooldownTicks, cfg.DashCooldownKey);
            player.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.DashCooldownKey,
                resolvedCd,
                readyLabel: cfg.DashReadyLabel,
                readyColor: new Color(96, 228, 255),
                readySound: SoundID.Item94 with { Pitch = 0.45f, Volume = 0.65f }
            );

            // 2. Резкий рывок ~200px по WASD!
            player.GetModPlayer<VoltstrideDashPlayer>().TriggerWasdDash(cfg);

            // 3. Мощный молниевый болт (+50% урона, БЕЗ хоминга) строго в сторону курсора!
            Vector2 muzzle = anchor + aimDir * 28f;
            int stormDmg = Math.Max(1, (int)MathF.Round(damage * cfg.StormBoltDamageMult));
            Projectile.NewProjectile(
                source,
                muzzle,
                aimDir * cfg.StormBoltSpeed,
                ModContent.ProjectileType<VoltstrideBolt>(),
                stormDmg,
                knockback * 1.45f,
                player.whoAmI,
                ai0: 1f, // Storm Bolt (без хоминга, +50% урона!)
                ai1: 0f,
                ai2: Type
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item94 with { Pitch = 0.10f, Volume = 0.92f }, muzzle);
                EffectDrawing.SpawnVoltstrideStormMuzzle(muzzle, aimDir.ToRotation());
                WeaponScreenEffectSystem.AddCameraPunch(player, muzzle, -aimDir, 6.2f, 10f, 7, 1100f, "VoltstrideRmb", Item, Profile.ScreenEffectScale);
            }
            return false;
        }

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<VoltstrideHoldout>(),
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
            .AddIngredient(ItemID.SoulofSight, 8)
            .AddIngredient(ItemID.SoulofMight, 6)
            .AddIngredient(ItemID.Cog, 20)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
