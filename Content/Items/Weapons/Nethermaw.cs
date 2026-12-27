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
/// Nethermaw — Late Pre-Hardmode (Post-Slime God / Pre-Wall of Flesh) оккультный арбалет 3-го уровня коррапта (AlignmentPhase.Apostate).
/// Требует ману и специальные болты Tendril Bolt!
/// ЛКМ (2.2с, 28 MP): Медленный баллистический болт; при попадании в тайл выпускает багрово-чёрные мерзкие щупальца (500px),
///                    бьющие ближайшую цель с умеренным Infernum-лайфстилом (с пределом).
/// ПКМ (2.0с, 40 MP, КД 15с): Стрела-Метка (18с, стакается): все щупальца бьют ИСКЛЮЧИТЕЛЬНО помеченную цель (+20% DPS),
///                            +1 доп. щупальце за каждую метку и +3 HP/с реген за каждую метку в радиусе 700px!
/// </summary>
public sealed class Nethermaw : CustomCrossbowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Nethermaw";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Nethermaw_Glow";
    public const string MarkCooldownKey = "Nethermaw_EldritchMark";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 3-й уровень коррапта: Apostate (-94 .. -70)!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Apostate;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was dragged into the Nethermaw by writhing crimson tendrils.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = GetPlayerVisualAnchor(player);
        ParticleSystem.SpawnBurst(EffectDrawing.NethermawIchorParticle, pos, 24, 4f, 16f, 1.1f, 2.0f);
        EffectDrawing.SpawnParallaxNeedleWave(pos, 26, 9f, 28f, new Color(195, 14, 36), new Color(6, 0, 5), 0.90f, 12, 22, 1.35f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.40f, 0.80f, 0.14f, Item, Profile.ScreenEffectScale);
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<NethermawHoldout>()] > 0)
            return false;

        NethermawProfile cfg = Profile.Nethermaw ?? new NethermawProfile();

        if (player.altFunctionUse == 2)
        {
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.MarkCooldownKey))
                return false;
            if (!player.CheckMana(cfg.MarkManaCost, pay: false))
                return false;

            Item.useAmmo = AmmoID.None;
        }
        else
        {
            if (!player.CheckMana(cfg.LmbManaCost, pay: false))
                return false;

            Item.useAmmo = Profile.ResolveAmmoType();
        }

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(212, 132),
        Scale = 0.40f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.NethermawEldritchEye,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 1.0f
        },

        // Late Pre-Hardmode (Post-Slime God / Pre-WoF) Occult Arbalest баланс
        Damage = 58,
        Crit = 12,
        Knockback = 5.5f,
        UseTicks = 24,
        AutoReuse = true,
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(gold: 5, silver: 50),

        ShootSpeed = 16.5f,
        CustomAmmoType = static () => ModContent.ItemType<TendrilBolt>(),
        AmmoSaveChance = 0,
        MuzzleForwardOffset = 30f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(218, 18, 44),
        DarkColor = new Color(6, 0, 5),
        AccentColor = new Color(255, 118, 128),
        CoreColor = new Color(255, 224, 220),
        BladeLight = new Vector3(0.95f, 0.14f, 0.24f),

        Nethermaw = new NethermawProfile(
            LmbChargeTicks: 132,
            LmbManaCost: 28,
            LmbBoltSpeed: 16.5f,
            LmbGravityPerTick: 0.28f,
            MaxActiveNests: 4,
            NestDurationTicks: 840,
            BaseTentaclesPerNest: 2,
            TentacleMaxReachPx: 500f,
            TentacleBaseIntervalTicks: 30,
            TentacleMarkedIntervalTicks: 25,
            TentacleDamageMult: 0.56f,
            LifestealCapPerWindow: 12f,
            LifestealRegenPerSec: 2.4f,
            MarkCooldownKey: MarkCooldownKey,
            MarkReadyLabel: "Eldritch Brand",
            MarkCooldownTicks: 900,
            MarkChargeTicks: 120,
            MarkManaCost: 40,
            MarkDurationTicks: 1080,
            MarkMaxStacks: 5,
            MarkRegenHpPerSecPerStack: 3,
            MarkRegenRadiusPx: 700f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(224, 20, 48),
            DarkColor: new Color(10, 2, 6),
            HighlightColor: new Color(255, 214, 210),
            AuraColor: new Color(148, 10, 28),
            OutlineColor: new Color(5, 0, 4),
            WaveSpeed: 4.4f,
            BobAmplitude: 0.50f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 465f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Occult Arbalest — Requires Tendril Bolts, Mana & Apostate (Tier 3 Corruption)", new Color(255, 92, 112)),
                TooltipEntry.Bullet("Fires exclusive [c/FF768A:Tendril Bolts] along a heavy ballistic arc."),

                TooltipEntry.Ability("LMB — Tendril Nest Bolt (2.2s Draw • 28 Mana)", new Color(255, 112, 126)),
                TooltipEntry.Bullet("On hitting a solid tile, sprouts a nest of [c/FF5A72:crimson-black tentacles] (up to 4 nests, [c/FFF2A8:500px reach]) that lash the nearest foe."),
                TooltipEntry.Bullet("Tentacle strikes siphon a modest, capped amount of life ([c/98FFB4:Infernum-balanced lifesteal])."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(MarkCooldownKey);
                    int stacks = p.TryGetModPlayer(out NethermawPlayer nmp) ? nmp.NearbyMarkedStacks : 0;
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : "[c/FFE69A:(READY — 2.0s Draw • 40 Mana)]";
                    string regen = stacks > 0 ? $" [c/98FFB4:• +{stacks * 3} HP/s]" : string.Empty;
                    return $"RMB — Eldritch Brand Arrow {state}{regen}";
                }, new Color(255, 168, 128)),
                TooltipEntry.Bullet("Brands the struck foe for [c/FFF2A8:18s] ([c/FFF2A8:15s cooldown], stackable): all tentacles attack [c/FF5A72:exclusively the branded foe] with [c/FFE69A:+20% DPS]."),
                TooltipEntry.Bullet("Each brand stack spawns [c/FF6878:+1 extra tentacle] per nest and grants [c/98FFB4:+3 HP/s life regeneration] while within [c/FFF2A8:700px] of the branded target."),

                TooltipEntry.Quote(
                    "«Feed the marrow, mark the prey, and let the walls grow hungry.»"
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
            ModContent.ProjectileType<NethermawHoldout>(),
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
        // Если установлен CalamityMod — Post-Slime God рецепт с Purified Gel!
        if (ModLoader.TryGetMod("CalamityMod", out Mod calamity) && calamity.TryFind("PurifiedGel", out ModItem purifiedGel))
        {
            CreateRecipe()
                .AddIngredient(purifiedGel.Type, 12)
                .AddIngredient(ItemID.HellstoneBar, 14)
                .AddIngredient(ItemID.CrimtaneBar, 10)
                .AddIngredient(ItemID.Bone, 14)
                .AddTile(TileID.Anvils)
                .Register();

            CreateRecipe()
                .AddIngredient(purifiedGel.Type, 12)
                .AddIngredient(ItemID.HellstoneBar, 14)
                .AddIngredient(ItemID.DemoniteBar, 10)
                .AddIngredient(ItemID.Bone, 14)
                .AddTile(TileID.Anvils)
                .Register();
            return;
        }

        // Ванильный Late Pre-Hardmode (Pre-WoF) фоллбэк без Calamity
        CreateRecipe()
            .AddIngredient(ItemID.HellstoneBar, 16)
            .AddIngredient(ItemID.CrimtaneBar, 12)
            .AddIngredient(ItemID.Bone, 18)
            .AddIngredient(ItemID.Obsidian, 10)
            .AddTile(TileID.Anvils)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.HellstoneBar, 16)
            .AddIngredient(ItemID.DemoniteBar, 12)
            .AddIngredient(ItemID.Bone, 18)
            .AddIngredient(ItemID.Obsidian, 10)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
