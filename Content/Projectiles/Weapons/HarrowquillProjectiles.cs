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
/// Проклятая игла-стрела лука Harrowquill:
/// - При попадании во врага или стену (тайл) остаётся торчать на ~3.0 сек (180 тиков)!
/// - ПКМ на луке мгновенно взрывает все существующие стрелы, нанося 50% от обычного выстрела по области 150px!
/// </summary>
public sealed class HarrowquillQuillArrow : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 10;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private bool _stuck;
    private int _stuckNpcIndex = -1;
    private Vector2 _stuckOffset;
    private float _stuckStartNpcRot;
    private float _stuckRot;
    private int _stuckAge;
    private int _baseDamage;
    private bool _init;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.arrow = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 90;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
    }

    public override bool? CanDamage() => !_stuck;

    public void DetonateByRmb(Player owner, HarrowquillProfile cfg)
    {
        Vector2 epic = Projectile.Center;
        float radius = cfg.DetonateRadiusPx; // 150px!
        float rSq = radius * radius;

        if (owner.whoAmI == Main.myPlayer && owner.active)
        {
            int blastDmg = Math.Max(1, (int)MathF.Round(Math.Max(_baseDamage, Projectile.damage) * cfg.DetonateDamageRatio)); // 50%!
            int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                Vector2 closest = Vector2.Clamp(epic, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epic, closest) > rSq)
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= epic.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, blastDmg, Projectile.knockBack * 0.85f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());
            }
        }

        if (!Main.dedServ)
            EffectDrawing.SpawnHarrowquillDetonation(epic, radius);

        Projectile.Kill();
    }

    public override void AI()
    {
        if (!_init)
        {
            _init = true;
            _baseDamage = Math.Max(1, Projectile.damage);
        }

        if (!_stuck)
        {
            if (Projectile.velocity.LengthSquared() > 0.5f)
            {
                _stuckRot = Projectile.velocity.ToRotation();
                Projectile.rotation = _stuckRot;
            }

            int keep = Math.Min(_trailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _trail[i] = _trail[i - 1];
            _trail[0] = Projectile.Center;
            _trailCount = keep + 1;

            if (!Main.dedServ)
                Lighting.AddLight(Projectile.Center, new Vector3(0.85f, 0.14f, 0.30f));
            return;
        }

        _stuckAge++;
        Projectile.velocity = Vector2.Zero;

        if (_stuckNpcIndex >= 0)
        {
            if (_stuckNpcIndex >= Main.maxNPCs || !Main.npc[_stuckNpcIndex].active || Main.npc[_stuckNpcIndex].life <= 0)
            {
                Projectile.Kill();
                return;
            }
            NPC host = Main.npc[_stuckNpcIndex];
            float dRot = host.rotation - _stuckStartNpcRot;
            Projectile.Center = host.Center + _stuckOffset.RotatedBy(dRot);
            Projectile.rotation = _stuckRot + dRot;
        }
        else
        {
            Projectile.rotation = _stuckRot;
        }

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.65f, 0.10f, 0.24f));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (_stuck) return;
        HarrowquillProfile cfg = Profile?.Harrowquill ?? new HarrowquillProfile();
        _stuck = true;
        _stuckNpcIndex = target.whoAmI;
        _stuckStartNpcRot = target.rotation;
        Vector2 rel = Projectile.Center - target.Center;
        float maxOff = MathF.Min(target.width, target.height) * 0.44f;
        if (rel.Length() > maxOff && rel.LengthSquared() > 1f)
            rel = Vector2.Normalize(rel) * maxOff;
        _stuckOffset = rel;
        _stuckRot = Projectile.rotation;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.extraUpdates = 0;
        Projectile.timeLeft = Math.Max(60, cfg.EmbedDurationTicks); // ~3.0 сек!
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_stuck) return false;
        HarrowquillProfile cfg = Profile?.Harrowquill ?? new HarrowquillProfile();
        _stuck = true;
        _stuckNpcIndex = -1;
        _stuckRot = oldVelocity.SafeNormalize(Vector2.UnitX).ToRotation();
        Projectile.Center += _stuckRot.ToRotationVector2() * 6f;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.extraUpdates = 0;
        Projectile.timeLeft = Math.Max(60, cfg.EmbedDurationTicks); // ~3.0 сек!
        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Dig with { Pitch = 0.25f, Volume = 0.45f }, Projectile.Center);
        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float pulse = _stuck ? (0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 14f + Projectile.identity)) : 0f;
        EffectDrawing.DrawHarrowquillArrow(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _stuck,
            pulse,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// ЛКМ-холдаут лука Harrowquill: 0.6 сек зарядка -> веер из 5 проклятых стрел!
/// </summary>
public sealed class HarrowquillHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Harrowquill.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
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
        HarrowquillProfile cfg = prof?.Harrowquill ?? new HarrowquillProfile();

        if (_ticks == 0)
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();

        if (!_fired && owner.whoAmI == Main.myPlayer)
        {
            Vector2 toCursor = Main.MouseWorld - CustomBowWeapon.GetPlayerVisualAnchor(owner);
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

        Projectile.Center = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 14f;
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_fired)
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
                Projectile.Kill();
            return;
        }

        _ticks++;
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbChargeTicks, prof, isRmb: false);
        if (_ticks >= reqTicks)
        {
            Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 24f;
            if (owner.whoAmI == Main.myPlayer)
            {
                int count = Math.Max(3, cfg.FanArrowCount);
                int arrowType = ModContent.ProjectileType<HarrowquillQuillArrow>();
                for (int i = 0; i < count; i++)
                {
                    float frac = count > 1 ? (i / (float)(count - 1) - 0.5f) : 0f;
                    float a = _aimAngle + frac * cfg.FanTotalSpreadRad;
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        muzzle,
                        a.ToRotationVector2() * cfg.ArrowSpeed,
                        arrowType,
                        Projectile.damage,
                        Projectile.knockBack,
                        owner.whoAmI,
                        ai0: 0f,
                        ai1: 0f,
                        ai2: SourceItemType
                    );
                }
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.10f, Volume = 0.90f }, muzzle);
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.25f, Volume = 0.60f }, muzzle);
                EffectDrawing.SpawnHarrowquillFanMuzzle(muzzle, _aimAngle);
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 3.8f, 9f, 6, 950f, "HarrowFan", owner.HeldItem, prof?.ScreenEffectScale ?? 0.92f);
            }

            _fired = true;
            _recoveryTicks = 6;
            return;
        }

        bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;
        if (!lmbHeld)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        HarrowquillProfile cfg = prof?.Harrowquill ?? new HarrowquillProfile();
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.39f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.86f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 11f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbChargeTicks, prof, isRmb: false);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            EffectDrawing.DrawHarrowquillChargeVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01);
        }

        return false;
    }
}
