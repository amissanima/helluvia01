#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    private const int Phase2FallAttackDurationTicks = 810; // ~13.5 с полёта вглубь с Z-лазерами
    private const int Phase2FallRampInTicks = 44;
    private const int Phase2FallStopSpawnTicks = 720;
    private const int Phase2InitialFallDelayTicks = 210;   // 3.5 с чистого блинк-прессинга до 1-й атаки падения
    private const int Phase2BetweenFallsTicks = 420;       // 7.0 с агрессивного блинк-боя между атаками падения

    // Глубина спавна лазеров:
    // Центральные — на самом глубоком слое (3.80), боковые — на пару слоёв ближе (2.65)!
    private const float DepthLaserCenterSpawnZ = 3.80f;
    private const float DepthLaserSideSpawnZ = 2.65f;
    private const float DepthLaserDespawnZ = 0.22f;
    private const float DepthLaserHitHalfWidthPx = 20f;
    private const float DepthLaserActiveZMin = 0.91f;
    private const float DepthLaserActiveZMax = 1.09f;

    private struct AbyssDepthLaser
    {
        public Vector2 TargetWorld;
        public bool IsHorizontal;
        public float DepthZ;
        public float SpawnDepthZ;
        public float SpeedZPerTick;
        public float PlaneFlash;
        public float Seed;
        public byte ColorKind;
        public bool PlaneCuePlayed;
    }

    private const int MaxPhase2DepthLasers = 64;
    private readonly AbyssDepthLaser[] _p2Lasers = new AbyssDepthLaser[MaxPhase2DepthLasers];
    private int _p2LaserCount;

    private float _p2AbyssFade;
    private float _p2FallOffsetZ;
    private float _p2FallSpeed01;

    private bool _p2FallAttackActive;
    private int _p2FallAttackTimer;
    private int _p2FallCooldownTicks;
    private int _p2NextLaserVolleyTick;
    private int _p2VolleyCounter;
    private int _p2LocalLaserHitCooldown;

    private bool _p2SecondStrikeChainPending;
    private int _p2AggressiveHoverCooldown;

    internal bool IsPhase2AbyssActive =>
        _state == BossPhaseState.Phase2_UnboundArcana || _p2AbyssFade > 0.01f;

    internal bool IsPhase2FallActive =>
        _state == BossPhaseState.Phase2_UnboundArcana && _p2FallAttackActive;

    internal float Phase2AbyssOpacity => _p2AbyssFade;
    internal float Phase2FallOffsetZ => _p2FallOffsetZ;
    internal float Phase2FallSpeed01 => _p2FallSpeed01;

    private void ResetPhase2AbyssState(bool enteringPhase2)
    {
        _p2LaserCount = 0;
        _p2FallAttackActive = false;
        _p2FallAttackTimer = 0;
        _p2FallCooldownTicks = enteringPhase2 ? Phase2InitialFallDelayTicks : 0;
        _p2NextLaserVolleyTick = 0;
        _p2VolleyCounter = 0;
        _p2SecondStrikeChainPending = false;
        _p2AggressiveHoverCooldown = 14;
        _p2LocalLaserHitCooldown = 0;
        if (!enteringPhase2)
            _p2FallSpeed01 = 0f;
    }

    private void WritePhase2AbyssSync(BinaryWriter writer)
    {
        writer.Write(_p2FallAttackActive);
        writer.Write(_p2FallAttackTimer);
        writer.Write(_p2FallCooldownTicks);
        writer.Write(_p2VolleyCounter);
        writer.Write(_p2SecondStrikeChainPending);
        writer.Write((byte)_p2LaserCount);
        for (int i = 0; i < _p2LaserCount; i++)
        {
            ref readonly AbyssDepthLaser l = ref _p2Lasers[i];
            writer.WriteVector2(l.TargetWorld);
            writer.Write(l.IsHorizontal);
            writer.Write(l.DepthZ);
            writer.Write(l.SpawnDepthZ);
            writer.Write(l.SpeedZPerTick);
            writer.Write(l.Seed);
            writer.Write(l.ColorKind);
        }
    }

    private void ReadPhase2AbyssSync(BinaryReader reader)
    {
        _p2FallAttackActive = reader.ReadBoolean();
        _p2FallAttackTimer = reader.ReadInt32();
        _p2FallCooldownTicks = reader.ReadInt32();
        _p2VolleyCounter = reader.ReadInt32();
        _p2SecondStrikeChainPending = reader.ReadBoolean();
        int count = Math.Min(MaxPhase2DepthLasers, (int)reader.ReadByte());
        _p2LaserCount = count;
        for (int i = 0; i < count; i++)
        {
            _p2Lasers[i] = new AbyssDepthLaser
            {
                TargetWorld = reader.ReadVector2(),
                IsHorizontal = reader.ReadBoolean(),
                DepthZ = reader.ReadSingle(),
                SpawnDepthZ = reader.ReadSingle(),
                SpeedZPerTick = reader.ReadSingle(),
                Seed = reader.ReadSingle(),
                ColorKind = reader.ReadByte(),
                PlaneFlash = 0f,
                PlaneCuePlayed = false
            };
        }
    }

    internal void DebugStartPhase2Fall(Player target)
    {
        ResetPhase2AbyssState(enteringPhase2: true);
        _p2AbyssFade = 1f;
        BeginPhase2AbyssalFallAttack(target);
        NPC.netUpdate = true;
    }

    private void TickPhase2AbyssRuntime(Player target)
    {
        bool inPhase2 = _state == BossPhaseState.Phase2_UnboundArcana;
        float targetFade = inPhase2 ? 1f : 0f;
        _p2AbyssFade = MathHelper.Lerp(_p2AbyssFade, targetFade, inPhase2 ? 0.09f : 0.08f);
        if (_p2AbyssFade < 0.004f && !inPhase2)
            _p2AbyssFade = 0f;

        if (_p2LocalLaserHitCooldown > 0)
            _p2LocalLaserHitCooldown--;

        float targetFallSpeed = 0f;
        if (inPhase2 && _p2FallAttackActive)
        {
            if (_p2FallAttackTimer < Phase2FallRampInTicks)
            {
                float r = _p2FallAttackTimer / (float)Phase2FallRampInTicks;
                targetFallSpeed = MathHelper.SmoothStep(0f, 1.0f, r);
            }
            else if (_p2FallAttackTimer > Phase2FallStopSpawnTicks)
            {
                float r = (_p2FallAttackTimer - Phase2FallStopSpawnTicks) / (float)Math.Max(1, Phase2FallAttackDurationTicks - Phase2FallStopSpawnTicks);
                targetFallSpeed = MathHelper.SmoothStep(1.0f, 0f, Math.Clamp(r, 0f, 1f));
            }
            else
            {
                float progress = (_p2FallAttackTimer - Phase2FallRampInTicks) / (float)(Phase2FallStopSpawnTicks - Phase2FallRampInTicks);
                targetFallSpeed = MathHelper.Lerp(0.95f, 1.26f, Math.Clamp(progress, 0f, 1f));
            }
        }

        _p2FallSpeed01 = MathHelper.Lerp(_p2FallSpeed01, targetFallSpeed, targetFallSpeed > _p2FallSpeed01 ? 0.09f : 0.06f);
        if (_p2FallSpeed01 < 0.002f && targetFallSpeed <= 0f)
            _p2FallSpeed01 = 0f;

        float zAdvance = _p2FallSpeed01 > 0.005f
            ? (0.0305f * _p2FallSpeed01)
            : 0.0012f;
        if (_p2AbyssFade > 0.01f)
            _p2FallOffsetZ = (_p2FallOffsetZ + zAdvance) % EffectDrawing.Phase2AbyssZSpan;

        // МОЩНОЕ РАСТЯЖЕНИЕ КРАЁВ ЭКРАНА ВО ВРЕМЯ ПАДЕНИЯ — подчёркивает бешеную глубину туннеля!
        if (inPhase2 && _p2FallSpeed01 > 0.03f && !Main.dedServ && Main.LocalPlayer is { active: true } lp)
        {
            float fallNorm = Math.Clamp(_p2FallSpeed01, 0f, 1.25f);
            float breath = 0.90f + 0.10f * MathF.Sin(Main.GlobalTimeWrappedHourly * 8.2f);
            float edgeStrength = MathHelper.Lerp(0.40f, 1.92f, Math.Min(1f, fallNorm)) * breath;
            float edgeRadius = MathHelper.Lerp(1.08f, 0.78f, Math.Min(1f, fallNorm));
            ScreenPostProcessSystem.TriggerEdgeDepth(lp.Center, strength: edgeStrength, radius: edgeRadius, decay: 0.16f);
            ScreenPostProcessSystem.TriggerFisheye(lp.Center, strength: -0.28f * Math.Min(1.1f, fallNorm), radius: 1.00f, decay: 0.16f);
        }

        for (int i = _p2LaserCount - 1; i >= 0; i--)
        {
            ref AbyssDepthLaser laser = ref _p2Lasers[i];
            float prevZ = laser.DepthZ;
            laser.DepthZ -= laser.SpeedZPerTick;

            if (laser.PlaneFlash > 0f)
                laser.PlaneFlash = Math.Max(0f, laser.PlaneFlash - 0.10f);

            if (!laser.PlaneCuePlayed && prevZ > 1.0f && laser.DepthZ <= 1.0f)
            {
                laser.PlaneCuePlayed = true;
                laser.PlaneFlash = 1.0f;
                if (!Main.dedServ)
                    PlayDepthLaserPlaneSliceCue(in laser);
            }

            if (laser.DepthZ >= DepthLaserActiveZMin && laser.DepthZ <= DepthLaserActiveZMax)
            {
                if (!Main.dedServ && Main.LocalPlayer is { active: true, dead: false } localP)
                    CheckLocalPositionalDepthLaserHit(localP, in laser);
            }

            if (laser.DepthZ <= DepthLaserDespawnZ)
            {
                for (int j = i + 1; j < _p2LaserCount; j++)
                    _p2Lasers[j - 1] = _p2Lasers[j];
                _p2LaserCount--;
            }
        }
    }

    private void PlayDepthLaserPlaneSliceCue(in AbyssDepthLaser laser)
    {
        if (Main.LocalPlayer is not { active: true } lp)
            return;

        Vector2 soundPos = laser.IsHorizontal
            ? new Vector2(lp.Center.X, laser.TargetWorld.Y)
            : new Vector2(laser.TargetWorld.X, lp.Center.Y);

        if (Vector2.DistanceSquared(lp.Center, soundPos) < 920f * 920f)
        {
            SoundEngine.PlaySound(SoundID.Item122 with
            {
                Volume = 0.44f,
                Pitch = laser.IsHorizontal ? 0.34f : 0.16f
            }, soundPos);

            Color sparkCol = laser.ColorKind == 1 ? new Color(72, 220, 255) : new Color(255, 32, 72);
            EffectDrawing.SpawnParallaxNeedleWave(
                soundPos, 9, 8f, 26f, sparkCol, Color.White,
                drag: 0.88f, minLife: 9, maxLife: 18, lengthScale: 1.05f,
                coneAngle: laser.IsHorizontal ? 0f : MathHelper.PiOver2, coneSpread: MathHelper.Pi
            );
        }
    }

    private void CheckLocalPositionalDepthLaserHit(Player player, in AbyssDepthLaser laser)
    {
        if (_p2LocalLaserHitCooldown > 0 || player.creativeGodMode)
            return;

        bool overlapping;
        int hitDir;
        if (!laser.IsHorizontal)
        {
            float beamLeft = laser.TargetWorld.X - DepthLaserHitHalfWidthPx;
            float beamRight = laser.TargetWorld.X + DepthLaserHitHalfWidthPx;
            overlapping = player.Right.X >= beamLeft && player.Left.X <= beamRight;
            hitDir = player.Center.X >= laser.TargetWorld.X ? 1 : -1;
        }
        else
        {
            float beamTop = laser.TargetWorld.Y - DepthLaserHitHalfWidthPx;
            float beamBottom = laser.TargetWorld.Y + DepthLaserHitHalfWidthPx;
            overlapping = player.Bottom.Y >= beamTop && player.Top.Y <= beamBottom;
            hitDir = player.direction;
        }

        if (!overlapping)
            return;

        _p2LocalLaserHitCooldown = 30;
        int damage = GetScaledProjectileDamage(1.30f);
        PlayerDeathReason reason = PlayerDeathReason.ByNPC(NPC.whoAmI);

        // Лазеры обходятся строго позиционно (дэш не даёт i-frames от лучей!)
        bool prevImmune = player.immune;
        int prevImmuneTime = player.immuneTime;
        double dealt;
        try
        {
            player.immune = false;
            dealt = player.Hurt(reason, damage, hitDir, dodgeable: false);
        }
        finally
        {
            if (prevImmune && !player.dead)
            {
                player.immune = true;
                player.immuneTime = Math.Max(prevImmuneTime, player.immuneTime);
            }
        }

        if (dealt > 0 && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item12 with { Volume = 0.80f, Pitch = 0.15f }, player.Center);
            Color hitCol = laser.ColorKind == 1 ? new Color(74, 224, 255) : new Color(255, 34, 72);
            EffectDrawing.SpawnParallaxNeedleWave(player.Center, 18, 8f, 28f, hitCol, Color.White,
                drag: 0.87f, minLife: 10, maxLife: 20, lengthScale: 1.15f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(hitCol, 0.18f, 1, 10, player.Center);
        }
    }

    private void AddDepthLaser(Vector2 targetWorld, bool isHorizontal, float spawnDepthZ, float speedZPerTick, byte colorKind)
    {
        if (_p2LaserCount >= MaxPhase2DepthLasers)
            return;

        _p2Lasers[_p2LaserCount++] = new AbyssDepthLaser
        {
            TargetWorld = targetWorld,
            IsHorizontal = isHorizontal,
            DepthZ = spawnDepthZ,
            SpawnDepthZ = spawnDepthZ,
            SpeedZPerTick = speedZPerTick,
            PlaneFlash = 0f,
            Seed = Main.rand.NextFloat(100f),
            ColorKind = colorKind,
            PlaneCuePlayed = false
        };
    }

    private void BeginPhase2AbyssalFallAttack(Player target)
    {
        _p2FallAttackActive = true;
        _p2FallAttackTimer = 0;
        _p2VolleyCounter = 0;
        _p2NextLaserVolleyTick = Phase2FallRampInTicks + 4;
        _p2LaserCount = 0;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 0.95f, Pitch = -0.30f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.80f, Pitch = -0.25f }, target.Center);
            PulseCamera(target.Center, Vector2.UnitY, 16f, 16f, 20);
            ScreenPostProcessSystem.TriggerEdgeDepth(target.Center, strength: 2.15f, radius: 0.76f, decay: 0.14f);
            ScreenPostProcessSystem.TriggerFisheye(target.Center, strength: -0.38f, radius: 1.00f, decay: 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(82, 214, 255), 0.20f, 2, 16, target.Center);
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 36, 12f, 38f,
                new Color(255, 28, 68), new Color(92, 224, 255), lengthScale: 1.40f);
        }

        NPC.netUpdate = true;
    }

    private void SpawnNextDepthLaserVolley(Player target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        bool isHorizontal = (_p2VolleyCounter & 1) == 1;
        int pairIndex = _p2VolleyCounter / 2;

        // Скорость полёта по Z (от z=3.80 в центре ~1.45-1.65 с, боковые с z=2.65 прилетают первыми, создавая 3D-воронку!)
        float speedZ = MathHelper.Lerp(0.0285f, 0.0340f, Math.Clamp(pairIndex / 5f, 0f, 1f));
        byte colorKind = isHorizontal ? (byte)1 : (byte)(pairIndex % 2 == 0 ? 0 : 2);

        if (!isHorizontal)
        {
            // ПОЛНАЯ ШИРИНА АРЕНЫ: 9 вертикальных лазеров (-4..+4, шаг 255 px = 2040 px на весь экран!)
            // Боковые (|i|=4) спавнятся на ~2 слоя ближе (z=2.65), центральные (i=0) — самые дальние (z=3.80)!
            const int halfCount = 4;
            const float spacing = 255f;
            float jitter = Main.rand.NextFloat(-88f, 88f);
            float centerX = target.Center.X + jitter;

            for (int i = -halfCount; i <= halfCount; i++)
            {
                float edgeFrac = MathF.Abs(i) / (float)halfCount; // 0 = центр (самый дальний), 1 = край арены (ближе на 2 слоя!)
                float spawnZ = MathHelper.Lerp(DepthLaserCenterSpawnZ, DepthLaserSideSpawnZ, MathF.Pow(edgeFrac, 1.08f));
                AddDepthLaser(new Vector2(centerX + i * spacing, target.Center.Y), isHorizontal: false, spawnZ, speedZ, colorKind);
            }
        }
        else
        {
            // ПОЛНАЯ ВЫСОТА АРЕНЫ: 8 горизонтальных лазеров (-3.5..+3.5, шаг 205 px = 1435 px):
            // 4 центральных луча (формируют 3 центральные области) идут почти на одной глубине
            // (3.80 и 3.72 — разница всего ~2–3 тика), а крайние верх/низ выходят на ~2 слоя ближе!
            const int beamCount = 8;
            const float spacing = 205f;
            float jitter = Main.rand.NextFloat(-68f, 68f);
            float centerY = target.Center.Y + jitter;

            for (int i = 0; i < beamCount; i++)
            {
                float idx = i - (beamCount - 1) * 0.5f; // -3.5, -2.5, -1.5, -0.5, +0.5, +1.5, +2.5, +3.5
                float absIdx = MathF.Abs(idx);
                float spawnZ = absIdx switch
                {
                    <= 0.6f => DepthLaserCenterSpawnZ,                                                // 3.80 — центральная область
                    <= 1.6f => DepthLaserCenterSpawnZ - 0.08f,                                        // 3.72 — верхне- и нижне-центральные области
                    <= 2.6f => MathHelper.Lerp(DepthLaserCenterSpawnZ, DepthLaserSideSpawnZ, 0.54f),  // 3.18 — переход к краям
                    _ => DepthLaserSideSpawnZ                                                         // 2.65 — крайние верх/низ (~2 слоя ближе)
                };
                AddDepthLaser(new Vector2(target.Center.X, centerY + idx * spacing), isHorizontal: true, spawnZ, speedZ, colorKind);
            }
        }

        _p2VolleyCounter++;

        int nextGap = !isHorizontal
            ? Math.Max(42, 52 - pairIndex * 2)
            : Math.Max(74, 90 - pairIndex * 3);
        _p2NextLaserVolleyTick = _p2FallAttackTimer + nextGap;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with
            {
                Volume = 0.45f,
                Pitch = isHorizontal ? -0.15f : -0.32f
            }, target.Center);
        }

        NPC.netUpdate = true;
    }

    private void RunPhase2AbyssalPressure(Player target)
    {
        if (_p2FallAttackActive)
        {
            _p2FallAttackTimer++;

            if (_p2FallAttackTimer >= _p2NextLaserVolleyTick && _p2FallAttackTimer <= Phase2FallStopSpawnTicks)
                SpawnNextDepthLaserVolley(target);

            if (_p2FallAttackTimer >= Phase2FallAttackDurationTicks)
            {
                _p2FallAttackActive = false;
                _p2FallAttackTimer = 0;
                _p2FallCooldownTicks = Phase2BetweenFallsTicks;
                NPC.netUpdate = true;
            }
        }
        else if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (--_p2FallCooldownTicks <= 0)
                BeginPhase2AbyssalFallAttack(target);
        }

        if (TickSharpDashEngine(target))
            return;

        if (_p2SecondStrikeChainPending)
        {
            _p2SecondStrikeChainPending = false;
            StartFeintChain(target, feintCount: Main.rand.Next(2, 4), strikesAtEnd: 1);
            return;
        }

        HoverWithPeriodicReposition(target, 330f, 155f, 0.16f, 23f, allowChain: false);

        if (--_p2AggressiveHoverCooldown <= 0)
        {
            int firstWaveBlinks = _p2FallAttackActive ? Main.rand.Next(3, 5) : Main.rand.Next(4, 6);
            _p2SecondStrikeChainPending = Main.rand.NextFloat() < (_p2FallAttackActive ? 0.85f : 0.78f);
            _p2AggressiveHoverCooldown = _p2FallAttackActive ? Main.rand.Next(18, 28) : Main.rand.Next(24, 38);
            StartFeintChain(target, feintCount: firstWaveBlinks, strikesAtEnd: 1);
        }
    }

    internal void DrawPhase2AbyssBackgroundLayer(SpriteBatch sb, int viewportWidth, int viewportHeight)
    {
        if (!IsPhase2AbyssActive)
            return;

        Span<EffectDrawing.AbyssDepthLaserSnapshot> snap = stackalloc EffectDrawing.AbyssDepthLaserSnapshot[_p2LaserCount];
        for (int i = 0; i < _p2LaserCount; i++)
        {
            ref readonly AbyssDepthLaser l = ref _p2Lasers[i];
            snap[i] = new EffectDrawing.AbyssDepthLaserSnapshot(
                l.TargetWorld, l.IsHorizontal, l.DepthZ, l.SpawnDepthZ, l.PlaneFlash, l.Seed, l.ColorKind
            );
        }

        EffectDrawing.DrawPhase2AbyssBackground(
            sb: sb,
            opacity: _p2AbyssFade,
            fallOffsetZ: _p2FallOffsetZ,
            fallSpeed01: _p2FallSpeed01,
            lasers: snap,
            viewportWidth: viewportWidth,
            viewportHeight: viewportHeight
        );
    }

    internal void DrawPhase2AbyssForegroundLayer(SpriteBatch sb, int canvasWidth, int canvasHeight)
    {
        if (!IsPhase2AbyssActive)
            return;

        Span<EffectDrawing.AbyssDepthLaserSnapshot> snap = stackalloc EffectDrawing.AbyssDepthLaserSnapshot[_p2LaserCount];
        for (int i = 0; i < _p2LaserCount; i++)
        {
            ref readonly AbyssDepthLaser l = ref _p2Lasers[i];
            snap[i] = new EffectDrawing.AbyssDepthLaserSnapshot(
                l.TargetWorld, l.IsHorizontal, l.DepthZ, l.SpawnDepthZ, l.PlaneFlash, l.Seed, l.ColorKind
            );
        }

        EffectDrawing.DrawPhase2AbyssForeground(
            sb: sb,
            opacity: _p2AbyssFade,
            fallOffsetZ: _p2FallOffsetZ,
            fallSpeed01: _p2FallSpeed01,
            lasers: snap,
            canvasWidth: canvasWidth,
            canvasHeight: canvasHeight
        );
    }
}
