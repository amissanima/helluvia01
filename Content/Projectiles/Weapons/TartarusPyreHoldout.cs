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
/// Зарядка пентаграмм лука Tartarus Pyre:
/// - ЛКМ (ai0 == 0): 0.4 сек (24 тика) зарядка одной огненной пентаграммы -> извержение столба багрового пламени со дна экрана +500px!
/// - ПКМ (ai0 == 1): 0.9 сек (54 тика) зарядка двойной пентаграммы (большой + поменьше) -> моментальный пламя-лазер с меткой!
/// </summary>
public sealed class TartarusPyreHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.TartarusPyre.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _seed;

    private bool IsRmbLaser => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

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
        TartarusPyreProfile cfg = prof?.TartarusPyre ?? new TartarusPyreProfile();
        int requiredCharge = BowChargeSpeedSystem.ResolveChargeTicks(owner, IsRmbLaser ? cfg.LaserChargeTicks : cfg.PillarChargeTicks, prof, isRmb: IsRmbLaser);

        if (_ticks == 0)
        {
            _seed = Projectile.identity * 17.3f + 2.1f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item20 with { Pitch = IsRmbLaser ? -0.35f : 0.05f, Volume = 0.65f }, owner.Center);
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
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * owner.direction);

        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Projectile.Center = playerAnchor + aimDir * 14f;
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (!_fired)
        {
            _ticks++;

            if (!Main.dedServ && _ticks % 3 == 0)
            {
                Vector2 pentaCenter = Projectile.Center + aimDir * 26f;
                Vector2 off = Main.rand.NextVector2CircularEdge(48f, 48f);
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.TartarusEmberParticle : EffectDrawing.UmbralDarkWispParticle,
                    pentaCenter + off,
                    -off * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.70f, 1.25f),
                    lifetimeOverride: 10
                );
            }

            if (_ticks >= requiredCharge)
            {
                _fired = true;
                _recoveryTicks = IsRmbLaser ? 14 : 6;
                FireWeapon(owner, cfg);
            }
        }
        else
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
                Projectile.Kill();
        }
    }

    private void FireWeapon(Player owner, TartarusPyreProfile cfg)
    {
        if (!Main.dedServ)
        {
            Vector2 fwd = _aimAngle.ToRotationVector2();
            Vector2 pentaWorld = Projectile.Center + fwd * 28f;
            EffectDrawing.SpawnTartarusPentagramRelease(pentaWorld, _aimAngle, IsRmbLaser);
        }

        if (owner.whoAmI != Main.myPlayer)
            return;

        if (IsRmbLaser)
        {
            Vector2 dir = _aimAngle.ToRotationVector2();
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                Projectile.Center + dir * 24f,
                dir,
                ModContent.ProjectileType<TartarusFlameLaser>(),
                Projectile.damage,
                Projectile.knockBack,
                owner.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }
        else
        {
            Vector2 cursor = Main.MouseWorld;
            // Самый низ экрана + 500px!
            float bottomWorldY = MathF.Max(
                Main.screenPosition.Y + Main.screenHeight + cfg.PillarBelowScreenPx,
                cursor.Y + cfg.PillarBelowScreenPx + 120f
            );

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                cursor,
                Vector2.Zero,
                ModContent.ProjectileType<TartarusFlamePillar>(),
                Projectile.damage,
                Projectile.knockBack,
                owner.whoAmI,
                ai0: bottomWorldY,
                ai1: cursor.Y,
                ai2: SourceItemType
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        TartarusPyreProfile cfg = prof?.TartarusPyre ?? new TartarusPyreProfile();
        Texture2D bowTex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.39f;
        Vector2 origin = bowTex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(bowTex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 11f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            int req = BowChargeSpeedSystem.ResolveChargeTicks(owner, IsRmbLaser ? cfg.LaserChargeTicks : cfg.PillarChargeTicks, prof, isRmb: IsRmbLaser);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, req), 0f, 1f);
            EffectDrawing.DrawTartarusPentagramCharge(
                Main.spriteBatch,
                Projectile.Center,
                _aimAngle,
                c01,
                isDoublePentagramRmb: IsRmbLaser,
                seed: _seed,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );
        }

        return false;
    }
}
