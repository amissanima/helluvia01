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
/// Управляет двумя системами оккультного арбалета Nocturne:
/// 1) Рой чёрно-бордовых светлячков тьмы, плавно летающих на экране вокруг игрока;
/// 2) 3-секундное парение без трения и ускорения на -40% скорости во время ПКМ-столба чёрного пламени!
/// </summary>
public sealed class NocturneFireflyPlayer : ModPlayer
{
    public struct ShadowFirefly
    {
        public bool Active;
        public Vector2 AnchorOffset; // Относительно центра экрана игрока
        public Vector2 WorldPos;
        public float PhaseA;
        public float PhaseB;
        public float SpeedA;
        public float SpeedB;
        public float AmpX;
        public float AmpY;
        public int RespawnDelay;
    }

    public const int MaxFireflies = 6;
    private readonly ShadowFirefly[] _fireflies = new ShadowFirefly[MaxFireflies];
    private bool _initialized;

    private int _pillarHoverTicks;
    private float _pillarSpeedFactor = 0.60f;

    public bool IsPillarHoverActive => _pillarHoverTicks > 0;
    public int PillarRemainingTicks => _pillarHoverTicks;
    public ReadOnlySpan<ShadowFirefly> Fireflies => _fireflies;

    public bool IsHoldingNocturne =>
        Player.active && !Player.dead && Player.HeldItem.type == ModContent.ItemType<Nocturne>();

    public void StartPillarHover(int durationTicks, float speedFactor)
    {
        _pillarHoverTicks = Math.Max(30, durationTicks);
        _pillarSpeedFactor = Math.Clamp(speedFactor, 0.30f, 1.0f);
        Player.RemoveAllGrapplingHooks();
        Player.mount?.Dismount(Player);
    }

    private void SpawnFireflySlot(int idx)
    {
        float halfW = Math.Clamp(Main.screenWidth * 0.36f, 220f, 520f);
        float halfH = Math.Clamp(Main.screenHeight * 0.34f, 160f, 340f);

        // Расставляем по секторам вокруг игрока, чтобы светлячки красиво распределялись по экрану
        float sectorAng = (MathHelper.TwoPi * idx / MaxFireflies) + Main.rand.NextFloat(-0.38f, 0.38f);
        float distX = Main.rand.NextFloat(125f, halfW);
        float distY = Main.rand.NextFloat(95f, halfH);
        Vector2 anchorOff = new(MathF.Cos(sectorAng) * distX, MathF.Sin(sectorAng) * distY);

        _fireflies[idx] = new ShadowFirefly
        {
            Active = true,
            AnchorOffset = anchorOff,
            WorldPos = Player.Center + anchorOff,
            PhaseA = Main.rand.NextFloat(MathHelper.TwoPi),
            PhaseB = Main.rand.NextFloat(MathHelper.TwoPi),
            SpeedA = Main.rand.NextFloat(0.018f, 0.032f),
            SpeedB = Main.rand.NextFloat(0.022f, 0.038f),
            AmpX = Main.rand.NextFloat(38f, 78f),
            AmpY = Main.rand.NextFloat(28f, 62f),
            RespawnDelay = 0
        };
    }

    public bool TryConsumeFireflyAlongSegment(Vector2 segA, Vector2 segB, float catchRadiusPx, out Vector2 popWorldPos)
    {
        float rSq = catchRadiusPx * catchRadiusPx;
        Vector2 ab = segB - segA;
        float abLenSq = ab.LengthSquared();

        for (int i = 0; i < MaxFireflies; i++)
        {
            if (!_fireflies[i].Active) continue;
            Vector2 p = _fireflies[i].WorldPos;

            float t = abLenSq > 0.001f ? Math.Clamp(Vector2.Dot(p - segA, ab) / abLenSq, 0f, 1f) : 0f;
            Vector2 closest = segA + ab * t;
            if (Vector2.DistanceSquared(p, closest) <= rSq)
            {
                popWorldPos = p;
                _fireflies[i].Active = false;
                _fireflies[i].RespawnDelay = 85; // Новый светлячок вылетит через ~1.4 сек!
                return true;
            }
        }

        popWorldPos = Vector2.Zero;
        return false;
    }

