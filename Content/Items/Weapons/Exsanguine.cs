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
/// Exsanguine — Оккультный арбалет кровного самопожертвования (Post-EoW/BoC, Corrupt Lvl 2 = AlignmentPhase.Heretic, OccultDamageClass).
/// Фишка: скейлится с ростом персонажа (statLifeMax2^1.30 × стадия мира), оставаясь смертоносным на ЛЮБОЙ стадии игры!
/// - Чем меньше у игрока HP, тем НАМНОГО выше урон (0.60x при 100% HP -> 6.00x + 100% КРИТ + 45% пробития брони при <= 10% HP)!
/// - ЛКМ: чем меньше HP, тем дольше зарядка (0.55с при 100% HP -> 3.50с при <= 10% HP)!
/// - ПКМ: Мгновенный сильный выстрел, тратящий 20% Max HP и НЕ дающий i-frames;
///        если у игрока активны i-frames -> спасают от потери 20% HP, но МГНОВЕННО отменяются!
/// </summary>
public sealed class Exsanguine : CustomCrossbowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Exsanguine";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Exsanguine_Glow";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 2-й уровень коррапта: Heretic!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Heretic;

    public string DevourDeathReason(Player player) =>
        $"{player.name} offered too little corruption to Exsanguine and was drained hollow.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ) return;
        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnExsanguineBloodDrain(pos);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.40f, 0.85f, 0.14f, Item, Profile.ScreenEffectScale);
    }

    public override void ModifyWeaponDamage(Player player, ref StatModifier damage)
    {
        base.ModifyWeaponDamage(player, ref damage);
        ExsanguineProfile cfg = Profile.Exsanguine ?? new ExsanguineProfile();

        // Скейлинг с ростом персонажа (statLifeMax2 + прогрессия мира) × экспонента от потерянного HP!
        float growth = ExsanguinePlayer.GetCharacterGrowthMultiplier(player);
        float hpMult = ExsanguinePlayer.GetLowHpDamageMultiplier(player, cfg);
        damage *= growth * hpMult;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<ExsanguineHoldout>()] > 0)
            return false;

        ExsanguineProfile cfg = Profile.Exsanguine ?? new ExsanguineProfile();
        int baseUse = Profile.UseTicks ?? 20;

        if (player.altFunctionUse == 2)
        {
            if (!player.GetModPlayer<ExsanguinePlayer>().CanUseRmbNow)
                return false;

            Item.useAmmo = AmmoID.None;
            Item.useTime = 16;
            Item.useAnimation = 16;
            Item.noUseGraphic = false;
            return true;
        }

        Item.useAmmo = Profile.ResolveAmmoType();
        Item.useTime = baseUse;
        Item.useAnimation = baseUse;
        Item.noUseGraphic = true;
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(212, 170),
        Scale = 0.41f,
        ScreenEffectScale = 0.98f,
        AmbientVfx = BowAmbientVfxKind.ExsanguineBloodGauge,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 0.96f
        },

        // База 34 на 200 HP в Pre-HM -> автоматически растёт с HP и стадиями мира (до сотен/тысяч урона при 10% HP!)
        Damage = 34,
        Crit = 10,
        Knockback = 5.2f,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.LightRed,
        Value = Item.sellPrice(gold: 6, silver: 50),

        ShootSpeed = 18f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 30f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(245, 16, 46),
        DarkColor = new Color(8, 0, 4),
        AccentColor = new Color(255, 188, 198),
        CoreColor = Color.White,
        BladeLight = new Vector3(1.18f, 0.14f, 0.24f),

        Exsanguine = new ExsanguineProfile(
            BaseReferenceDamage: 34f,
            MinChargeTicks: 33f,
            MaxChargeTicks: 210f,
            FullHpDamageMult: 0.60f,
            LowHpBonusMult: 5.40f,
            MissingHpCurvePower: 2.40f,
            LowHpCritThreshold: 0.12f,
            LowHpArmorPenRatio: 0.45f,
            BoltSpeed: 18f,
            RmbMaxHpCostRatio: 0.20f,
            RmbDamageMult: 0.92f,
            RmbCooldownTicks: 36
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(245, 22, 52),
            DarkColor: new Color(10, 1, 4),
            HighlightColor: Color.White,
            AuraColor: new Color(188, 10, 34),
            OutlineColor: new Color(5, 0, 2),
            WaveSpeed: 4.6f,
            BobAmplitude: 0.50f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 495f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability(p =>
                {
                    ExsanguineProfile c = new();
                    float growth = ExsanguinePlayer.GetCharacterGrowthMultiplier(p);
                    float hpMult = ExsanguinePlayer.GetLowHpDamageMultiplier(p, c);
                    float chSec = ExsanguinePlayer.GetChargeTicksForPlayer(p, c) / 60f;
                    return $"Blood-Gauge Crossbow — Heretic (Growth ×{growth:0.00} • HP Mult ×{hpMult:0.00} • Charge {chSec:0.00}s)";
                }, new Color(255, 86, 106)),
                TooltipEntry.Bullet("Scales continuously with your [c/FFE69A:Max HP & World Progression] — lethal at every stage of the game!"),
                TooltipEntry.Bullet("Deals exponentially [c/FF526C:MASSIVE damage] as your HP drops: [c/FFFFFF:0.6×] at 100% HP → [c/FFE69A:6.0×, 100% Crit & 45% armor pen] at [c/FF4058:≤ 10% HP]!"),

                TooltipEntry.Ability("LMB — Hemorrhage Draw (0.55s → 3.50s at ≤10% HP)", new Color(255, 198, 206)),
                TooltipEntry.Bullet("Lower HP extends draw time up to [c/FF6878:3.5s at 10% HP], unleashing a piercing arterial rail-bolt."),

                TooltipEntry.Ability("RMB — Instant Bloodletting Shot (-20% Max HP • I-Frame Gamble)", new Color(255, 96, 114)),
                TooltipEntry.Bullet("Fires instantly with full low-HP scaling for [c/FF4058:20% Max HP] (can kill you!) and grants [c/FF768A:NO i-frames]."),
                TooltipEntry.Bullet("If you currently have [c/98F2FF:active i-frames], they [c/98FFB4:block the 20% HP cost] — but are [c/FFE69A:immediately canceled]!"),

                TooltipEntry.Quote(
                    "«At full blood it barely scratches. At a single heartbeat it splits heaven in two.»"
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

        ExsanguineProfile cfg = Profile.Exsanguine ?? new ExsanguineProfile();
        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        if (player.altFunctionUse == 2)
        {
            ExsanguinePlayer ep = player.GetModPlayer<ExsanguinePlayer>();
            ep.StartRmbCooldown(cfg.RmbCooldownTicks);

            // Списываем 20% Max HP (без i-frames!) или поглощаем активные i-frames!
            if (!ep.PayBloodCostOrConsumeIFrames(cfg))
                return false;

            // Пересчитываем урон и фактор HP уже ПОСЛЕ списания 20% Max HP (выстрел сразу получает новый бонус!)
            float missing01 = ExsanguinePlayer.GetMissingHpFactor(player);
            bool lethal = ExsanguinePlayer.IsAtLethalThreshold(player, cfg);
            int instantDmg = Math.Max(1, (int)MathF.Round(player.GetWeaponDamage(Item) * cfg.RmbDamageMult));
            Vector2 muzzle = anchor + aimDir * 30f;

            Projectile.NewProjectile(
                source,
                muzzle,
                aimDir * (cfg.BoltSpeed * (1.04f + 0.12f * missing01)),
                ModContent.ProjectileType<ExsanguineBloodBolt>(),
                instantDmg,
                knockback * (1.15f + 0.55f * missing01),
                player.whoAmI,
                ai0: missing01,
                ai1: lethal ? 1f : 0f,
                ai2: Type
            );

            if (!player.mount.Active)
            {
                Vector2 kick = -aimDir * (2.2f + 2.8f * missing01);
                if (player.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
                player.velocity += kick;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.25f, Volume = 0.92f }, muzzle);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.15f, Volume = 0.85f }, muzzle);
                EffectDrawing.SpawnExsanguineMuzzle(muzzle, aimDir.ToRotation(), missing01);
                WeaponScreenEffectSystem.AddCameraPunch(player, muzzle, -aimDir, 4.8f + 5.2f * missing01, 10f, 8, 1350f, "ExsanguineRmb", Item, Profile.ScreenEffectScale);
            }
            return false;
        }

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<ExsanguineHoldout>(),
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
        // Mid Pre-Hardmode (Post-EoW / BoC, Pre-Skeletron) — самый пустой участок до Moon Lord!
        CreateRecipe()
            .AddIngredient(ItemID.DemoniteBar, 14)
            .AddIngredient(ItemID.ShadowScale, 12)
            .AddIngredient(ItemID.LifeCrystal, 2)
            .AddIngredient(ItemID.Obsidian, 15)
            .AddTile(TileID.Anvils)
            .Register();

        CreateRecipe()
            .AddIngredient(ItemID.CrimtaneBar, 14)
            .AddIngredient(ItemID.TissueSample, 12)
            .AddIngredient(ItemID.LifeCrystal, 2)
            .AddIngredient(ItemID.Obsidian, 15)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
