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
/// Длинный крупный плазменный болт арбалета Ionoclast (ЛКМ, 25 маны):
/// На каждом подшаге проверяет точное пересечение отрезка траектории с маленьким хитбоксом
/// плазменной гранаты (ПКМ) -> при попадании вызывает сокрушительный плазменный взрыв!
/// </summary>
public sealed class IonoclastPlasmaBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 16;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private float _seed;
    private bool _init;
    private Vector2 _prevCenter;
    private bool _hasPrevCenter;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Rectangle expanded = projHitbox;
        expanded.Inflate(4, 4);
        if (expanded.Intersects(targetHitbox))
            return true;
        if (_hasPrevCenter && SweptCollisionHelper.CheckSegmentHitbox(_prevCenter, Projectile.Center, 22f, targetHitbox))
            return true;
        return false;
    }

    public override void AI()
    {
        IonoclastProfile cfg = Profile?.Ionoclast ?? new IonoclastProfile();

        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 19.7f + 3.1f;
            Projectile.penetrate = Math.Max(1, cfg.BoltPenetrate);
            _prevCenter = Projectile.Center;
            _hasPrevCenter = true;
        }

        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        // Непрерывная (swept) проверка попадания по маленькому скиллшот-хитбоксу плазменной гранаты!
        if (Projectile.owner == Main.myPlayer && TryHitPlasmaGrenade(cfg))
        {
            Projectile.Kill();
            return;
        }

        _prevCenter = Projectile.Center;
        _hasPrevCenter = true;

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.42f, 0.95f, 1.35f));
            if (Main.rand.NextBool(2))
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.IonoclastVioletArcParticle : EffectDrawing.IonoclastCyanPlasmaParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
                    -Projectile.velocity * 0.14f + Main.rand.NextVector2Circular(2.4f, 2.4f),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.30f),
                    lifetimeOverride: 13
                );
            }
        }
    }

    private bool TryHitPlasmaGrenade(IonoclastProfile cfg)
    {
        int grenadeType = ModContent.ProjectileType<IonoclastPlasmaGrenade>();
        float hitR = cfg.GrenadeSkillshotHitRadiusPx; // Маленький точный хитбокс (22px)!
        float hitRSq = hitR * hitR;

        Vector2 segA = _hasPrevCenter ? _prevCenter : Projectile.Center;
        Vector2 segB = Projectile.Center;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Projectile.owner || p.type != grenadeType)
                continue;
            if (p.ModProjectile is not IonoclastPlasmaGrenade grenade || !grenade.CanBeShotByBolt)
                continue;

            float distSq = DistancePointToSegmentSquared(p.Center, segA, segB);
            if (distSq <= hitRSq)
            {
                grenade.TriggerSkillshotPlasmaDetonation(Projectile.damage, Projectile.knockBack, Projectile.rotation);
                return true;
            }
        }
        return false;
    }

    private static float DistancePointToSegmentSquared(Vector2 pt, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 0.001f)
            return Vector2.DistanceSquared(pt, a);
        float t = Math.Clamp(Vector2.Dot(pt - a, ab) / lenSq, 0f, 1f);
        Vector2 proj = a + ab * t;
        return Vector2.DistanceSquared(pt, proj);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item93 with { Pitch = 0.25f, Volume = 0.65f }, target.Center);
            EffectDrawing.SpawnIonoclastBoltHit(target.Center, Projectile.rotation);
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (!Main.dedServ)
            EffectDrawing.SpawnIonoclastBoltHit(Projectile.Center, oldVelocity.ToRotation());
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawIonoclastPlasmaBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Небольшая параболическая плазменная граната (ПКМ Ionoclast, 50 маны, КД 2.0с):
/// Летит по сильной навесной параболе недалеко от игрока.
/// Попадание ЛКМ-болта в её маленький скиллшот-хитбокс (22px) вызывает мощнейший 440px плазменный взрыв на 520% урона!
/// </summary>
public sealed class IonoclastPlasmaGrenade : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int _age;
    private float _seed;
    private int _bouncesLeft = 2;
    private bool _detonated;

    public bool CanBeShotByBolt => !_detonated && _age >= 1;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 150;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = false;
    }

    // Граната сама по себе почти не мешает скиллшоту (не исчезает при случайном касании, пока не попадёт в цель или не истечёт)
    public override bool? CanDamage() => _age >= 8;

    public override void AI()
    {
        IonoclastProfile cfg = Profile?.Ionoclast ?? new IonoclastProfile();

        if (_age == 0)
        {
            _seed = Projectile.identity * 29.3f + 5.7f;
            Projectile.timeLeft = Math.Max(60, cfg.GrenadeLifetimeTicks);
        }

        _age++;

        // Сильная параболическая гравитация + лёгкое воздушное сопротивление -> компактная дуга для выстрела!
        Projectile.velocity.X *= 0.992f;
        Projectile.velocity.Y = MathF.Min(22f, Projectile.velocity.Y + cfg.GrenadeGravityPerTick);
        Projectile.rotation += Projectile.velocity.X * 0.045f + 0.08f;

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.75f, 0.45f, 1.35f));
            if (_age % 3 == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.IonoclastCyanPlasmaParticle : EffectDrawing.IonoclastVioletArcParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
                    Main.rand.NextVector2Circular(2.2f, 2.2f),
                    scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                    lifetimeOverride: 13
                );
            }
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_bouncesLeft > 0)
        {
            _bouncesLeft--;
            if (MathF.Abs(Projectile.velocity.X - oldVelocity.X) > 0.1f)
                Projectile.velocity.X = -oldVelocity.X * 0.48f;
            if (MathF.Abs(Projectile.velocity.Y - oldVelocity.Y) > 0.1f)
                Projectile.velocity.Y = -oldVelocity.Y * 0.44f;

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item56 with { Pitch = 0.35f, Volume = 0.55f }, Projectile.Center);
            return false;
        }

        Projectile.velocity *= 0.35f;
        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        TriggerMinorFizzle(target.whoAmI);
    }

    public override void OnKill(int timeLeft)
    {
        if (!_detonated)
            TriggerMinorFizzle(-1);
    }

    /// <summary>
    /// КОЛОССАЛЬНЫЙ ПЛАЗМЕННЫЙ ВЗРЫВ при точном попадании ЛКМ-болта по маленькому хитбоксу гранаты!
    /// </summary>
    public void TriggerSkillshotPlasmaDetonation(int boltDamage, float boltKb, float boltAngle)
    {
        if (_detonated)
            return;
        _detonated = true;

        BowWeaponProfile? prof = Profile;
        IonoclastProfile cfg = prof?.Ionoclast ?? new IonoclastProfile();
        Player owner = Main.player[Projectile.owner];
        Vector2 epic = Projectile.Center;
        float radius = cfg.SkillshotBlastRadiusPx; // 440px!
        float rSq = radius * radius;

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int refDmg = Math.Max(boltDamage, Projectile.damage);
            int blastDmg = Math.Max(1, (int)MathF.Round(refDmg * cfg.SkillshotDamageMultiplier));

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(epic, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epic, closest) > rSq)
                    continue;

                int penBonus = (int)MathF.Round(npc.defense * cfg.SkillshotArmorPenRatio * 0.5f);
                int hitDir = npc.Center.X >= epic.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, blastDmg + penBonus, MathF.Max(boltKb, Projectile.knockBack) * 1.65f, hitDir, crit: true, DamageClass.Ranged);
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.15f, Volume = 1.0f }, epic);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = 0.05f, Volume = 1.0f }, epic);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 0.95f }, epic);

            EffectDrawing.SpawnIonoclastSupernovaBlast(epic, radius, boltAngle);

            if (Projectile.owner == Main.myPlayer && owner.active)
            {
                float sScale = prof?.ScreenEffectScale ?? 1.0f;
                WeaponScreenEffectSystem.TriggerImpactFrame(owner, epic, ticks: 3, withDesaturate: false, item: owner.HeldItem, weaponBaseScale: sScale);
                WeaponScreenEffectSystem.TriggerFisheye(owner, epic, -0.44f, 0.90f, 0.14f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.TriggerPixelSort(owner, epic, 0.78f, boltAngle, 0.10f, 0.28f, 0.16f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, epic, Vector2.Zero, 13.5f, 13f, 12, 1900f, "IonoclastBlast", owner.HeldItem, sScale);
                CombatText.NewText(Projectile.Hitbox, new Color(118, 248, 255), "PLASMA DETONATION!", dramatic: true);
            }
        }

        Projectile.Kill();
    }

    private void TriggerMinorFizzle(int directHitNpc)
    {
        if (_detonated)
            return;
        _detonated = true;

        IonoclastProfile cfg = Profile?.Ionoclast ?? new IonoclastProfile();
        Player owner = Main.player[Projectile.owner];
        Vector2 epic = Projectile.Center;
        float radius = cfg.MinorFizzleRadiusPx;
        float rSq = radius * radius;

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int minorDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.MinorFizzleDamageMult));
            int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == directHitNpc) continue;
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                Vector2 closest = Vector2.Clamp(epic, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epic, closest) > rSq)
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                owner.ApplyDamageToNPC(npc, minorDmg, 3f, npc.Center.X >= epic.X ? 1 : -1, crit, DamageClass.Ranged);
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item93 with { Pitch = -0.10f, Volume = 0.70f }, epic);
            EffectDrawing.SpawnIonoclastBoltHit(epic, 0f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        IonoclastProfile cfg = Profile?.Ionoclast ?? new IonoclastProfile();
        EffectDrawing.DrawIonoclastPlasmaGrenade(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            cfg.GrenadeSkillshotHitRadiusPx,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// ЛКМ-холдаут плазменного арбалета Ionoclast (быстрый 0.37с взвод, скейл от Attack Speed, 25 маны + болт!).
/// </summary>
public sealed class IonoclastHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Ionoclast.AssetPath;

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
        IonoclastProfile cfg = prof?.Ionoclast ?? new IonoclastProfile();

        if (_ticks == 0 && !_fired)
        {
            _seed = Projectile.identity * 17.3f + 2.1f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.25f, Volume = 0.55f }, owner.Center);
        }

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
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * owner.direction);

        _recoilVisual *= 0.72f;
        Projectile.Center = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (14f - _recoilVisual);
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_fired)
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
            {
                owner.itemTime = 0;
                owner.itemAnimation = 0;
                Projectile.Kill();
            }
            return;
        }

        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false, minTicksOverride: 8);
        _ticks++;

        if (_ticks >= reqTicks)
        {
            FirePlasmaBolt(owner, cfg, prof);
            _fired = true;
            _recoveryTicks = 6;
            return;
        }

        bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;
        if (!lmbHeld)
            Projectile.Kill();
    }

    private void FirePlasmaBolt(Player owner, IonoclastProfile cfg, BowWeaponProfile? prof)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (prof?.MuzzleForwardOffset ?? 34f);

        if (owner.whoAmI == Main.myPlayer)
        {
            if (!owner.CheckMana(cfg.LmbManaCost, pay: true))
                return;
            owner.manaRegenDelay = (int)owner.maxRegenDelay;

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
                ModContent.ProjectileType<IonoclastPlasmaBolt>(),
                finalDamage,
                finalKb,
                owner.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        _recoilVisual = 11f;
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item91 with { Pitch = 0.05f, Volume = 0.90f }, muzzle);
            SoundEngine.PlaySound(SoundID.Item72 with { Pitch = 0.25f, Volume = 0.72f }, muzzle);
            EffectDrawing.SpawnIonoclastMuzzle(muzzle, _aimAngle, isGrenade: false);
            if (owner.whoAmI == Main.myPlayer)
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 4.4f, 10f, 7, 1000f, "IonoclastLmb", owner.HeldItem, prof?.ScreenEffectScale ?? 1.0f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        IonoclastProfile cfg = prof?.Ionoclast ?? new IonoclastProfile();
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.34f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.88f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 12f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            int req = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false, minTicksOverride: 8);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, req), 0f, 1f);
            EffectDrawing.DrawIonoclastChargeVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, _seed);
        }

        return false;
    }
}