    public override void PostUpdate()
    {
        bool holding = IsHoldingNocturne;
        if (!holding)
        {
            for (int i = 0; i < MaxFireflies; i++)
                _fireflies[i].Active = false;
            _initialized = false;
        }
        else
        {
            if (!_initialized)
            {
                _initialized = true;
                for (int i = 0; i < MaxFireflies; i++)
                    SpawnFireflySlot(i);
            }

            float halfW = Math.Clamp(Main.screenWidth * 0.42f, 260f, 620f);
            float halfH = Math.Clamp(Main.screenHeight * 0.38f, 180f, 380f);

            for (int i = 0; i < MaxFireflies; i++)
            {
                ref ShadowFirefly f = ref _fireflies[i];
                if (!f.Active)
                {
                    if (f.RespawnDelay > 0)
                        f.RespawnDelay--;
                    else
                        SpawnFireflySlot(i);
                    continue;
                }

                f.PhaseA += f.SpeedA;
                f.PhaseB += f.SpeedB;

                Vector2 desiredWorld = Player.Center
                    + f.AnchorOffset
                    + new Vector2(MathF.Sin(f.PhaseA) * f.AmpX, MathF.Cos(f.PhaseB) * f.AmpY);

                // Плавно удерживаем в границах экрана игрока
                Vector2 rel = desiredWorld - Player.Center;
                rel.X = Math.Clamp(rel.X, -halfW, halfW);
                rel.Y = Math.Clamp(rel.Y, -halfH, halfH);
                Vector2 clampedDesired = Player.Center + rel;

                f.WorldPos = Vector2.Lerp(f.WorldPos, clampedDesired, 0.08f);

                if (!Main.dedServ)
                {
                    Lighting.AddLight(f.WorldPos, new Vector3(0.45f, 0.06f, 0.14f));
                    if (Main.rand.NextBool(16))
                    {
                        ParticleSystem.Spawn(
                            EffectDrawing.NocturneFireflyAshParticle,
                            f.WorldPos,
                            Main.rand.NextVector2Circular(0.8f, 0.8f),
                            scaleMult: Main.rand.NextFloat(0.40f, 0.78f),
                            lifetimeOverride: 16
                        );
                    }
                }
            }
        }
    }

    public override void PreUpdateMovement()
    {
        if (_pillarHoverTicks <= 0)
            return;

        _pillarHoverTicks--;

        // Плавное движение БЕЗ фрикшена и БЕЗ асселерейта (мгновенная чёткая скорость) на -40% скорости!
        Player.gravity = 0f;
        Player.noFallDmg = true;
        Player.fallStart = (int)(Player.position.Y / 16f);

        float ix = (Player.controlRight ? 1f : 0f) - (Player.controlLeft ? 1f : 0f);
        float iy = (Player.controlDown ? 1f : 0f) - (Player.controlUp ? 1f : 0f);
        Vector2 input = new(ix, iy);

        if (input.LengthSquared() > 0.01f)
        {
            input.Normalize();
            float baseRun = MathF.Max(Player.maxRunSpeed, Player.accRunSpeed);
            if (baseRun < 6.5f) baseRun = 6.5f;
            Player.velocity = input * (baseRun * _pillarSpeedFactor); // Ровно -40% скорости (0.60x), 0 инерции!
        }
        else
        {
            // 0 фрикшн-скольжения — мгновенная точная остановка в воздухе!
            Player.velocity = Vector2.Zero;
        }
    }

    public override void UpdateDead()
    {
        _pillarHoverTicks = 0;
        _initialized = false;
        for (int i = 0; i < MaxFireflies; i++)
            _fireflies[i].Active = false;
    }

    public override void OnEnterWorld()
    {
        _pillarHoverTicks = 0;
        _initialized = false;
        for (int i = 0; i < MaxFireflies; i++)
            _fireflies[i].Active = false;
    }
}
