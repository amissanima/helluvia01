#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет резким WASD-рывком ~200px арбалета Voltstride:
/// - Считывает зажатые W/A/S/D (все 8 направлений; если ничего не нажато — рывок по направлению взгляда);
/// - Переносит персонажа примерно на 200px за 8 тиков (25 px/тик) с короткими i-frames и шлейфом молний!
/// </summary>
public sealed class VoltstrideDashPlayer : ModPlayer
{
    private int _dashTicksRemaining;
    private Vector2 _dashVelocity;
    private Vector2 _dashStartWorld;

    public bool IsDashing => _dashTicksRemaining > 0;

    public Vector2 ResolveWasdDashDirection()
    {
        float x = (Player.controlRight ? 1f : 0f) - (Player.controlLeft ? 1f : 0f);
        float y = (Player.controlDown ? 1f : 0f) - (Player.controlUp ? 1f : 0f);
        Vector2 v = new(x, y);
        if (v.LengthSquared() < 0.01f)
            return new Vector2(Player.direction, 0f);
        return Vector2.Normalize(v);
    }

    public void TriggerWasdDash(VoltstrideProfile cfg)
    {
        Vector2 dir = ResolveWasdDashDirection();
        int ticks = Math.Max(4, cfg.DashDurationTicks); // 8 тиков
        float speedPerTick = cfg.DashDistancePx / ticks; // 200 / 8 = 25 px/тик!

        _dashStartWorld = Player.Center;
        _dashVelocity = dir * speedPerTick;
        _dashTicksRemaining = ticks;

        Player.RemoveAllGrapplingHooks();
        Player.velocity = _dashVelocity;
        Player.fallStart = (int)(Player.position.Y / 16f);
        Player.SetImmuneTimeForAllTypes(ticks + 6);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.45f, Volume = 0.85f }, Player.Center);
            EffectDrawing.SpawnVoltstrideDashArc(_dashStartWorld, _dashStartWorld + dir * cfg.DashDistancePx);
        }
    }

    public override void PreUpdateMovement()
    {
        if (_dashTicksRemaining <= 0)
            return;

        Player.gravity = 0f;
        Player.noFallDmg = true;
        Player.fallStart = (int)(Player.position.Y / 16f);
        Player.velocity = _dashVelocity;

        if (!Main.dedServ && _dashTicksRemaining % 2 == 0)
        {
            ParticleSystem.Spawn(
                EffectDrawing.StormNeedleParticle,
                Player.Center + Main.rand.NextVector2Circular(16f, 22f),
                -_dashVelocity * 0.25f + Main.rand.NextVector2Circular(2.5f, 2.5f),
                scaleMult: Main.rand.NextFloat(0.65f, 1.25f),
                lifetimeOverride: 11
            );
        }

        _dashTicksRemaining--;
        if (_dashTicksRemaining == 0)
        {
            // Плавный выход из рывка без резкого улёта за арену
            Player.velocity = _dashVelocity * 0.42f;
        }
    }

    public override void UpdateDead() => _dashTicksRemaining = 0;
    public override void OnEnterWorld() => _dashTicksRemaining = 0;
}
