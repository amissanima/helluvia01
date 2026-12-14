#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed record UnfetteredCraftProfile(
    int SwapCooldownTicks = 72,              // 1.2 сек КД на эхо-плетение при смене оружия
    int BuffDurationTicks = 150,           // 2.5 сек баффа скорости атаки и экономии ресурсов
    float EchoDamageRatio = 0.55f,         // 55% урона удара для эхо-снаряда прошлого оружия
    float AttackSpeedBonus = 0.16f,        // +16% скорости атаки после свапа
    float AmmoSaveChance = 0.20f,          // 20% экономии патронов
    float ManaCostReduction = 0.20f,       // 20% экономии маны
    float DefensePenaltyRatio = 0.12f,     // -12% защиты после свапа
    int DefensePenaltyTicks = 120,         // 2.0 сек уязвимости после переплетения
    float WildSpreadChance = 0.20f,        // 20% снарядов получают дикий разброс
    float WildSpreadRadians = 0.122f       // ±7° отклонения
);

public sealed class RiteOfUnfetteredCraftPerk : PerkDefinition
{
    public static readonly UnfetteredCraftProfile DefaultProfile = new();

    public override string DisplayName => "Rite of Unfettered Craft";
    public override PerkRarity Rarity => PerkRarity.Ascendant;
    public override int MaxStacks => 1;

    public override string FlavorQuote =>
        "\"True artisans do not wait for the mountain's sanctuary to reweave the spell-thread mid-cast.\"";

    public override IReadOnlyList<string> BoonLines =>
    [
        "Switching weapons in combat weaves a spell-chain: your previous weapon's projectile echoes alongside your first strike for 55% hit damage (1.2s cooldown).",
        "Weapon swaps grant +16% attack speed and +20% ammo and mana conservation for 2.5 seconds."
    ];

    public override IReadOnlyList<string> TollLines =>
    [
        "Rewriting the weave outside a sanctuary destabilizes your guard (-12% defense for 2s after swapping) and adds ±7° wild spread to 20% of projectiles."
    ];

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
            return;

        ScreenPostProcessSystem.RequestFocusWarp(
            player.MountedCenter,
            strength: 0.36f,
            powerScale: 0.14f,
            maxRadius: 0.28f,
            chroma: 0.22f
        );
    }

    public override void PostUpdateEquips(Player player, int stacks)
    {
        if (stacks <= 0 || !player.TryGetModPlayer(out UnfetteredCraftPlayer up))
            return;

        UnfetteredCraftProfile cfg = DefaultProfile;
        if (up.BuffTicks > 0)
        {
            player.GetAttackSpeed(DamageClass.Generic) += cfg.AttackSpeedBonus;
            player.manaCost = Math.Max(0.1f, player.manaCost - cfg.ManaCostReduction);
        }

        if (up.DefensePenaltyTicks > 0)
            player.statDefense *= Math.Max(0.25f, 1f - cfg.DefensePenaltyRatio);
    }

    public override float ModifyUseTimeMultiplier(Player player, Item item, int stacks)
    {
        if (stacks <= 0 || !player.TryGetModPlayer(out UnfetteredCraftPlayer up) || up.BuffTicks <= 0)
            return 1f;

        return 1f / (1f + DefaultProfile.AttackSpeedBonus);
    }
}

public sealed class UnfetteredCraftPlayer : ModPlayer
{
    private int _lastHeldType;
    private int _previousWeaponProj;
    private float _previousWeaponShootSpeed;
    private bool _echoArmed;

    public int SwapCooldownTicks { get; private set; }
    public int BuffTicks { get; private set; }
    public int DefensePenaltyTicks { get; private set; }
    public int SwapFlashTicks { get; private set; }

    public bool HasPerk =>
        Player.TryGetModPlayer(out PerkPlayer pp) && pp.GetStacks(nameof(RiteOfUnfetteredCraftPerk)) > 0;

