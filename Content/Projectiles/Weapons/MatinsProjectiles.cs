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
/// Лунный мотылёк арбалета Matins (макс. 3 живых):
/// - Кружит вокруг персонажа на дистанции ~300px по кругу;
/// - Если в него попадает свой серебряный крест — мотылёк исчезает, а крест вспыхивает, ускоряется и получает 100% крит +30% взрыв!
/// - Если сквозь мотылька пролетает вражеский снаряд — мотылёк погибает, а снаряд наносит игроку на 15% меньше урона!
/// </summary>
public sealed class MatinsLunarMoth : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private int _age;
    private float _orbitAngle;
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
        Projectile.width = 34;
        Projectile.height = 34;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<FaithDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 1800; // Долгоживущий орбитальный спутник (до 30с, пока не использован / не пожертвован)
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        MatinsProfile cfg = Profile?.Matins ?? new MatinsProfile();

        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 23.7f + 4.1f;
            _orbitAngle = (Projectile.Center - owner.Center).SafeNormalize(Vector2.UnitX).ToRotation();
            EnforceMothCap(Projectile.owner, cfg.MaxActiveMoths);
        }

        _age++;
        _orbitAngle = MathHelper.WrapAngle(_orbitAngle + 0.026f);

        // Плавная круговая орбита вокруг игрока на дистанции ~300px!
        Vector2 desiredPos = owner.MountedCenter + _orbitAngle.ToRotationVector2() * cfg.MothOrbitRadiusPx;
        Projectile.Center = Vector2.Lerp(Projectile.Center, desiredPos, _age < 25 ? 0.10f : 0.22f);
        Projectile.velocity = Vector2.Zero;

        // Проверяем вражеские снаряды, пролетающие сквозь мотылька -> жертва мотылька и -15% урона снаряду!
        if (Projectile.owner == Main.myPlayer)
        {
            const float interceptR = 34f;
            const float interceptRSq = interceptR * interceptR;

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile hostile = Main.projectile[i];
                if (!hostile.active || !hostile.hostile || hostile.damage <= 0)
                    continue;
                if (Vector2.DistanceSquared(Projectile.Center, hostile.Center) > interceptRSq)
                    continue;

                if (hostile.TryGetGlobalProjectile(out MatinsWeakenedProjectile wp) && wp.TryWeaken(cfg.MothProjectileDamageCut))
                {
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.55f, Volume = 0.72f }, Projectile.Center);
                        EffectDrawing.SpawnMatinsMothSacrifice(Projectile.Center);
                    }
                    Projectile.Kill();
                    return;
                }
            }
        }

        if (!Main.dedServ && _age % 6 == 0)
        {
            ParticleSystem.Spawn(
                EffectDrawing.MatinsMothDustParticle,
                Projectile.Center + Main.rand.NextVector2Circular(12f, 12f),
                Main.rand.NextVector2Circular(1.0f, 1.0f),
                scaleMult: Main.rand.NextFloat(0.45f, 0.85f),
                lifetimeOverride: 16
            );
        }
    }

    private void EnforceMothCap(int owner, int maxMoths)
    {
        int count = 0;
        int oldestIdx = -1;
        int lowestTime = int.MaxValue;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != owner || p.type != Type) continue;
            count++;
            if (i != Projectile.whoAmI && p.timeLeft < lowestTime)
            {
                lowestTime = p.timeLeft;
                oldestIdx = i;
            }
        }

        if (count > maxMoths && oldestIdx >= 0)
            Main.projectile[oldestIdx].Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float open01 = MathHelper.SmoothStep(0f, 1f, Math.Clamp(_age / 12f, 0f, 1f))
            * MathHelper.SmoothStep(0f, 1f, Math.Clamp(Projectile.timeLeft / 18f, 0f, 1f));
        EffectDrawing.DrawMatinsLunarMoth(Main.spriteBatch, Projectile.Center, _orbitAngle + MathHelper.PiOver2, open01, _seed, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }
}

