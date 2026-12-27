#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// ЛКМ-снаряд лука Hecatomb: мощное тёмное крест-копьё.
/// Сначала медленно и тяжело набирает плотную плавающую тень, затем резко ускоряется до сверхзвука
/// и при попадании взрывается облаком теней + веером из 8 тёмных крест-копий во все стороны!
/// </summary>
public sealed class HecatombCrossSpear : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 18;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int _age;
    private float _seed;
    private float _speed01;
    private Vector2 _travelDir = Vector2.UnitX;
    private bool _init;
    private bool _snapped;
    private bool _detonated;

    private int RefBaseDamage => Math.Max(1, (int)MathF.Round(Projectile.ai[0]));
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.arrow = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 240;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2; // 3 sub-steps/tick -> crisp slow-to-hypersonic acceleration!
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        HecatombProfile cfg = Profile?.Hecatomb ?? new HecatombProfile();
        modifiers.ScalingArmorPenetration += cfg.ArmorPenRatio;
    }

    public override void AI()
    {
        HecatombProfile cfg = Profile?.Hecatomb ?? new HecatombProfile();

        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 29.3f + 4.7f;
            _travelDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Projectile.rotation = _travelDir.ToRotation();
        }

        _age++;

        int slowTicks = Math.Max(10, cfg.SpearSlowHoldTicks);
        int rampTicks = Math.Max(8, cfg.SpearAccelRampTicks);

        float spd;
        if (_age <= slowTicks)
        {
            // Фаза 1: тяжёлый медленный полёт, собирающий плотные клубы тени
            float slowT = _age / (float)slowTicks;
            spd = MathHelper.Lerp(cfg.SpearInitialSpeed, cfg.SpearInitialSpeed * 1.45f, slowT * slowT);
            _speed01 = slowT * 0.14f;
        }
        else
        {
            // Фаза 2: внезапный срыв в сверхбыстрый гиперзвуковой рывок!
            if (!_snapped)
            {
                _snapped = true;
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item72 with { Pitch = -0.18f, Volume = 0.85f }, Projectile.Center);
                    SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.32f, Volume = 0.60f }, Projectile.Center);
                    EffectDrawing.SpawnHecatombSpearSnap(Projectile.Center, Projectile.rotation);
                }
            }

            float rampT = Math.Clamp((_age - slowTicks) / (float)rampTicks, 0f, 1f);
            float ease = MathF.Pow(rampT, 2.25f);
            spd = MathHelper.Lerp(cfg.SpearInitialSpeed * 1.55f, cfg.SpearMaxSpeed, ease);
            _speed01 = MathHelper.Lerp(0.18f, 1.0f, ease);
        }

        Projectile.velocity = _travelDir * spd;
        Projectile.rotation = _travelDir.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.92f, 0.12f, 0.34f) * (0.55f + 0.55f * _speed01));

            if (_age % (_snapped ? 2 : 3) == 0)
            {
                Vector2 perp = new(-_travelDir.Y, _travelDir.X);
                Vector2 jitter = perp * Main.rand.NextFloat(-12f, 12f) + Main.rand.NextVector2Circular(6f, 6f);
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.HecatombCrimsonAshParticle : EffectDrawing.HecatombShadowInkParticle,
                    Projectile.Center + jitter,
                    -_travelDir * (2.5f + 8.5f * _speed01) + Main.rand.NextVector2Circular(2.2f, 2.2f),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.45f),
                    lifetimeOverride: _snapped ? 14 : 18
                );
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        DetonateCrossSpear(target.whoAmI);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        DetonateCrossSpear(-1);
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        DetonateCrossSpear(-1);
    }

    private void DetonateCrossSpear(int directHitNpcIndex)
    {
        if (_detonated)
            return;
        _detonated = true;

        BowWeaponProfile? prof = Profile;
        HecatombProfile cfg = prof?.Hecatomb ?? new HecatombProfile();
        Player owner = Main.player[Projectile.owner];
        Vector2 epic = Projectile.Center;
        int baseDmg = RefBaseDamage > 1 ? RefBaseDamage : Projectile.damage;

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            DamageClass occult = ModContent.GetInstance<OccultDamageClass>();
            int critChance = (int)owner.GetTotalCritChance(occult);

            // 1. Компактная теневая ударная волна в точке попадания (155px)
            int blastDmg = Math.Max(1, (int)MathF.Round(baseDmg * cfg.SpearBlastDamageMult));
            float rSq = cfg.SpearBlastRadiusPx * cfg.SpearBlastRadiusPx;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == directHitNpcIndex)
                    continue;
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                if (Vector2.DistanceSquared(epic, npc.Center) > rSq)
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= epic.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, blastDmg, Projectile.knockBack * 0.65f, hitDir, crit, occult);
            }

            // 2. Взрыв копий во все стороны (8 тёмных крест-копий на 360°!)
            int count = Math.Clamp(cfg.FragmentCount, 6, 12);
            int fragDmg = Math.Max(1, (int)MathF.Round(baseDmg * cfg.FragmentDamageMult));
            int fragType = ModContent.ProjectileType<HecatombSpearFragment>();
            float baseAngle = Projectile.rotation + MathHelper.PiOver4 * 0.5f;

            for (int k = 0; k < count; k++)
            {
                float ang = baseAngle + k * (MathHelper.TwoPi / count) + Main.rand.NextFloat(-0.14f, 0.14f);
                Vector2 dir = ang.ToRotationVector2();
                float spd = cfg.FragmentSpeed * Main.rand.NextFloat(0.90f, 1.15f);

                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    epic + dir * 10f,
                    dir * spd,
                    fragType,
                    fragDmg,
                    Projectile.knockBack * 0.45f,
                    owner.whoAmI,
                    ai0: directHitNpcIndex >= 0 ? directHitNpcIndex + 1 : 0f,
                    ai1: 0f,
                    ai2: SourceItemType
                );
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 0.85f }, epic);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.15f, Volume = 0.72f }, epic);
            EffectDrawing.SpawnHecatombSpearExplosion(epic, Projectile.rotation, cfg.SpearBlastRadiusPx);

            if (Projectile.owner == Main.myPlayer && owner.active)
            {
                float sScale = prof?.ScreenEffectScale ?? 1f;
                WeaponScreenEffectSystem.AddCameraPunch(owner, epic, _travelDir, 4.8f, 10f, 8, 1300f, "HecatombSpearBurst", owner.HeldItem, sScale);
                WeaponScreenEffectSystem.TriggerFisheye(owner, epic, -0.14f, 0.72f, 0.05f, owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawHecatombCrossSpear(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _speed01,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Осколочное тёмное крест-копьё от взрыва основного снаряда ЛКМ Hecatomb (разлетаются во все стороны).
/// </summary>
public sealed class HecatombSpearFragment : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private float _seed;
    private bool _init;

    private int IgnoreInitialNpcId => (int)Projectile.ai[0] - 1;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 10;
        Projectile.height = 10;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 2;
        Projectile.timeLeft = 34;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    public override bool? CanHitNPC(NPC target)
    {
        if (_age < 5 && IgnoreInitialNpcId >= 0 && target.whoAmI == IgnoreInitialNpcId)
            return false;
        return null;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        HecatombProfile cfg = Profile?.Hecatomb ?? new HecatombProfile();
        modifiers.ScalingArmorPenetration += cfg.ArmorPenRatio;
    }

    public override void AI()
    {
        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 17.9f + 2.3f;
            HecatombProfile cfg = Profile?.Hecatomb ?? new HecatombProfile();
            Projectile.timeLeft = Math.Max(18, cfg.FragmentLifeTicks);
        }

        _age++;
        Projectile.velocity *= 0.962f;

        if (Projectile.velocity.LengthSquared() > 0.25f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.68f, 0.08f, 0.28f));
            if (_age % 4 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.HecatombShadowInkParticle,
                    Projectile.Center,
                    -Projectile.velocity * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.55f, 1.0f),
                    lifetimeOverride: 10
                );
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
            EffectDrawing.SpawnHecatombBoltHit(target.Center, Projectile.rotation);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float lifeFade = Math.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        EffectDrawing.DrawHecatombSpearFragment(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            lifeFade,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Холдаут 1.5-секундной зарядки ПКМ «DARK LEGION» лука Hecatomb:
/// За спиной персонажа начинает подниматься плотная стена плавающей бездны,
/// стягивая тени со всего экрана — на 100% пробуждает 9 теневых клонов вдоль всей высоты стены!
/// </summary>
public sealed class HecatombLegionHoldout : ModProjectile
{
    public override string Texture => Hecatomb.AssetPath;

    private int _ticks;
    private bool _unleashed;
    private int _recoveryTicks;
    private float _aimAngle;
    private int _castFacing = 1;
    private float _seed;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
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
        HecatombProfile cfg = prof?.Hecatomb ?? new HecatombProfile();
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LegionChargeTicks, prof, isRmb: true, minTicksOverride: 30);

        if (_ticks == 0 && !_unleashed)
        {
            _seed = Projectile.identity * 31.3f + 5.7f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            _castFacing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.55f, Volume = 0.92f }, owner.Center);
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.45f, Volume = 0.78f }, owner.Center);
            }
        }

        if (!_unleashed && owner.whoAmI == Main.myPlayer)
        {
            Vector2 toCursor = Main.MouseWorld - CustomBowWeapon.GetPlayerVisualAnchor(owner);
            if (toCursor.LengthSquared() > 4f)
            {
                _aimAngle = toCursor.ToRotation();
                _castFacing = toCursor.X >= 0f ? 1 : -1;
            }
        }

        Vector2 aimDir = _aimAngle.ToRotationVector2();
        owner.ChangeDir(_castFacing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.itemRotation = MathF.Atan2(aimDir.Y * owner.direction, aimDir.X * owner.direction);

        float armRot = _aimAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * owner.direction);

        Projectile.Center = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 14f;
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_unleashed)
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

        _ticks++;
        float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);

        if (!Main.dedServ)
        {
            Vector2 wallCenter = new(owner.Center.X - _castFacing * cfg.LegionWallBackOffsetPx, owner.Center.Y);
            Lighting.AddLight(owner.Center, new Vector3(0.82f, 0.10f, 0.36f) * (0.45f + 0.75f * c01));

            if (_ticks % 2 == 0)
            {
                float wallH = MathF.Max(Main.screenHeight, 1020f) * Math.Clamp(c01 * 1.35f, 0.15f, 1.0f);
                // Стягиваем тёмные потоки СНАРУЖИ внутрь разрывающейся трещины!
                for (int k = 0; k < 2; k++)
                {
                    float side = Main.rand.NextBool() ? 1f : -1f;
                    Vector2 off = new(side * Main.rand.NextFloat(90f, 220f), Main.rand.NextFloat(-wallH * 0.5f, wallH * 0.5f));
                    Vector2 spawnPt = wallCenter + off;
                    Vector2 pullVel = new(-off.X * 0.095f, Main.rand.NextFloat(-2.0f, 2.0f));
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(3) ? EffectDrawing.HecatombCrimsonAshParticle : EffectDrawing.HecatombShadowInkParticle,
                        spawnPt,
                        pullVel,
                        scaleMult: Main.rand.NextFloat(1.05f, 2.15f),
                        lifetimeOverride: 16
                    );
                }
            }

            if (_ticks % 22 == 0 && _ticks < reqTicks)
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.50f + 0.55f * c01, Volume = 0.65f }, owner.Center);

            if (owner.whoAmI == Main.myPlayer && c01 > 0.45f && _ticks % 5 == 0)
            {
                WeaponScreenEffectSystem.AddCameraPunch(
                    owner, owner.Center, new Vector2(-_castFacing, 0f), 2.4f * c01, 12f, 4, 1100f,
                    "HecatombLegionCharge", owner.HeldItem, prof?.ScreenEffectScale ?? 1f
                );
            }
        }

        if (_ticks >= reqTicks)
        {
            UnleashDarkLegion(owner, cfg, prof);
            _unleashed = true;
            _recoveryTicks = 10;
            return;
        }

        bool rmbHeld = owner.whoAmI == Main.myPlayer ? Main.mouseRight : owner.channel;
        if (!rmbHeld)
        {
            owner.itemTime = 0;
            owner.itemAnimation = 0;
            Projectile.Kill();
        }
    }

    private void UnleashDarkLegion(Player owner, HecatombProfile cfg, BowWeaponProfile? prof)
    {
        if (owner.whoAmI == Main.myPlayer)
        {
            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
                owner,
                owner.HeldItem,
                cfg.LegionCooldownTicks,
                cfg.LegionCooldownKey
            );
            owner.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.LegionCooldownKey,
                resolvedCd,
                readyLabel: cfg.LegionReadyLabel,
                readyColor: new Color(255, 68, 108),
                readySound: SoundID.Item103 with { Pitch = -0.25f, Volume = 0.90f }
            );

            Vector2 wallCenter = new(owner.Center.X - _castFacing * cfg.LegionWallBackOffsetPx, owner.Center.Y);
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                wallCenter,
                Vector2.Zero,
                ModContent.ProjectileType<HecatombLegionWall>(),
                Projectile.damage,
                Projectile.knockBack,
                owner.whoAmI,
                ai0: _castFacing,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.45f, Volume = 1.0f }, owner.Center);
            SoundEngine.PlaySound(SoundID.Roar with { Pitch = -0.35f, Volume = 0.85f }, owner.Center);

            Vector2 wallCenter = new(owner.Center.X - _castFacing * cfg.LegionWallBackOffsetPx, owner.Center.Y);
            EffectDrawing.SpawnHecatombLegionUnleash(wallCenter, _castFacing);

            if (owner.whoAmI == Main.myPlayer)
            {
                float sScale = prof?.ScreenEffectScale ?? 1f;
                float fwdAng = _castFacing > 0 ? 0f : MathHelper.Pi;
                WeaponScreenEffectSystem.TriggerImpactFrame(owner, wallCenter, ticks: 2, withDesaturate: false, item: owner.HeldItem, weaponBaseScale: sScale);
                WeaponScreenEffectSystem.TriggerFisheye(owner, owner.Center, -0.44f, 0.95f, 0.11f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.TriggerPixelSort(owner, wallCenter, 0.72f, fwdAng, 0.10f, 0.28f, 0.16f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.RequestSoftScreenFlash(owner, new Color(178, 14, 48), 0.26f, 2, 18, owner.Center, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, owner.Center, new Vector2(_castFacing, 0f), 10.5f, 12f, 15, 2200f, "HecatombLegionRoar", owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        HecatombProfile cfg = prof?.Hecatomb ?? new HecatombProfile();
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LegionChargeTicks, prof, isRmb: true, minTicksOverride: 30);
        float c01 = _unleashed ? 1f : Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);

        Vector2 wallCenter = new(owner.Center.X - _castFacing * cfg.LegionWallBackOffsetPx, owner.Center.Y);
        EffectDrawing.DrawHecatombLegionChargeVfx(
            Main.spriteBatch,
            owner.Center,
            wallCenter,
            _castFacing,
            c01,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );

        // Рисуем сам лук в руках во время зарядки
        Texture2D tex = ModContent.Request<Texture2D>(Hecatomb.AssetPath, AssetRequestMode.ImmediateLoad).Value;
        float scale = prof?.Scale ?? 0.44f;
        SpriteEffects fx = _castFacing < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 sc = Projectile.Center - Main.screenPosition + Main.rand.NextVector2Circular(1.8f * c01, 1.8f * c01);
        Main.spriteBatch.Draw(tex, sc, null, lightColor, Projectile.rotation, tex.Size() * 0.5f, scale, fx, 0f);

        if (ModContent.HasAsset(Hecatomb.GlowAssetPath))
        {
            Texture2D glow = ModContent.Request<Texture2D>(Hecatomb.GlowAssetPath, AssetRequestMode.ImmediateLoad).Value;
            Main.spriteBatch.Draw(glow, sc, null, Color.White * (0.75f + 0.25f * c01), Projectile.rotation, glow.Size() * 0.5f, scale, fx, 0f);
        }

        return false;
    }
}

