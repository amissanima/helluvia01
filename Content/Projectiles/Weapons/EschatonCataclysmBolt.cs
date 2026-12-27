#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// ЛКМ-снаряд ультимативного арбалета Eschaton ("Event Horizon Rail-Cataclysm"):
/// 1) В момент вылета прорезает через весь экран рельсовый разлом реальности с мгновенным уроном;
/// 2) Сам сверхбыстрый болт (extraUpdates = 3) несётся следом, разрывая воздух пространственными разломами;
/// 3) При первом попадании или встрече со стеной схлопывается в ДВОЙНУЮ СВЕРХНОВУЮ (350px)!
/// </summary>
public sealed class EschatonCataclysmBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 18;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int _age;
    private float _seed;
    private bool _railExecuted;
    private bool _detonated;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 26;
        Projectile.height = 26;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 3; // 136 px/тик!
        Projectile.ArmorPenetration = 40;
    }

    public override void AI()
    {
        if (!_railExecuted)
        {
            _railExecuted = true;
            _seed = Projectile.identity * 23.7f + 5.1f;
            FireInstantRailRift();
        }

        _age++;

        if (Projectile.velocity.LengthSquared() > 1f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(1.4f, 0.35f, 0.25f));
            if (_age % 3 == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.TartarusEmberParticle : EffectDrawing.UmbralDarkWispParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(12f, 12f),
                    -Projectile.velocity * 0.14f + Main.rand.NextVector2Circular(3.2f, 3.2f),
                    scaleMult: Main.rand.NextFloat(1.0f, 1.75f),
                    lifetimeOverride: 14
                );
            }
        }
    }

    private void FireInstantRailRift()
    {
        BowWeaponProfile? prof = Profile;
        EschatonProfile cfg = prof?.Eschaton ?? new EschatonProfile();
        Player owner = Main.player[Projectile.owner];
        Vector2 startWorld = Projectile.Center;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float angle = dir.ToRotation();

        float finalLen = cfg.LmbRailRangePx;
        const float step = 18f;
        for (float d = step; d <= cfg.LmbRailRangePx; d += step)
        {
            Vector2 probe = startWorld + dir * d;
            if (Collision.SolidCollision(probe - new Vector2(5f), 10, 10))
            {
                finalLen = d;
                break;
            }
        }

        Vector2 endWorld = startWorld + dir * finalLen;

        // Мгновенный рельсовый урон всем врагам вдоль прорезанного разлома!
        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);
            int railDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.LmbRailDamageMult));
            int hitDir = dir.X >= 0f ? 1 : -1;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                float col = 0f;
                if (!Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), startWorld, endWorld, cfg.LmbRailHitWidthPx, ref col))
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                owner.ApplyDamageToNPC(npc, railDmg, Projectile.knockBack * 0.9f, hitDir, crit, DamageClass.Ranged);

                if (!Main.dedServ)
                {
                    EffectDrawing.SpawnParallaxNeedleWave(
                        npc.Center, 12, 12f, 38f,
                        new Color(245, 22, 52), new Color(255, 226, 138), 0.90f, 8, 16, 1.25f,
                        coneAngle: angle, coneSpread: 0.85f
                    );
                }
            }
        }

        if (!Main.dedServ)
            EffectDrawing.SpawnEschatonRailBeam(startWorld, endWorld, angle);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        DetonateSupernova(target.whoAmI);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        DetonateSupernova(-1);
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        DetonateSupernova(-1);
    }

    private void DetonateSupernova(int directHitNpcIndex)
    {
        if (_detonated)
            return;
        _detonated = true;

        BowWeaponProfile? prof = Profile;
        EschatonProfile cfg = prof?.Eschaton ?? new EschatonProfile();
        Player owner = Main.player[Projectile.owner];
        Vector2 epicenter = Projectile.Center;
        float radius = cfg.LmbSupernovaRadiusPx; // 350px!
        float radiusSq = radius * radius;

        // Двойная Сверхновая — сокрушительный взрыв по радиусу 350px!
        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);
            int novaDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.LmbSupernovaDamageMult));

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epicenter, closest) > radiusSq)
                    continue;

                bool crit = i == directHitNpcIndex || Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, novaDmg, Projectile.knockBack * 1.4f, hitDir, crit, DamageClass.Ranged);
            }
        }

        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f, Volume = 1.0f }, epicenter);
        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.25f, Volume = 0.92f }, epicenter);
        SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = -0.22f, Volume = 0.90f }, epicenter);

        EffectDrawing.SpawnEschatonDoubleSupernova(epicenter, Projectile.rotation, radius);
        EffectDrawing.SpawnHoleCollapseLasers(epicenter, count: 10, minLengthPx: 180f, maxLengthPx: 440f, minLife: 20, maxLife: 32);

        EffectDrawing.SpawnParallaxNeedleWave(
            epicenter, count: 42, minSpeed: 14f, maxSpeed: 54f,
            glowColor: new Color(245, 22, 52), coreColor: new Color(255, 238, 178),
            drag: 0.90f, minLife: 14, maxLife: 26, lengthScale: 1.65f
        );
        EffectDrawing.SpawnParallaxNeedleWave(
            epicenter, count: 18, minSpeed: 18f, maxSpeed: 60f,
            glowColor: new Color(6, 0, 5), coreColor: new Color(255, 198, 92),
            drag: 0.91f, minLife: 12, maxLife: 22, lengthScale: 1.85f
        );

        ParticleSystem.SpawnBurst(EffectDrawing.TartarusEmberParticle, epicenter, 24, 4f, 18f, 1.2f, 2.2f);
        ParticleSystem.SpawnBurst(EffectDrawing.UmbralDarkWispParticle, epicenter, 16, 4f, 14f, 1.2f, 2.0f);

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            float sScale = prof?.ScreenEffectScale ?? 1f;
            WeaponScreenEffectSystem.TriggerImpactFrame(owner, epicenter, ticks: 3, withDesaturate: false, item: owner.HeldItem, weaponBaseScale: sScale);
            WeaponScreenEffectSystem.TriggerFisheye(owner, epicenter, -0.44f, 0.85f, 0.16f, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.TriggerPixelSort(owner, epicenter, 0.72f, Projectile.rotation, 0.10f, 0.28f, 0.18f, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.RequestSoftScreenFlash(owner, new Color(255, 168, 92), 0.18f, 1, 12, epicenter, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, epicenter, Projectile.rotation.ToRotationVector2(), 10.5f, 12f, 12, 1500f, "EschatonLmbNova", owner.HeldItem, sScale);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawEschatonCataclysmBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _age,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}