/// <summary>
/// Большой серебряный святой крест (ЛКМ Matins):
/// - При попадании в тайл спавнит 1 лунного мотылька (если крест НЕ был усилен);
/// - При попадании по любому мотыльку: мотылёк исчезает, крест вспыхивает, резко ускоряется с потоком частиц назад,
///   а при столкновении с врагом или тайлом взрывается святым взрывом (100% КРИТ + 30% урона)!
/// </summary>
public sealed class MatinsHolyCross : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private bool _empowered;
    private bool _detonated;
    private Vector2 _prevCenter;
    private bool _hasPrev;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<FaithDamageClass>();
        Projectile.penetrate = 1;
        Projectile.timeLeft = 220;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
    }

    public override void AI()
    {
        if (!_hasPrev)
        {
            _hasPrev = true;
            _prevCenter = Projectile.Center;
        }

        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        MatinsProfile cfg = Profile?.Matins ?? new MatinsProfile();

        // Проверяем пробитие собственного лунного мотылька!
        if (!_empowered && Projectile.owner == Main.myPlayer)
        {
            int mothType = ModContent.ProjectileType<MatinsLunarMoth>();
            float catchRSq = cfg.MothCatchRadiusPx * cfg.MothCatchRadiusPx;
            Vector2 ab = Projectile.Center - _prevCenter;
            float abLenSq = ab.LengthSquared();

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile m = Main.projectile[i];
                if (!m.active || m.owner != Projectile.owner || m.type != mothType)
                    continue;

                float t = abLenSq > 0.001f ? Math.Clamp(Vector2.Dot(m.Center - _prevCenter, ab) / abLenSq, 0f, 1f) : 0f;
                Vector2 closest = _prevCenter + ab * t;
                if (Vector2.DistanceSquared(m.Center, closest) > catchRSq)
                    continue;

                // Мотылёк исчезает, а крест резко ускоряется, вспыхивает и выбрасывает частицы назад!
                Vector2 mothPos = m.Center;
                m.Kill();
                EmpowerByMoth(mothPos, cfg);
                break;
            }
        }

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;
        _prevCenter = Projectile.Center;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, _empowered ? new Vector3(1.15f, 1.32f, 1.55f) : new Vector3(0.85f, 0.96f, 1.15f));
            if (_empowered)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.MatinsSilverPetalParticle : EffectDrawing.MatinsMothDustParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(12f, 12f),
                    -Projectile.velocity * 0.25f + Main.rand.NextVector2Circular(3.2f, 3.2f),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.35f),
                    lifetimeOverride: 13
                );
            }
        }
    }

    private void EmpowerByMoth(Vector2 mothPos, MatinsProfile cfg)
    {
        _empowered = true;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Projectile.extraUpdates = 2;
        Projectile.velocity = dir * (cfg.CrossBoostedSpeed / 1.5f); // С extraUpdates=2 -> безумно резкое ускорение!
        Projectile.damage = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.EmpoweredDamageMult)); // +30% урона!
        Projectile.timeLeft = 140;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.55f, Volume = 0.95f }, mothPos);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.45f, Volume = 0.80f }, mothPos);
            EffectDrawing.SpawnMatinsMothBoostConsume(mothPos, dir.ToRotation());
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (_empowered)
            modifiers.SetCrit(); // Гарантированный 100% КРИТ!
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (_empowered)
            DetonateHolyBlast(target.Center, target.whoAmI);
        else if (!Main.dedServ)
            ParticleSystem.SpawnBurst(EffectDrawing.MatinsSilverPetalParticle, target.Center, 7, 2.5f, 10f, 0.60f, 1.15f);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_empowered)
        {
            DetonateHolyBlast(Projectile.Center, -1);
            return true;
        }

        // При столкновении обычного креста с тайлом — спавнит 1 лунного мотылька!
        if (Projectile.owner == Main.myPlayer)
        {
            Vector2 spawnPos = Projectile.Center - oldVelocity.SafeNormalize(Vector2.UnitX) * 14f;
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                spawnPos,
                Vector2.Zero,
                ModContent.ProjectileType<MatinsLunarMoth>(),
                0,
                0f,
                Projectile.owner,
                ai0: 0f,
                ai1: 0f,
                ai2: SourceItemType
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.35f, Volume = 0.65f }, spawnPos);
                EffectDrawing.SpawnMatinsMothBorn(spawnPos);
            }
        }
        return true;
    }

    private void DetonateHolyBlast(Vector2 epicenter, int directHitNpc)
    {
        if (_detonated) return;
        _detonated = true;

        MatinsProfile cfg = Profile?.Matins ?? new MatinsProfile();
        float r = cfg.EmpoweredBlastRadiusPx; // 195px!
        float rSq = r * r;
        Player owner = Main.player[Projectile.owner];

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == directHitNpc) continue;
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epicenter, closest) > rSq)
                    continue;

                int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, Projectile.damage, Projectile.knockBack * 1.35f, hitDir, crit: true, ModContent.GetInstance<FaithDamageClass>());
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.25f, Volume = 0.90f }, epicenter);
            SoundEngine.PlaySound(SoundID.Item35 with { Pitch = 0.35f, Volume = 0.85f }, epicenter);
            EffectDrawing.SpawnMatinsEmpoweredHolyBlast(epicenter, r);
            if (Projectile.owner == Main.myPlayer && owner.active)
            {
                float sScale = Profile?.ScreenEffectScale ?? 0.94f;
                WeaponScreenEffectSystem.TriggerFisheye(owner, epicenter, -0.26f, 0.72f, 0.16f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, epicenter, Vector2.Zero, 6.4f, 10f, 8, 1250f, "MatinsBlast", owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawMatinsSilverHolyCross(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _empowered,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// ЛКМ-холдаут святого арбалета Matins: 1.2 сек (72 тика) зарядка -> большой серебряный святой крест!
/// </summary>
public sealed class MatinsHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Matins.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;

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
        Projectile.DamageType = ModContent.GetInstance<FaithDamageClass>();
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
        MatinsProfile cfg = prof?.Matins ?? new MatinsProfile();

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
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * owner.direction);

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
        if (!Main.dedServ && _ticks % 5 == 0)
        {
            Vector2 mz = Projectile.Center + aimDir * 28f;
            Vector2 off = Main.rand.NextVector2CircularEdge(46f, 46f);
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.MatinsMothDustParticle : EffectDrawing.MatinsSilverPetalParticle,
                mz + off,
                -off * 0.14f,
                scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                lifetimeOverride: 10
            );
        }

        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
        if (_ticks >= reqTicks)
        {
            Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 30f;
            if (owner.whoAmI == Main.myPlayer)
            {
                int finalDmg = Projectile.damage;
                float finalKb = Projectile.knockBack;

                CrossbowPlayer cb = owner.GetModPlayer<CrossbowPlayer>();
                bool foundAmmo;
                cb.AllowBoltConsumptionNow = true;
                try
                {
                    foundAmmo = owner.PickAmmo(owner.HeldItem, out _, out _, out int pDmg, out float pKb, out _, dontConsume: false);
                    if (foundAmmo) { finalDmg = Math.Max(1, pDmg); finalKb = pKb; }
                }
                finally { cb.AllowBoltConsumptionNow = false; }

                if (foundAmmo)
                {
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        muzzle,
                        aimDir * cfg.CrossBaseSpeed,
                        ModContent.ProjectileType<MatinsHolyCross>(),
                        finalDmg,
                        finalKb,
                        owner.whoAmI,
                        ai0: 0f,
                        ai1: 0f,
                        ai2: SourceItemType
                    );
                }
            }

            if (!owner.mount.Active)
            {
                Vector2 kick = -aimDir * 1.8f;
                if (owner.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
                owner.velocity += kick;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = 0.25f, Volume = 0.85f }, muzzle);
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.40f, Volume = 0.65f }, muzzle);
                EffectDrawing.SpawnMatinsLmbMuzzle(muzzle, _aimAngle);
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 3.6f, 9f, 6, 950f, "MatinsShot", owner.HeldItem, prof?.ScreenEffectScale ?? 0.94f);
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
        MatinsProfile cfg = prof?.Matins ?? new MatinsProfile();
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);
        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * 0.94f, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            EffectDrawing.DrawMatinsChargeVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, Projectile.identity * 17.3f, Main.GameViewMatrix.TransformationMatrix);
        }

        return false;
    }
}

