#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Deicide — Post-Moon Lord оккультный лезвийный великий лук ближнего боя 4-го ранга коррапта (AlignmentPhase.Anathema).
/// ЛКМ (удержание — 10-ударная серия):
/// 1) 600px пронзающий выпад меч-лучом;
/// 2–3) Два быстрых горизонтальных 3D-разреза с тягой вперёд (отпускание ЛКМ здесь -> внеочередной алый молниевый выстрел);
/// 4) Круговой 360° алый разрез с молниями;
/// 5–6) Два строго горизонтальных 360° разреза вокруг персонажа туда и в обратную сторону;
/// 7–8) Два зеркальных алых молниевых выстрела (340px детонации) с сильным отбросом назад;
/// 9) Объёмная 360° сфера плотных алых 3D-разрезов с комбо-трейлом и молниями;
/// 10) Быстрая очередь из 12 алых молниевых выстрелов на 360° + финальный выстрел вперёд мощной Энергией Смерти на пол-экрана!
/// ПКМ (КД 12с): Горизонтальный 3D-вихрь по траектории курсора (~2.0с).
/// </summary>
public sealed class Deicide : CustomMeleeWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Deicide";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Deicide_Glow";
    public const string VortexCooldownKey = "Deicide_CursorVortex";

    private static MeleeWeaponProfile? _profile;
    public override MeleeWeaponProfile Profile => _profile ??= BuildProfile();

    protected override int SwingType => ModContent.ProjectileType<DeicideComboHoldout>();

    // 4-й уровень коррапта: Anathema!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Anathema;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was unmade by the unstable crimson-black light of Deicide.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = player.MountedCenter;
        EffectDrawing.SpawnDeicidePlasmaDetonation(pos, 260f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.45f, 0.85f, 0.14f, Item, 1.0f);
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<DeicideComboHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<DeicideCursorVortex>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(VortexCooldownKey))
                return false;
        }

        return true;
    }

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

        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(new Vector2(player.direction, 0f));

        if (player.altFunctionUse == 2)
        {
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<DeicideCursorVortex>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: Type
            );
            return false;
        }

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<DeicideComboHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: 0f,
            ai1: 0f,
            ai2: Type
        );
        return false;
    }

    private static MeleeWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = EffectDrawing.GlowPresets.CrimsonBlade,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(86, 228),
        Grip = new Vector2(40f, 114f),
        TipAngle = 0f,
        Length = 128f,
        Scale = 0.44f,

        Damage = 310,
        Crit = 16,
        Knockback = 7.8f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 30),

        BladeLight = new Vector3(1.20f, 0.10f, 0.16f),
        SheenColor = new Color(255, 78, 52),

        IdleStance = new MeleeStroke.IdleStanceProfile(
            BladeAngle: 0.28f,
            HandOffset: new Vector2(8f, 2f),
            ArmAngle: -0.52f,
            TwoHanded: true,
            BreathAmplitude: 0.035f,
            BreathSpeed: 2.8f,
            ShowGlowInIdle: true,
            IdleGlowIntensity: 0.92f
        ),

        HeldDistortion = new ScreenDistortionProfile(
            Desaturate: 0.14f,
            BlindspotIntensity: 0.16f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(228, 12, 22),
            DarkColor: new Color(8, 1, 3),
            HighlightColor: new Color(255, 138, 96),
            AuraColor: new Color(168, 8, 20),
            OutlineColor: new Color(4, 0, 2),
            WaveSpeed: 5.2f,
            BobAmplitude: 0.54f,
            EmberCount: 20,
            ShowDivider: true,
            DividerWidth: 495f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: true,
            Entries: new[]
            {
                TooltipEntry.Ability("Melee Bladed Greatbow — Anathema (Tier 4 Corruption • No Ammo)", new Color(255, 78, 68)),

                TooltipEntry.Ability("LMB — Hold 10-Strike Crimson Death Combo", new Color(255, 102, 82)),
                TooltipEntry.Bullet("[c/FFE69A:1st–4th]: 750px sword-beam lunge → vertical & angled 3D cleaves ([c/FF6878:release here for early shot!]) → massive 560px 360° slash."),
                TooltipEntry.Bullet("[c/FFE69A:5th–6th]: Twin [c/FF4858:strictly horizontal 360° slashes] around you (forward & reverse)."),
                TooltipEntry.Bullet("[c/FFE69A:7th–9th]: Dual mirrored [c/FF4858:crimson-lightning blasts] (425px detonations) with recoil → [c/FF3648:360° 3D Slash Sphere]."),
                TooltipEntry.Bullet("[c/FFE69A:10th Finale]: [c/FF6878:12 homing 360° bolts] (explode + 5s [c/FF4858:Black Flame] DOT scaling with Ranged Damage) → [c/FF2838:half-screen Death Beam] → [c/FFE69A:full-screen Crimson-Black Lightning Star]!"),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(VortexCooldownKey);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/98FFB4:(READY — 2.0s Flight • 12s CD)]";
                    return $"RMB — 3D Horizontal Crimson Vortex {state}";
                }, new Color(255, 186, 118)),
                TooltipEntry.Bullet("Sharply accelerates and flies along your cursor trajectory for [c/FFF2A8:2.0s] while spinning in a [c/FF4858:3D horizontal disc], shredding everything in your path ([c/FFF2A8:12s cooldown])."),

                TooltipEntry.Quote(
                    "«No arrow could survive its draw — so the bow itself became the blade of death.»"
                )
            }
        )
    };

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 18)
            .AddIngredient(ItemID.FragmentSolar, 10)
            .AddIngredient(ItemID.FragmentNebula, 10)
            .AddIngredient(ItemID.FragmentVortex, 10)
            .AddIngredient(ItemID.DarkShard, 2)
            .AddTile(TileID.LunarCraftingStation)
            .Register();
    }
}
