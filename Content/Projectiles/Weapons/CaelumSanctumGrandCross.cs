#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Огромный святой крест (ПКМ Caelum Sanctum):
/// - При попадании в тайл застревает в нём и пульсирует нежной бело-серой святой энергией в радиусе 700px:
///   игрок внутри получает -30% урона, +30% FaithDamage, и 1 раз за область обновляет Holy Protection!
/// - При попадании в существо происходит мощнейший выброс святой энергии и накладывается Метка Серафима
///   (+10% получаемого урона на 60 секунд, стакается до 5 раз)!
/// </summary>
public sealed class CaelumSanctumGrandCross : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 16;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private bool _embeddedInTile;
    private bool _hitCreature;
    private bool _holyProtectionRefreshed;
    private int _age;
    private int _eruptionAge;
    private int _maxZoneTicks = 840;
    private float _seed;
    private float _fixedAngle;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public bool IsEmbeddedSanctuary => _embeddedInTile;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 34;
        Projectile.height = 34;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<FaithDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => (!_embeddedInTile && !_hitCreature) ? null : false;

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_embeddedInTile || _hitCreature)
            return false;

        EmbedIntoTile(oldVelocity);
        return false;
    }

    private void EmbedIntoTile(Vector2 incomingVel)
    {
        CaelumSanctumProfile cfg = Profile?.CaelumSanctum ?? new CaelumSanctumProfile();

        // Убираем предыдущую застрявшую область этого игрока, чтобы не стакать зоны бесконечно
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            if (i == Projectile.whoAmI) continue;
            Projectile other = Main.projectile[i];
            if (other.active && other.owner == Projectile.owner && other.type == Type
                && other.ModProjectile is CaelumSanctumGrandCross { IsEmbeddedSanctuary: true })
            {
                other.Kill();
            }
        }

        _embeddedInTile = true;
        _fixedAngle = incomingVel.LengthSquared() > 1f ? incomingVel.ToRotation() : Projectile.rotation;
        Projectile.Center += _fixedAngle.ToRotationVector2() * 10f;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        _maxZoneTicks = cfg.SanctuaryDurationTicks;
        Projectile.timeLeft = _maxZoneTicks;
        Projectile.netUpdate = true;

        if (!Main.dedServ)
        {
            Player owner = Main.player[Projectile.owner];
            float screenScale = Profile?.ScreenEffectScale ?? 1f;
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.15f, Volume = 1.0f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.35f, Volume = 0.72f }, Projectile.Center);

            ParticleSystem.Spawn(EffectDrawing.SanctumRingParticle, Projectile.Center, Vector2.Zero, scaleMult: 3.4f, lifetimeOverride: 24);
            ParticleSystem.SpawnBurst(EffectDrawing.SanctumMoteParticle, Projectile.Center, 26, 3f, 13f, 1.15f, 2.2f);
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 34, 12f, 38f,
                new Color(185, 194, 210), Color.White, 0.90f, 12, 24, 1.50f
            );

            if (owner.active && owner.whoAmI == Main.myPlayer)
            {
                WeaponScreenEffectSystem.RequestSoftScreenFlash(owner, new Color(235, 240, 250), 0.18f, 1, 12, Projectile.Center, owner.HeldItem, screenScale);
                WeaponScreenEffectSystem.TriggerFisheye(owner, Projectile.Center, -0.32f, 0.78f, 0.16f, owner.HeldItem, screenScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, Projectile.Center, _fixedAngle.ToRotationVector2(), 7.5f, 10f, 11, 1300f, "CaelumSanctuaryEmbed", owner.HeldItem, screenScale);
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (_embeddedInTile || _hitCreature)
            return;

        _hitCreature = true;
        _eruptionAge = 0;
        _fixedAngle = Projectile.velocity.LengthSquared() > 1f ? Projectile.velocity.ToRotation() : Projectile.rotation;
        Projectile.Center = target.Center;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 32;

        CaelumSanctumProfile cfg = Profile?.CaelumSanctum ?? new CaelumSanctumProfile();
        int stacks = target.GetGlobalNPC<CaelumSanctumGlobalNPC>().ApplySeraphMark(cfg.SeraphMarkMaxStacks, cfg.SeraphMarkDurationTicks);

        // Взрыв святой энергии по ближайшим целям вокруг попадания
        Player owner = Main.player[Projectile.owner];
        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            DamageClass faith = ModContent.GetInstance<FaithDamageClass>();
            int critChance = (int)owner.GetTotalCritChance(faith);
            float splashSq = 280f * 280f;
            int splashDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.75f));

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == target.whoAmI) continue;
                NPC other = Main.npc[i];
                if (!other.active || other.friendly || other.dontTakeDamage || other.life <= 0)
                    continue;
                if (Vector2.DistanceSquared(target.Center, other.Center) > splashSq)
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                owner.ApplyDamageToNPC(other, splashDmg, Projectile.knockBack * 0.8f, other.Center.X >= target.Center.X ? 1 : -1, crit, faith);
            }
        }

        if (!Main.dedServ)
        {
            float screenScale = Profile?.ScreenEffectScale ?? 1f;
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 1.0f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.10f, Volume = 1.0f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.35f, Volume = 0.85f }, target.Center);

            CombatText.NewText(target.Hitbox, new Color(245, 248, 255), $"Seraph's Brand ({stacks}/{cfg.SeraphMarkMaxStacks})", dramatic: true);

            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 54, 16f, 52f, new Color(185, 194, 210), Color.White, 0.90f, 14, 28, 1.75f);
            ParticleSystem.SpawnBurst(EffectDrawing.SanctumMoteParticle, target.Center, 28, 3f, 16f, 1.3f, 2.5f);
            ParticleSystem.SpawnBurst(EffectDrawing.SanctumNeedleParticle, target.Center, 26, 6f, 22f, 1.1f, 1.9f);
            ParticleSystem.Spawn(EffectDrawing.SanctumRingParticle, target.Center, Vector2.Zero, scaleMult: 3.0f, lifetimeOverride: 20);

            if (owner.active && owner.whoAmI == Main.myPlayer)
            {
                WeaponScreenEffectSystem.TriggerImpactFrame(owner, target.Center, 3, false, owner.HeldItem, screenScale);
                WeaponScreenEffectSystem.RequestSoftScreenFlash(owner, new Color(242, 246, 255), 0.28f, 1, 13, target.Center, owner.HeldItem, screenScale);
                WeaponScreenEffectSystem.TriggerFisheye(owner, target.Center, -0.52f, 0.92f, 0.14f, owner.HeldItem, screenScale);
                WeaponScreenEffectSystem.TriggerPixelSort(owner, target.Center, 0.82f, _fixedAngle, 0.11f, 0.28f, 0.16f, owner.HeldItem, screenScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, target.Center, _fixedAngle.ToRotationVector2(), 12.5f, 11f, 15, 1600f, "CaelumSeraphEruption", owner.HeldItem, screenScale);
            }
        }
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _seed = Projectile.identity * 27.9f + 4.1f;
            _fixedAngle = Projectile.velocity.LengthSquared() > 1f ? Projectile.velocity.ToRotation() : 0f;
            Projectile.rotation = _fixedAngle;
        }

        _age++;

        if (_hitCreature)
        {
            _eruptionAge++;
            if (!Main.dedServ)
            {
                float fade = 1f - Math.Clamp(_eruptionAge / 32f, 0f, 1f);
                Lighting.AddLight(Projectile.Center, new Vector3(1.8f, 1.85f, 2.0f) * fade);
            }
            return;
        }

        if (_embeddedInTile)
        {
            CaelumSanctumProfile cfg = Profile?.CaelumSanctum ?? new CaelumSanctumProfile();
            Player owner = Main.player[Projectile.owner];
            float rSq = cfg.SanctuaryRadiusPx * cfg.SanctuaryRadiusPx;

            if (owner.active && !owner.dead && Vector2.DistanceSquared(owner.Center, Projectile.Center) <= rSq)
            {
                CaelumSanctumPlayer csp = owner.GetModPlayer<CaelumSanctumPlayer>();
                csp.ApplySanctuaryPresence(cfg.SanctuaryDamageReduction, cfg.SanctuaryFaithDamageBonus);

                // Обновляет Holy Protection ровно 1 раз за эту область!
                if (!_holyProtectionRefreshed)
                {
                    _holyProtectionRefreshed = true;
                    csp.RefreshHolyProtectionOnce(Projectile.Center);
                }
            }

            if (!Main.dedServ)
            {
                Lighting.AddLight(Projectile.Center, new Vector3(1.25f, 1.30f, 1.42f));
                if (_age % 5 == 0)
                {
                    Vector2 pPos = Projectile.Center + Main.rand.NextVector2Circular(cfg.SanctuaryRadiusPx * 0.85f, cfg.SanctuaryRadiusPx * 0.85f);
                    ParticleSystem.Spawn(
                        EffectDrawing.SanctumMoteParticle,
                        pPos,
                        new Vector2(Main.rand.NextFloat(-0.7f, 0.7f), Main.rand.NextFloat(-2.2f, -0.6f)),
                        scaleMult: Main.rand.NextFloat(0.75f, 1.45f),
                        lifetimeOverride: Main.rand.Next(24, 42)
                    );
                }
            }

            return;
        }

        // В полёте к тайлу или врагу
        if (Projectile.velocity.LengthSquared() > 1f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(1.45f, 1.50f, 1.65f));
            if (_age % 2 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.SanctumMoteParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(16f, 16f),
                    -Projectile.velocity * 0.14f + Main.rand.NextVector2Circular(2f, 2f),
                    scaleMult: Main.rand.NextFloat(0.95f, 1.65f),
                    lifetimeOverride: Main.rand.Next(14, 24)
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (_hitCreature)
        {
            float p = Math.Clamp(_eruptionAge / 32f, 0f, 1f);
            EffectDrawing.DrawCaelumSeraphicEruption(
                Main.spriteBatch,
                Projectile.Center,
                _fixedAngle,
                p,
                _seed,
                Main.GameViewMatrix.TransformationMatrix
            );
            return false;
        }

        if (_embeddedInTile)
        {
            CaelumSanctumProfile cfg = Profile?.CaelumSanctum ?? new CaelumSanctumProfile();
            float lifeRem01 = Math.Clamp(Projectile.timeLeft / (float)Math.Max(1, _maxZoneTicks), 0f, 1f);
            EffectDrawing.DrawCaelumSanctuaryZone(
                Main.spriteBatch,
                Projectile.Center,
                _fixedAngle,
                cfg.SanctuaryRadiusPx,
                lifeRem01,
                _seed,
                Main.GameViewMatrix.TransformationMatrix
            );
            return false;
        }

        EffectDrawing.DrawGracefulNeedleCross(
            Main.spriteBatch,
            Projectile.Center,
            Projectile.rotation,
            scale: 1.95f,
            pulsePhase: _seed,
            opacity: 1f,
            trailWorld: _trail.AsSpan(0, _trailCount),
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        return false;
    }
}