/// <summary>
/// ПКМ «ТЁМНЫЙ ЛЕГИОН» лука Hecatomb:
/// Колоссальная стена плавающей тени во всю высоту экрана за спиной игрока с 9 теневыми клонами,
/// каждый из которых выпускает ровно 6 тёмных снарядов в секунду в сторону игрока, накрывая весь экран залпом!
/// </summary>
public sealed class HecatombLegionWall : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int MaxClones = 12;
    private readonly float[] _cloneFirePulse = new float[MaxClones];
    private readonly float[] _cloneAimAngles = new float[MaxClones];
    private readonly bool[] _cloneEmerged = new bool[MaxClones];
    private Player? _visualDummy;

    private int GetCloneEmergeDelay(int index, int count)
    {
        float mid = (count - 1) * 0.5f;
        return (int)MathF.Round(MathF.Abs(index - mid) * 3.0f);
    }

    private float GetCloneEmerge01(int index, int count)
    {
        int delay = GetCloneEmergeDelay(index, count);
        return Math.Clamp((_age - delay) / 10f, 0f, 1f);
    }

    private int _age;
    private float _seed;
    private float _wallHeightPx = 1180f;
    private bool _init;

    private int Facing => Projectile.ai[0] >= 0f ? 1 : -1;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 160;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    private Vector2 GetCloneWorldPos(int index, int count)
    {
        float frac = count <= 1 ? 0.5f : index / (float)(count - 1);
        float yOff = MathHelper.Lerp(-_wallHeightPx * 0.44f, _wallHeightPx * 0.44f, frac);
        // Клоны эффектно шагают/вырываются вперёд из толщи теневой стены каскадом от центра к краям!
        float emerge = GetCloneEmerge01(index, count);
        float stepEase = 1f - MathF.Pow(1f - emerge, 3.0f);
        float stepOutX = MathHelper.Lerp(-76f, 22f, stepEase) * Facing;
        float time = Main.GlobalTimeWrappedHourly;
        float arcX = -MathF.Abs(frac - 0.5f) * 44f * Facing;
        float swayX = MathF.Sin(time * 4.2f + index * 1.37f + _seed) * 10f;
        float swayY = MathF.Cos(time * 3.4f + index * 1.91f + _seed) * 8f;
        return Projectile.Center + new Vector2(arcX + stepOutX + swayX, yOff + swayY);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        HecatombProfile cfg = Profile?.Hecatomb ?? new HecatombProfile();
        int totalTicks = Math.Max(60, cfg.LegionDurationTicks);
        int cloneCount = Math.Clamp(cfg.LegionCloneCount, 5, MaxClones);
        int fireInterval = Math.Max(6, cfg.LegionFireIntervalTicks); // 10 тиков = ровно 6 выстрелов/сек на каждого клона!

        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 37.1f + 9.3f;
            Projectile.timeLeft = totalTicks;
            _wallHeightPx = MathF.Max(Main.screenHeight + 160f, 1140f);
        }

        _age++;
        _wallHeightPx = MathHelper.Lerp(_wallHeightPx, MathF.Max(Main.screenHeight + 160f, 1140f), 0.15f);

        // Плавно держим стену теней за спиной игрока, чтобы она всегда охватывала всю высоту экрана!
        Vector2 desiredCenter = new(owner.Center.X - Facing * cfg.LegionWallBackOffsetPx, owner.Center.Y);
        Projectile.Center = Vector2.Lerp(Projectile.Center, desiredCenter, 0.18f);

        float baseForwardAngle = Facing > 0 ? 0f : MathHelper.Pi;
        int boltType = ModContent.ProjectileType<HecatombLegionBolt>();
        int boltDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.LegionBoltDamageMult));

        bool playedShotSoundThisTick = false;

        for (int i = 0; i < cloneCount; i++)
        {
            if (_cloneFirePulse[i] > 0f)
                _cloneFirePulse[i] = MathF.Max(0f, _cloneFirePulse[i] - 0.12f);

            Vector2 clonePos = GetCloneWorldPos(i, cloneCount);

            if (!_cloneEmerged[i] && _age >= GetCloneEmergeDelay(i, cloneCount))
            {
                _cloneEmerged[i] = true;
                _cloneFirePulse[i] = 1.0f;
                if (!Main.dedServ)
                    EffectDrawing.SpawnHecatombCloneEmerge(clonePos, Facing);
            }

            // Вычисляем направление залпа в сторону игрока (и далее сквозь него по всему экрану!)
            // Лёгкий веер + волнообразное колебание гарантируют сплошное покрытие всего экрана!
            float dyNorm = Math.Clamp((owner.Center.Y - clonePos.Y) / MathF.Max(300f, _wallHeightPx * 0.5f), -1f, 1f);
            float wave = MathF.Sin(_age * 0.13f + i * 0.85f) * 0.055f;
            float aimOffset = (dyNorm * 0.11f + wave) * Facing;
            float shotAngle = baseForwardAngle + aimOffset;
            _cloneAimAngles[i] = shotAngle;

            // Смещённая фаза стрельбы между клонами -> непрерывный шквал 54 копий/сек (9 × 6/с)!
            int stagger = (i * 3) % fireInterval;
            if (_age >= 6 && _age <= totalTicks - 8 && (_age + stagger) % fireInterval == 0)
            {
                _cloneFirePulse[i] = 1.0f;

                if (Projectile.owner == Main.myPlayer)
                {
                    float jitter = Main.rand.NextFloat(-0.045f, 0.045f);
                    Vector2 dir = (shotAngle + jitter).ToRotationVector2();
                    float spd = cfg.LegionBoltSpeed * Main.rand.NextFloat(0.94f, 1.08f);

                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        clonePos + dir * 22f,
                        dir * spd,
                        boltType,
                        boltDmg,
                        Projectile.knockBack * 0.35f,
                        owner.whoAmI,
                        ai0: i,
                        ai1: 0f,
                        ai2: SourceItemType
                    );
                }

                if (!Main.dedServ)
                {
                    EffectDrawing.SpawnHecatombCloneMuzzle(clonePos + shotAngle.ToRotationVector2() * 20f, shotAngle);
                    if (!playedShotSoundThisTick && _age % 3 == 0)
                    {
                        playedShotSoundThisTick = true;
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = Main.rand.NextFloat(-0.35f, 0.05f), Volume = 0.42f }, clonePos);
                    }
                }
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.95f, 0.12f, 0.40f));

            // Густой поток плавающей тени, срывающийся со стены вперёд
            for (int k = 0; k < 4; k++)
            {
                Vector2 pt = Projectile.Center + new Vector2(Main.rand.NextFloat(-75f, 85f), Main.rand.NextFloat(-_wallHeightPx * 0.48f, _wallHeightPx * 0.48f));
                ParticleSystem.Spawn(
                    k == 0 ? EffectDrawing.HecatombCrimsonAshParticle : EffectDrawing.HecatombShadowInkParticle,
                    pt,
                    new Vector2(Facing * Main.rand.NextFloat(6f, 18f), Main.rand.NextFloat(-2.5f, 2.5f)),
                    scaleMult: Main.rand.NextFloat(1.05f, 2.25f),
                    lifetimeOverride: Main.rand.Next(14, 24)
                );
            }
        }
    }

    private void SyncVisualDummy(Player owner, Vector2 cloneCenter, float aimAngle)
    {
        _visualDummy ??= new Player();
        Player d = _visualDummy;

        d.active = true;
        d.dead = false;
        d.invis = false;
        d.width = owner.width;
        d.height = owner.height;
        d.Center = cloneCenter;
        d.direction = Facing;
        d.gravDir = 1f;
        d.velocity = Vector2.Zero;
        d.fullRotation = 0f;
        d.fullRotationOrigin = owner.fullRotationOrigin;

        d.skinVariant = owner.skinVariant;
        d.hair = owner.hair;
        d.head = owner.head;
        d.body = owner.body;
        d.legs = owner.legs;
        d.wings = owner.wings;
        d.wingFrame = owner.wingFrame;
        d.headFrame = owner.headFrame;
        d.bodyFrame = owner.bodyFrame;
        d.legFrame = owner.legFrame;
        d.front = owner.front;
        d.back = owner.back;
        d.shoe = owner.shoe;
        d.waist = owner.waist;
        d.neck = owner.neck;
        d.face = owner.face;
        d.balloon = owner.balloon;
        d.shield = owner.shield;
        d.handon = owner.handon;
        d.handoff = owner.handoff;

        d.cHead = owner.cHead;
        d.cBody = owner.cBody;
        d.cLegs = owner.cLegs;
        d.cWings = owner.cWings;

        for (int i = 0; i < d.armor.Length && i < owner.armor.Length; i++)
            d.armor[i] = owner.armor[i];
        for (int i = 0; i < d.dye.Length && i < owner.dye.Length; i++)
            d.dye[i] = owner.dye[i];

        float armRot = aimAngle - MathHelper.PiOver2;
        d.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        d.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * Facing);

        // Глубокий обсидианово-теневой силуэт клона с багровым глазом
        d.skinColor = new Color(14, 4, 22);
        d.hairColor = new Color(8, 2, 14);
        d.eyeColor = new Color(255, 24, 62);
        d.shirtColor = new Color(10, 2, 16);
        d.underShirtColor = new Color(8, 2, 14);
        d.pantsColor = new Color(8, 2, 14);
        d.shoeColor = new Color(6, 1, 10);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        HecatombProfile cfg = Profile?.Hecatomb ?? new HecatombProfile();
        int totalTicks = Math.Max(60, cfg.LegionDurationTicks);
        int cloneCount = Math.Clamp(cfg.LegionCloneCount, 5, MaxClones);

        // Стена стартует с 0.74 (продолжение разлома из зарядки) и срывается в полный прорыв 1.0, а в конце схлопывается в разрез!
        float openProg = MathHelper.Lerp(0.74f, 1.0f, MathHelper.SmoothStep(0f, 1f, Math.Clamp(_age / 12f, 0f, 1f)));
        float closeProg = MathHelper.SmoothStep(0f, 1f, Math.Clamp(Projectile.timeLeft / 22f, 0f, 1f));
        float wallProg = openProg * closeProg;
        if (wallProg <= 0.01f)
            return false;

        float eruptionPulse = MathF.Pow(Math.Clamp(1f - _age / 24f, 0f, 1f), 1.6f);
        float alpha = closeProg;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        // 1. ОГРОМНАЯ БЕСШОВНАЯ СТЕНА ПЛАВАЮЩЕЙ ТЕНИ ВО ВСЮ ВЫСОТУ ЭКРАНА (HecatombShadow.fx Wall + uProgress!)
        EffectDrawing.DrawHecatombShadowWall(
            Main.spriteBatch,
            Projectile.Center,
            _wallHeightPx,
            Facing,
            wallProg,
            eruptionPulse,
            _seed,
            view
        );

        Texture2D bowTex = ModContent.Request<Texture2D>(Hecatomb.AssetPath, AssetRequestMode.ImmediateLoad).Value;
        Texture2D? glowTex = ModContent.HasAsset(Hecatomb.GlowAssetPath)
            ? ModContent.Request<Texture2D>(Hecatomb.GlowAssetPath, AssetRequestMode.ImmediateLoad).Value
            : null;
        float bowScale = (Profile?.Scale ?? 0.44f) * 0.90f;

        // 2. РИСУЕМ ВСЕХ 9 ТЕНЕВЫХ КЛОНОВ ВДОЛЬ СТЕНЫ
        for (int i = 0; i < cloneCount; i++)
        {
            float cEmerge = GetCloneEmerge01(i, cloneCount);
            float cAlpha = cEmerge * alpha;
            if (cAlpha <= 0.02f)
                continue;

            Vector2 clonePos = GetCloneWorldPos(i, cloneCount);
            float pulse = _cloneFirePulse[i];
            float aimAng = _cloneAimAngles[i];

            // Плавающий теневой плащ / аура клона (HecatombShadow.fx Mode 3!)
            EffectDrawing.DrawHecatombCloneShadowMantle(
                Main.spriteBatch,
                clonePos,
                cAlpha,
                pulse,
                _seed + i * 17.3f,
                view
            );

            // Сам силуэт теневого клона игрока
            bool drewClone = false;
            try
            {
                SyncVisualDummy(owner, clonePos, aimAng);
                if (_visualDummy != null)
                {
                    Main.spriteBatch.End();
                    Main.PlayerRenderer.DrawPlayer(Main.Camera, _visualDummy, _visualDummy.position, 0f, _visualDummy.fullRotationOrigin, shadow: MathHelper.Lerp(0.92f, 0.36f, cAlpha));
                    Main.spriteBatch.Begin(
                        SpriteSortMode.Deferred,
                        BlendState.AlphaBlend,
                        SamplerState.LinearClamp,
                        DepthStencilState.None,
                        RasterizerState.CullNone,
                        null,
                        view
                    );
                    drewClone = true;
                }
            }
            catch
            {
                try
                {
                    Main.spriteBatch.Begin(
                        SpriteSortMode.Deferred,
                        BlendState.AlphaBlend,
                        SamplerState.LinearClamp,
                        DepthStencilState.None,
                        RasterizerState.CullNone,
                        null,
                        view
                    );
                }
                catch { }
            }

            Vector2 sc = clonePos - Main.screenPosition;
            if (!drewClone)
            {
                Texture2D bloom = EffectDrawing.SoftBloomCircle;
                Main.spriteBatch.Draw(bloom, sc, null, EffectDrawing.Surface(new Color(4, 1, 8), 0.92f * cAlpha), 0f, bloom.Size() * 0.5f, new Vector2(30f / bloom.Width, 52f / bloom.Height), SpriteEffects.None, 0f);
            }

            // Светящиеся багровые глаза + теневой великий лук Hecatomb в руках клона
            Vector2 fwd = aimAng.ToRotationVector2();
            Vector2 bowSc = sc + fwd * (16f - pulse * 5f);
            SpriteEffects bFx = Facing < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

            Main.spriteBatch.Draw(bowTex, bowSc, null, new Color(46, 14, 58) * (0.90f * cAlpha), aimAng, bowTex.Size() * 0.5f, bowScale, bFx, 0f);
            if (glowTex != null)
                Main.spriteBatch.Draw(glowTex, bowSc, null, EffectDrawing.Emission(new Color(255, 42, 82), (0.78f + 0.22f * pulse) * cAlpha), aimAng, glowTex.Size() * 0.5f, bowScale, bFx, 0f);

            Texture2D star = EffectDrawing.PointedStarRay;
            Vector2 eyeSc = sc + new Vector2(Facing * 5f, -11f);
            Main.spriteBatch.Draw(star, eyeSc, null, EffectDrawing.Emission(new Color(255, 28, 68), 0.95f * cAlpha), 0f, star.Size() * 0.5f, new Vector2((18f + 10f * pulse) / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(star, eyeSc, null, EffectDrawing.Emission(Color.White, 0.92f * cAlpha), 0f, star.Size() * 0.5f, new Vector2((8f + 4f * pulse) / star.Width, 1.6f / star.Height), SpriteEffects.None, 0f);
        }

        return false;
    }
}

/// <summary>
/// Скоростное теневое крест-копьё из полноэкранного залпа «ТЁМНОГО ЛЕГИОНА» (ПКМ Hecatomb).
/// Проходит сквозь блоки, чтобы рельеф не ломал сплошной шквал через весь экран.
/// </summary>
public sealed class HecatombLegionBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private float _seed;
    private bool _init;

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
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 1;
        Projectile.timeLeft = 58;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 8;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        HecatombProfile cfg = Profile?.Hecatomb ?? new HecatombProfile();
        modifiers.ScalingArmorPenetration += cfg.ArmorPenRatio;
    }

    public override void AI()
    {
        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 21.7f + Projectile.ai[0] * 11.3f;
        }

        _age++;
        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.75f, 0.08f, 0.30f));
            if (_age % 5 == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(4) ? EffectDrawing.HecatombCrimsonAshParticle : EffectDrawing.HecatombShadowInkParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(5f, 5f),
                    -Projectile.velocity * 0.12f,
                    scaleMult: Main.rand.NextFloat(0.60f, 1.15f),
                    lifetimeOverride: 10
                );
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
            EffectDrawing.SpawnHecatombBoltHit(target.Center, Projectile.rotation);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawHecatombLegionBolt(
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
