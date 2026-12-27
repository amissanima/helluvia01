#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Холдаут арбалета Gelspire:
/// - ЛКМ (ai0 == 0): 0.65 сек (39 тиков) натяжение -> списывает 1 болт -> упругий рикошетящий гель-болт;
/// - ПКМ (ai0 == 1): 0.45 сек (27 тиков) быстрый выстрел -> Гель-Призма (КД 8с)!
/// </summary>
public sealed class GelspireHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Gelspire.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _recoilVisual;

    private bool IsPrismShot => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.noItems || owner.CCed || owner.HeldItem.type != SourceItemType)
        {
            Projectile.Kill();
            return;
        }

        BowWeaponProfile? prof = Profile;
        GelspireProfile cfg = prof?.Gelspire ?? new GelspireProfile();
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, IsPrismShot ? cfg.PrismDrawTicks : cfg.LmbDrawTicks, prof, isRmb: IsPrismShot);

        if (_ticks == 0)
        {
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Unlock with { Pitch = IsPrismShot ? 0.35f : 0.05f, Volume = 0.52f }, owner.Center);
        }

        if (!_fired && owner.whoAmI == Main.myPlayer)
        {
            Vector2 anchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
            Vector2 toCursor = Main.MouseWorld - anchor;
            if (toCursor.LengthSquared() > 4f)
                _aimAngle = toCursor.ToRotation();
        }

        Vector2 aimDir = _aimAngle.ToRotationVector2();
        owner.ChangeDir(aimDir.X >= 0f ? 1 : -1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.itemRotation = MathF.Atan2(aimDir.Y * owner.direction, aimDir.X * owner.direction);

        float armRot = _aimAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * owner.direction);

        _recoilVisual *= 0.74f;
        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Projectile.Center = playerAnchor + aimDir * (14f - _recoilVisual);
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_fired)
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
                Projectile.Kill();
            return;
        }

        bool buttonHeld = owner.whoAmI == Main.myPlayer
            ? (IsPrismShot ? Main.mouseRight : (Main.mouseLeft || owner.channel))
            : owner.channel;

        _ticks++;
        if (_ticks >= reqTicks)
        {
            if (IsPrismShot)
                FirePrism(owner, cfg, prof);
            else
                FireElasticBolt(owner, cfg, prof);

            _fired = true;
            _recoveryTicks = 7;
            return;
        }

        if (!buttonHeld)
            Projectile.Kill();
    }

    private void FireElasticBolt(Player owner, GelspireProfile cfg, BowWeaponProfile? prof)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (prof?.MuzzleForwardOffset ?? 28f);

        if (owner.whoAmI == Main.myPlayer)
        {
            int finalDamage = Projectile.damage;
            float finalKb = Projectile.knockBack;

            CrossbowPlayer cbPlayer = owner.GetModPlayer<CrossbowPlayer>();
            bool foundAmmo;
            cbPlayer.AllowBoltConsumptionNow = true;
            try
            {
                foundAmmo = owner.PickAmmo(
                    owner.HeldItem,
                    out _,
                    out _,
                    out int pickedDamage,
                    out float pickedKb,
                    out _,
                    dontConsume: false
                );
                if (foundAmmo)
                {
                    finalDamage = Math.Max(1, pickedDamage);
                    finalKb = pickedKb;
                }
            }
            finally
            {
                cbPlayer.AllowBoltConsumptionNow = false;
            }

            if (!foundAmmo)
                return;

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                aimDir * cfg.BoltBaseSpeed,
                ModContent.ProjectileType<GelspireBoltProjectile>(),
                finalDamage,
                finalKb,
                owner.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        _recoilVisual = 8.5f;
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = 0.08f, Volume = 0.85f }, muzzle);
            SoundEngine.PlaySound(SoundID.Item56 with { Pitch = 0.15f, Volume = 0.45f }, muzzle);
            ParticleSystem.SpawnBurst(EffectDrawing.GelspireRubyGelParticle, muzzle, 5, 2.5f, 9f, 0.65f, 1.15f);
            if (owner.whoAmI == Main.myPlayer)
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 2.6f, 9f, 6, 800f, "GelspireLmb", owner.HeldItem, prof?.ScreenEffectScale ?? 1f);
        }
    }

    private void FirePrism(Player owner, GelspireProfile cfg, BowWeaponProfile? prof)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (prof?.MuzzleForwardOffset ?? 28f);

        if (owner.whoAmI == Main.myPlayer)
        {
            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
                owner,
                owner.HeldItem,
                cfg.PrismCooldownTicks,
                cfg.PrismCooldownKey
            );
            owner.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.PrismCooldownKey,
                resolvedCd,
                readyLabel: cfg.PrismReadyLabel,
                readyColor: new Color(214, 132, 255),
                readySound: SoundID.Item29 with { Pitch = 0.35f, Volume = 0.72f }
            );

            Vector2 targetWorld = Main.MouseWorld;
            if (Vector2.DistanceSquared(muzzle, targetWorld) < 36f * 36f)
                targetWorld = muzzle + aimDir * 72f;

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                aimDir * 22f,
                ModContent.ProjectileType<GelspirePrismProjectile>(),
                Math.Max(1, (int)MathF.Round(Projectile.damage * 0.60f)),
                Projectile.knockBack * 0.5f,
                owner.whoAmI,
                ai0: targetWorld.X,
                ai1: targetWorld.Y,
                ai2: SourceItemType
            );
        }

        _recoilVisual = 7f;
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item28 with { Pitch = 0.25f, Volume = 0.82f }, muzzle);
            ParticleSystem.SpawnBurst(EffectDrawing.GelspireVioletGelParticle, muzzle, 8, 3f, 11f, 0.7f, 1.3f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        GelspireProfile cfg = prof?.Gelspire ?? new GelspireProfile();
        int req = BowChargeSpeedSystem.ResolveChargeTicks(owner, IsPrismShot ? cfg.PrismDrawTicks : cfg.LmbDrawTicks, prof, isRmb: IsPrismShot);

        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.39f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.86f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 9f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, req), 0f, 1f);
            EffectDrawing.DrawGelspireDrawVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, IsPrismShot);
        }

        return false;
    }
}
