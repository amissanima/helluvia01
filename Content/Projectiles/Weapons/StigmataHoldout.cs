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
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Холдаут ЛКМ арбалета Stigmata:
/// - Без Blood Choir: натяжение 0.72 сек (с учётом Attack Speed через BowChargeSpeedSystem);
/// - Под баффом Blood Choir: ПОЛНОСТЬЮ убирает зарядку — стреляет мгновенно, а интервал между выстрелами
///   напрямую масштабируется от скорострельности игрока (включая +25% скорострельности от Blood Choir)!
/// </summary>
public sealed class StigmataHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Stigmata.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _recoilVisual;
    private float _seed;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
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
        StigmataProfile cfg = prof?.Stigmata ?? new StigmataProfile();
        bool bloodChoir = owner.TryGetModPlayer(out StigmataPlayer sp) && sp.IsBloodChoirActive;

        if (_ticks == 0 && !_fired)
        {
            _seed = Projectile.identity * 21.7f + 2.9f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!bloodChoir && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Unlock with { Pitch = -0.25f, Volume = 0.65f }, owner.Center);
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

        // Под баффом Blood Choir — мгновенный выстрел БЕЗ зарядки, интервал зависит напрямую от Attack Speed!
        if (bloodChoir)
        {
            FireStigmataNail(owner, cfg, prof);
            _fired = true;
            float effAtkSpeed = MathF.Max(0.45f, BowChargeSpeedSystem.GetEffectiveAttackSpeed(owner, prof, owner.HeldItem));
            int baseUseTicks = prof?.UseTicks ?? 22;
            _recoveryTicks = Math.Max(3, (int)MathF.Round(baseUseTicks / effAtkSpeed) - 2);
            return;
        }

        int drawTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
        bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;
        _ticks++;

        if (!Main.dedServ && _ticks % 16 == 0 && _ticks < drawTicks)
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.25f + 0.45f * (_ticks / (float)drawTicks), Volume = 0.55f }, Projectile.Center);

        if (_ticks >= drawTicks)
        {
            FireStigmataNail(owner, cfg, prof);
            _fired = true;
            _recoveryTicks = 8;
            return;
        }

        if (!lmbHeld)
            Projectile.Kill();
    }

    private void FireStigmataNail(Player owner, StigmataProfile cfg, BowWeaponProfile? prof)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Vector2 muzzle = playerAnchor + aimDir * (prof?.MuzzleForwardOffset ?? 30f);

        int finalDamage = Projectile.damage;
        float finalKb = Projectile.knockBack;

        if (owner.whoAmI == Main.myPlayer)
        {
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

            Vector2 targetWorld = Main.MouseWorld;
            if (Vector2.DistanceSquared(muzzle, targetWorld) < 36f * 36f)
                targetWorld = muzzle + aimDir * 64f;

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                aimDir * cfg.NailSpeed,
                ModContent.ProjectileType<StigmataNailProjectile>(),
                finalDamage,
                finalKb,
                owner.whoAmI,
                ai0: targetWorld.X,
                ai1: targetWorld.Y,
                ai2: SourceItemType
            );
        }

        _recoilVisual = 11f;

        if (!owner.mount.Active)
        {
            Vector2 kick = -aimDir * 2.15f;
            if (owner.velocity.Y == 0f && kick.Y > 0f)
                kick.Y = 0f;
            owner.velocity += kick;
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.40f, Volume = 0.92f }, muzzle);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.15f, Volume = 0.72f }, muzzle);

            EffectDrawing.SpawnParallaxNeedleWave(
                muzzle, count: 16, minSpeed: 9f, maxSpeed: 28f,
                glowColor: new Color(235, 20, 54), coreColor: new Color(255, 238, 224),
                drag: 0.89f, minLife: 8, maxLife: 16, lengthScale: 0.95f,
                coneAngle: _aimAngle + MathHelper.Pi, coneSpread: 1.0f
            );

            if (owner.whoAmI == Main.myPlayer)
            {
                float sScale = prof?.ScreenEffectScale ?? 1f;
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 4.2f, 10f, 7, 1000f, "StigmataNailFire", owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        StigmataProfile cfg = prof?.Stigmata ?? new StigmataProfile();
        bool bloodChoir = owner.TryGetModPlayer(out StigmataPlayer sp) && sp.IsBloodChoirActive;
        int drawTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);

        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired && !bloodChoir)
        {
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, drawTicks), 0f, 1f);
            int embedded = StigmataNailProjectile.CountOwnerEmbeddedNails(owner.whoAmI);
            EffectDrawing.DrawStigmataDrawCharge(
                Main.spriteBatch,
                Projectile.Center,
                _aimAngle,
                c01,
                bloodChoir,
                embedded,
                cfg.MaxActiveNails,
                _seed
            );
        }

        return false;
    }
}
