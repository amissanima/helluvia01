#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Harrowquill — Mid-Hardmode оккультный лук 2-го ранга коррапта (AlignmentPhase.Heretic).
/// ЛКМ (0.6с заряд): Выпускает веер из 5 проклятых игл-стрел, торчащих во врагах и стенах ~3.0 сек!
/// ПКМ: Мгновенно взрывает все существующие стрелы, нанося 50% от обычного выстрела по области 150px!
/// </summary>
public sealed class Harrowquill : CustomBowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Harrowquill";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Harrowquill_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 2-й уровень коррапта: Heretic!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Heretic;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was impaled and detonated by Harrowquill's cursed barbs.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;
        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnHarrowquillDetonation(pos, 190f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.40f, 0.80f, 0.15f, Item, Profile.ScreenEffectScale);
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<HarrowquillHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            if (player.ownedProjectileCounts[ModContent.ProjectileType<HarrowquillQuillArrow>()] <= 0)
                return false;

            Item.useAmmo = AmmoID.None;
            Item.UseSound = null;
            Item.noUseGraphic = false;
        }
        else
        {
            Item.useAmmo = Profile.ResolveAmmoType();
            Item.UseSound = null;
            Item.noUseGraphic = true;
        }

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(100, 224),
        Scale = 0.39f,
        ScreenEffectScale = 0.94f,
        AmbientVfx = BowAmbientVfxKind.HarrowquillBloodHeart,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.96f
        },

        // Mid-Hardmode (Post-Mech) Occult баланс
        Damage = 58,
        Crit = 10,
        Knockback = 3.8f,
        UseTicks = 18,
        AutoReuse = true,
        Rarity = ItemRarityID.Pink,
        Value = Item.sellPrice(gold: 8, silver: 50),

        ShootSpeed = 24f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 24f,
        HoldoutOffset = new Vector2(-8f, 0f),

        PrimaryColor = new Color(245, 22, 68),
        DarkColor = new Color(8, 0, 6),
        AccentColor = new Color(255, 118, 152),
        CoreColor = new Color(255, 228, 236),
        BladeLight = new Vector3(0.95f, 0.16f, 0.34f),

        Harrowquill = new HarrowquillProfile(
            LmbChargeTicks: 36,
            FanArrowCount: 5,
            FanTotalSpreadRad: 0.42f,
            ArrowSpeed: 24f,
            EmbedDurationTicks: 90,
            DetonateRadiusPx: 150f,
            DetonateDamageRatio: 0.35f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(245, 28, 76),
            DarkColor: new Color(10, 2, 8),
            HighlightColor: new Color(255, 226, 236),
            AuraColor: new Color(172, 16, 48),
            OutlineColor: new Color(5, 0, 4),
            WaveSpeed: 4.6f,
            BobAmplitude: 0.48f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 460f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Cursed Quill Warbow — Requires Heretic (Tier 2 Corruption)", new Color(255, 102, 134)),

                TooltipEntry.Ability("LMB — Barbed Fan Volley (0.6s Charge)", new Color(255, 132, 162)),
                TooltipEntry.Bullet("Charges for [c/FFF2A8:0.6s] to loose a fan of [c/FFE69A:5 cursed quills] that stay embedded in foes and walls for [c/FFF2A8:1.5s]."),

                TooltipEntry.Ability(p =>
                {
                    int active = p.ownedProjectileCounts[ModContent.ProjectileType<HarrowquillQuillArrow>()];
                    string tag = active > 0 ? $"[c/98FFB4:({active} Quills Ready!)]" : "[c/9E8E98:(No Active Quills)]";
                    return $"RMB — Detonate Embedded Quills {tag}";
                }, new Color(255, 86, 112)),
                TooltipEntry.Bullet("Instantly detonates [c/FFE69A:every active quill] on the field, dealing [c/FF6880:35% of normal shot damage] in a [c/FFF2A8:150px blast] per quill."),

                TooltipEntry.Quote(
                    "«Pin them to the stone, then pull the crimson thread.»"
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

        HarrowquillProfile cfg = Profile.Harrowquill ?? new HarrowquillProfile();

        if (player.altFunctionUse == 2)
        {
            int quillType = ModContent.ProjectileType<HarrowquillQuillArrow>();
            int detonated = 0;
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || p.owner != player.whoAmI || p.type != quillType)
                    continue;
                if (p.ModProjectile is HarrowquillQuillArrow quill)
                {
                    quill.DetonateByRmb(player, cfg);
                    detonated++;
                }
            }

            if (detonated > 0 && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.05f, Volume = 0.92f }, player.Center);
                WeaponScreenEffectSystem.AddCameraPunch(player, player.Center, Vector2.Zero, MathHelper.Clamp(3.5f + detonated * 0.45f, 4f, 9f), 10f, 8, 1200f, "HarrowPop", Item, Profile.ScreenEffectScale);
            }
            return false;
        }

        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<HarrowquillHoldout>(),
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
            .AddIngredient(ItemID.SoulofNight, 10)
            .AddIngredient(ItemID.DarkShard, 2)
            .AddIngredient(ItemID.Bone, 20)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
