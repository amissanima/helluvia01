#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

public sealed class AbyssalNadirFlightPlayer : ModPlayer
{
    private const int TrailCapacity = 18;
    private readonly Vector2[] _trail = new Vector2[TrailCapacity];
    private readonly HashSet<int> _hitDuringFlight = new();

    private bool _isFlying;
    private int _age;
    private int _duration = 28;
    private Vector2 _startPos;
    private Vector2 _controlPos;
    private Vector2 _targetPos;
    private float _currentAngle;
    private float _seed;
    private int _trailCount;
    private int _baseWeaponDamage;
    private float _baseKnockback;
    private float _damageReduction = 0.30f;
    private float _arrivalBlastRadius = 220f;
    private float _arrivalDamageMult = 1.85f;
    private float _pathDamageMult = 1.25f;
    private float _screenEffectScale = 1.0f;

    public bool IsFlyingAsArrow => _isFlying;
    public float CurrentAngle => _currentAngle;
    public float FlightProgress => _duration > 0 ? Math.Clamp(_age / (float)_duration, 0f, 1f) : 0f;
    public ReadOnlySpan<Vector2> TrailSpan => _trail.AsSpan(0, _trailCount);
    public float Seed => _seed;
    public int Age => _age;

    public bool TryStartFlight(
        Vector2 cursorWorld,
        NadirArrowFlightProfile cfg,
        int baseWeaponDamage,
        float baseKnockback,
        float weaponScreenScale)
    {
        if (_isFlying || Player.dead || !Player.active)
            return false;

        Vector2 startCenter = CustomBowWeapon.GetPlayerVisualAnchor(Player);
        Vector2 delta = cursorWorld - startCenter;
        float rawDist = delta.Length();
        Vector2 dir = rawDist > 2f ? delta / rawDist : new Vector2(Player.direction, 0f);
        float clampedDist = Math.Clamp(rawDist, cfg.MinRangePx, cfg.MaxRangePx);

        Vector2 desiredTarget = startCenter + dir * clampedDist;
        Vector2 safeTarget = FindSafeLandingCenter(startCenter, desiredTarget, Player.width, Player.height);

        float actualDist = Vector2.Distance(startCenter, safeTarget);
        if (actualDist < 24f)
            return false;

        _isFlying = true;
        _age = 0;
        _duration = (int)MathF.Round(MathHelper.Lerp(cfg.MinFlightTicks, cfg.MaxFlightTicks, Math.Clamp(actualDist / cfg.MaxRangePx, 0f, 1f)));
        _startPos = startCenter;
        _targetPos = safeTarget;

        // Выраженная параболическая дуга: поднимаем контрольную точку вверх (и слегка сдвигаем к вершине)
        float arcHeight = MathHelper.Lerp(cfg.ArcHeightMinPx, cfg.ArcHeightMaxPx, Math.Clamp(actualDist / cfg.MaxRangePx, 0f, 1f));
        Vector2 mid = Vector2.Lerp(_startPos, _targetPos, 0.46f);
        // Поднимаем дугу вверх в сторону свободного неба (или чуть вбок, если полёт почти вертикальный)
        float horizFactor = MathF.Abs(dir.X);
        Vector2 arcOffset = horizFactor > 0.25f
            ? new Vector2(0f, -arcHeight)
            : new Vector2(-Player.direction * arcHeight * 0.72f, -arcHeight * 0.55f);
        _controlPos = mid + arcOffset;

        _currentAngle = (_controlPos - _startPos).ToRotation();
        _seed = Main.rand.NextFloat(1f, 999f);
        _trail[0] = startCenter;
        _trailCount = 1;
        _hitDuringFlight.Clear();

        _baseWeaponDamage = Math.Max(1, baseWeaponDamage);
        _baseKnockback = baseKnockback;
        _damageReduction = cfg.DamageReductionRatio;
        _arrivalBlastRadius = cfg.ArrivalBlastRadiusPx;
        _arrivalDamageMult = cfg.ArrivalDamageMultiplier;
        _pathDamageMult = cfg.PathDamageMultiplier;
        _screenEffectScale = weaponScreenScale;

        Player.RemoveAllGrapplingHooks();
        Player.mount?.Dismount(Player);
        Player.direction = safeTarget.X >= startCenter.X ? 1 : -1;
        Player.fallStart = (int)(Player.position.Y / 16f);

        // Эффекты в точке, где был игрок!
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = 0.95f }, startCenter);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.25f, Volume = 0.85f }, startCenter);

            EffectDrawing.SpawnNadirArrowDeparture(startCenter, _currentAngle);

            // Круговой выброс чёрных и багровых ParallaxNeedle в точке ухода
            EffectDrawing.SpawnParallaxNeedleWave(
                startCenter,
                count: 34,
                minSpeed: 12f,
                maxSpeed: 38f,
                glowColor: new Color(20, 2, 10),
                coreColor: new Color(238, 18, 50),
                drag: 0.90f,
                minLife: 12,
                maxLife: 24,
                lengthScale: 1.50f
            );
            EffectDrawing.SpawnParallaxNeedleWave(
                startCenter,
                count: 14,
                minSpeed: 16f,
                maxSpeed: 44f,
                glowColor: new Color(238, 18, 50),
                coreColor: new Color(255, 224, 232),
                drag: 0.91f,
                minLife: 9,
                maxLife: 18,
                lengthScale: 1.35f,
                coneAngle: _currentAngle + MathHelper.Pi,
                coneSpread: 1.15f
            );

            ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, startCenter, 20, 3f, 12f, 1.2f, 2.0f);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, startCenter, 10, 3f, 10f, 1.3f, 2.1f);

            WeaponScreenEffectSystem.TriggerFisheye(Player, startCenter, strength: -0.34f, radius: 0.68f, decay: 0.16f, item: Player.HeldItem, weaponBaseScale: _screenEffectScale);
            WeaponScreenEffectSystem.TriggerPixelSort(Player, startCenter, strength: 0.55f, angle: _currentAngle, threshold: 0.12f, streakLength: 0.22f, decay: 0.18f, item: Player.HeldItem, weaponBaseScale: _screenEffectScale);
            WeaponScreenEffectSystem.AddCameraPunch(Player, startCenter, _currentAngle.ToRotationVector2(), strength: 7.5f, vibrationCycles: 11f, frames: 10, distanceFalloff: 1100f, uniqueId: "NadirArrowDepart", item: Player.HeldItem, weaponBaseScale: _screenEffectScale);
        }

        return true;
    }

    private static Vector2 FindSafeLandingCenter(Vector2 start, Vector2 desired, int width, int height)
    {
        Vector2 half = new(width * 0.5f, height * 0.5f);
        if (!Collision.SolidCollision(desired - half, width, height))
            return desired;

        // Пробуем слегка приподнять точку приземления над полом/блоками (до 8 тайлов вверх)
        for (int up = 16; up <= 128; up += 16)
        {
            Vector2 raised = desired - new Vector2(0f, up);
            if (!Collision.SolidCollision(raised - half, width, height))
                return raised;
        }

        // Откатываемся вдоль луча к старту до первой свободной клетки
        for (int step = 1; step <= 24; step++)
        {
            float frac = 1f - step / 24f;
            Vector2 probe = Vector2.Lerp(start, desired, frac);
            if (!Collision.SolidCollision(probe - half, width, height))
                return probe;
        }

        return start;
    }

    public override void UpdateDead()
    {
        _isFlying = false;
        _trailCount = 0;
        _hitDuringFlight.Clear();
    }

    public override void OnEnterWorld()
    {
        _isFlying = false;
        _trailCount = 0;
        _hitDuringFlight.Clear();
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (_isFlying)
            modifiers.FinalDamage *= (1f - _damageReduction);
    }

    public override void PreUpdateMovement()
    {
        if (!_isFlying)
            return;

        _age++;
        float rawT = Math.Clamp(_age / (float)_duration, 0f, 1f);
        // Энергичная баллистическая кривая: быстрый выстрел -> мягкое прохождение вершины -> резкое пикирование в курсор
        float s = rawT < 0.5f
            ? 0.5f * MathF.Pow(rawT * 2f, 0.85f)
            : 1f - 0.5f * MathF.Pow((1f - rawT) * 2f, 1.35f);
        float u = 1f - s;

        Vector2 prevCenter = Player.Center;
        Vector2 nextCenter = (u * u) * _startPos + (2f * u * s) * _controlPos + (s * s) * _targetPos;
        Vector2 delta = nextCenter - prevCenter;

        if (delta.LengthSquared() > 0.25f)
            _currentAngle = delta.ToRotation();

        Player.Center = nextCenter;
        Player.velocity = delta;
        Player.gravity = 0f;
        Player.maxFallSpeed = 42f;
        Player.fallStart = (int)(Player.position.Y / 16f);
        Player.noFallDmg = true;
        Player.delayUseItem = true;
        Player.direction = MathF.Cos(_currentAngle) >= 0f ? 1 : -1;

        PushTrail(nextCenter);

        // Пронзающий урон врагам по траектории полёта чёрной стрелы
        if (Player.whoAmI == Main.myPlayer)
        {
            DamageClass occult = ModContent.GetInstance<OccultDamageClass>();
            int pathDmg = Math.Max(1, (int)MathF.Round(_baseWeaponDamage * _pathDamageMult));
            int critChance = (int)Player.GetTotalCritChance(occult);
            Rectangle flightBox = Player.Hitbox;
            flightBox.Inflate(18, 18);

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (_hitDuringFlight.Contains(i))
                    continue;

                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                if (!flightBox.Intersects(npc.Hitbox))
                    continue;

                _hitDuringFlight.Add(i);
                bool crit = Main.rand.Next(100) < critChance;
                Player.ApplyDamageToNPC(npc, pathDmg, _baseKnockback * 1.15f, Player.direction, crit, occult);

                if (!Main.dedServ)
                {
                    EffectDrawing.SpawnCrimsonRevenantImpact(npc.Center, _currentAngle, empowered: true);
                    ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, npc.Center, 10, 3f, 11f, 1.0f, 1.7f);
                }
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(nextCenter, new Vector3(1.25f, 0.12f, 0.26f));
            Vector2 back = -_currentAngle.ToRotationVector2();
            for (int k = 0; k < 2; k++)
            {
                ParticleSystem.Spawn(
                    k == 0 ? ParticlePresets.AbyssAsh : ParticlePresets.CrimsonNeedle,
                    nextCenter + Main.rand.NextVector2Circular(10f, 10f),
                    back * Main.rand.NextFloat(4f, 12f) + Main.rand.NextVector2Circular(2f, 2f),
                    scaleMult: Main.rand.NextFloat(0.95f, 1.6f),
                    lifetimeOverride: Main.rand.Next(10, 18)
                );
            }
        }

        if (_age >= _duration)
            CompleteArrival();
    }

    private void PushTrail(Vector2 pos)
    {
        int keep = Math.Min(_trailCount, TrailCapacity - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];

        _trail[0] = pos;
        _trailCount = keep + 1;
    }

    private void CompleteArrival()
    {
        Vector2 arrivePos = Player.Center;
        float arriveAngle = _currentAngle;

        _isFlying = false;
        // Мягкое сохранение части импульса при выходе из стрелы (игрок не падает камнем)
        Player.velocity = arriveAngle.ToRotationVector2() * 6.5f;
        if (Player.velocity.Y > 2f)
            Player.velocity.Y = -2.5f;
        Player.fallStart = (int)(Player.position.Y / 16f);

        // Взрыв прибытия по врагам вокруг точки появления
        if (Player.whoAmI == Main.myPlayer)
        {
            DamageClass occult = ModContent.GetInstance<OccultDamageClass>();
            int blastDmg = Math.Max(1, (int)MathF.Round(_baseWeaponDamage * _arrivalDamageMult));
            int critChance = (int)Player.GetTotalCritChance(occult);
            float rSq = _arrivalBlastRadius * _arrivalBlastRadius;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(arrivePos, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(arrivePos, closest) > rSq)
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= arrivePos.X ? 1 : -1;
                Player.ApplyDamageToNPC(npc, blastDmg, _baseKnockback * 1.45f, hitDir, crit, occult);
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.30f, Volume = 0.95f }, arrivePos);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = -0.25f, Volume = 0.85f }, arrivePos);

            EffectDrawing.SpawnNadirArrowArrival(arrivePos, arriveAngle, _arrivalBlastRadius);

            // Круговой 360° выброс чёрных ParallaxNeedle + багровых игл в точке появления
            EffectDrawing.SpawnParallaxNeedleWave(
                arrivePos,
                count: 42,
                minSpeed: 14f,
                maxSpeed: 46f,
                glowColor: new Color(18, 2, 10),
                coreColor: new Color(240, 18, 50),
                drag: 0.90f,
                minLife: 13,
                maxLife: 26,
                lengthScale: 1.60f
            );
            EffectDrawing.SpawnParallaxNeedleWave(
                arrivePos,
                count: 20,
                minSpeed: 18f,
                maxSpeed: 52f,
                glowColor: new Color(240, 18, 50),
                coreColor: new Color(255, 224, 232),
                drag: 0.91f,
                minLife: 10,
                maxLife: 20,
                lengthScale: 1.45f
            );

            ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, arrivePos, 26, 4f, 15f, 1.3f, 2.2f);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, arrivePos, 14, 3f, 13f, 1.4f, 2.3f);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, arrivePos, 20, 6f, 20f, 1.1f, 1.8f);

            WeaponScreenEffectSystem.TriggerImpactFrame(Player, arrivePos, ticks: 2, withDesaturate: false, item: Player.HeldItem, weaponBaseScale: _screenEffectScale);
            WeaponScreenEffectSystem.TriggerFisheye(Player, arrivePos, strength: -0.45f, radius: 0.80f, decay: 0.15f, item: Player.HeldItem, weaponBaseScale: _screenEffectScale);
            WeaponScreenEffectSystem.TriggerPixelSort(Player, arrivePos, strength: 0.65f, angle: arriveAngle, threshold: 0.10f, streakLength: 0.25f, decay: 0.17f, item: Player.HeldItem, weaponBaseScale: _screenEffectScale);
            WeaponScreenEffectSystem.RequestSoftScreenFlash(Player, new Color(195, 14, 42), peakAlpha: 0.18f, fadeInTicks: 1, fadeOutTicks: 9, worldCenter: arrivePos, item: Player.HeldItem, weaponBaseScale: _screenEffectScale);
            WeaponScreenEffectSystem.AddCameraPunch(Player, arrivePos, arriveAngle.ToRotationVector2(), strength: 10.5f, vibrationCycles: 11f, frames: 13, distanceFalloff: 1400f, uniqueId: "NadirArrowArrive", item: Player.HeldItem, weaponBaseScale: _screenEffectScale);
        }
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (!_isFlying)
            return;

        // Скрываем стандартные слои персонажа, пока он полностью превращён в чёрную стрелу
        foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
        {
            if (layer is not AbyssalNadirFlightLayer)
                layer.Hide();
        }
    }
}

/// <summary>
/// Рисует игрока в форме чёрно-багровой энергетической стрелы во время ПКМ-полёта Abyssal Nadir.
/// </summary>
public sealed class AbyssalNadirFlightLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f
        && drawInfo.drawPlayer.active
        && !drawInfo.drawPlayer.dead
        && drawInfo.drawPlayer.TryGetModPlayer(out AbyssalNadirFlightPlayer fp)
        && fp.IsFlyingAsArrow;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (!drawInfo.drawPlayer.TryGetModPlayer(out AbyssalNadirFlightPlayer fp) || !fp.IsFlyingAsArrow)
            return;

        EffectDrawing.DrawPlayerAsBlackArrow(
            Main.spriteBatch,
            fp.TrailSpan,
            drawInfo.drawPlayer.Center,
            fp.CurrentAngle,
            fp.FlightProgress,
            fp.Seed,
            fp.Age
        );
    }
}
