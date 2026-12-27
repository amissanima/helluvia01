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
/// Schism — Hardmode двухстоечный оккультный арбалет 2-го уровня коррапта (AlignmentPhase.Heretic).
/// ЛКМ (0.4с заряд, КД 0.8с НЕЗАВИСИМО на каждую стойку): выпускает Чёрный или Красный готический крест.
/// Связка Чёрная -> Красная: выстрел Красным крестом после выстрела Чёрным вызывает небольшой взрыв на 150% урона!
/// ПКМ (мгновенно, БЕЗ КД): переключает стойку между Чёрной (Obsidian Vigil) и Красной (Crimson Zeal)!
/// </summary>
public sealed class Schism : CustomCrossbowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Schism";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Schism_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 2-й уровень коррапта: Heretic (-69 .. -40)!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Heretic;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was sundered between crimson zeal and obsidian vigil by Schism.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnSchismBlackKillExplosion(pos, 150f);
        EffectDrawing.SpawnSchismCrossHit(pos, 0f, isRed: true);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.42f, 0.80f, 0.15f, Item, Profile.ScreenEffectScale);
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = false;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<SchismHoldout>()] > 0)
            return false;

        if (!player.GetModPlayer<SchismStancePlayer>().IsActiveStanceReady())
            return false;

        Item.useAmmo = Profile.ResolveAmmoType();
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(208, 144),
        Scale = 0.41f,
        ScreenEffectScale = 0.95f,
        AmbientVfx = BowAmbientVfxKind.SchismDualCross,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 1.0f
        },

        // Общий урон увеличен на +25% (74 -> 93)!
        Damage = 93,
        Crit = 10,
        Knockback = 5.6f,
        UseTicks = 18,
        AutoReuse = true,
        Rarity = ItemRarityID.LightRed,
        Value = Item.sellPrice(gold: 7, silver: 20),

        ShootSpeed = 27f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 28f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(242, 24, 54),
        DarkColor = new Color(6, 4, 10),
        AccentColor = new Color(204, 214, 242),
        CoreColor = new Color(255, 232, 188),
        BladeLight = new Vector3(0.85f, 0.22f, 0.34f),

        Schism = new SchismProfile(
            LmbChargeTicks: 24,
            StanceLmbCooldownTicks: 48,
            BoltSpeed: 27f,
            BlackMoveSpeedBonus: 0.15f,
            BlackDamageReduction: 0.05f,
            BlackHealPotionBonus: 0.13f,
            BlackFlightTimeBonus: 0.20f,
            BlackKillExplosionRadiusPx: 125f,
            BlackKillExplosionDamageMult: 0.90f,
            RedMoveSpeedPenalty: 0.07f,
            RedIncomingDamagePenalty: 0.05f,
            RedHealPotionPenalty: 0.13f,
            RedDamageMultiplier: 1.35f,
            RedArmorPenRatio: 0.25f,
            RedCritChanceBonus: 25f,
            BlackToRedExplosionRadiusPx: 145f,
            BlackToRedExplosionDamageMult: 1.50f,
            BlackToRedPrimeTicks: 420
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(242, 36, 68),
            DarkColor: new Color(8, 4, 12),
            HighlightColor: new Color(238, 242, 255),
            AuraColor: new Color(165, 18, 42),
            OutlineColor: new Color(4, 2, 8),
            WaveSpeed: 4.6f,
            BobAmplitude: 0.48f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 465f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Dual-Stance Occult Crossbow — Requires Bolts & Heretic (Tier 2 Corruption)", new Color(255, 118, 138)),

                TooltipEntry.Ability(p =>
                {
                    bool isRed = p.TryGetModPlayer(out SchismStancePlayer ssp) && ssp.IsRedStance;
                    int bCd = p.TryGetModPlayer(out SchismStancePlayer s1) ? s1.BlackLmbCooldownTicks : 0;
                    int rCd = p.TryGetModPlayer(out SchismStancePlayer s2) ? s2.RedLmbCooldownTicks : 0;
                    string bState = bCd > 0 ? $"{bCd / 60f:0.0}s" : "READY";
                    string rState = rCd > 0 ? $"{rCd / 60f:0.0}s" : "READY";
                    string activeTag = isRed ? "[c/FF526C:CRIMSON ZEAL]" : "[c/D2DCFF:OBSIDIAN VIGIL]";
                    return $"LMB — Cross Bolt (0.4s Charge • 0.8s Cooldown per Stance) • Active: {activeTag} [c/A8B2CC:(B:{bState} | R:{rState})]";
                }, new Color(236, 224, 255)),
                TooltipEntry.Bullet("Charges for [c/FFF2A8:0.4s] to fire a piercing Black or Red gothic cross. Each stance tracks its own [c/FFE69A:independent 0.8s cooldown]."),
                TooltipEntry.Bullet("[c/FFE69A:Schism Detonation]: Firing a [c/FF526C:Red Cross] after firing a [c/D2DCFF:Black Cross] triggers a [c/FF6880:145px crimson-void explosion] for [c/98FFB4:150% damage] on impact!"),

                TooltipEntry.Ability("RMB — Instant Stance Swap (No Cooldown)", new Color(255, 178, 118)),
                TooltipEntry.Bullet("[c/D2DCFF:Black Stance (Obsidian Vigil)]: [c/98FFB4:+15% move speed], [c/98FFB4:+5% damage reduction], [c/98FFB4:+13% healing from potions], [c/98FFB4:+20% flight time]; kills trigger a [c/D2DCFF:125px void explosion]."),
                TooltipEntry.Bullet("[c/FF526C:Red Stance (Crimson Zeal)]: [c/FFE69A:+35% more damage], [c/FFE69A:+25% crit chance], and [c/FFE69A:25% armor penetration], but [c/FF8A98:-7% move speed], [c/FF8A98:+5% damage taken], and [c/FF8A98:-13% healing from potions]."),

                TooltipEntry.Quote(
                    "«Two vows carved into one frame — switch on the heartbeat, fire twice as cruel.»"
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
        if (player.whoAmI != Main.myPlayer || player.altFunctionUse == 2)
            return false;

        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<SchismHoldout>(),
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
            .AddIngredient(ItemID.AdamantiteBar, 12)
            .AddIngredient(ItemID.SoulofNight, 12)
            .AddIngredient(ItemID.SoulofLight, 8)
            .AddIngredient(ItemID.DarkShard, 2)
            .AddTile(TileID.MythrilAnvil)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.TitaniumBar, 12)
            .AddIngredient(ItemID.SoulofNight, 12)
            .AddIngredient(ItemID.SoulofLight, 8)
            .AddIngredient(ItemID.DarkShard, 2)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
