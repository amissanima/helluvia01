#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Verdantspire — Pre-Hardmode природный Ranged лук, требующий ману!
/// ЛКМ: Длинная быстрая травяная природная стрела (5 MP).
/// ПКМ: Заряжает Powershot (~5.0с, 36 MP) — во время зарядки +25% скорости бега; заряд сохраняется в луке!
///      При повторном нажатии ПКМ за 1.0с выпускает мощный пробивной Powershot (100% КРИТ + 220px взрыв, ДПС ~80% от ЛКМ).
/// </summary>
public sealed class Verdantspire : CustomBowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Verdantspire";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Verdantspire_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    protected override bool CloneNewInstances => true;

    public bool IsPowershotStored { get; set; }

    public override ModItem Clone(Item newEntity)
    {
        var copy = (Verdantspire)base.Clone(newEntity);
        copy.IsPowershotStored = IsPowershotStored;
        return copy;
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<VerdantspireRmbHoldout>()] > 0)
            return false;

        VerdantspireProfile cfg = Profile.Verdantspire ?? new VerdantspireProfile();

        if (player.altFunctionUse == 2)
        {
            if (player.GetModPlayer<CrossbowPlayer>().RequireRmbReleaseBeforeVolley)
                return false;
            if (!IsPowershotStored && !player.CheckMana(cfg.RmbChargeManaCost, pay: false))
                return false;

            Item.useAmmo = AmmoID.None;
            Item.UseSound = null;
            Item.noUseGraphic = true;
        }
        else
        {
            if (!player.CheckMana(cfg.LmbManaCost, pay: false))
                return false;

            Item.useAmmo = Profile.ResolveAmmoType();
            Item.UseSound = Profile.UseSound;
            Item.noUseGraphic = false;
        }

        return base.CanUseItem(player);
    }

    public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        base.PostDrawInInventory(spriteBatch, position, frame, drawColor, itemColor, origin, scale);
        if (!IsPowershotStored)
            return;

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D star = EffectDrawing.PointedStarRay;
        float pulse = 0.80f + 0.20f * MathF.Sin(Main.GlobalTimeWrappedHourly * 8f);
        Vector2 badgePos = position + new Vector2(10f, -10f);

        spriteBatch.Draw(bloom, badgePos, null, EffectDrawing.Emission(new Color(56, 232, 114), 0.78f * pulse), 0f, bloom.Size() * 0.5f, 19f / bloom.Width, SpriteEffects.None, 0f);
        spriteBatch.Draw(star, badgePos, null, EffectDrawing.Emission(new Color(255, 238, 128), 0.96f * pulse), 0f, star.Size() * 0.5f, new Vector2(14f / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);
        spriteBatch.Draw(star, badgePos, null, EffectDrawing.Emission(Color.White, 0.94f * pulse), MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(14f / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(82, 224),
        Scale = 0.39f,
        ScreenEffectScale = 0.90f,
        AmbientVfx = BowAmbientVfxKind.VerdantspireNatureGlow,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.92f
        },

        Damage = 31,
        Crit = 8,
        Knockback = 4.2f,
        UseTicks = 20,
        AutoReuse = true,
        UseSound = SoundID.Item5 with { Pitch = 0.16f, Volume = 0.80f },
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 2, silver: 60),

        ShootSpeed = 19.5f,
        AmmoType = AmmoID.Arrow,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 22f,
        HoldoutOffset = new Vector2(-8f, 0f),
        ConvertedProjectileType = static () => ModContent.ProjectileType<VerdantspireArrow>(),

        PrimaryColor = new Color(56, 232, 114),
        DarkColor = new Color(10, 38, 16),
        AccentColor = new Color(248, 224, 96),
        CoreColor = new Color(244, 255, 226),
        BladeLight = new Vector3(0.28f, 0.92f, 0.44f),

        Verdantspire = new VerdantspireProfile(
            LmbManaCost: 5,
            LmbArrowSpeed: 19.5f,
            RmbChargeTicks: 300,
            RmbChargeManaCost: 36,
            RmbReleaseTicks: 60,
            PowershotSpeed: 30f,
            PowershotDamageMult: 8.00f,
            PowershotBlastRadiusPx: 220f,
            ChargeMoveSpeedBonus: 0.25f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(68, 232, 122),
            DarkColor: new Color(8, 26, 14),
            HighlightColor: new Color(255, 238, 138),
            AuraColor: new Color(34, 158, 72),
            OutlineColor: new Color(4, 14, 8),
            WaveSpeed: 4.1f,
            BobAmplitude: 0.44f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 460f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Botanical Mana-Warbow — Uses Arrows & Mana", new Color(118, 246, 156)),

                TooltipEntry.Ability("LMB — Long Verdant Arrow (5 Mana)", new Color(138, 244, 168)),
                TooltipEntry.Bullet("Fires a swift, elongated natural arrow that poisons foes on hit."),

                TooltipEntry.Ability(p =>
                {
                    bool stored = p.HeldItem.ModItem is Verdantspire vs && vs.IsPowershotStored;
                    string tag = stored ? "[c/FFE69A:(POWERSHOT STORED — 1.0s FIRE!)]" : "[c/98FFB4:(5.0s Charge • 36 Mana)]";
                    return $"RMB — Stored Nature Powershot {tag}";
                }, new Color(255, 226, 112)),
                TooltipEntry.Bullet("Hold RMB for [c/FFF2A8:5.0s] to store a concentrated [c/98FFB4:Nature Powershot] inside this bow (persists in inventory!). Grants [c/98FFB4:+25% movement speed] while charging!"),
                TooltipEntry.Bullet("Press RMB again when stored to aim for [c/FFF2A8:1.0s] and unleash a [c/FFE69A:massive 100% Crit piercing nature blast] (220px bloom detonation)."),

                TooltipEntry.Quote(
                    "«Patience grows the root; release splits the canopy.»"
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

        Projectile.NewProjectile(
            source,
            GetPlayerVisualAnchor(player),
            aimDir,
            ModContent.ProjectileType<VerdantspireRmbHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: IsPowershotStored ? 1f : 0f,
            ai1: 0f,
            ai2: Type
        );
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
        isEmpoweredShot = false;
        VerdantspireProfile cfg = Profile.Verdantspire ?? new VerdantspireProfile();
        if (player.whoAmI == Main.myPlayer)
        {
            player.CheckMana(cfg.LmbManaCost, pay: true);
            player.manaRegenDelay = (int)player.maxRegenDelay;
        }
        if (!Main.dedServ)
            EffectDrawing.SpawnVerdantLmbShot(position, velocity.ToRotation());
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.RichMahogany, 25)
            .AddIngredient(ItemID.JungleSpores, 12)
            .AddIngredient(ItemID.Stinger, 10)
            .AddIngredient(ItemID.Vine, 4)
            .AddIngredient(ItemID.Emerald, 5)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
