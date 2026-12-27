#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Хранит стаки метки Crimson Revenant на каждом NPC (per-player), ищет цели с 2 стаками
/// для гарантированного 3-го самонаводящегося выстрела и выполняет взрыв на 2x урона в радиусе 400px при убийстве.
/// </summary>
public sealed class CrimsonRevenantMarkGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private readonly byte[] _stacksByOwner = new byte[Main.maxPlayers];
    private readonly int[] _timerByOwner = new int[Main.maxPlayers];
    private float _popFlash;

    // Защита на случай, если модифицированный NPC умирает в OnKill сразу после OnHitNPC
    private int _pendingBlastOwner = -1;
    private int _pendingBlastDamage;
    private float _pendingBlastRadius;
    private float _pendingBlastMultiplier;
    private int _pendingBlastTicks;
    private bool _blastTriggered;

    public int GetStacks(int owner) =>
        (uint)owner < Main.maxPlayers ? _stacksByOwner[owner] : 0;

    public int GetHighestVisibleStacks()
    {
        if (!Main.dedServ && (uint)Main.myPlayer < Main.maxPlayers && _stacksByOwner[Main.myPlayer] > 0)
            return _stacksByOwner[Main.myPlayer];

        int best = 0;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            if (_stacksByOwner[i] > best)
                best = _stacksByOwner[i];
        }
        return best;
    }

    public int AddStack(NPC npc, int owner, RevenantMarkProfile cfg)
    {
        if ((uint)owner >= Main.maxPlayers)
            return 0;

        int maxStacks = Math.Max(1, cfg.StacksBeforeHoming);
        byte current = _stacksByOwner[owner];
        byte next = (byte)Math.Min(maxStacks, current + 1);
        _stacksByOwner[owner] = next;
        _timerByOwner[owner] = cfg.MarkDurationTicks;
        _popFlash = 1f;

        if (!Main.dedServ)
        {
            bool justPrimed = current < maxStacks && next >= maxStacks;
            if (justPrimed)
            {
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.25f, Volume = 0.85f }, npc.Center);
                ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, npc.Center, 8, 2.5f, 7.5f, 1.15f, 1.85f);
                EffectDrawing.SpawnParallaxNeedleWave(
                    npc.Center,
                    count: 14,
                    minSpeed: 8f,
                    maxSpeed: 20f,
                    glowColor: cfg.MarkAccentColor ?? new Color(255, 186, 72),
                    coreColor: Color.White,
                    drag: 0.88f,
                    minLife: 8,
                    maxLife: 15,
                    lengthScale: 1.0f
                );
            }
            else
            {
                SoundEngine.PlaySound(SoundID.Item10 with { Pitch = 0.55f, Volume = 0.55f }, npc.Center);
            }
        }

        return next;
    }

    public void ConsumeStacks(int owner)
    {
        if ((uint)owner >= Main.maxPlayers)
            return;

        _stacksByOwner[owner] = 0;
        _timerByOwner[owner] = 0;
        _popFlash = 1f;
    }

    public void ArmExecutionKillBlast(int owner, int damageDone, RevenantMarkProfile cfg)
    {
        _pendingBlastOwner = owner;
        _pendingBlastDamage = Math.Max(1, damageDone);
        _pendingBlastRadius = cfg.KillExplosionRadiusPx;
        _pendingBlastMultiplier = cfg.KillExplosionDamageMultiplier;
        _pendingBlastTicks = 2;
        _blastTriggered = false;
    }

    public void TryDetonateImmediately(NPC target, Player owner, int damageDone, RevenantMarkProfile cfg)
    {
        if (_blastTriggered)
            return;

        NPC root = target.realLife >= 0 && target.realLife < Main.maxNPCs
            ? Main.npc[target.realLife]
            : target;

        bool killed = target.life <= 0 || !target.active || root.life <= 0 || !root.active;
        if (!killed)
            return;

        _blastTriggered = true;
        _pendingBlastTicks = 0;
        ExecuteRevenantExplosion(owner, target, damageDone, cfg.KillExplosionRadiusPx, cfg.KillExplosionDamageMultiplier);
    }

    public override void ResetEffects(NPC npc)
    {
        if (_popFlash > 0f)
            _popFlash = MathF.Max(0f, _popFlash - 0.08f);

        if (_pendingBlastTicks > 0)
            _pendingBlastTicks--;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            if (_timerByOwner[i] > 0)
            {
                _timerByOwner[i]--;
                if (_timerByOwner[i] == 0)
                    _stacksByOwner[i] = 0;
            }
        }
    }

    public override void OnKill(NPC npc)
    {
        if (_blastTriggered || _pendingBlastTicks <= 0 || (uint)_pendingBlastOwner >= Main.maxPlayers)
            return;

        Player owner = Main.player[_pendingBlastOwner];
        if (!owner.active)
            return;

        _blastTriggered = true;
        _pendingBlastTicks = 0;
        ExecuteRevenantExplosion(owner, npc, _pendingBlastDamage, _pendingBlastRadius, _pendingBlastMultiplier);
    }

    public static bool TryFindPrimedTarget(
        Player owner,
        Vector2 origin,
        Vector2 aimDir,
        float maxRangePx,
        int requiredStacks,
        out NPC? bestNpc,
        int excludeProjectileWhoAmI = -1)
    {
        bestNpc = null;
        float bestScore = float.MaxValue;
        float maxRangeSq = maxRangePx * maxRangePx;
        int boltType = ModContent.ProjectileType<CrimsonRevenantBolt>();

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0 || !npc.CanBeChasedBy())
                continue;

            CrimsonRevenantMarkGlobalNPC mark = npc.GetGlobalNPC<CrimsonRevenantMarkGlobalNPC>();
            if (mark.GetStacks(owner.whoAmI) < requiredStacks)
                continue;

            Vector2 toNpc = npc.Center - origin;
            float distSq = toNpc.LengthSquared();
            if (distSq > maxRangeSq)
                continue;

            // Если в этого врага уже летит другой залоченный 3-й снаряд — пропускаем, чтобы не тратить два выстрела на один стак
            if (IsAlreadyClaimedByEmpoweredBolt(owner.whoAmI, i, boltType, excludeProjectileWhoAmI))
                continue;

            float dist = MathF.Sqrt(MathF.Max(1f, distSq));
            float alignment = Vector2.Dot(toNpc / dist, aimDir); // -1..1
            // Предпочитаем цель по направлению взгляда/курсора, но при необходимости лочим любую в радиусе
            float score = dist * (1.35f - 0.55f * alignment);
            if (score < bestScore)
            {
                bestScore = score;
                bestNpc = npc;
            }
        }

        return bestNpc != null;
    }

    private static bool IsAlreadyClaimedByEmpoweredBolt(int owner, int npcWhoAmI, int boltType, int excludeProjWhoAmI)
    {
        for (int p = 0; p < Main.maxProjectiles; p++)
        {
            if (p == excludeProjWhoAmI)
                continue;

            Projectile proj = Main.projectile[p];
            if (proj.active && proj.owner == owner && proj.type == boltType && (int)proj.ai[0] == npcWhoAmI + 1)
                return true;
        }
        return false;
    }

    public static void ExecuteRevenantExplosion(
        Player owner,
        NPC slainTarget,
        int killingDamageDone,
        float radiusPx,
        float damageMultiplier)
    {
        Vector2 epicenter = slainTarget.Center;
        int blastDamage = Math.Max(1, (int)MathF.Round(Math.Max(1, killingDamageDone) * damageMultiplier));
        float radiusSq = radiusPx * radiusPx;
        DamageClass occult = ModContent.GetInstance<OccultDamageClass>();

        // Наносим урон 2x от полученного убитой целью всем врагам в радиусе 400px (считаем до ближайшей точки хитбокса)
        if (owner.whoAmI == Main.myPlayer || Main.netMode == NetmodeID.Server)
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == slainTarget.whoAmI)
                    continue;

                NPC other = Main.npc[i];
                if (!other.active || other.friendly || other.dontTakeDamage || other.life <= 0)
                    continue;

                if (slainTarget.realLife >= 0 && (other.whoAmI == slainTarget.realLife || other.realLife == slainTarget.realLife))
                    continue;

                Vector2 closest = Vector2.Clamp(epicenter, other.Hitbox.TopLeft(), other.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epicenter, closest) > radiusSq)
                    continue;

                int hitDir = other.Center.X >= epicenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(other, blastDamage, 8.5f, hitDir, crit: false, occult);
            }
        }

        if (Main.dedServ)
            return;

        // Агрессивный оккультный взрыв на полный радиус 400px
        EffectDrawing.SpawnCrimsonRevenantExplosion(epicenter, radiusPx);

        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f, Volume = 1.0f }, epicenter);
        SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = -0.22f, Volume = 0.95f }, epicenter);

        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: epicenter,
            count: 54,
            minSpeed: 18f,
            maxSpeed: 54f,
            glowColor: new Color(238, 20, 50),
            coreColor: new Color(255, 224, 155),
            drag: 0.90f,
            minLife: 16,
            maxLife: 30,
            lengthScale: 1.75f
        );

        ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, epicenter, 16, 4f, 15f, 1.5f, 2.6f);
        ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, epicenter, 26, 7f, 22f, 1.15f, 1.9f);
        ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, epicenter, 22, 3f, 13f, 1.25f, 2.2f);

        if (owner.whoAmI == Main.myPlayer)
        {
            WeaponScreenEffectSystem.TriggerImpactFrame(owner, epicenter, ticks: 3, withDesaturate: false, item: owner.HeldItem);
            WeaponScreenEffectSystem.TriggerFisheye(owner, epicenter, strength: -0.68f, radius: 0.95f, decay: 0.14f, item: owner.HeldItem);
            WeaponScreenEffectSystem.TriggerPixelSort(
                owner,
                epicenter,
                strength: 0.85f,
                angle: Main.rand.NextFloat(-0.6f, 0.6f),
                threshold: 0.10f,
                streakLength: 0.28f,
                decay: 0.16f,
                item: owner.HeldItem
            );
            WeaponScreenEffectSystem.RequestSoftScreenFlash(owner, new Color(235, 22, 52), 0.24f, 1, 10, epicenter, item: owner.HeldItem);
            WeaponScreenEffectSystem.AddCameraPunch(
                owner,
                epicenter,
                Main.rand.NextVector2CircularEdge(1f, 1f),
                14f,
                10f,
                16,
                1600f,
                "CrimsonRevenantKillBlast",
                item: owner.HeldItem
            );
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || !npc.active || npc.life <= 0)
            return;

        int stacks = GetHighestVisibleStacks();
        if (stacks <= 0)
            return;

        EffectDrawing.DrawRevenantMarkOverNpc(
            spriteBatch,
            npc,
            stacks,
            requiredStacks: 2,
            popFlash: _popFlash
        );
    }
}