/// <summary>
/// ПКМ арбалета Matins (КД 40с, живёт 5.0с = 300 тиков):
/// Красивый, нежный, большой-широкий и медленно плывущий горизонтально в сторону выстрела святой луч,
/// уходящий вверх за верхний край экрана + 200px!
/// </summary>
public sealed class MatinsGracefulBeam : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private int _age;
    private int _maxAge = 300;
    private float _baseY;
    private float _seed;

    private float DriftSign => Projectile.ai[0] < 0f ? -1f : 1f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 160;
        Projectile.height = 160;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<FaithDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 300;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    private (Vector2 bottom, Vector2 top) ResolveColumnEndpoints(MatinsProfile cfg)
    {
        float x = Projectile.Center.X;
        float bottomY = _baseY + 80f;
        // Уходит за верхний край экрана + 200px!
        float screenTopY = Main.screenPosition.Y - cfg.BeamAboveScreenPx;
        float topY = MathF.Min(bottomY - 760f, screenTopY);
        return (new Vector2(x, bottomY), new Vector2(x, topY));
    }

    public override void AI()
    {
        MatinsProfile cfg = Profile?.Matins ?? new MatinsProfile();

        if (_age == 0)
        {
            _seed = Projectile.identity * 27.9f + 3.1f;
            _maxAge = Math.Max(60, cfg.BeamDurationTicks); // 300 тиков = 5.0 сек!
            Projectile.timeLeft = _maxAge;
            _baseY = Projectile.Center.Y;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.25f, Volume = 0.95f }, Projectile.Center);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.45f, Volume = 0.78f }, Projectile.Center);
            }
        }

        _age++;

        // Медленно и грациозно плывёт горизонтально в сторону, куда был выпущен!
        Projectile.Center += new Vector2(DriftSign * cfg.BeamDriftSpeedPx, 0f);

        (Vector2 botWorld, Vector2 topWorld) = ResolveColumnEndpoints(cfg);

        // Плавный тикающий Faith-урон по всей ширине и высоте небесной завесы
        if (_age % Math.Max(4, cfg.BeamTickInterval) == 1 && Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            if (owner.active)
            {
                int tickDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.BeamTickDamageMult));
                int critChance = (int)owner.GetTotalCritChance<FaithDamageClass>();
                float dummy = 0f;

                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC npc = Main.npc[i];
                    if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                        continue;
                    if (!Collision.CheckAABBvLineCollision(npc.position, npc.Size, botWorld, topWorld, cfg.BeamWidthPx, ref dummy))
                        continue;

                    bool crit = Main.rand.Next(100) < critChance;
                    int hitDir = DriftSign >= 0f ? 1 : -1;
                    owner.ApplyDamageToNPC(npc, tickDmg, 1.5f, hitDir, crit, ModContent.GetInstance<FaithDamageClass>());

                    if (!Main.dedServ)
                        ParticleSystem.SpawnBurst(EffectDrawing.MatinsSilverPetalParticle, npc.Center, 3, 2f, 8f, 0.55f, 1.05f);
                }
            }
        }

        if (!Main.dedServ && _age % 2 == 0)
        {
            float y = MathHelper.Lerp(botWorld.Y, topWorld.Y, Main.rand.NextFloat(0.05f, 0.90f));
            Vector2 pt = new(botWorld.X + Main.rand.NextFloat(-cfg.BeamWidthPx * 0.48f, cfg.BeamWidthPx * 0.48f), y);
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.MatinsMothDustParticle : EffectDrawing.MatinsSilverPetalParticle,
                pt,
                new Vector2(DriftSign * 0.9f + Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-4.2f, -1.2f)),
                scaleMult: Main.rand.NextFloat(0.55f, 1.20f),
                lifetimeOverride: 22
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        MatinsProfile cfg = Profile?.Matins ?? new MatinsProfile();
        (Vector2 botWorld, Vector2 topWorld) = ResolveColumnEndpoints(cfg);
        float lifeP = Math.Clamp(_age / (float)Math.Max(1, _maxAge), 0f, 1f);

        EffectDrawing.DrawMatinsGracefulBeam(
            Main.spriteBatch,
            botWorld,
            topWorld,
            cfg.BeamWidthPx,
            lifeP,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}
