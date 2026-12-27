#nullable enable
using System;
using System.Collections.Generic;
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
/// Epitaph — Post-Mechs мрачный готический лук 4-го ранга коррапта (AlignmentPhase.Anathema), требующий ману и Wraithbone Arrow!
/// ПКМ (клик, ItemChargeSystem — 4 заряда, КД 1.0с, 80 маны): ставит идентичных тёмно-багровых клонов (до 4, дистанция между клонами <= 850px).
/// ПКМ (зажатие): сбрасывает всех клонов (КД 4 сек!).
/// ЛКМ (КД 2с; требует наведения курсора прямо на клона!): меняется местами с выбранным клоном с мощным двойным взрывом
/// и 1-секундной чёрно-багровой нитью, а все активные клоны стреляют неотвратимыми чёрными хоминг-кометами!
/// </summary>
public sealed class Epitaph : CustomBowWeapon, ICorruptionGatedItem, IRmbTapHoldHandler
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Epitaph";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Epitaph_Glow";
    public const string TeleportCooldownKey = "Epitaph_CloneSwap";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    private static uint _lastNoCloneWarnTick;
    private static uint _lastHoverWarnTick;

    // 4-й уровень коррапта: Anathema!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Anathema;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was torn apart between their own crimson shadows by Epitaph.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnEpitaphSwapExplosion(pos, 220f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.45f, 0.85f, 0.14f, Item, Profile.ScreenEffectScale);
    }

    public int RmbHoldRecallTicks => 26;
    public Color HoldRingColor => new(242, 24, 58);

    public bool HasRecallableEntities(Player player) =>
        player.ownedProjectileCounts[ModContent.ProjectileType<EpitaphCloneProjectile>()] > 0;

    public void OnRmbTap(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return;

        EpitaphProfile cfg = Profile.Epitaph ?? new EpitaphProfile();
        ItemChargesProfile? charges = Profile.Charges;
        if (charges == null)
            return;

        var chargePlayer = player.GetModPlayer<ItemChargePlayer>();
        if (!chargePlayer.CanUse(Item, charges))
            return;

        if (!player.CheckMana(cfg.RmbManaCost, pay: false))
            return;

        Vector2 placePos = ResolveClampedClonePosition(player, Main.MouseWorld, cfg.MaxCloneDistancePx);

        if (!chargePlayer.TryConsume(Item, charges))
            return;

        player.CheckMana(cfg.RmbManaCost, pay: true);
        player.manaRegenDelay = (int)player.maxRegenDelay;

        Projectile.NewProjectile(
            player.GetSource_ItemUse(Item),
            placePos,
            Vector2.Zero,
            ModContent.ProjectileType<EpitaphCloneProjectile>(),
            0,
            0f,
            player.whoAmI,
            ai0: 0f,
            ai1: 0f,
            ai2: Type
        );

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.15f, Volume = 0.85f }, placePos);
            EffectDrawing.SpawnEpitaphCloneSummon(placePos);
        }
    }

    public void OnRmbHoldRecall(Player player)
    {
        EpitaphProfile cfg = Profile.Epitaph ?? new EpitaphProfile();
        int cloneType = ModContent.ProjectileType<EpitaphCloneProjectile>();
        int removed = 0;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != player.whoAmI || p.type != cloneType)
                continue;

            if (!Main.dedServ)
                EffectDrawing.SpawnEpitaphCloneDismiss(p.Center);
            p.Kill();
            removed++;
        }

        if (removed <= 0)
            return;

        if (Profile.Charges is { } charges)
        {
            var cp = player.GetModPlayer<ItemChargePlayer>();
            cp.RefillAll(Item, charges);
            cp.SetCooldown(Item, charges, cfg.ResetCooldownTicks);
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.30f, Volume = 0.90f }, player.Center);
            if (player.whoAmI == Main.myPlayer)
                CombatText.NewText(player.Hitbox, new Color(255, 76, 98), $"Clones Reset ({cfg.ResetCooldownTicks / 60f:0.0}s CD)", dramatic: false);
        }
    }

    /// <summary>
    /// Гарантирует, что расстояние между любыми активными клонами НЕ превышает MaxCloneDistancePx (850px)!
    /// </summary>
    private static Vector2 ResolveClampedClonePosition(Player player, Vector2 desiredWorld, float maxDistPx)
    {
        int cloneType = ModContent.ProjectileType<EpitaphCloneProjectile>();
        var existing = new List<Vector2>(4);
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == player.whoAmI && p.type == cloneType)
                existing.Add(p.Center);
        }

        if (existing.Count == 0)
            return desiredWorld;

        Vector2 pos = desiredWorld;
        float limit = MathF.Max(80f, maxDistPx - 6f);
        for (int iter = 0; iter < 5; iter++)
        {
            for (int k = 0; k < existing.Count; k++)
            {
                Vector2 d = pos - existing[k];
                float lenSq = d.LengthSquared();
                if (lenSq > limit * limit && lenSq > 1f)
                    pos = existing[k] + d * (limit / MathF.Sqrt(lenSq));
            }
        }
        return pos;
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

        EpitaphProfile cfg = Profile.Epitaph ?? new EpitaphProfile();

        if (player.ownedProjectileCounts[ModContent.ProjectileType<EpitaphCloneProjectile>()] <= 0)
        {
            if (player.whoAmI == Main.myPlayer && !Main.dedServ && Main.GameUpdateCount - _lastNoCloneWarnTick >= 38)
            {
                _lastNoCloneWarnTick = Main.GameUpdateCount;
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.45f, Volume = 0.60f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(255, 76, 98), "Need Shadow Clones! (RMB)", dramatic: false);
            }
            return false;
        }

        // Требуется навестись курсором прямо на клона (внутри компактного хитбокса радиусом 19px)!
        if (player.whoAmI == Main.myPlayer && EpitaphCloneProjectile.FindHoveredClone(player.whoAmI, Main.MouseWorld, cfg.CloneHoverRadiusPx) == null)
        {
            if (!Main.dedServ && Main.GameUpdateCount - _lastHoverWarnTick >= 38)
            {
                _lastHoverWarnTick = Main.GameUpdateCount;
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.25f, Volume = 0.45f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(255, 132, 148), "Hover a Clone to Swap!", dramatic: false);
            }
            return false;
        }

        if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.TeleportCooldownKey))
            return false;

        if (!player.CheckMana(cfg.LmbManaCost, pay: false))
            return false;

        Item.useAmmo = Profile.ResolveAmmoType();
        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(88, 228),
        Scale = 0.39f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.EpitaphBloodClone,
        BowIdleStance = BowIdleStancePresets.LowCradle with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 1.0f
        },

        // Общий урон лука +100% (88 -> 176)!
        Damage = 176,
        Crit = 12,
        Knockback = 5.4f,
        UseTicks = 20,
        AutoReuse = true,
        UseSound = null,
        Rarity = ItemRarityID.Pink,
        Value = Item.sellPrice(gold: 11, silver: 50),

        ShootSpeed = 30f,
        CustomAmmoType = static () => ModContent.ItemType<WraithboneArrow>(),
        AmmoSaveChance = 20,
        MuzzleForwardOffset = 22f,
        HoldoutOffset = new Vector2(-8f, 0f),

        PrimaryColor = new Color(242, 16, 48),
        DarkColor = new Color(6, 0, 5),
        AccentColor = new Color(255, 92, 118),
        CoreColor = new Color(255, 224, 228),
        BladeLight = new Vector3(0.95f, 0.14f, 0.24f),

        Charges = new ItemChargesProfile(
            MaxCharges: 4,
            RechargeTicks: 5 * 60,
            UseCooldownTicks: 60, // КД 1.0 сек на постановку клона ПКМ!
            PoolKey: "Epitaph_ShadowClones",
            ReadyLabel: "Shadow Clone",
            ReadyColor: new Color(245, 38, 68),
            ReadySound: SoundID.Item103 with { Pitch = 0.25f, Volume = 0.60f }
        ),

        Epitaph = new EpitaphProfile(
            MaxClones: 4,
            MaxCloneDistancePx: 850f,
            LmbManaCost: 18,
            RmbManaCost: 80,
            CloneHoverRadiusPx: 19f,
            TeleportCooldownKey: TeleportCooldownKey,
            TeleportReadyLabel: "Shadow Swap",
            TeleportCooldownTicks: 120,
            ResetCooldownTicks: 240,
            CometSpeed: 30f,
            CometDamageMultiplier: 1.15f,
            SwapExplosionRadiusPx: 165f,
            SwapExplosionDamageMult: 0.95f,
            TetherDurationTicks: 60
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(242, 24, 54),
            DarkColor: new Color(8, 2, 6),
            HighlightColor: new Color(255, 218, 224),
            AuraColor: new Color(165, 14, 34),
            OutlineColor: new Color(4, 1, 4),
            WaveSpeed: 4.8f,
            BobAmplitude: 0.50f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 475f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Gothic Shadow-Clone Bow — Wraithbone Arrows & Mana • Anathema (Tier 4)", new Color(255, 86, 108)),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(TeleportCooldownKey);
                    int clones = p.ownedProjectileCounts[ModContent.ProjectileType<EpitaphCloneProjectile>()];
                    string state = clones <= 0
                        ? "[c/FF768A:(NEEDS CLONES!)]"
                        : (rem > 0 ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]" : "[c/98FFB4:(READY • Hover Clone • 18 Mana)]");
                    return $"LMB — Shadow Swap & Black Comet Volley {state}";
                }, new Color(255, 118, 134)),
                TooltipEntry.Bullet("[c/FFE69A:Hover your cursor directly over an active clone] and press LMB to swap places ([c/FFF2A8:2s cooldown]), detonating both ends and tearing a [c/FF526C:crimson-black rift thread]."),
                TooltipEntry.Bullet("Every swap causes [c/FFE69A:all active clones] to launch [c/FF526C:unavoidable homing black comets] at nearby foes (Boss priority)."),

                TooltipEntry.Ability(p =>
                {
                    int clones = p.ownedProjectileCounts[ModContent.ProjectileType<EpitaphCloneProjectile>()];
                    return $"RMB — Shadow Clones [c/FFE69A:({clones}/4 Active • Max 850px Spread)]";
                }, new Color(245, 68, 96)),
                TooltipEntry.Bullet("[c/FFE69A:Tap RMB (80 Mana • 1.0s CD)]: Places an identical darkened crimson clone at your cursor (uses charges, max 4 within [c/FFF2A8:850px] of each other)."),
                TooltipEntry.Bullet("[c/FFE69A:Hold RMB]: Dismisses all active clones and puts clones on a [c/FF8A98:4.0s reset cooldown]."),

                TooltipEntry.Quote(
                    "«Stand in four graves at once — aim for your shadow, and vanish before the blade falls.»"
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

        EpitaphProfile cfg = Profile.Epitaph ?? new EpitaphProfile();
        int cloneType = ModContent.ProjectileType<EpitaphCloneProjectile>();

        // Выбираем ТОЛЬКО клона, на которого наведён курсор (в пределах CloneHoverRadiusPx = 19px)!
        EpitaphCloneProjectile? targetClone = EpitaphCloneProjectile.FindHoveredClone(player.whoAmI, Main.MouseWorld, cfg.CloneHoverRadiusPx);
        if (targetClone == null)
            return false;

        var clones = new List<EpitaphCloneProjectile>(4);
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == player.whoAmI && p.type == cloneType && p.ModProjectile is EpitaphCloneProjectile cl)
                clones.Add(cl);
        }

        if (!player.CheckMana(cfg.LmbManaCost, pay: true))
            return false;
        player.manaRegenDelay = (int)player.maxRegenDelay;

        int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
            player,
            Item,
            cfg.TeleportCooldownTicks,
            cfg.TeleportCooldownKey
        );
        player.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
            cfg.TeleportCooldownKey,
            resolvedCd,
            readyLabel: cfg.TeleportReadyLabel,
            readyColor: new Color(255, 86, 108),
            readySound: SoundID.Item103 with { Pitch = 0.30f, Volume = 0.72f }
        );

        Vector2 departureWorld = player.Center;
        Vector2 arrivalWorld = targetClone.Projectile.Center;

        Vector2 cloneDest = departureWorld;
        float maxDist = MathF.Max(80f, cfg.MaxCloneDistancePx - 6f);
        for (int iter = 0; iter < 4; iter++)
        {
            for (int i = 0; i < clones.Count; i++)
            {
                if (clones[i] == targetClone) continue;
                Vector2 d = cloneDest - clones[i].Projectile.Center;
                float lenSq = d.LengthSquared();
                if (lenSq > maxDist * maxDist && lenSq > 1f)
                    cloneDest = clones[i].Projectile.Center + d * (maxDist / MathF.Sqrt(lenSq));
            }
        }

        player.RemoveAllGrapplingHooks();
        player.Center = arrivalWorld;
        player.fallStart = (int)(player.position.Y / 16f);
        player.SetImmuneTimeForAllTypes(16);
        targetClone.MoveToPositionAndPulse(cloneDest, player.direction);

        int blastDmg = Math.Max(1, (int)MathF.Round(damage * cfg.SwapExplosionDamageMult));
        DealSwapExplosionDamage(player, departureWorld, cfg.SwapExplosionRadiusPx, blastDmg, knockback);
        DealSwapExplosionDamage(player, arrivalWorld, cfg.SwapExplosionRadiusPx, blastDmg, knockback);

        int cometDmg = Math.Max(1, (int)MathF.Round(damage * cfg.CometDamageMultiplier));
        for (int i = 0; i < clones.Count; i++)
            clones[i].FireHomingBlackComet(player, cometDmg, knockback, cfg);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.20f, Volume = 0.96f }, arrivalWorld);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.15f, Volume = 0.85f }, departureWorld);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = 0.10f, Volume = 0.82f }, arrivalWorld);

            EffectDrawing.SpawnEpitaphSwapExplosion(departureWorld, cfg.SwapExplosionRadiusPx);
            EffectDrawing.SpawnEpitaphSwapExplosion(arrivalWorld, cfg.SwapExplosionRadiusPx);
            EffectDrawing.SpawnEpitaphSwapTether(departureWorld, arrivalWorld, cfg.TetherDurationTicks);

            float sScale = Profile.ScreenEffectScale;
            float swapAngle = (arrivalWorld - departureWorld).SafeNormalize(Vector2.UnitX).ToRotation();
            WeaponScreenEffectSystem.TriggerImpactFrame(player, arrivalWorld, ticks: 2, withDesaturate: false, item: Item, weaponBaseScale: sScale);
            WeaponScreenEffectSystem.TriggerFisheye(player, arrivalWorld, -0.34f, 0.85f, 0.16f, Item, sScale);
            WeaponScreenEffectSystem.TriggerPixelSort(player, arrivalWorld, 0.65f, swapAngle, 0.10f, 0.25f, 0.18f, Item, sScale);
            WeaponScreenEffectSystem.AddCameraPunch(player, arrivalWorld, swapAngle.ToRotationVector2(), 9.2f, 12f, 10, 1500f, "EpitaphSwap", Item, sScale);
        }

        return false;
    }

    private static void DealSwapExplosionDamage(Player owner, Vector2 epicenter, float radiusPx, int damage, float knockback)
    {
        float rSq = radiusPx * radiusPx;
        int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
            if (Vector2.DistanceSquared(epicenter, closest) > rSq)
                continue;

            bool crit = Main.rand.Next(100) < critChance;
            int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
            owner.ApplyDamageToNPC(npc, damage, knockback * 1.15f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());
        }
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.HallowedBar, 12)
            .AddIngredient(ItemID.SoulofFright, 6)
            .AddIngredient(ItemID.SoulofMight, 6)
            .AddIngredient(ItemID.SoulofSight, 6)
            .AddIngredient(ItemID.DarkShard, 2)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
