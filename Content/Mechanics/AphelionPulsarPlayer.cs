#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет Спином Пульсара (0..100%) и отзывом орбитальных спутников эндгейм-арбалета Aphelion:
/// - Каждый оборот орбитального болта вокруг цели накачивает +12% Спина;
/// - Спин ускоряет натяжение ЛКМ с 0.65с (39 тиков) до 0.36с (22 тика);
/// - При зарядке ПКМ (Gamma-Ray Burst) втягивает все активные орбитальные спутники в ствол арбалета!
/// </summary>
public sealed class AphelionPulsarPlayer : ModPlayer
{
    private float _pulsarSpin; // 0..100
    private int _spinDecayDelay;
    private bool _isRecallingSatellites;
    private Vector2 _recallMuzzleWorld;
    private int _recalledCountForBurst;

    public float PulsarSpin => _pulsarSpin;
    public float Spin01 => Math.Clamp(_pulsarSpin / 100f, 0f, 1f);
    public bool IsFullSpin => _pulsarSpin >= 99.5f;
    public bool IsRecallingSatellites => _isRecallingSatellites;
    public Vector2 RecallMuzzleWorld => _recallMuzzleWorld;
    public int RecalledCountForBurst => _recalledCountForBurst;

    public void AddSpin(float amount)
    {
        _pulsarSpin = Math.Clamp(_pulsarSpin + amount, 0f, 100f);
        _spinDecayDelay = 240; // 4 сек без спада
    }

    public int ResolveLmbDrawTicks(int baseTicks = 39, int minTicks = 22)
    {
        return Math.Max(minTicks, (int)MathF.Round(MathHelper.Lerp(baseTicks, minTicks, Spin01)));
    }

    public void BeginRecallCharge(Vector2 muzzleWorld)
    {
        _isRecallingSatellites = true;
        _recallMuzzleWorld = muzzleWorld;
        _recalledCountForBurst = 0;
    }

    public void UpdateRecallMuzzle(Vector2 muzzleWorld)
    {
        _recallMuzzleWorld = muzzleWorld;
    }

    public void RegisterRecalledSatellite()
    {
        _recalledCountForBurst++;
        AddSpin(8f);
    }

    public (float consumedSpin01, int absorbedSatellites) ConsumeBurstCharge()
    {
        float spin = Spin01;
        int sats = _recalledCountForBurst;
        _isRecallingSatellites = false;
        _recalledCountForBurst = 0;
        _pulsarSpin = 0f;
        return (spin, sats);
    }

    public void CancelRecall()
    {
        _isRecallingSatellites = false;
        _recalledCountForBurst = 0;
    }

    public int CountActiveSatellites()
    {
        int type = ModContent.ProjectileType<AphelionOrbitalBolt>();
        int c = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == type
                && p.ModProjectile is AphelionOrbitalBolt bolt && bolt.IsOrbiting)
                c++;
        }
        return c;
    }

    public override void ResetEffects()
    {
        if (_spinDecayDelay > 0)
            _spinDecayDelay--;
        else if (_pulsarSpin > 0f && !_isRecallingSatellites)
            _pulsarSpin = MathF.Max(0f, _pulsarSpin - 0.14f);
    }

    public override void UpdateDead()
    {
        _pulsarSpin = 0f;
        _spinDecayDelay = 0;
        _isRecallingSatellites = false;
        _recalledCountForBurst = 0;
    }

    public override void OnEnterWorld()
    {
        _pulsarSpin = 0f;
        _spinDecayDelay = 0;
        _isRecallingSatellites = false;
        _recalledCountForBurst = 0;
    }
}