    public override void OnEnterWorld()
    {
        _lastHeldType = 0;
        _previousWeaponProj = 0;
        _echoArmed = false;
        SwapCooldownTicks = 0;
        BuffTicks = 0;
        DefensePenaltyTicks = 0;
        SwapFlashTicks = 0;
    }

    public override void PostUpdate()
    {
        if (SwapCooldownTicks > 0) SwapCooldownTicks--;
        if (BuffTicks > 0) BuffTicks--;
        if (DefensePenaltyTicks > 0) DefensePenaltyTicks--;
        if (SwapFlashTicks > 0) SwapFlashTicks--;

        if (!HasPerk || Player.dead || !Player.active)
        {
            _echoArmed = false;
            return;
        }

        Item held = Player.HeldItem;
        if (held == null || held.IsAir || held.damage <= 0)
            return;

        if (_lastHeldType != 0 && _lastHeldType != held.type && SwapCooldownTicks <= 0)
        {
            Item prevItem = ContentSamples.ItemsByType.TryGetValue(_lastHeldType, out Item? sample) ? sample : held;
            _previousWeaponProj = prevItem.shoot > ProjectileID.None ? prevItem.shoot : ProjectileID.None;
            _previousWeaponShootSpeed = Math.Max(10f, prevItem.shootSpeed);
            _echoArmed = true;

            UnfetteredCraftProfile cfg = RiteOfUnfetteredCraftPerk.DefaultProfile;
            SwapCooldownTicks = cfg.SwapCooldownTicks;
            BuffTicks = cfg.BuffDurationTicks;
            DefensePenaltyTicks = cfg.DefensePenaltyTicks;
            SwapFlashTicks = 24;

            if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
            {
                SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.35f, Volume = 0.65f }, Player.MountedCenter);
                ParticleSystem.SpawnBurst(ParticlePresets.SolarSpark, Player.MountedCenter, 8, 3f, 7f);
            }
        }

        _lastHeldType = held.type;
    }

    public override bool CanConsumeAmmo(Item weapon, Item ammo)
    {
        if (HasPerk && BuffTicks > 0 && Main.rand.NextFloat() < RiteOfUnfetteredCraftPerk.DefaultProfile.AmmoSaveChance)
            return false;

        return true;
    }

    public override void ModifyShootStats(Item item, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
    {
        if (!HasPerk || item.damage <= 0)
            return;

        UnfetteredCraftProfile cfg = RiteOfUnfetteredCraftPerk.DefaultProfile;
        if (Main.rand.NextFloat() < cfg.WildSpreadChance)
        {
            float jitter = Main.rand.NextFloat(-cfg.WildSpreadRadians, cfg.WildSpreadRadians);
            velocity = velocity.RotatedBy(jitter);
        }
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        TryFireWeaveEcho(target, hit.SourceDamage);
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (proj.ModProjectile is UnfetteredCraftEchoBolt)
            return;

        TryFireWeaveEcho(target, hit.SourceDamage);
    }

    private void TryFireWeaveEcho(NPC target, int sourceDamage)
    {
        if (!_echoArmed || sourceDamage <= 0 || Player.whoAmI != Main.myPlayer)
            return;

        _echoArmed = false;
        int echoDamage = Math.Max(1, (int)MathF.Round(sourceDamage * RiteOfUnfetteredCraftPerk.DefaultProfile.EchoDamageRatio));
        Vector2 toTarget = (target.Center - Player.MountedCenter).SafeNormalize(new Vector2(Player.direction, 0f));

        int projType = _previousWeaponProj > ProjectileID.None
            ? _previousWeaponProj
            : ModContent.ProjectileType<UnfetteredCraftEchoBolt>();

        // Безопасно исключаем held-прожектайлы при эхо-выстреле
        Projectile sample = ContentSamples.ProjectilesByType.TryGetValue(projType, out Projectile? pSample) ? pSample : null!;
        if (sample != null && (sample.aiStyle is ProjAIStyleID.HeldProjectile or ProjAIStyleID.Spear or ProjAIStyleID.ShortSword or ProjAIStyleID.Whip or ProjAIStyleID.Yoyo))
            projType = ModContent.ProjectileType<UnfetteredCraftEchoBolt>();

        int idx = Projectile.NewProjectile(
            Player.GetSource_Misc("helluvia01:UnfetteredCraftEcho"),
            Player.MountedCenter,
            toTarget * Math.Max(14f, _previousWeaponShootSpeed),
            projType,
            echoDamage,
            2.5f,
            Player.whoAmI
        );

        if (idx >= 0 && idx < Main.maxProjectiles)
        {
            Projectile spawned = Main.projectile[idx];
            spawned.friendly = true;
            spawned.hostile = false;
            spawned.usesLocalNPCImmunity = true;
            spawned.localNPCHitCooldown = 15;
        }
    }
}

