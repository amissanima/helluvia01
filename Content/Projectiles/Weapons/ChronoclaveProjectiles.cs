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
/// Хроно-болт арбалета Chronoclave (+25% крупнее!):
/// - В обычном режиме: сразу летит по заданной траектории;
/// - В режиме Стазиса (ai[0] > 0.5f): зависает в воздухе (до 15 штук),
///   каждую секунду (макс. заряд на 6-й сек!) меняет цвет, обрастает эффектами и получает +15% урона и +10% шанса крита!
/// - При снятии стазиса на ПКМ мгновенно размораживается и летит по исходной траектории!
/// </summary>
public sealed class ChronoclaveBoltProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private bool _initialized;
    private bool _isFrozen;
    private int _stasisTicks;
    private int _lastAnnouncedSec;
    private int _baseDamage;
    private Vector2 _storedVelocity;
    private float _seed;

    public bool IsFrozenInStasis => _isFrozen;
    public int StasisAgeTicks => _stasisTicks;
    public int StasisSeconds
    {
        get
        {
            int maxSec = Profile?.Chronoclave?.MaxStasisSeconds ?? 6;
            return Math.Clamp(_stasisTicks / 60, 0, maxSec);
        }
    }

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 200;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override bool? CanDamage() => !_isFrozen;

    public void ReleaseFromStasis()
    {
        if (!_isFrozen)
            return;

        ChronoclaveProfile cfg = Profile?.Chronoclave ?? new ChronoclaveProfile();
        int sec = StasisSeconds;

        _isFrozen = false;
        Projectile.extraUpdates = 2;
        Projectile.timeLeft = 200;
        Projectile.penetrate = sec >= 4 ? 3 : (sec >= 2 ? 2 : 1);

        // +15% доп. урона и +10% шанса крита за каждую секунду в стазисе (макс. на 6с = +90% урона и +60% крита!)
        float dmgMult = 1f + sec * cfg.DamageBonusPerStasisSec;
        Projectile.damage = Math.Max(1, (int)MathF.Round(_baseDamage * dmgMult));
        Projectile.CritChance += sec * cfg.CritChancePerStasisSec;

        Projectile.velocity = _storedVelocity * (1f + sec * 0.05f);
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
            EffectDrawing.SpawnChronoclaveBoltRelease(Projectile.Center, Projectile.rotation, sec);
    }

    public override void AI()
    {
        ChronoclaveProfile cfg = Profile?.Chronoclave ?? new ChronoclaveProfile();

        if (!_initialized)
        {
            _initialized = true;
            _baseDamage = Math.Max(1, Projectile.damage);
            _seed = Projectile.identity * 17.3f + 2.9f;
            _storedVelocity = Projectile.velocity;
            if (_storedVelocity.LengthSquared() < 1f)
                _storedVelocity = new Vector2(cfg.BoltSpeed, 0f);
            Projectile.rotation = _storedVelocity.ToRotation();

            if (Projectile.ai[0] > 0.5f)
            {
                _isFrozen = true;
                Projectile.velocity = Vector2.Zero;
                Projectile.extraUpdates = 0;
                EnforceMaxStasisCap(Projectile.owner, cfg.MaxStasisBolts);
            }
        }

        if (_isFrozen)
        {
            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead)
            {
                ReleaseFromStasis();
                return;
            }

            Projectile.timeLeft = 180;
            Projectile.velocity = Vector2.Zero;
            Projectile.rotation = _storedVelocity.ToRotation();

            int maxTicks = Math.Max(60, cfg.MaxStasisSeconds * 60);
            if (_stasisTicks < maxTicks)
                _stasisTicks++;

            int sec = StasisSeconds;
            if (sec > _lastAnnouncedSec)
            {
                _lastAnnouncedSec = sec;
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(
                        sec >= cfg.MaxStasisSeconds
                            ? SoundID.MaxMana with { Pitch = 0.55f, Volume = 0.65f }
                            : SoundID.MenuTick with { Pitch = -0.10f + sec * 0.16f, Volume = 0.45f },
                        Projectile.Center
                    );
                    EffectDrawing.SpawnChronoclaveStasisLevelUp(Projectile.Center, Projectile.rotation, sec);
                }
            }

            if (!Main.dedServ)
            {
                var (_, mc, _) = EffectDrawing.GetChronoclaveStasisPalette(sec);
                Lighting.AddLight(Projectile.Center, mc.ToVector3() * (0.55f + sec * 0.09f));

                if (sec >= 3 && _stasisTicks % (sec >= 6 ? 5 : 9) == 0)
                {
                    ParticleSystem.Spawn(
                        sec >= 4 ? EffectDrawing.ChronoclaveGoldGearParticle : EffectDrawing.ChronoclaveEmeraldParticle,
                        Projectile.Center + Main.rand.NextVector2Circular(16f, 16f),
                        new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-1.8f, -0.4f)),
                        scaleMult: Main.rand.NextFloat(0.45f, 0.90f),
                        lifetimeOverride: 14
                    );
                }
            }
            return;
        }

        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            var (_, mc, _) = EffectDrawing.GetChronoclaveStasisPalette(StasisSeconds);
            Lighting.AddLight(Projectile.Center, mc.ToVector3() * 0.85f);
        }
    }

    private void EnforceMaxStasisCap(int owner, int maxBolts)
    {
        int count = 0;
        int oldestIdx = -1;
        int maxAge = -1;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != owner || p.type != Type) continue;
            if (p.ModProjectile is ChronoclaveBoltProjectile cb && cb.IsFrozenInStasis)
            {
                count++;
                if (i != Projectile.whoAmI && cb.StasisAgeTicks > maxAge)
                {
                    maxAge = cb.StasisAgeTicks;
                    oldestIdx = i;
                }
            }
        }

        if (count > maxBolts && oldestIdx >= 0 && Main.projectile[oldestIdx].ModProjectile is ChronoclaveBoltProjectile oldest)
            oldest.ReleaseFromStasis();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
        {
            var (_, mainCol, coreCol) = EffectDrawing.GetChronoclaveStasisPalette(StasisSeconds);
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 7 + StasisSeconds, 8f, 24f + StasisSeconds * 2f,
                mainCol, coreCol, 0.89f, 6, 13, 0.95f + StasisSeconds * 0.08f
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float subSec01 = (_stasisTicks % 60) / 60f;
        EffectDrawing.DrawChronoclaveBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _isFrozen,
            StasisSeconds,
            subSec01,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Холдаут арбалета Chronoclave (с поддержкой скейлинга скорости натяжения от Attack Speed!).
/// </summary>
public sealed class ChronoclaveHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Chronoclave.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _recoilVisual;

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
        ChronoclaveProfile cfg = prof?.Chronoclave ?? new ChronoclaveProfile();
        bool stasisOn = owner.GetModPlayer<ChronoclavePlayer>().IsStasisMode;

        if (_ticks == 0)
        {
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = stasisOn ? 0.35f : 0.05f, Volume = 0.60f }, owner.Center);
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

        _recoilVisual *= 0.72f;
        Projectile.Center = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (14f - _recoilVisual);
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
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
        if (_ticks >= reqTicks)
        {
            FireChronoBolt(owner, cfg, prof, stasisOn);
            _fired = true;
            _recoveryTicks = 6;
            return;
        }

        bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;
        if (!lmbHeld)
            Projectile.Kill();
    }

    private void FireChronoBolt(Player owner, ChronoclaveProfile cfg, BowWeaponProfile? prof, bool stasisMode)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (prof?.MuzzleForwardOffset ?? 30f);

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
                aimDir * cfg.BoltSpeed,
                ModContent.ProjectileType<ChronoclaveBoltProjectile>(),
                finalDamage,
                finalKb,
                owner.whoAmI,
                ai0: stasisMode ? 1f : 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        _recoilVisual = stasisMode ? 6.0f : 8.5f;
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(
                stasisMode
                    ? SoundID.Item29 with { Pitch = 0.45f, Volume = 0.65f }
                    : SoundID.Item5 with { Pitch = 0.10f, Volume = 0.85f },
                muzzle
            );
            EffectDrawing.SpawnChronoclaveMuzzleShot(muzzle, _aimAngle, stasisMode);
            if (!stasisMode && owner.whoAmI == Main.myPlayer)
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 3.0f, 9f, 6, 850f, "ChronoclaveLmb", owner.HeldItem, prof?.ScreenEffectScale ?? 0.94f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        ChronoclaveProfile cfg = prof?.Chronoclave ?? new ChronoclaveProfile();
        bool stasisOn = owner.GetModPlayer<ChronoclavePlayer>().IsStasisMode;

        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Color tint = stasisOn ? new Color(255, 232, 168) : Color.White;
            float pulse = 0.88f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, tint * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            EffectDrawing.DrawChronoclaveDrawVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, stasisOn);
        }

        return false;
    }
}
