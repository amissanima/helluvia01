#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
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
/// Ossiarch — Post-Plantera оккультный якорно-цепной арбалет 3-го ранга коррапта (AlignmentPhase.Apostate).
/// ПКМ: Запускает медленный тяжёлый кроваво-костный крест-якорь с сильной баллистикой;
///      при попадании в существо привязывает игрока кинетической оккультной цепью (W/S — резкая вертикаль,
///      A/D — подтягивание/удлинение цепи и разгон 360° «солнышка» вокруг босса; Space/ПКМ — отцепление!).
/// ЛКМ (0.65с заряд): Выпускает костяное копьё, наносящее тем больше урона, чем ближе игрок к цели (до +75%)!
/// </summary>
public sealed class Ossiarch : CustomCrossbowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Ossiarch";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Ossiarch_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 3-й уровень коррапта: Apostate!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Apostate;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was dragged into the abyss by the spinal chains of Ossiarch.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;
        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnOssiarchAnchorEmbed(pos, 0f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.42f, 0.82f, 0.15f, Item, Profile.ScreenEffectScale);
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = false;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<OssiarchHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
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
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(212, 150),
        Scale = 0.41f,
        ScreenEffectScale = 0.98f,
        AmbientVfx = BowAmbientVfxKind.OssiarchSoulRibcage,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.96f
        },

        // Post-Plantera (Dungeon Ectoplasm -> Leviathan & Anahita / Astrum Aureus / Golem) Occult T3 баланс
        Damage = 118,
        Crit = 14,
        Knockback = 6.2f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 13),

        ShootSpeed = 30f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 30f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(238, 18, 52),
        DarkColor = new Color(6, 0, 5),
        AccentColor = new Color(176, 42, 242),
        CoreColor = new Color(255, 236, 218),
        BladeLight = new Vector3(0.98f, 0.14f, 0.30f),

        Ossiarch = new OssiarchProfile(
            LmbDrawTicks: 39,
            SpearSpeed: 30f,
            MaxCloseBonus: 0.75f,
            CloseBonusFullDistPx: 165f,
            CloseBonusZeroDistPx: 620f,
            AnchorLaunchSpeed: 14.8f,
            AnchorGravityPerTick: 0.36f,
            AnchorUpwardLoft: 2.4f,
            AnchorDamageMult: 1.35f,
            MinRopeLengthPx: 80f,
            MaxRopeLengthPx: 640f,
            BreakRopeDistancePx: 1200f,
            ChainSpeedFromPlayerMult: 1.42f,
            ChainResponseLerp: 0.26f,
            ChainExtendSpeedRatio: 0.92f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(242, 24, 58),
            DarkColor: new Color(8, 1, 6),
            HighlightColor: new Color(255, 236, 218),
            AuraColor: new Color(165, 16, 48),
            OutlineColor: new Color(4, 0, 4),
            WaveSpeed: 4.5f,
            BobAmplitude: 0.48f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 470f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Kinetic Chain-Anchor Crossbow — Bolts • Apostate (Tier 3 Corruption)", new Color(255, 96, 122)),

                TooltipEntry.Ability("LMB — Point-Blank Bone Spear (0.65s Charge)", new Color(255, 224, 198)),
                TooltipEntry.Bullet("Fires a jagged spinal spear that deals up to [c/FFE69A:+75% bonus damage] the closer you are to the target!"),

                TooltipEntry.Ability(p =>
                {
                    bool tethered = p.TryGetModPlayer(out OssiarchChainPlayer ocp) && ocp.IsTethered;
                    string tag = tethered ? "[c/98FFB4:(CHAINED — RMB/JUMP TO DETACH)]" : "[c/FF98A8:(HEAVY ANCHOR)]";
                    return $"RMB — Blood-Bone Anchor & Kinetic Chain {tag}";
                }, new Color(224, 108, 255)),
                TooltipEntry.Bullet("Hurls a slow, heavy blood-bone anchor cross with steep ballistics. Hitting a foe [c/FF526C:tethers you to it with a kinetic occult chain] as it pulls you along."),
                TooltipEntry.Bullet("Grants [c/98FFB4:full 360° zero-gravity WASD control] around the target scaling directly with your [c/FFE69A:movement speed] (enemies can close distance if you don't pull away!). Press [c/FFE69A:Space or RMB] to detach."),

                TooltipEntry.Quote(
                    "«Hook the leviathan by the rib, reel in close, and carve at point-blank.»"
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

        OssiarchProfile cfg = Profile.Ossiarch ?? new OssiarchProfile();
        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        if (player.altFunctionUse == 2)
        {
            OssiarchChainPlayer ocp = player.GetModPlayer<OssiarchChainPlayer>();
            if (ocp.IsTethered)
            {
                ocp.Detach(slingshotBoost: true);
                return false;
            }

            // Убираем старый летящий якорь, если игрок перебрасывает
            int ancType = ModContent.ProjectileType<OssiarchAnchorCross>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == ancType)
                    p.Kill();
            }

            Vector2 muzzle = anchor + aimDir * 28f;
            Vector2 launchVel = aimDir * cfg.AnchorLaunchSpeed + new Vector2(0f, -cfg.AnchorUpwardLoft);
            int ancDmg = Math.Max(1, (int)MathF.Round(damage * cfg.AnchorDamageMult));

            Projectile.NewProjectile(
                source,
                muzzle,
                launchVel,
                ancType,
                ancDmg,
                knockback * 1.4f,
                player.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: Type
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item1 with { Pitch = -0.45f, Volume = 0.95f }, muzzle);
                SoundEngine.PlaySound(SoundID.Item37 with { Pitch = -0.25f, Volume = 0.80f }, muzzle);
                EffectDrawing.SpawnOssiarchSpearMuzzle(muzzle, aimDir.ToRotation(), isAnchorThrow: true);
                WeaponScreenEffectSystem.AddCameraPunch(player, muzzle, -aimDir, 5.2f, 10f, 7, 1100f, "OssiarchThrow", Item, Profile.ScreenEffectScale);
            }
            return false;
        }

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<OssiarchHoldout>(),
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
            .AddIngredient(ItemID.Ectoplasm, 14)
            .AddIngredient(ItemID.SpectreBar, 10)
            .AddIngredient(ItemID.Bone, 25)
            .AddIngredient(ItemID.DarkShard, 2)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
