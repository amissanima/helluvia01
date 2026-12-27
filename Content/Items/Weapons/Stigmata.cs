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
/// Stigmata — Mid-Game (Post-Mech / Pre-Plantera) оккультный арбалет 4-го уровня коррапта (AlignmentPhase.Anathema).
/// - Blood Choir (бафф за ПКМ) полностью убирает зарядку арбалета, позволяет скорострельности напрямую влиять на скорость стрельбы и даёт +25% скорострельности!
/// - Взрыв ПКМ наносит ×2 базового урона + 25% за каждого моба внутри площади!
/// </summary>
public sealed class Stigmata : CustomCrossbowWeapon, ICorruptionGatedItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Stigmata";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Weapons/Stigmata_Glow";
    public const string ExcommunicationCooldownKey = "Stigmata_Excommunication";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    // 4-й уровень коррапта: Anathema (-100 .. -95)!
    public AlignmentPhase RequiredCorruptionPhase => AlignmentPhase.Anathema;

    public string DevourDeathReason(Player player) =>
        $"{player.name} was bound in iron chains and crucified by Stigmata.";

    public void OnDevourPlayer(Player player)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = GetPlayerVisualAnchor(player);
        EffectDrawing.SpawnStigmataNailCrossExecution(pos, 0f);
        EffectDrawing.SpawnParallaxNeedleWave(pos, 32, 10f, 34f, new Color(235, 20, 54), new Color(7, 1, 4), 0.90f, 12, 24, 1.55f);
        WeaponScreenEffectSystem.TriggerFisheye(player, pos, -0.45f, 0.85f, 0.14f, Item, Profile.ScreenEffectScale);
    }

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<StigmataHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            StigmataProfile cfg = Profile.Stigmata ?? new StigmataProfile();
            if (!player.GetModPlayer<OccultCooldownPlayer>().IsReady(cfg.ExcommunicationCooldownKey))
                return false;
            if (player.ownedProjectileCounts[ModContent.ProjectileType<StigmataExcommunication>()] > 0)
                return false;
            if (StigmataNailProjectile.CountOwnerEmbeddedNails(player.whoAmI) <= 0)
                return false;

            Item.useAmmo = AmmoID.None;
        }
        else
        {
            Item.useAmmo = Profile.ResolveAmmoType();
        }

        return base.CanUseItem(player);
    }

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        ItemSize = new Point(212, 140),
        Scale = 0.40f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.StigmataBloodHeart,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady with
        {
            SubtleAuraBloom = true,
            GlowPulseIntensity = 1.0f
        },

        Damage = 96,
        Crit = 16,
        Knockback = 6.2f,
        UseTicks = 22,
        AutoReuse = true,
        Rarity = ItemRarityID.LightPurple,
        Value = Item.sellPrice(gold: 12),

        ShootSpeed = 30f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 15,
        MuzzleForwardOffset = 30f,
        HoldoutOffset = new Vector2(-9f, 2f),

        PrimaryColor = new Color(235, 20, 54),
        DarkColor = new Color(7, 1, 4),
        AccentColor = new Color(230, 180, 90),
        CoreColor = new Color(255, 242, 226),
        BladeLight = new Vector3(1.10f, 0.16f, 0.28f),

        Stigmata = new StigmataProfile(
            LmbDrawTicks: 43,
            NailSpeed: 30f,
            MaxActiveNails: 4,
            NailEmbedDurationTicks: 540,
            MaxChainLinkDistancePx: 420f,
            ChainTouchTickInterval: 14,
            ChainTouchDamageMult: 0.34f,
            ChainEchoDamageMult: 0.30f,
            LinkedDamageShareRatio: 0.30f,
            LinkedIncomingDamageReduction: 0.08f,
            LinkedOwnerMoveSpeedPerTarget: 0.08f,
            LinkedOwnerDamagePerTarget: 0.04f,
            LinkedDeathSoulMaxHpRatio: 0.25f,
            ExcommunicationCooldownKey: ExcommunicationCooldownKey,
            ExcommunicationReadyLabel: "EXCOMMUNICATION",
            ExcommunicationCooldownTicks: 480,
            ExcommunicationNailSlashMult: 3.30f,
            ExcommunicationChainSnapMult: 1.15f,
            FullCrucifixionFinaleMult: 5.70f,
            ExcommunicationBonusPerEnemyInside: 0.25f,
            FullCrucifixionFinaleRadiusPx: 380f,
            BloodChoirBaseDurationTicks: 240,
            BloodChoirBonusTicksPerEnemy: 120,
            BloodChoirAttackSpeedBonus: 0.25f,
            BloodChoirBaseDrawSpeedBonus: 0.12f,
            BloodChoirDrawSpeedPerEnemy: 0.03f,
            BloodChoirMoveSpeedBonus: 0.15f,
            BloodChoirOccultBonus: 0.22f,
            BloodChoirVulnerability: 0.12f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(235, 20, 54),
            DarkColor: new Color(10, 2, 6),
            HighlightColor: new Color(255, 238, 220),
            AuraColor: new Color(165, 12, 34),
            OutlineColor: new Color(6, 1, 4),
            WaveSpeed: 4.5f,
            BobAmplitude: 0.55f,
            EmberCount: 16,
            ShowDivider: true,
            DividerWidth: 475f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Occult Arbalest — Requires Crossbow Bolts & Anathema (Tier 4 Corruption)", new Color(255, 84, 106)),
                TooltipEntry.Bullet("Curses any [c/FFD89A:Crossbow Bolt] into a nail that pins into foes or locks in midair at your cursor ([c/FFF2A8:9s], max chain link [c/FF6878:420px])."),

                TooltipEntry.Ability(p =>
                {
                    int pinned = StigmataNailProjectile.CountOwnerEmbeddedNails(p.whoAmI);
                    int linked = p.TryGetModPlayer(out StigmataPlayer sp) ? sp.ActiveLinkedEnemyCount : 0;
                    string choir = sp != null && sp.IsBloodChoirActive
                        ? $" [c/FF6880:• Blood Choir {sp.BloodChoirRemainingTicks / 60f:0.0}s (INSTANT FIRE!)]"
                        : string.Empty;
                    return $"LMB — Drive Stigmata Nail [c/FFD89A:({pinned}/4 Nails • {linked} Linked)]{choir}";
                }, new Color(255, 108, 126)),
                TooltipEntry.Bullet("Linked foes [c/FF6878:share 30% damage], move slower, and deal [c/98FFB4:8% less damage] to you; gain [c/98FFB4:+8% move speed & +4% damage] per linked foe."),
                TooltipEntry.Bullet("When a linked foe dies, its [c/FFE69A:crimson soul] surges along the chains, dealing [c/FF5A72:25% of its max HP] to all other linked foes."),

                TooltipEntry.Ability(p =>
                {
                    int rem = p.GetModPlayer<OccultCooldownPlayer>().GetRemainingTicks(ExcommunicationCooldownKey);
                    int pinned = StigmataNailProjectile.CountOwnerEmbeddedNails(p.whoAmI);
                    string state = rem > 0
                        ? $"[c/FF768A:(Cooldown: {rem / 60f:0.0}s)]"
                        : (pinned >= 4 ? "[c/FFE69A:(4/4 FULL CRUCIFIXION READY!)]" : (pinned > 0 ? $"[c/D4E4FF:(Ready — {pinned} Nails)]" : "[c/9E8E92:(Pin a Nail First)]"));
                    return $"RMB — EXCOMMUNICATION {state}";
                }, new Color(238, 192, 104)),
                TooltipEntry.Bullet("Snaps all chains taut and detonates [c/FF5A72:devastating 2× cross-rifts & 4/4 Crit crucifixion], amplified by [c/FFE69A:+25% per foe inside the loop] ([c/FFF2A8:8s cooldown])."),
                TooltipEntry.Bullet("[c/FF6880:Blood Choir] (requires closed loop ≤420px with foes inside): [c/FFE69A:removes crossbow charge completely] (scales with Attack Speed!), grants [c/98FFB4:+25% attack speed], [c/98FFB4:+15% move speed], [c/98FFB4:+22% Occult dmg], [c/FF768A:+12% dmg taken]."),

                TooltipEntry.Quote(
                    "«Four nails enclose the altar. None bound within die alone.»"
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

        StigmataProfile cfg = Profile.Stigmata ?? new StigmataProfile();

        if (player.altFunctionUse == 2)
        {
            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
                player,
                Item,
                cfg.ExcommunicationCooldownTicks,
                cfg.ExcommunicationCooldownKey
            );
            player.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.ExcommunicationCooldownKey,
                resolvedCd,
                readyLabel: cfg.ExcommunicationReadyLabel,
                readyColor: new Color(255, 118, 134),
                readySound: SoundID.Item35 with { Pitch = -0.35f, Volume = 0.78f }
            );

            Projectile.NewProjectile(
                source,
                player.Center,
                Vector2.Zero,
                ModContent.ProjectileType<StigmataExcommunication>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: Type
            );
            return false;
        }

        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

        Projectile.NewProjectile(
            source,
            anchor,
            aimDir,
            ModContent.ProjectileType<StigmataHoldout>(),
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
            .AddIngredient(ItemID.SoulofFright, 8)
            .AddIngredient(ItemID.SoulofMight, 8)
            .AddIngredient(ItemID.SoulofSight, 8)
            .AddIngredient(ItemID.Chain, 12)
            .AddIngredient(ItemID.Bone, 20)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
