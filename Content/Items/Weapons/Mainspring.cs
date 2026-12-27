#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Mainspring — Post-Mech (Pre-Plantera) механический Ranged арбалет (10-зарядный реворк).
/// ЛКМ: Шкала Идеального Взвода (жёлтая зона):
/// - Попадание в жёлтую зону: Перегруженный болт (+118% урона, 100% КРИТ, пронзает ВСЕ цели!) +1 заряд (до 10);
/// - Промах мимо жёлтой зоны или получение урона сбрасывают ВСЕ заряды до 0!
/// - На 10/10 зарядах: +25% скорости бега, -50% получаемого урона и расширенная жёлтая зона!
/// ПКМ (КД 7с): Мощный пробивной часовой лазер! Скейлится от зарядов:
/// - 1..8 зарядов: до финального скейла на 8 зарядах (= 5 заряженным выстрелам);
/// - 9 зарядов: +20% сверху (= 6 заряженных выстрелов);
/// - 10 зарядов: ещё +20% сверху (= 7 заряженных выстрелов)!
/// </summary>
public sealed class Mainspring : CustomCrossbowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Mainspring";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Mainspring_Glow";
    public const string UnloadCooldownKey = "Mainspring_SpringUnload";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();
    private static uint _lastNoChargeWarnTick;

    public override void ModifyWeaponCrit(Player player, ref float crit)
    {
        crit = 0f;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<MainspringHoldout>()] > 0)
            return false;

        Item.useAmmo = Profile.ResolveAmmoType();

        if (player.altFunctionUse == 2)
        {
            MainspringProfile cfg = Profile.Mainspring ?? new MainspringProfile();
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.UnloadCooldownKey))
                return false;

            if (player.GetModPlayer<MainspringPlayer>().SpringStacks <= 0)
            {
                if (player.whoAmI == Main.myPlayer && !Main.dedServ && Main.GameUpdateCount - _lastNoChargeWarnTick >= 38)
                {
                    _lastNoChargeWarnTick = Main.GameUpdateCount;
                    SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.40f, Volume = 0.55f }, player.Center);
                    CombatText.NewText(player.Hitbox, new Color(255, 196, 108), "Need Spring Charges! (LMB)", dramatic: false);
                }
                return false;
            }
        }

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(208, 132),
        Scale = 0.39f,
        ScreenEffectScale = 0.94f,
        AmbientVfx = BowAmbientVfxKind.MainspringClockwork,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.94f
        },

        Damage = 103,
        Crit = 0,
        Knockback = 5.4f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Pink,
        Value = Item.sellPrice(gold: 9, silver: 50),

        ShootSpeed = 30f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 30f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(68, 224, 255),
        DarkColor = new Color(18, 24, 38),
        AccentColor = new Color(255, 212, 92),
        CoreColor = Color.White,
        BladeLight = new Vector3(0.32f, 0.88f, 1.05f),

        Mainspring = new MainspringProfile(
            BaseFullDrawTicks: 57,
            MinReleaseRatio: 0.22f,
            SweetSpotMinRatio: 0.61f,
            SweetSpotMaxRatio: 0.87f,
            MaxStackSweetSpotExpand: 0.035f,
            BoltSpeed: 30f,
            OverclockedDamageMult: 2.18f,
            OverclockedPenetrate: -1,
            MaxSpringStacks: 10,
            LaserFullScaleStacks: 8,
            LaserEquivShotsAtFullScale: 5.0f,
            LaserOverchargeBonusPerStack: 0.20f,
            LaserRangePx: 1680f,
            LaserHitWidthPx: 56f,
            SpringStackDurationTicks: 720,
            DrawSpeedBonusPerStack: 0.06f,
            MaxStackMoveSpeedBonus: 0.25f,
            MaxStackDamageReduction: 0.50f,
            UnloadCooldownKey: UnloadCooldownKey,
            UnloadReadyLabel: "Mainspring Laser",
            UnloadCooldownTicks: 420
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(86, 224, 255),
            DarkColor: new Color(12, 18, 30),
            HighlightColor: new Color(255, 232, 152),
            AuraColor: new Color(46, 158, 232),
            OutlineColor: new Color(6, 10, 18),
            WaveSpeed: 4.4f,
            BobAmplitude: 0.45f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 485f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Clockwork Compound Crossbow — Requires Bolts (0% Base Crit)", new Color(128, 234, 255)),

                TooltipEntry.Ability(p =>
                {
                    int stacks = p.TryGetModPlayer(out MainspringPlayer mp) ? mp.SpringStacks : 0;
                    string sText = stacks >= 10
                        ? " [c/FFE69A:(10/10 MAX OVERDRIVE!)]"
                        : (stacks > 0 ? $" [c/FFE69A:({stacks}/10 Charges • +{stacks * 6}% Draw Speed)]" : string.Empty);
                    return $"LMB — Perfect Wind Sweet-Spot{sText}";
                }, new Color(255, 218, 108)),
                TooltipEntry.Bullet("Release inside the [c/FFE69A:golden window] to fire an [c/78E8FF:Overclocked Bolt] ([c/98FFB4:+118% damage], [c/FFE69A:100% Crit], [c/FFFFFF:pierces ALL targets]) and gain [c/78E8FF:+1 Charge] (max 10)."),
                TooltipEntry.Bullet("[c/FF768A:High Risk]: Missing the golden window or [c/FF768A:taking any damage] resets ALL charges to 0!"),
                TooltipEntry.Bullet("[c/FFE69A:At 10/10 Charges]: [c/98FFB4:+25% move speed], [c/98FFB4:-50% damage taken], and a [c/FFE69A:wider golden window]!"),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(UnloadCooldownKey);
                    int stacks = p.TryGetModPlayer(out MainspringPlayer mp) ? mp.SpringStacks : 0;
                    MainspringProfile cfg = new();
                    float eq = cfg.ResolveLaserEquivShots(stacks);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : (stacks > 0 ? $"[c/98FFB4:(READY — {eq:0.0}× Overclocked Power)]" : "[c/9EB4CC:(Needs Charges)]");
                    return $"RMB — Overdrive Clockwork Laser {state}";
                }, new Color(122, 232, 255)),
                TooltipEntry.Bullet("Consumes all charges to fire a piercing [c/78E8FF:clockwork rail-laser] (100% Crit): scales up to [c/FFE69A:5× Overclocked shots at 8 charges], plus [c/98FFB4:+20% at 9 (6×)] and [c/98FFB4:+20% at 10 (7×)] ([c/FFF2A8:7s CD])."),

                TooltipEntry.Quote(
                    "«Ten flawless ticks without a scratch — then unleash the entire clocktower in one beam.»"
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

        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));
        bool isRmb = player.altFunctionUse == 2;

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<MainspringHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: isRmb ? 1f : 0f,
            ai1: 0f,
            ai2: Type
        );
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.HallowedBar, 12)
            .AddIngredient(ItemID.Cog, 15)
            .AddIngredient(ItemID.SoulofMight, 6)
            .AddIngredient(ItemID.SoulofSight, 6)
            .AddIngredient(ItemID.SoulofFright, 6)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