public sealed class UnfetteredCraftEchoBolt : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.penetrate = 2;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 65;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 15;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        NPC? nearest = null;
        float bestSq = 480f * 480f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.lifeMax <= 5)
                continue;

            float dSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                nearest = npc;
            }
        }

        if (nearest != null)
        {
            Vector2 desired = (nearest.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * Projectile.velocity.Length();
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.11f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D needle = EffectDrawing.ElongatedNeedleRay;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Vector2 origin = new(needle.Width * 0.5f, needle.Height * 0.5f);
        float rot = Projectile.rotation;

        Main.EntitySpriteDraw(needle, pos, null, EffectDrawing.Emission(new Color(255, 195, 65), 0.85f),
            rot, origin, new Vector2(46f / needle.Width, 10f / needle.Height), SpriteEffects.None, 0f);
        Main.EntitySpriteDraw(needle, pos, null, EffectDrawing.Emission(new Color(145, 235, 255), 0.95f),
            rot, origin, new Vector2(34f / needle.Width, 4.5f / needle.Height), SpriteEffects.None, 0f);
        return false;
    }
}

public sealed class UnfetteredCraftVisualSystem : ModSystem, ICinematicScenePass
{
    public int Priority => 22;

    public bool IsActive =>
        !Main.dedServ && !Main.gameMenu &&
        Main.LocalPlayer is { active: true, dead: false } lp &&
        lp.TryGetModPlayer(out UnfetteredCraftPlayer up) &&
        up.HasPerk && up.SwapFlashTicks > 0;

    public override void Load()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.RegisterScenePass(this);
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.UnregisterScenePass(this);
    }

    public override void PostDrawTiles()
    {
        if (!IsActive || ScreenPostProcessSystem.IsPostProcessingActive)
            return;

        DrawSwapRing(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (IsActive)
            DrawSwapRing(sb, targetTransform);
    }

    private static void DrawSwapRing(SpriteBatch sb, Matrix transform)
    {
        Player lp = Main.LocalPlayer;
        UnfetteredCraftPlayer up = lp.GetModPlayer<UnfetteredCraftPlayer>();
        float t = up.SwapFlashTicks / 24f;
        Vector2 screenPos = lp.MountedCenter - Main.screenPosition;

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);

        Texture2D ring = EffectDrawing.SeraphicRuneRing;
        float diam = MathHelper.Lerp(118f, 54f, t);
        sb.Draw(ring, screenPos, null, EffectDrawing.Emission(new Color(255, 205, 75), 0.85f * t),
            Main.GlobalTimeWrappedHourly * 3.5f, ring.Size() * 0.5f, diam / ring.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawSapphireRays(
            sb, screenPos, diameterPx: 96f * t, rotation: -Main.GlobalTimeWrappedHourly * 4f,
            outerColor: new Color(40, 18, 6), innerColor: new Color(255, 205, 75), coreColor: new Color(165, 242, 255),
            intensity: 0.95f * t, rayDensity: 1.2f, coreRadius: 0.14f, transformMatrix: transform
        );

        sb.End();
    }
}