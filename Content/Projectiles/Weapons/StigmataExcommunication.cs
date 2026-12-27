#nullable enable
using System;
using System.Collections.Generic;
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
/// ПКМ арбалета Stigmata — "EXCOMMUNICATION: Звон Анафемы":
/// - Взрыв ПКМ (крест-разломы на гвоздях и финальное Распятие 4/4) увеличен в 2 раза + 25% за каждого моба внутри площади!
/// - Blood Choir (если цепи целы и внутри есть враги) убирает зарядку арбалета и даёт +25% скорострельности!
/// </summary>
public sealed class StigmataExcommunication : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int Phase1EndTick = 18;
    private const int Phase3FinaleTick = 33;
    private const int TotalTicks = 63;

    private readonly List<Projectile> _lockedNails = new(6);
    private readonly List<Vector2> _snapshotPositions = new(6);
    private readonly List<float> _snapshotAngles = new(6);

    private int _age;
    private int _nailCount;
    private int _enemiesInsideAreaAtSnap;
    private bool _allChainsIntactAtSnap;
    private Vector2 _centroidWorld;
    private bool _phase2Done;
    private bool _phase3Done;

    public float StringTension01 => _age < Phase1EndTick
        ? MathHelper.SmoothStep(0f, 1f, Math.Clamp(_age / (float)Phase1EndTick, 0f, 1f))
        : 0f;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = TotalTicks;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        BowWeaponProfile? prof = Profile;
        StigmataProfile cfg = prof?.Stigmata ?? new StigmataProfile();
        float sScale = prof?.ScreenEffectScale ?? 1f;

        if (_age == 0)
        {
            _lockedNails.Clear();
            StigmataNailProjectile.CollectOwnerEmbeddedNails(Projectile.owner, ModContent.ProjectileType<StigmataNailProjectile>(), _lockedNails);
            _nailCount = _lockedNails.Count;
            if (_nailCount == 0)
            {
                Projectile.Kill();
                return;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -0.60f, Volume = 0.95f }, owner.Center);
                SoundEngine.PlaySound(SoundID.Unlock with { Pitch = -0.45f, Volume = 0.85f }, owner.Center);

                if (Projectile.owner == Main.myPlayer && owner.active)
                    WeaponScreenEffectSystem.TriggerFisheye(owner, owner.Center, -0.22f, 0.72f, 0.14f, owner.HeldItem, sScale);
            }
        }

        _age++;

        if (_age < Phase1EndTick)
        {
            float t = StringTension01;
            _centroidWorld = Vector2.Zero;
            int alive = 0;

            for (int i = 0; i < _lockedNails.Count; i++)
            {
                Projectile np = _lockedNails[i];
                if (!np.active || np.ModProjectile is not StigmataNailProjectile nail)
                    continue;
                nail.SetExecutionTension(t);
                _centroidWorld += nail.ShackleWorldPos;
                alive++;
            }

            if (alive > 0)
            {
                _centroidWorld /= alive;
                Projectile.Center = _centroidWorld;
            }

            if (!Main.dedServ && Projectile.owner == Main.myPlayer && owner.active && _age % 5 == 0)
                WeaponScreenEffectSystem.AddCameraPunch(owner, Projectile.Center, Main.rand.NextVector2Unit(), 2.2f * t, 12f, 4, 1600f, "StigmataChainHum", owner.HeldItem, sScale);
        }
        else if (!_phase2Done && _age >= Phase1EndTick)
        {
            _phase2Done = true;
            ExecutePhase2CrossSlashesAndChainSnap(owner, cfg, sScale);
        }
        else if (!_phase3Done && _age >= Phase3FinaleTick)
        {
            _phase3Done = true;
            if (_nailCount >= cfg.MaxActiveNails && _allChainsIntactAtSnap)
                ExecutePhase3FullCrucifixion(owner, cfg, sScale);
            else
                Projectile.Kill();
        }
    }

    private void ExecutePhase2CrossSlashesAndChainSnap(Player owner, StigmataProfile cfg, float sScale)
    {
        _snapshotPositions.Clear();
        _snapshotAngles.Clear();
        _centroidWorld = Vector2.Zero;

        var liveNails = new List<Projectile>(_lockedNails.Count);
        for (int i = 0; i < _lockedNails.Count; i++)
        {
            if (_lockedNails[i].active && _lockedNails[i].ModProjectile is StigmataNailProjectile)
                liveNails.Add(_lockedNails[i]);
        }

        if (liveNails.Count == 0)
        {
            Projectile.Kill();
            return;
        }

        float maxChainDist = cfg.MaxChainLinkDistancePx;
        float maxChainDistSq = maxChainDist * maxChainDist;
        _allChainsIntactAtSnap = StigmataNailProjectile.BuildPerimeterAndCheckIntact(liveNails, _snapshotPositions, maxChainDist);

        var pinnedNpcIds = new HashSet<int>();
        for (int i = 0; i < liveNails.Count; i++)
        {
            var nail = (StigmataNailProjectile)liveNails[i].ModProjectile;
            if (nail.PinnedNpcIndex >= 0)
                pinnedNpcIds.Add(nail.PinnedNpcIndex);
            _snapshotAngles.Add(nail.NailRotation);
            _centroidWorld += nail.ShackleWorldPos;
            liveNails[i].Kill();
        }

        int n = _snapshotPositions.Count;
        _nailCount = n;
        _centroidWorld /= n;
        Projectile.Center = _centroidWorld;

        // Враги с вбитыми в них кольями ВСЕГДА засчитываются как находящиеся внутри области!
        if (n >= 3 && _allChainsIntactAtSnap)
            _enemiesInsideAreaAtSnap = StigmataNailProjectile.CountEnemiesInsideNailPolygon(_snapshotPositions, pinnedNpcIds);
        else if (pinnedNpcIds.Count > 0 && (n == 1 || _allChainsIntactAtSnap))
            _enemiesInsideAreaAtSnap = StigmataNailProjectile.CountEnemiesInsideNailPolygon(_snapshotPositions, pinnedNpcIds);
        else
            _enemiesInsideAreaAtSnap = 0;

        // Бонус +25% к урону взрыва ПКМ за каждого моба внутри площади!
        float insideEnemiesMult = 1f + _enemiesInsideAreaAtSnap * cfg.ExcommunicationBonusPerEnemyInside;

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();
            int slashDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.ExcommunicationNailSlashMult * insideEnemiesMult));
            int snapDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.ExcommunicationChainSnapMult * insideEnemiesMult));
            const float slashRadiusSq = 185f * 185f;

            for (int k = 0; k < n; k++)
            {
                Vector2 pos = _snapshotPositions[k];
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC npc = Main.npc[i];
                    if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                        continue;

                    Vector2 closest = Vector2.Clamp(pos, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                    if (Vector2.DistanceSquared(pos, closest) > slashRadiusSq)
                        continue;

                    bool crit = Main.rand.Next(100) < critChance;
                    owner.ApplyDamageToNPC(npc, slashDmg, 7f, npc.Center.X >= pos.X ? 1 : -1, crit, ModContent.GetInstance<OccultDamageClass>());
                }
            }

            if (n >= 2)
            {
                int edgeCount = n == 2 ? 1 : n;
                for (int e = 0; e < edgeCount; e++)
                {
                    Vector2 a = _snapshotPositions[e];
                    Vector2 b = _snapshotPositions[(e + 1) % n];
                    if (Vector2.DistanceSquared(a, b) > maxChainDistSq)
                        continue;
                    for (int i = 0; i < Main.maxNPCs; i++)
                    {
                        NPC npc = Main.npc[i];
                        if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                            continue;

                        float col = 0f;
                        if (!Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), a, b, 30f, ref col))
                            continue;

                        bool crit = Main.rand.Next(100) < critChance;
                        owner.ApplyDamageToNPC(npc, snapDmg, 5f, npc.Center.X >= a.X ? 1 : -1, crit, ModContent.GetInstance<OccultDamageClass>());
                    }
                }
            }

            if (n >= 3 && !_allChainsIntactAtSnap && !Main.dedServ)
                CombatText.NewText(owner.Hitbox, new Color(168, 92, 102), $"Chain Broken (>{(int)maxChainDist}px)!", dramatic: false);

            if (_enemiesInsideAreaAtSnap > 0)
            {
                int durTicks = cfg.BloodChoirBaseDurationTicks + _enemiesInsideAreaAtSnap * cfg.BloodChoirBonusTicksPerEnemy;
                float drawBonus = cfg.BloodChoirBaseDrawSpeedBonus + _enemiesInsideAreaAtSnap * cfg.BloodChoirDrawSpeedPerEnemy;
                owner.GetModPlayer<StigmataPlayer>().ActivateBloodChoir(
                    durTicks,
                    cfg.BloodChoirOccultBonus,
                    drawBonus,
                    cfg.BloodChoirMoveSpeedBonus,
                    cfg.BloodChoirVulnerability,
                    cfg.BloodChoirAttackSpeedBonus
                );

                if (!Main.dedServ)
                {
                    float sec = Math.Min(1200, durTicks) / 60f;
                    int atkPct = (int)MathF.Round(cfg.BloodChoirAttackSpeedBonus * 100f);
                    CombatText.NewText(owner.Hitbox, new Color(255, 118, 134), $"BLOOD CHOIR ({sec:0}s • NO CHARGE +{atkPct}% SPD)!", dramatic: true);
                }
            }
        }

        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f, Volume = 1.0f }, _centroidWorld);
        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.22f, Volume = 0.92f }, _centroidWorld);

        for (int k = 0; k < n; k++)
        {
            Vector2 pos = _snapshotPositions[k];
            EffectDrawing.SpawnStigmataNailCrossExecution(pos, _snapshotAngles[k]);
            EffectDrawing.SpawnParallaxNeedleWave(
                pos, count: 14, minSpeed: 12f, maxSpeed: 36f,
                glowColor: new Color(235, 20, 54), coreColor: new Color(255, 236, 220),
                drag: 0.90f, minLife: 10, maxLife: 20, lengthScale: 1.20f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.StigmataBloodParticle, pos, 10, 3f, 13f, 0.90f, 1.65f);
        }

        if (n >= 2)
        {
            int edgeCount = n == 2 ? 1 : n;
            for (int e = 0; e < edgeCount; e++)
            {
                Vector2 a = _snapshotPositions[e];
                Vector2 b = _snapshotPositions[(e + 1) % n];
                if (Vector2.DistanceSquared(a, b) > maxChainDistSq)
                    continue;
                EffectDrawing.SpawnStigmataChainSnap(a, b);
                Vector2 mid = (a + b) * 0.5f;
                EffectDrawing.SpawnParallaxNeedleWave(
                    mid, count: 8, minSpeed: 10f, maxSpeed: 30f,
                    glowColor: new Color(7, 1, 4), coreColor: new Color(235, 20, 54),
                    drag: 0.90f, minLife: 9, maxLife: 17, lengthScale: 1.05f
                );
            }
        }

        if (_enemiesInsideAreaAtSnap > 0 && owner.active)
        {
            for (int k = 0; k < _snapshotPositions.Count; k++)
            {
                Vector2 from = _snapshotPositions[k];
                Vector2 toPlayer = (owner.MountedCenter - from).SafeNormalize(Vector2.UnitY);
                for (int s = 0; s < 5; s++)
                {
                    ParticleSystem.Spawn(
                        EffectDrawing.StigmataBloodParticle,
                        from + Main.rand.NextVector2Circular(14f, 14f),
                        toPlayer * Main.rand.NextFloat(12f, 22f) + Main.rand.NextVector2Circular(3f, 3f),
                        scaleMult: Main.rand.NextFloat(1.1f, 1.8f),
                        lifetimeOverride: 22
                    );
                }
            }
        }

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            WeaponScreenEffectSystem.TriggerPixelSort(owner, _centroidWorld, 0.52f, _snapshotAngles[0], 0.12f, 0.22f, 0.19f, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, _centroidWorld, Vector2.UnitY, 7.8f, 12f, 10, 1600f, "StigmataCrossExec", owner.HeldItem, sScale);
        }
    }

    private void ExecutePhase3FullCrucifixion(Player owner, StigmataProfile cfg, float sScale)
    {
        Vector2 epic = _centroidWorld;
        float radius = cfg.FullCrucifixionFinaleRadiusPx;
        float radiusSq = radius * radius;
        // Взрыв ×2 + 25% за каждого моба внутри площади!
        float insideEnemiesMult = 1f + _enemiesInsideAreaAtSnap * cfg.ExcommunicationBonusPerEnemyInside;

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int finaleDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.FullCrucifixionFinaleMult * insideEnemiesMult));
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(epic, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epic, closest) > radiusSq)
                    continue;

                owner.ApplyDamageToNPC(npc, finaleDmg, 11f, npc.Center.X >= epic.X ? 1 : -1, crit: true, ModContent.GetInstance<OccultDamageClass>());
            }
        }

        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.35f, Volume = 0.98f }, epic);
        SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = -0.28f, Volume = 0.90f }, epic);

        EffectDrawing.SpawnStigmataFullCrucifixionFinale(epic, radius);

        EffectDrawing.SpawnParallaxNeedleWave(
            epic, count: 32, minSpeed: 14f, maxSpeed: 46f,
            glowColor: new Color(235, 20, 54), coreColor: new Color(255, 240, 224),
            drag: 0.90f, minLife: 14, maxLife: 26, lengthScale: 1.65f
        );
        EffectDrawing.SpawnParallaxNeedleWave(
            epic, count: 16, minSpeed: 16f, maxSpeed: 50f,
            glowColor: new Color(7, 1, 4), coreColor: new Color(230, 180, 90),
            drag: 0.91f, minLife: 12, maxLife: 22, lengthScale: 1.75f
        );

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            WeaponScreenEffectSystem.TriggerImpactFrame(owner, epic, ticks: 5, withDesaturate: true, item: owner.HeldItem, weaponBaseScale: sScale);
            WeaponScreenEffectSystem.TriggerPixelSort(owner, epic, 0.82f, MathHelper.PiOver4, 0.08f, 0.28f, 0.14f, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.TriggerFisheye(owner, epic, -0.44f, 0.86f, 0.14f, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.RequestSoftScreenFlash(owner, new Color(235, 24, 58), 0.22f, 1, 15, epic, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, epic, Vector2.UnitY, 12.0f, 12f, 14, 2000f, "StigmataCrucifixion", owner.HeldItem, sScale);
        }
    }

    public override bool PreDraw(ref Color lightColor) => false;
}
