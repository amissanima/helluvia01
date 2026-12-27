#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет 3 концентрическими кругами с белыми зонами усиления арбалета Covenant:
/// Угловые скорости за 1 цикл u: Круг 1 = +1.25 об., Круг 2 = +2.25 об., Круг 3 = +3.25 об.
/// Благодаря разнице ровно 1.00 об./цикл между соседними кругами ВСЕ белые зоны сходятся по прямой линии
/// строго 1 раз за цикл — сдвигаясь каждый раз на 90°: Справа (0°) -> Снизу (90°) -> Слева (180°) -> Сверху (270°)!
/// </summary>
public sealed class CovenantAstrolabePlayer : ModPlayer
{
    private int _unlockedCircles; // 0, 1, 2, 3!
    private int _outOfCombatTimer;
    private float _cycleU;        // Непрерывная фаза цикла [0..4): целые u=0,1,2,3 -> Право, Низ, Лево, Верх!
    private float _alignmentFlash01;
    private int _lastAlignedCycleIndex = -1;

    public bool IsHoldingCovenant =>
        Player.active && !Player.dead && Player.HeldItem.type == ModContent.ItemType<Covenant>()
        && Player.TryGetModPlayer(out RighteousnessPlayer rp)
        && rp.MeetsRighteousnessRank(AlignmentPhase.Exalted);

    public int UnlockedCircles => _unlockedCircles;
    public float AlignmentFlash01 => _alignmentFlash01;

    /// <summary>
    /// Угол ближайшего следующего выравнивания всех зон (0° Право -> 90° Низ -> 180° Лево -> 270° Верх)!
    /// </summary>
    public float NextAlignmentAngle
    {
        get
        {
            int nextInt = (int)MathF.Ceiling(_cycleU - 0.04f);
            int idx = ((nextInt % 4) + 4) % 4;
            return MathHelper.WrapAngle(idx * MathHelper.PiOver2);
        }
    }

    /// <summary>
    /// Угол текущего (последнего сработавшего) выравнивания для вспышки луча.
    /// </summary>
    public float LastAlignmentAngle
    {
        get
        {
            int idx = _lastAlignedCycleIndex >= 0 ? (_lastAlignedCycleIndex % 4) : 0;
            return MathHelper.WrapAngle(idx * MathHelper.PiOver2);
        }
    }

    private CovenantProfile GetConfig() =>
        BowWeaponProfile.For(ModContent.ItemType<Covenant>())?.Covenant ?? new CovenantProfile();

    public float GetCircleRadius(int circleIndex)
    {
        CovenantProfile cfg = GetConfig();
        return circleIndex switch
        {
            0 => cfg.Circle1RadiusPx,
            1 => cfg.Circle2RadiusPx,
            _ => cfg.Circle3RadiusPx
        };
    }

    public float GetCircleWhiteZoneAngle(int circleIndex)
    {
        // +1.25 / +2.25 / +3.25 оборота за 1 цикл u:
        // u=0 -> 0° (Справа), u=1 -> +90° (Снизу), u=2 -> 180° (Слева), u=3 -> 270° (Сверху), u=4 -> 0° (Справа)!
        float revPerCycle = (circleIndex + 1) + 0.25f;
        return MathHelper.WrapAngle(_cycleU * revPerCycle * MathHelper.TwoPi);
    }

    public static float GetCircleWhiteZoneHalfArc(int circleIndex) => circleIndex switch
    {
        0 => 0.44f,
        1 => 0.40f,
        _ => 0.36f
    };

    public bool IsAngleInWhiteZone(int circleIndex, float angleFromPlayer)
    {
        if (circleIndex < 0 || circleIndex >= _unlockedCircles)
            return false;

        float zoneCenter = GetCircleWhiteZoneAngle(circleIndex);
        float halfArc = GetCircleWhiteZoneHalfArc(circleIndex) + 0.06f;
        return MathF.Abs(MathHelper.WrapAngle(angleFromPlayer - zoneCenter)) <= halfArc;
    }

    public void NotifyEnemyHitWithBoostTier(int boostTier)
    {
        CovenantProfile cfg = GetConfig();
        _outOfCombatTimer = cfg.CircleKeepOutOfCombatTicks;

        int targetUnlock = Math.Clamp(boostTier + 1, 1, 3);
        if (targetUnlock > _unlockedCircles)
        {
            if (_unlockedCircles == 0)
            {
                // Стартуем чуть раньше u=0 -> первое выравнивание гарантированно пройдёт СПРАВА (0°), затем СНИЗУ, СЛЕВА, СВЕРХУ!
                _cycleU = -0.14f;
                _lastAlignedCycleIndex = -1;
            }

            _unlockedCircles = targetUnlock;
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item35 with { Pitch = 0.20f + _unlockedCircles * 0.16f, Volume = 0.88f }, Player.MountedCenter);
                EffectDrawing.SpawnCovenantCircleUnlock(Player.MountedCenter, GetCircleRadius(_unlockedCircles - 1));
                if (Player.whoAmI == Main.myPlayer)
                {
                    string txt = _unlockedCircles switch
                    {
                        1 => "CIRCLE I AWAKENED!",
                        2 => "CIRCLE II AWAKENED!",
                        _ => "CIRCLE III — TRINITY READY!"
                    };
                    CombatText.NewText(Player.Hitbox, new Color(255, 246, 188), txt, dramatic: _unlockedCircles == 3);
                }
            }
        }
    }

    public override void PostUpdate()
    {
        CovenantProfile cfg = GetConfig();
        if (_alignmentFlash01 > 0f)
            _alignmentFlash01 = MathF.Max(0f, _alignmentFlash01 - 0.055f);

        if (!IsHoldingCovenant)
        {
            if (_outOfCombatTimer > 0) _outOfCombatTimer -= 2;
            if (_outOfCombatTimer <= 0)
            {
                _unlockedCircles = 0;
                _lastAlignedCycleIndex = -1;
            }
            return;
        }

        if (_unlockedCircles > 0)
        {
            _cycleU += cfg.BaseCycleRatePerTick;
            if (_cycleU >= 4f)
            {
                _cycleU -= 4f;
                if (_lastAlignedCycleIndex >= 4)
                    _lastAlignedCycleIndex -= 4;
            }

            // Проверяем прохождение целого цикла u ≈ 0 (Право), 1 (Низ), 2 (Лево), 3 (Верх)!
            int nearestInt = (int)MathF.Round(_cycleU);
            float distToInt = MathF.Abs(_cycleU - nearestInt);
            int wrappedIdx = ((nearestInt % 4) + 4) % 4;

            if (_unlockedCircles >= 2 && distToInt <= 0.025f && wrappedIdx != _lastAlignedCycleIndex)
            {
                _lastAlignedCycleIndex = wrappedIdx;
                _alignmentFlash01 = 1.0f;
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.62f, Volume = 0.62f }, Player.MountedCenter);
            }

            if (_outOfCombatTimer > 0)
            {
                _outOfCombatTimer--;
                if (_outOfCombatTimer == 0)
                {
                    _unlockedCircles = 0;
                    _lastAlignedCycleIndex = -1;
                }
            }
        }
    }

    public override void UpdateDead()
    {
        _unlockedCircles = 0;
        _outOfCombatTimer = 0;
        _alignmentFlash01 = 0f;
        _lastAlignedCycleIndex = -1;
    }

    public override void OnEnterWorld()
    {
        _unlockedCircles = 0;
        _outOfCombatTimer = 0;
        _alignmentFlash01 = 0f;
        _lastAlignedCycleIndex = -1;
    }
}
