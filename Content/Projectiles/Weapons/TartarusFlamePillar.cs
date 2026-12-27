#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// ЛКМ-столб багрово-чёрного пламени Tartarus Pyre:
/// - Стартует в самом низу экрана + 500px и стремительно вздымается чуть выше точки курсора;
/// - Первое касание каждого врага: ГАРАНТИРОВАННЫЙ 100% КРИТ + 50% бонус урона (1.5x)!
/// - Двигается к меченому врагу с НАИВЫСШИМ HP (база +10%, а каждые 12% бонуса MS игрока дают +5% скорости луча!);
/// - Во всех ОСТАЛЬНЫХ меченых врагов стреляет языками огня прямо из основного столба на 30% урона!
/// </summary>
public sealed class TartarusFlamePillar : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int RiseTicks = 6;
    private const int FadeTicks = 10;

    private static readonly List<NPC> _otherMarkedScratch = new(16);

    private readonly HashSet<int> _firstHitConsumed = new();
    private int _age;
    private float _seed;
    private float _bottomWorldY;
    private float _targetTopWorldY;
    private float _cursorWorldY;
    private float _currentTopWorldY;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 96;
        Projectile.height = 96;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 80;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    /// <summary>
    /// Вычисляет скорость движения столба: базовая (+10%) × (1 + (msBonus / 0.12) * 0.05).
    /// Каждые +12% бонуса Movement Speed персонажа дают +5% к скорости луча!
    /// </summary>
    private float ResolveTrackSpeed(Player owner, TartarusPyreProfile cfg)
    {
        float msBonus = owner.active ? MathF.Max(0f, owner.moveSpeed - 1f) : 0f;
        float stepMs = MathF.Max(0.01f, cfg.PillarMoveSpeedStepMs);
        float mult = 1f + (msBonus / stepMs) * cfg.PillarMoveSpeedStepBonus;
        return cfg.PillarTrackSpeedPx * mult;
    }

    public override void AI()
    {
        TartarusPyreProfile cfg = Profile?.TartarusPyre ?? new TartarusPyreProfile();
        Player owner = Main.player[Projectile.owner];
        int lingerTicks = Math.Max(30, cfg.PillarDurationTicks);
        int totalTicks = RiseTicks + lingerTicks + FadeTicks;

        if (_age == 0)
        {
            _seed = Projectile.identity * 19.7f + 2.3f;
            _cursorWorldY = Projectile.ai[1];
            _bottomWorldY = Projectile.ai[0];
            _targetTopWorldY = _cursorWorldY - cfg.PillarAboveCursorPx;
            _currentTopWorldY = _bottomWorldY;
            Projectile.timeLeft = totalTicks;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.28f, Volume = 0.85f }, new Vector2(Projectile.Center.X, _cursorWorldY));
                SoundEngine.PlaySound(SoundID.DD2_BetsyFlameBreath with { Pitch = -0.15f, Volume = 0.65f }, new Vector2(Projectile.Center.X, _cursorWorldY));

                EffectDrawing.SpawnParallaxNeedleWave(
                    new Vector2(Projectile.Center.X, _cursorWorldY),
                    count: 18,
                    minSpeed: 10f,
                    maxSpeed: 30f,
                    glowColor: new Color(8, 0, 5),
                    coreColor: new Color(242, 24, 52),
                    drag: 0.90f,
                    minLife: 10,
                    maxLife: 20,
                    lengthScale: 1.35f,
                    coneAngle: -MathHelper.PiOver2,
                    coneSpread: 0.72f
                );
            }
        }

        _age++;

        // 1. Взлёт столба снизу до чуть выше точки курсора
        float riseT = Math.Clamp(_age / (float)RiseTicks, 0f, 1f);
        float riseEase = 1f - MathF.Pow(1f - riseT, 2.6f);
        _currentTopWorldY = MathHelper.Lerp(_bottomWorldY, _targetTopWorldY, riseEase);

        // 2. Движение столба к меченой цели с НАИВЫСШИМ HP (со скейлом от Movement Speed игрока!)
        NPC? primaryMarked = TartarusPyreMarkGlobalNPC.FindHighestHpMarkedNpcForPlayer(Projectile.owner);
        if (primaryMarked != null)
        {
            float trackSpeed = ResolveTrackSpeed(owner, cfg);
            float dx = primaryMarked.Center.X - Projectile.Center.X;
            if (MathF.Abs(dx) > 3f)
            {
                float move = Math.Clamp(dx, -trackSpeed, trackSpeed);
                Projectile.Center = new Vector2(Projectile.Center.X + move, _cursorWorldY);
            }

            float desiredTop = MathF.Min(_targetTopWorldY, primaryMarked.Top.Y - 70f);
            _targetTopWorldY = MathHelper.Lerp(_targetTopWorldY, desiredTop, 0.08f);
        }

        // 3. Тикающий урон по всему столбу + языки огня из основного луча во всех остальных меченых!
        bool isActiveDamagePhase = _age >= 2 && _age <= RiseTicks + lingerTicks;
        if (isActiveDamagePhase)
        {
            bool regularTickFrame = (_age - 2) % Math.Max(3, cfg.PillarTickInterval) == 0;
            if (Projectile.owner == Main.myPlayer)
                ApplyPillarDamageAndTongues(owner, cfg, primaryMarked, regularTickFrame);
        }

        // 4. Атмосферный свет и искры вдоль столба
        if (!Main.dedServ)
        {
            float colX = Projectile.Center.X;
            Lighting.AddLight(new Vector2(colX, _cursorWorldY), new Vector3(1.15f, 0.16f, 0.24f));
            Lighting.AddLight(new Vector2(colX, _currentTopWorldY + 60f), new Vector3(1.05f, 0.14f, 0.22f));

            if (_age % 2 == 0)
            {
                float spawnY = Main.rand.NextFloat(_currentTopWorldY, MathF.Min(_bottomWorldY, _cursorWorldY + 420f));
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.UmbralDarkWispParticle : EffectDrawing.TartarusEmberParticle,
                    new Vector2(colX + Main.rand.NextFloat(-cfg.PillarWidthPx * 0.45f, cfg.PillarWidthPx * 0.45f), spawnY),
                    new Vector2(Main.rand.NextFloat(-1.8f, 1.8f), Main.rand.NextFloat(-12f, -5f)),
                    scaleMult: Main.rand.NextFloat(0.85f, 1.55f),
                    lifetimeOverride: Main.rand.Next(12, 22)
                );
            }
        }
    }

    private void ApplyPillarDamageAndTongues(Player owner, TartarusPyreProfile cfg, NPC? primaryMarked, bool regularTickFrame)
    {
        if (!owner.active)
            return;

        float halfW = cfg.PillarWidthPx * 0.5f;
        Rectangle columnRect = new(
            (int)(Projectile.Center.X - halfW),
            (int)_currentTopWorldY,
            (int)cfg.PillarWidthPx,
            Math.Max(16, (int)(_bottomWorldY - _currentTopWorldY))
        );

        int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);
        int firstHitDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.PillarFirstHitDamageMult));
        int tickDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.PillarTickDamageMult));

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            if (!npc.Hitbox.Intersects(columnRect))
                continue;

            bool isFirstTouch = _firstHitConsumed.Add(i);
            if (!isFirstTouch && !regularTickFrame)
                continue;

            int dmg = isFirstTouch ? firstHitDmg : tickDmg;
            bool crit = isFirstTouch || (Main.rand.Next(100) < critChance);
            int hitDir = npc.Center.X >= Projectile.Center.X ? 1 : -1;

            owner.ApplyDamageToNPC(npc, dmg, isFirstTouch ? Projectile.knockBack : 0.6f, hitDir, crit, DamageClass.Ranged);

            if (!Main.dedServ && isFirstTouch)
            {
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.15f, Volume = 0.65f }, npc.Center);
                ParticleSystem.SpawnBurst(EffectDrawing.TartarusEmberParticle, npc.Center, 10, 3f, 12f, 1.0f, 1.75f);
                EffectDrawing.SpawnParallaxNeedleWave(
                    npc.Center, 12, 10f, 28f,
                    new Color(6, 0, 5), new Color(245, 24, 52), 0.90f, 8, 16, 1.15f
                );
            }
        }

        // Языки огня из основного луча во всех ОСТАЛЬНЫХ меченых врагов (30% урона от луча!)
        if (regularTickFrame && primaryMarked != null)
        {
            Vector2 pillarFocus = new(Projectile.Center.X, _cursorWorldY);
            TartarusPyreMarkGlobalNPC.FillOtherMarkedNpcsForPlayer(
                Projectile.owner,
                primaryMarked.whoAmI,
                pillarFocus,
                cfg.FlameTongueMaxRangePx,
                _otherMarkedScratch
            );

            int tongueTickDmg = Math.Max(1, (int)MathF.Round(tickDmg * cfg.FlameTongueDamageRatio));
            int tongueFirstDmg = Math.Max(1, (int)MathF.Round(firstHitDmg * cfg.FlameTongueDamageRatio));

            for (int k = 0; k < _otherMarkedScratch.Count; k++)
            {
                NPC other = _otherMarkedScratch[k];
                if (other.Hitbox.Intersects(columnRect))
                    continue; // Уже горит внутри самого основного столба

                bool isFirst = _firstHitConsumed.Add(other.whoAmI);
                int dmg = isFirst ? tongueFirstDmg : tongueTickDmg;
                bool crit = isFirst || (Main.rand.Next(100) < critChance);
                int hitDir = other.Center.X >= Projectile.Center.X ? 1 : -1;

                owner.ApplyDamageToNPC(other, dmg, 0.8f, hitDir, crit, DamageClass.Ranged);

                if (!Main.dedServ)
                {
                    float originY = Math.Clamp(other.Center.Y, _currentTopWorldY + 24f, MathF.Max(_currentTopWorldY + 32f, _bottomWorldY - 40f));
                    Vector2 originWorld = new(Projectile.Center.X, originY);
                    EffectDrawing.SpawnTartarusFlameTongue(originWorld, other.Center);
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        TartarusPyreProfile cfg = Profile?.TartarusPyre ?? new TartarusPyreProfile();
        int lingerEnd = RiseTicks + Math.Max(30, cfg.PillarDurationTicks);

        float alpha = _age <= lingerEnd
            ? Math.Clamp(_age / 3f, 0.35f, 1f)
            : Math.Clamp(1f - (_age - lingerEnd) / (float)FadeTicks, 0f, 1f);

        EffectDrawing.DrawTartarusFlamePillar(
            Main.spriteBatch,
            Projectile.Center.X,
            _bottomWorldY,
            _currentTopWorldY,
            _cursorWorldY,
            cfg.PillarWidthPx,
            alpha,
            _seed,
            _age,
            Main.GameViewMatrix.TransformationMatrix
        );

        return false;
    }
}
