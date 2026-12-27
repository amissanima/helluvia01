#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Verdict — Early Hardmode святой соборный Ranged арбалет (требует 2-й ранг Праведности — AlignmentPhase.Consecrated!).
/// Пассивно: при ношении в руках каждые 2с за спиной появляется святой болт (до 5 штук).
///           Лук НЕ тратит святые болты на ЛКМ, но получаемый урон тратит 2 святых болта!
/// ЛКМ: при 5/5 болтов превращает выстрел в почти-хитскан луч святого света с 2 тиками урона!
/// ПКМ (удержание): болты выстраиваются в направленный щит перед персонажем в сторону курсора;
///      при попадании вражеского снаряда урон снижается на 70%, игрок получает +20% скорости на 5с
///      и +30% к скорости восстановления болтов, а щит взрывается на осколки (3x урон всем врагам на экране)!
/// </summary>
public sealed class Verdict : CustomCrossbowWeapon, IRighteousnessGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Verdict";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Verdict_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // Требует 2-й уровень святости (Consecrated)!
    public AlignmentPhase RequiredRighteousnessPhase => AlignmentPhase.Consecrated;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = false;
    }

    public override bool CanUseItem(Player player)
    {
        // Удержание ПКМ-щита целиком обрабатывается в VerdictPlayer (без анимации и КД предмета)!
        if (player.altFunctionUse == 2)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<VerdictHoldout>()] > 0)
            return false;

        VerdictPlayer vp = player.GetModPlayer<VerdictPlayer>();
        if (vp.IsShieldActive)
            return false;

        // При 5/5 святых болтов арбалет перестаёт стрелять болтами -> чистый почти-хитскан луч света!
        Item.useAmmo = vp.IsFull5Bolts ? AmmoID.None : Profile.ResolveAmmoType();
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(208, 156),
        Scale = 0.40f,
        ScreenEffectScale = 0.92f,
        AmbientVfx = BowAmbientVfxKind.VerdictHolyHalo,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.96f
        },

        // Early Hardmode (Pre-Mech) святой Ranged баланс
        Damage = 68,
        Crit = 12,
        Knockback = 5.0f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.LightRed,
        Value = Item.sellPrice(gold: 7, silver: 40),

        ShootSpeed = 28f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 28f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(255, 224, 118),
        DarkColor = new Color(68, 44, 10),
        AccentColor = new Color(255, 244, 198),
        CoreColor = Color.White,
        BladeLight = new Vector3(1.05f, 0.90f, 0.48f),

        Verdict = new VerdictProfile(
            LmbDrawTicks: 28,
            BoltSpeed: 28f,
            MaxHolyBolts: 5,
            BaseBoltRegenTicks: 120,
            BoltsLostOnDamage: 2,
            BeamRangePx: 1280f,
            BeamHitWidthPx: 34f,
            BeamSecondTickDelay: 5,
            ShieldRadiusPx: 68f,
            ShieldHalfArcRad: 1.05f,
            ShieldDamageReduction: 0.70f,
            ShieldSpeedBuffBonus: 0.20f,
            ShieldBuffDurationTicks: 300,
            ShieldRegenSpeedBonus: 0.30f,
            ShieldShatterDamageMult: 3.0f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(255, 228, 134),
            DarkColor: new Color(34, 24, 10),
            HighlightColor: Color.White,
            AuraColor: new Color(224, 168, 48),
            OutlineColor: new Color(18, 12, 4),
            WaveSpeed: 4.0f,
            BobAmplitude: 0.44f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 465f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Consecrated Cathedral Crossbow — Requires Consecrated (Righteousness Tier 2)", new Color(255, 234, 152)),

                TooltipEntry.Ability(p =>
                {
                    int bolts = p.TryGetModPlayer(out VerdictPlayer vp) ? vp.HolyBoltCount : 0;
                    string state = bolts >= 5 ? "[c/98FFB4:(5/5 JUDGMENT BEAM ACTIVE!)]" : $"[c/FFE69A:({bolts}/5 Holy Bolts)]";
                    return $"Passive & LMB — Seraphic Halo Bolts {state}";
                }, new Color(255, 242, 186)),
                TooltipEntry.Bullet("While held, manifests [c/FFE69A:1 Holy Bolt] behind your back every [c/FFF2A8:2.0s] (max 5). Firing [c/98FFB4:never consumes Holy Bolts], but [c/FF8A98:taking damage costs 2 bolts]."),
                TooltipEntry.Bullet("At [c/98FFB4:5/5 Holy Bolts], stops firing bolts and converts LMB into a [c/FFF8D4:near-hitscan holy light beam] dealing [c/FFE69A:2 rapid ticks of damage]."),

                TooltipEntry.Ability("Hold RMB — Directional Holy Shield & Verdict Shatter", new Color(172, 236, 255)),
                TooltipEntry.Bullet("Raises your Holy Bolts into a [c/FFE69A:directional shield] facing your cursor."),
                TooltipEntry.Bullet("Blocking an enemy projectile reduces its damage by [c/98FFB4:70%], grants [c/98FFB4:+20% speed & +30% faster bolt regen for 5s], and shatters the shield for [c/FFE69A:3x normal shot damage] to every foe on screen!"),

                TooltipEntry.Quote(
                    "«Five golden spears guard the unblemished — strike the ward, and face judgment.»"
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
            ModContent.ProjectileType<VerdictHoldout>(),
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
            .AddIngredient(ItemID.LightShard, 2)
            .AddIngredient(ItemID.SoulofLight, 12)
            .AddIngredient(ItemID.MythrilBar, 10)
            .AddIngredient(ItemID.CrystalShard, 12)
            .AddTile(TileID.MythrilAnvil)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.LightShard, 2)
            .AddIngredient(ItemID.SoulofLight, 12)
            .AddIngredient(ItemID.OrichalcumBar, 10)
            .AddIngredient(ItemID.CrystalShard, 12)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
