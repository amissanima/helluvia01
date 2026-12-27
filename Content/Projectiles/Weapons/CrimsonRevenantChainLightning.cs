#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Graphics;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

public sealed class CrimsonRevenantChainLightning : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private readonly List<Vector2> _nodesWorld = new(8);
    private readonly HashSet<int> _visitedNpcIds = new();
    private bool _initialized;
    private int _age;
    private int _maxLife = 22;
    private float _seed;

    private Vector2 CursorWorld => new(Projectile.ai[0], Projectile.ai[1]);
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 22;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (!_initialized)
            InitializeChain();

        _age++;

        if (!Main.dedServ && _nodesWorld.Count >= 2)
        {
            float fade = 1f - Math.Clamp(_age / (float)_maxLife, 0f, 1f);
            Vector3 light = new Vector3(1.35f, 0.16f, 0.28f) * fade;
            for (int i = 0; i < _nodesWorld.Count; i++)
                Lighting.AddLight(_nodesWorld[i], light);
        }
    }

    private void InitializeChain()
    {
        _initialized = true;
        _seed = Projectile.identity * 23.17f + 7.4f;

        BowWeaponProfile? profile = Profile;
        ChainLightningAltProfile cfg = profile?.ChainLightningAlt ?? new ChainLightningAltProfile();
        RevenantMarkProfile markCfg = profile?.RevenantMark ?? new RevenantMarkProfile();

        _maxLife = Math.Max(12, cfg.DurationTicks);
        Projectile.timeLeft = _maxLife;

        Player owner = Main.player[Projectile.owner];
        Vector2 aimDir = Projectile.velocity.SafeNormalize(new Vector2(owner.active ? owner.direction : 1, 0f));
        Vector2 startPos = owner.active && !owner.dead
            ? CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (profile?.MuzzleForwardOffset ?? 22f)
            : Projectile.Center;

        _nodesWorld.Clear();
        _visitedNpcIds.Clear();
        _nodesWorld.Add(startPos);

        NPC? current = FindNearestEnemy(CursorWorld, startPos, cfg.FirstTargetSearchRadiusPx, _visitedNpcIds);

        if (current == null)
        {
            Vector2 toCursor = CursorWorld - startPos;
            float dist = Math.Clamp(toCursor.Length(), 160f, 640f);
            Vector2 endPoint = startPos + toCursor.SafeNormalize(aimDir) * dist;
            _nodesWorld.Add(endPoint);

            if (!Main.dedServ)
                EffectDrawing.SpawnCrimsonRevenantImpact(endPoint, (endPoint - startPos).ToRotation(), empowered: false);

            return;
        }

        DamageClass occult = ModContent.GetInstance<OccultDamageClass>();
        int critChance = (int)owner.GetTotalCritChance(occult);
        int maxHops = Math.Max(1, cfg.MaxChains);

        for (int hop = 0; hop < maxHops && current != null; hop++)
        {
            _visitedNpcIds.Add(current.whoAmI);
            Vector2 prevPos = _nodesWorld[^1];
            Vector2 hitPos = current.Center;
            _nodesWorld.Add(hitPos);

            if (Projectile.owner == Main.myPlayer)
            {
                bool isCrit = Main.rand.Next(100) < critChance;
                int hitDir = hitPos.X >= prevPos.X ? 1 : -1;
                owner.ApplyDamageToNPC(current, Projectile.damage, Projectile.knockBack, hitDir, isCrit, occult);

                if (current.active && current.life > 0)
                    current.GetGlobalNPC<CrimsonRevenantMarkGlobalNPC>().AddStack(current, Projectile.owner, markCfg);
            }

            if (!Main.dedServ)
            {
                float segAngle = (hitPos - prevPos).ToRotation();
                EffectDrawing.SpawnCrimsonRevenantImpact(hitPos, segAngle, empowered: hop == 0);
                ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, hitPos, 6, 2.5f, 8.5f, 1.0f, 1.7f);
                ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, hitPos, 6, 2f, 7f, 0.9f, 1.4f);

                EffectDrawing.SpawnParallaxNeedleWave(
                    hitPos,
                    count: hop == 0 ? 16 : 10,
                    minSpeed: 9f,
                    maxSpeed: 24f,
                    glowColor: profile?.PrimaryColor ?? new Color(238, 18, 48),
                    coreColor: profile?.AccentColor ?? new Color(255, 182, 68),
                    drag: 0.88f,
                    minLife: 8,
                    maxLife: 16,
                    lengthScale: 1.15f
                );
            }

            current = FindNearestEnemy(hitPos, hitPos, cfg.ChainJumpRadiusPx, _visitedNpcIds);
        }

        if (!Main.dedServ && Projectile.owner == Main.myPlayer)
        {
            float sScale = profile?.ScreenEffectScale ?? 1f;
            WeaponScreenEffectSystem.AddCameraPunch(owner, startPos, aimDir, 5.5f, 10f, 9, 900f, "RevenantChainPunch", owner.HeldItem, sScale);
            WeaponScreenEffectSystem.TriggerFisheye(owner, _nodesWorld[1], strength: 0.22f, radius: 0.55f, decay: 0.18f, item: owner.HeldItem, weaponBaseScale: sScale);
        }
    }

    private static NPC? FindNearestEnemy(Vector2 preferPoint, Vector2 maxOrigin, float maxRadius, HashSet<int> exclude)
    {
        NPC? best = null;
        float bestDistSq = maxRadius * maxRadius;
        float originLimitSq = (maxRadius * 1.45f) * (maxRadius * 1.45f);

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (exclude.Contains(i))
                continue;

            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0 || !npc.CanBeChasedBy())
                continue;

            if (Vector2.DistanceSquared(maxOrigin, npc.Center) > originLimitSq)
                continue;

            float dSq = Vector2.DistanceSquared(preferPoint, npc.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = npc;
            }
        }

        return best;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!_initialized || _nodesWorld.Count < 2)
            return false;

        BowWeaponProfile? cfg = Profile;
        float p = Math.Clamp(_age / (float)_maxLife, 0f, 1f);

        EffectDrawing.DrawCrimsonChainLightningArc(
            sb: Main.spriteBatch,
            nodesWorld: _nodesWorld,
            lifeProgress: p,
            seed: _seed,
            ageTicks: _age,
            darkColor: cfg?.DarkColor ?? new Color(8, 1, 6),
            primaryColor: cfg?.PrimaryColor ?? new Color(238, 18, 48),
            accentColor: cfg?.AccentColor ?? new Color(255, 182, 68),
            coreColor: cfg?.CoreColor ?? new Color(255, 234, 240),
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        return false;
    }
}
