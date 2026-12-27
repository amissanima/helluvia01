#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

public sealed class CaelumSanctumNeedleCross : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 16;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int _age;
    private float _seed;
    private int _slotIndex;
    private bool _isEcho;
    private bool _launched;
    private int _lockedNpcIndex = -1;

    private static uint _lastImpactFeedbackTick;

    private static readonly Vector2[] FormationOffsets =
    {
        new(-28f, -60f),
        new(-46f, -34f),
        new(-58f, -4f),
        new(-46f, 28f),
        new(-28f, 54f),
        new(-70f, -46f)
    };

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public bool IsHoveringForOwner(int ownerWhoAmI) =>
        Projectile.active && Projectile.owner == ownerWhoAmI && !_launched && Projectile.ai[0] < 0.5f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1900;
    }

    public override void SetDefaults()
    {
        Projectile.width = 26;
        Projectile.height = 26;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<FaithDamageClass>();
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
    }

    public override bool? CanDamage() => _launched ? null : false;

    public void LaunchToward(Vector2 targetWorld, int lockedNpcIndex, float speed)
    {
        if (_launched)
            return;

        _launched = true;
        Projectile.ai[0] = 1f;
        _lockedNpcIndex = lockedNpcIndex;
        Vector2 dir = (targetWorld - Projectile.Center).SafeNormalize(Projectile.rotation.ToRotationVector2());
        Projectile.velocity = dir * speed;
        Projectile.rotation = dir.ToRotation();
        Projectile.timeLeft = 110;
        Projectile.netUpdate = true;

        if (!Main.dedServ)
        {
            // Импактный, красивый срыв игла-креста: кольцо + крест-вспышка + белые иглы!
            EffectDrawing.SpawnCaelumLaunchFlare(Projectile.Center, dir.ToRotation());
            ParticleSystem.Spawn(EffectDrawing.SanctumRingParticle, Projectile.Center, Vector2.Zero, scaleMult: 0.92f, lifetimeOverride: 12);
            ParticleSystem.SpawnBurst(EffectDrawing.SanctumMoteParticle, Projectile.Center, 8, 2.0f, 8.5f, 0.85f, 1.45f);
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center,
                count: 10,
                minSpeed: 10f,
                maxSpeed: 26f,
                glowColor: new Color(210, 218, 232),
                coreColor: Color.White,
                drag: 0.89f,
                minLife: 7,
                maxLife: 14,
                lengthScale: 0.92f,
                coneAngle: dir.ToRotation() + MathHelper.Pi,
                coneSpread: 0.85f
            );
        }
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _seed = Projectile.identity * 17.3f + 3.7f;
            if (Projectile.ai[0] >= 1.5f)
            {
                _isEcho = true;
                _launched = true;
                _lockedNpcIndex = (int)Projectile.ai[1] - 1;
                Projectile.rotation = Projectile.velocity.ToRotation();
                Projectile.timeLeft = 110;
            }
            else
            {
                _slotIndex = Math.Clamp((int)Projectile.ai[1], 0, FormationOffsets.Length - 1);
                Player initOwner = Main.player[Projectile.owner];
                if (initOwner.active && initOwner.whoAmI == Main.myPlayer)
                    Projectile.rotation = (Main.MouseWorld - Projectile.Center).SafeNormalize(new Vector2(initOwner.direction, 0f)).ToRotation();
            }
        }

        _age++;
        Player owner = Main.player[Projectile.owner];

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(1.02f, 1.05f, 1.15f) * (_launched ? 1.15f : 0.86f));

        if (!_launched)
        {
            if (!owner.active || owner.dead)
            {
                Projectile.Kill();
                return;
            }

            Projectile.timeLeft = 120;

            Vector2 baseOff = FormationOffsets[_slotIndex];
            Vector2 orientedOff = new(baseOff.X * owner.direction, baseOff.Y);
            float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 4.5f + _seed) * 4.5f;
            Vector2 desired = CustomBowWeapon.GetPlayerVisualAnchor(owner) + orientedOff + new Vector2(0f, bob);

            Projectile.Center = Vector2.Lerp(Projectile.Center, desired, 0.24f);
            Projectile.velocity = Vector2.Zero;

            // Наводим длинное острие креста строго ВПЕРЁД в точку курсора!
            Vector2 aimDir = owner.whoAmI == Main.myPlayer
                ? (Main.MouseWorld - Projectile.Center).SafeNormalize(new Vector2(owner.direction, 0f))
                : new Vector2(owner.direction, 0f);
            Projectile.rotation = Projectile.rotation.AngleLerp(aimDir.ToRotation(), 0.32f);

            if (!Main.dedServ && _age % 4 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.SanctumMoteParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(15f, 11f),
                    new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(0.6f, 2.2f)),
                    scaleMult: Main.rand.NextFloat(0.60f, 1.12f),
                    lifetimeOverride: Main.rand.Next(18, 30)
                );
            }

            return;
        }

        CaelumSanctumProfile cfg = Profile?.CaelumSanctum ?? new CaelumSanctumProfile();
        NPC? target = ResolveTarget(cfg.NeedleHomingRangePx);

        if (target != null)
        {
            Vector2 toTarget = (target.Center - Projectile.Center).SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX));
            float speed = MathF.Max(Projectile.velocity.Length(), cfg.NeedleLaunchSpeed);
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, toTarget * speed, 0.36f);
        }

        if (Projectile.velocity.LengthSquared() > 1f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        PushTrail(Projectile.Center);

        if (!Main.dedServ && _age % 2 == 0)
        {
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.SanctumMoteParticle : EffectDrawing.SanctumNeedleParticle,
                Projectile.Center + Main.rand.NextVector2Circular(7f, 7f),
                -Projectile.velocity * 0.12f + Main.rand.NextVector2Circular(1.4f, 1.4f),
                scaleMult: Main.rand.NextFloat(0.70f, 1.25f),
                lifetimeOverride: Main.rand.Next(10, 18)
            );
        }
    }

    private NPC? ResolveTarget(float searchRadius)
    {
        if ((uint)_lockedNpcIndex < Main.maxNPCs)
        {
            NPC cand = Main.npc[_lockedNpcIndex];
            if (cand.active && !cand.friendly && !cand.dontTakeDamage && cand.life > 0 && cand.CanBeChasedBy())
                return cand;
        }

        NPC? best = null;
        float bestSq = searchRadius * searchRadius;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0 || !npc.CanBeChasedBy())
                continue;

            float dSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = npc;
            }
        }

        if (best != null)
            _lockedNpcIndex = best.whoAmI;
        return best;
    }

    private void PushTrail(Vector2 pos)
    {
        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = pos;
        _trailCount = keep + 1;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        CaelumSanctumProfile cfg = Profile?.CaelumSanctum ?? new CaelumSanctumProfile();

        if (owner.active && !owner.dead)
        {
            CaelumSanctumPlayer csp = owner.GetModPlayer<CaelumSanctumPlayer>();
            csp.BindEnemyToHolyThread(
                target,
                maxLinks: cfg.MaxLinkedEnemies,
                durationTicks: cfg.LinkDurationTicks,
                baseCrossDamage: Projectile.damage,
                baseKnockback: Projectile.knockBack,
                sourceItemType: SourceItemType,
                canSpawnDeathEcho: !_isEcho
            );

            if (target.life <= 0 || !target.active)
                csp.TryTriggerDeathEchoFor(target);
        }

        if (!Main.dedServ)
        {
            Vector2 flightDir = Projectile.velocity.SafeNormalize(Projectile.rotation.ToRotationVector2());
            float flightAng = flightDir.ToRotation();
            // Точка выхода строго ИЗ СПИНЫ моба по направлению пролёта иглы!
            Vector2 exitBackPos = target.Center + flightDir * (MathF.Max(target.width, target.height) * 0.46f);

            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.50f, Volume = 0.72f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.65f, Volume = 0.55f }, target.Center);

            // 1. Большой вылет святой энергии в виде КРЕСТА из спины моба!
            EffectDrawing.SpawnCaelumExitCrossBurst(exitBackPos, flightAng, scale: 1.05f);

            // 2. Белые ParallaxNeedle, срывающиеся мощным конусом ИЗ СПИНЫ моба + круговой разлёт!
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: exitBackPos,
                count: 20,
                minSpeed: 14f,
                maxSpeed: 40f,
                glowColor: new Color(215, 222, 236),
                coreColor: Color.White,
                drag: 0.90f,
                minLife: 10,
                maxLife: 20,
                lengthScale: 1.42f,
                coneAngle: flightAng,
                coneSpread: 0.92f
            );
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: exitBackPos,
                count: 10,
                minSpeed: 10f,
                maxSpeed: 28f,
                glowColor: new Color(200, 208, 224),
                coreColor: Color.White,
                drag: 0.89f,
                minLife: 8,
                maxLife: 16,
                lengthScale: 1.15f
            );

            ParticleSystem.Spawn(EffectDrawing.SanctumRingParticle, exitBackPos, Vector2.Zero, scaleMult: 1.45f, lifetimeOverride: 15);
            ParticleSystem.SpawnBurst(EffectDrawing.SanctumMoteParticle, exitBackPos, 14, 3f, 12f, 0.95f, 1.75f);
            ParticleSystem.SpawnBurst(EffectDrawing.SanctumNeedleParticle, exitBackPos, 12, 5f, 16f, 0.95f, 1.55f);

            if (Projectile.owner == Main.myPlayer && owner.active && Main.GameUpdateCount - _lastImpactFeedbackTick >= 6)
            {
                _lastImpactFeedbackTick = Main.GameUpdateCount;
                float sScale = Profile?.ScreenEffectScale ?? 1f;
                WeaponScreenEffectSystem.AddCameraPunch(owner, exitBackPos, flightDir, 3.8f, 11f, 7, 1000f, "CaelumCrossImpact", owner.HeldItem, sScale);
                WeaponScreenEffectSystem.TriggerFisheye(owner, exitBackPos, 0.14f, 0.44f, 0.22f, owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float intro = Math.Clamp(_age / 10f, 0.15f, 1f);
        float scale = (_launched ? 0.98f : 0.86f) * intro;

        EffectDrawing.DrawGracefulNeedleCross(
            Main.spriteBatch,
            Projectile.Center,
            Projectile.rotation,
            scale,
            _seed,
            intro,
            _launched ? _trail.AsSpan(0, _trailCount) : default,
            Main.GameViewMatrix.TransformationMatrix
        );

        return false;
    }
}
