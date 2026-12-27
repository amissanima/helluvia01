#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    private const int Phase2RushIntroGraceTicks = 120; // 2.0 штрафные секунды на подготовку до первого рывка!
    private const int Phase2RushDurationTicks = 900;   // 15.0 секунд безостановочных рывков
    private const int Phase2RushTotalTicks = Phase2RushIntroGraceTicks + Phase2RushDurationTicks;
    private const int Phase2StaggerDurationTicks = 360; // 6.0 секунд стаггера при безупречном прохождении!
    private const float Phase2StaggerDamageMultiplier = 0.60f; // Мина получает 60% урона во время стаггера
    private const float FlawlessParryPercentDamage = 0.04f; // 4% макс. HP Мины за каждое парирование под FLAWLESS ADVANCE!

    // Погрешность расширенного закреплённого сектора: +8.5° в каждую сторону (итого 62° вместо 45°)
    private const float Phase2SectorGraceRad = 0.14835f; // ~8.5 градусов

    private const int Phase2Act2Tick = 300;
    private const int Phase2Act3Tick = 600;
    private const int Phase2RushRecoveryTicks = 4;
    private const float Phase2ZoomOutTarget = 0.90f;

    private int _p2FeintsBeforeStrike;
    private int _p2CancelAtTick;
    private bool _p2CancelIntoStrike;
    private float _p2LastAngle;

    // Закрепление угла/сектора в момент остановки Мины перед рывком в игрока
    private bool _p2HasLockedSector;
    private int _p2LockedSector;
    private float _p2LockedAngle;

    // Флаг безупречного прохождения (сохраняется на весь бой для выдачи особенного лута!)
    public bool FlawlessPhase2RushAchieved { get; private set; }
    private bool _p2RushPlayerHit;
    private bool _p2StaggerActive;
    private int _p2StaggerTicks;
    private bool _bypassDamageCapForParry;

    private float _p2DashSurge;
    private float _p2ParryFlash;
    private int _p2WaveAge = -1;
    private int _p2WaveStyle;
    private Vector2 _p2WaveOrigin;

    private struct DashScarEntry
    {
        public Vector2 Start;
        public Vector2 End;
        public int Age;
        public int MaxAge;
        public bool IsPalm;
        public bool IsReversal;
    }

    private readonly DashScarEntry[] _p2Scars = new DashScarEntry[14];
    private int _p2ScarCount;

    internal bool IsPhase2Staggered => _state == BossPhaseState.Phase2Transition_MeditationHell && _p2StaggerActive;
    internal bool IsPhase2RushActive => _state == BossPhaseState.Phase2Transition_MeditationHell && !_p2StaggerActive;

    private int Phase2RushElapsed => Math.Max(0, _stateTimer - Phase2RushIntroGraceTicks);

    internal float Phase2StaggerProgress => !IsPhase2Staggered
        ? 0f
        : Math.Clamp(1f - _p2StaggerTicks / (float)Phase2StaggerDurationTicks, 0f, 1f);

    internal float Phase2DriveProgress => !IsPhase2RushActive ? 0f : Math.Clamp(Phase2RushElapsed / (float)Phase2RushDurationTicks, 0f, 1f);
    internal float Phase2RemainingRatio => !IsPhase2RushActive ? 0f : Math.Clamp(1f - Phase2RushElapsed / (float)Phase2RushDurationTicks, 0f, 1f);
    internal float Phase2DashSurge => _p2DashSurge;
    internal float Phase2ParryFlash => _p2ParryFlash;

    internal float Phase2CompassAlpha => !IsPhase2RushActive
        ? 0f
        : MathHelper.SmoothStep(0f, 1f, Math.Clamp(_stateTimer / 18f, 0f, 1f))
          * MathHelper.SmoothStep(1f, 0f, Math.Clamp((Phase2RushElapsed - (Phase2RushDurationTicks - 14)) / 14f, 0f, 1f));

    internal static readonly string[] SectorComboLabels =
    [
        "W + DASH",
        "W+D + DASH",
        "D + DASH",
        "S+D + DASH",
        "S + DASH",
        "S+A + DASH",
        "A + DASH",
        "W+A + DASH"
    ];

    internal static int GetSectorFromVector(Vector2 dir)
    {
        if (dir.LengthSquared() < 0.0001f)
            return -1;
        float angle = dir.ToRotation();
        float shifted = angle + MathHelper.PiOver2 + (MathHelper.Pi / 8f);
        shifted = ((shifted % MathHelper.TwoPi) + MathHelper.TwoPi) % MathHelper.TwoPi;
        return (int)(shifted / MathHelper.PiOver4) & 7;
    }

    internal static int GetSectorFromPlayerToPoint(Vector2 playerCenter, Vector2 targetWorld) =>
        GetSectorFromVector(targetWorld - playerCenter);

    internal static float SectorCenterAngle(int sector) =>
        -MathHelper.PiOver2 + (sector & 7) * MathHelper.PiOver4;

    internal static Vector2 SectorUnitVector(int sector) =>
        SectorCenterAngle(sector).ToRotationVector2();

    internal static int GetSectorFromHeldWASD(Player player)
    {
        int dx = (player.controlRight ? 1 : 0) - (player.controlLeft ? 1 : 0);
        int dy = (player.controlDown ? 1 : 0) - (player.controlUp ? 1 : 0);
        if (dx == 0 && dy == 0)
            return -1;
        return GetSectorFromVector(new Vector2(dx, dy));
    }

    internal void ClearPhase2SectorLock() => _p2HasLockedSector = false;

    private void BeginPhase2PalmStrike(Player target)
    {
        Vector2 fromPlayer = NPC.Center - target.Center;
        _p2LockedAngle = fromPlayer.LengthSquared() > 4f
            ? fromPlayer.ToRotation()
            : (NPC.spriteDirection >= 0 ? 0f : MathHelper.Pi);
        int sector = GetSectorFromVector(fromPlayer);
        _p2LockedSector = sector >= 0 ? sector : 0;
        _p2HasLockedSector = true;
        BeginPalmCharge(PalmStarLeadTicks);
    }

    internal int GetActivePhase2DisplaySector(Vector2 playerCenter, out bool isLocked)
    {
        if (_p2HasLockedSector && (_charge > 0 || _isSuddenStrikeActive))
        {
            isLocked = true;
            return _p2LockedSector;
        }

        isLocked = false;
        return GetSectorFromPlayerToPoint(playerCenter, NPC.Center);
    }

    internal byte BuildPhase2AllowedSectorMask(Player target, Vector2 strikeOrigin)
    {
        int locked = _p2HasLockedSector
            ? _p2LockedSector
            : GetSectorFromPlayerToPoint(target.Center, strikeOrigin);
        if (locked < 0)
            locked = 0;

        byte mask = (byte)(1 << (locked & 7));

        Vector2 nowVec = strikeOrigin - target.Center;
        if (nowVec.LengthSquared() > 4f)
        {
            int nowSector = GetSectorFromVector(nowVec);
            if (nowSector >= 0 && nowSector != locked)
            {
                int delta = ((nowSector - locked) + 8) & 7;
                if (delta == 1 || delta == 7)
                    mask |= (byte)(1 << (nowSector & 7));
            }
            else
            {
                float nowAngle = nowVec.ToRotation();
                float diff = MathHelper.WrapAngle(nowAngle - SectorCenterAngle(locked));
                float innerStrictHalf = (MathHelper.Pi / 8f) - Phase2SectorGraceRad;
                if (MathF.Abs(diff) > innerStrictHalf)
                {
                    int neighbor = diff > 0f ? ((locked + 1) & 7) : ((locked + 7) & 7);
                    mask |= (byte)(1 << neighbor);
                }
            }
        }

        if (_p2HasLockedSector)
        {
            float lockedDiff = MathHelper.WrapAngle(_p2LockedAngle - SectorCenterAngle(locked));
            float innerStrictHalf = (MathHelper.Pi / 8f) - Phase2SectorGraceRad;
            if (MathF.Abs(lockedDiff) > innerStrictHalf)
            {
                int neighbor = lockedDiff > 0f ? ((locked + 1) & 7) : ((locked + 7) & 7);
                mask |= (byte)(1 << neighbor);
            }
        }

        return mask;
    }

    internal void NotifyPhase2RushHit()
    {
        if (IsPhase2RushActive && _stateTimer >= Phase2RushIntroGraceTicks)
            _p2RushPlayerHit = true;
    }

    internal void NotifyPhase2ParryClash(Vector2 clashWorld, int streak)
    {
        _p2ParryFlash = 1.0f;
        _p2DashSurge = Math.Max(_p2DashSurge, 0.85f);
        PulseCamera(clashWorld, Vector2.UnitY, 10f + Math.Min(streak, 5) * 1.6f, 20f, 10);
    }

    internal void ApplyFlawlessAdvanceParryDamage(Player attacker, Vector2 strikeDir)
    {
        if (!NPC.active || IsInvulnerablePhase || _state == BossPhaseState.DeathSupernova)
            return;

        int minLife = GetMinimumAllowedLife();
        int allowed = Math.Max(0, NPC.life - minLife);
        if (allowed <= 0)
            return;

        int targetDamage = Math.Clamp((int)MathF.Round(NPC.lifeMax * FlawlessParryPercentDamage), 1, allowed);
        int hitDir = strikeDir.X >= 0f ? 1 : -1;

        var hit = new NPC.HitInfo
        {
            Damage = targetDamage,
            SourceDamage = targetDamage,
            Crit = true,
            HitDirection = hitDir,
            Knockback = 0f,
            DamageType = DamageClass.Generic
        };

        _bypassDamageCapForParry = true;
        try
        {
            NPC.StrikeNPC(hit);
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendStrikeNPC(NPC, hit);
        }
        finally
        {
            _bypassDamageCapForParry = false;
        }

        PulseCamera(NPC.Center, strikeDir, 18f, 18f, 14);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 32, 12f, 40f,
                new Color(52, 220, 255), Color.White, drag: 0.88f, minLife: 12, maxLife: 24, lengthScale: 1.45f);
        }
    }

    private void RecordPhase2Scar(Vector2 start, Vector2 end, bool isPalm, bool isReversal)
    {
        if (Main.dedServ) return;
        int maxAge = isPalm ? 48 : (isReversal ? 44 : 34);
        var entry = new DashScarEntry
        {
            Start = start,
            End = end,
            Age = 0,
            MaxAge = maxAge,
            IsPalm = isPalm,
            IsReversal = isReversal
        };

        if (_p2ScarCount < _p2Scars.Length)
        {
            _p2Scars[_p2ScarCount++] = entry;
        }
        else
        {
            for (int i = 1; i < _p2Scars.Length; i++)
                _p2Scars[i - 1] = _p2Scars[i];
            _p2Scars[^1] = entry;
        }
    }

    private void TriggerPhase2ActWave(Vector2 origin, int style)
    {
        _p2WaveOrigin = origin;
        _p2WaveStyle = style;
        _p2WaveAge = 0;
        _p2DashSurge = 1.0f;
    }

    private void TickPhase2OverdriveVfx()
    {
        _p2DashSurge = Math.Max(0f, _p2DashSurge - 0.065f);
        _p2ParryFlash = Math.Max(0f, _p2ParryFlash - 0.055f);

        if (_p2WaveAge >= 0)
        {
            _p2WaveAge++;
            if (_p2WaveAge >= 46)
                _p2WaveAge = -1;
        }

        for (int i = _p2ScarCount - 1; i >= 0; i--)
        {
            _p2Scars[i].Age++;
            if (_p2Scars[i].Age >= _p2Scars[i].MaxAge)
            {
                for (int j = i + 1; j < _p2ScarCount; j++)
                    _p2Scars[j - 1] = _p2Scars[j];
                _p2ScarCount--;
            }
        }
    }

    private void WritePhase2RushSync(BinaryWriter writer)
    {
        writer.Write(_p2FeintsBeforeStrike);
        writer.Write(_p2CancelAtTick);
        writer.Write(_p2CancelIntoStrike);
        writer.Write(_p2LastAngle);
        writer.Write(_p2HasLockedSector);
        writer.Write((sbyte)_p2LockedSector);
        writer.Write(_p2LockedAngle);
        writer.Write(FlawlessPhase2RushAchieved);
        writer.Write(_p2RushPlayerHit);
        writer.Write(_p2StaggerActive);
        writer.Write(_p2StaggerTicks);
    }

    private void ReadPhase2RushSync(BinaryReader reader)
    {
        _p2FeintsBeforeStrike = reader.ReadInt32();
        _p2CancelAtTick = reader.ReadInt32();
        _p2CancelIntoStrike = reader.ReadBoolean();
        _p2LastAngle = reader.ReadSingle();
        _p2HasLockedSector = reader.ReadBoolean();
        _p2LockedSector = reader.ReadSByte();
        _p2LockedAngle = reader.ReadSingle();
        FlawlessPhase2RushAchieved = reader.ReadBoolean();
        _p2RushPlayerHit = reader.ReadBoolean();
        _p2StaggerActive = reader.ReadBoolean();
        _p2StaggerTicks = reader.ReadInt32();
    }

    internal void BeginPhase2RushTransition(Player target)
    {
        InterruptAllWards();
        ResetAttackTransientState();
        ClearTransientAttackProjectiles(includeWards: false);

        _meditationAnchor = target.Center;
        _p2FeintsBeforeStrike = Main.rand.Next(2, 4);
        _p2CancelAtTick = 0;
        _p2CancelIntoStrike = false;
        _p2HasLockedSector = false;
        _p2LastAngle = (NPC.Center - target.Center).SafeNormalize(Vector2.UnitX).ToRotation();
        _p2RushPlayerHit = false;
        _p2StaggerActive = false;
        _p2StaggerTicks = 0;
        _p2ScarCount = 0;
        _p2ParryFlash = 0f;
        TriggerPhase2ActWave(target.Center, style: 0);

        if (!Main.dedServ && Main.LocalPlayer is { active: true } lp)
            lp.GetModPlayer<MinaCommittedPalmPlayer>().ResetPhase2ParryStreak();

        NPC.velocity = Vector2.Zero;
        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        SetAnimState(MinaAnimState.Hover, forceRestart: true);

        MinaAudio.PlayOneShot(MinaCue.MeditationBurst, NPC.Center);
        PulseCamera(target.Center, Vector2.UnitY, 18f, 16f, 20);
        EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 48, 12f, 42f,
            Visuals.Palette.AmuletRuby, Visuals.Palette.AmuletGold, lengthScale: 1.50f);
        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.TriggerPixelSort(NPC.Center, 0.96f, 0f, 0.14f, 0.28f, 0.18f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(Visuals.Palette.AmuletRuby, 0.24f, 1, 14, target.Center);
        }

        // Не запускаем рывок мгновенно — даём игроку 2.0 штрафные секунды (Phase2RushIntroGraceTicks = 120)!
        NPC.netUpdate = true;
    }

    internal void TriggerFlawlessStagger(Player target)
    {
        FlawlessPhase2RushAchieved = true;
        _p2StaggerActive = true;
        _p2StaggerTicks = Phase2StaggerDurationTicks;

        ResetAttackTransientState();
        _p2CancelAtTick = 0;
        _p2CancelIntoStrike = false;
        _p2HasLockedSector = false;
        _p2ScarCount = 0;

        NPC.dontTakeDamage = false;
        NPC.damage = 0;

        Vector2 away = (NPC.Center - target.Center).SafeNormalize(new Vector2(target.direction >= 0 ? 1f : -1f, -0.25f));
        if (Vector2.Distance(NPC.Center, target.Center) < 170f)
            NPC.Center = target.Center + away * 190f;
        NPC.velocity = away * 14f;
        NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.Meditation, 0);

        int buffType = ModContent.BuffType<FlawlessAdvanceBuff>();
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p.active && !p.dead)
                p.AddBuff(buffType, FlawlessAdvanceBuff.DurationTicks);
        }

        TriggerPhase2ActWave(NPC.Center, style: 3);
        PulseCamera(NPC.Center, away, 26f, 20f, 24);
        MinaAudio.PlayOneShot(MinaCue.MeditationBurst, NPC.Center);

        if (!Main.dedServ)
        {
            Color azure = new(62, 220, 255);
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.0f, Pitch = 0.20f }, NPC.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.95f, Pitch = 0.30f }, NPC.Center);
            ScreenPostProcessSystem.TriggerPixelSort(NPC.Center, 1.15f, away.ToRotation(), 0.10f, 0.34f, 0.16f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(azure, 0.34f, 1, 18, NPC.Center);
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 56, 14f, 48f, azure, Color.White,
                drag: 0.89f, minLife: 16, maxLife: 34, lengthScale: 1.65f);
            CombatText.NewText(target.Hitbox, azure, "FLAWLESS ADVANCE!", dramatic: true);
        }

        NPC.netUpdate = true;
    }

    internal bool TryGetPhase2RushZoom(out float zoom, out float rate)
    {
        if (!IsPhase2RushActive)
        {
            zoom = 1f;
            rate = 0.14f;
            return false;
        }

        zoom = Phase2ZoomOutTarget;
        rate = 0.16f;
        return true;
    }

    private void RunPhase2RushTransition(Player target)
    {
        TickPhase2OverdriveVfx();

        // =====================================================================
        // ЭТАП СТАГГЕРА (ровно 6 секунд — Мина оглушена и получает 60% урона!)
        // =====================================================================
        if (_p2StaggerActive)
        {
            NPC.dontTakeDamage = false;
            NPC.damage = 0;
            NPC.velocity *= 0.87f;
            NPC.velocity.Y += MathF.Sin(_p2StaggerTicks * 0.18f) * 0.12f;
            NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;
            NPC.rotation = MathF.Sin(_p2StaggerTicks * 0.45f) * 0.06f * (1f - Phase2StaggerProgress * 0.5f);
            SetAnimFrameDirect(MinaAnimState.Meditation, _p2StaggerTicks > 60 ? 0 : 1);

            if (!Main.dedServ && Main.rand.NextBool(3))
            {
                Color c = Main.rand.NextBool() ? new Color(64, 224, 255) : new Color(255, 220, 140);
                Dust d = Dust.NewDustPerfect(
                    NPC.Center + Main.rand.NextVector2Circular(36f, 48f),
                    DustID.UltraBrightTorch,
                    new Vector2(Main.rand.NextFloat(-1.8f, 1.8f), Main.rand.NextFloat(-3.2f, -0.8f)),
                    Alpha: 40, newColor: c, Scale: Main.rand.NextFloat(1.0f, 1.6f)
                );
                d.noGravity = true;
            }

            if (--_p2StaggerTicks <= 0)
            {
                _p2StaggerActive = false;
                NPC.rotation = 0f;
                PulseCamera(NPC.Center, Vector2.UnitY, 14f, 14f, 18);
                EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 36, 10f, 32f,
                    Visuals.Palette.ArcaneViolet, new Color(82, 224, 255), lengthScale: 1.35f);
                TransitionTo(BossPhaseState.Phase2_UnboundArcana);
            }
            return;
        }

        // =====================================================================
        // 2.0 ШТРАФНЫЕ СЕКУНДЫ ПЕРЕД НАЧАЛОМ РЫВКОВ (игрок видит компас и готовится!)
        // =====================================================================
        NPC.dontTakeDamage = true;

        if (_stateTimer < Phase2RushIntroGraceTicks)
        {
            NPC.damage = 0;
            Vector2 hoverGoal = target.Center + new Vector2(0f, -310f + MathF.Sin(_stateTimer * 0.08f) * 14f);
            Vector2 delta = hoverGoal - NPC.Center;
            if (delta.Length() > 18f)
                delta = Vector2.Normalize(delta) * 18f;
            NPC.velocity = Vector2.Lerp(NPC.velocity, delta, 0.14f);
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.22f);
            NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;
            SetAnimState(MinaAnimState.Hover);
            return;
        }

        if (_stateTimer == Phase2RushIntroGraceTicks)
        {
            TriggerPhase2ActWave(target.Center, style: 0);
            LaunchPhase2RushDash(target, reverse180: false);
            return;
        }

        // =====================================================================
        // ОСНОВНАЯ 15-СЕКУНДНАЯ ФАЗА БЕЗОСТАНОВОЧНЫХ РЫВКОВ
        // =====================================================================
        int rushTick = Phase2RushElapsed;
        float drive = Phase2DriveProgress;
        if (!Main.dedServ)
            ScreenPostProcessSystem.TriggerEdgeDepth(target.Center, MathHelper.Lerp(0.38f, 0.76f, drive), 1.24f, 0.16f);

        if (rushTick == Phase2Act2Tick)
        {
            TriggerPhase2ActWave(target.Center, style: 1);
            MinaAudio.PlayOneShot(MinaCue.MeditationBurst, target.Center);
            PulseCamera(target.Center, Vector2.UnitY, 16f, 18f, 18);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 36, 14f, 40f,
                Visuals.Palette.AmuletRuby, Visuals.Palette.ArcaneViolet, lengthScale: 1.35f);
            if (!Main.dedServ)
                ScreenPostProcessSystem.RequestSoftScreenFlash(Visuals.Palette.AmuletRuby, 0.20f, 1, 12, target.Center);
        }
        else if (rushTick == Phase2Act3Tick)
        {
            TriggerPhase2ActWave(target.Center, style: 2);
            MinaAudio.PlayOneShot(MinaCue.MeditationBurst, target.Center);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.15f, Volume = 0.95f }, target.Center);
            PulseCamera(target.Center, Vector2.UnitY, 22f, 20f, 22);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 54, 16f, 48f,
                Visuals.Palette.AmuletGold, Color.White, lengthScale: 1.55f);
            if (!Main.dedServ)
                ScreenPostProcessSystem.RequestSoftScreenFlash(Visuals.Palette.AmuletGold, 0.26f, 1, 16, target.Center);
        }

        if (rushTick >= Phase2RushDurationTicks && !PalmPursuing && _charge == 0)
        {
            if (!_p2RushPlayerHit)
            {
                TriggerFlawlessStagger(target);
                return;
            }

            NPC.dontTakeDamage = false;
            PulseCamera(target.Center, Vector2.UnitY, 22f, 16f, 24);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 58, 14f, 44f,
                Visuals.Palette.AmuletRuby, Visuals.Palette.AmuletGold, lengthScale: 1.60f);
            if (!Main.dedServ)
                ScreenPostProcessSystem.RequestSoftScreenFlash(Visuals.Palette.AmuletGold, 0.28f, 1, 16, target.Center);
            BroadcastLine("Now try keeping your eyes on me!", Visuals.Palette.ArcaneViolet);
            TransitionTo(BossPhaseState.Phase2_UnboundArcana);
            return;
        }

        if (_charge > 0)
        {
            NPC.velocity = Vector2.Zero;
            NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;
            if (_charge <= ChargeTicks)
            {
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 1);
                if (!Main.dedServ)
                    ScreenPostProcessSystem.RequestFocusWarp(NPC.Center, 0.85f, powerScale: 0.19f, maxRadius: 0.16f);
            }
            if (--_charge == 0)
            {
                _p2DashSurge = 1.0f;
                ReleasePalm(target);
            }
            return;
        }

        if (_isSuddenStrikeActive)
        {
            NPC.damage = 0;
            _strikeTicks++;
            if (!Main.dedServ && _strikeTicks <= PalmPursuitTicks + 1)
                MinaRupture.Trace(_palmOrigin, NPC.Center, true);

            if (_strikeTicks <= PalmPursuitTicks)
            {
                if ((uint)_strikeTarget < Main.maxPlayers)
                {
                    Player victim = Main.player[_strikeTarget];
                    if (victim.active && !victim.dead &&
                        (Main.netMode == NetmodeID.MultiplayerClient || ReferenceEquals(victim, _strikeVictim)))
                    {
                        Vector2 delta = victim.Center - NPC.Center;
                        _strikeDir = delta.SafeNormalize(_strikeDir);
                        _strikeAngle = _strikeDir.ToRotation();
                        if (_strikeTicks == PalmPursuitTicks)
                        {
                            MovingNeedles(NPC.Center, victim.Center, true);
                            RecordPhase2Scar(_palmOrigin, victim.Center, isPalm: true, isReversal: false);
                            NPC.Center = victim.Center;
                            NPC.velocity = _strikeDir * 48f;
                            if (Main.netMode != NetmodeID.MultiplayerClient)
                            {
                                MinaCommittedPalmPlayer.Resolve(this, victim, _strikeSequence, _strikeAngle);
                                NPC.netUpdate = true;
                            }
                        }
                        else
                            NPC.velocity = delta / (PalmPursuitTicks - _strikeTicks);
                    }
                    else
                        _strikeTarget = -1;
                }
                NPC.spriteDirection = _strikeDir.X >= 0f ? 1 : -1;
                MovingNeedles(NPC.Center, NPC.Center + NPC.velocity, true);
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);

                float tilt = NPC.spriteDirection == 1 ? _strikeAngle : MathHelper.WrapAngle(_strikeAngle - MathHelper.Pi);
                NPC.rotation = MathHelper.Clamp(tilt * 0.42f, -0.52f, 0.52f);
            }
            else
            {
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);
                NPC.velocity *= 0.68f;
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.35f);
            }

            if (_strikeTicks >= PalmPursuitTicks + Phase2RushRecoveryTicks)
            {
                ResonantNeedlePath(_palmOrigin, NPC.Center, true);
                ClearPhase2SectorLock();
                _isSuddenStrikeActive = false;
                _strikeTarget = -1;
                _strikeVictim = null;
                NPC.velocity = Vector2.Zero;
                NPC.rotation = 0f;
                NPC.damage = Balance.BaseContactDamage;

                if (rushTick < Phase2RushDurationTicks - 8)
                {
                    int maxFeints = rushTick >= Phase2Act3Tick ? 4 : 5;
                    _p2FeintsBeforeStrike = Main.rand.Next(2, maxFeints);
                    LaunchPhase2RushDash(target, reverse180: false);
                }
            }
            return;
        }

        if (_isFeintDashing)
        {
            _feintDashTicks++;
            float t = Math.Clamp(_feintDashTicks / (float)Math.Max(1, _feintDashTotal), 0f, 1f);
            float prevT = Math.Clamp((_feintDashTicks - 1) / (float)Math.Max(1, _feintDashTotal), 0f, 1f);

            float ease = 1f - MathF.Pow(1f - t, 4f);
            float prevEase = 1f - MathF.Pow(1f - prevT, 4f);

            Vector2 prevPos = Vector2.Lerp(_feintStartPos, _feintEndPos, prevEase);
            Vector2 nextPos = Vector2.Lerp(_feintStartPos, _feintEndPos, ease);
            MovingNeedles(prevPos, nextPos, false);
            NPC.velocity = nextPos - prevPos;
            NPC.Center = t >= 1f ? nextPos : prevPos;
            if (!Main.dedServ && t < 0.65f)
                MinaRupture.Trace(_feintStartPos, nextPos, false);

            SetAnimFrameDirect(MinaAnimState.SnapDash, t < 0.25f ? 1 : (t < 0.78f ? 2 : 3));
            float tilt = NPC.spriteDirection == 1 ? _feintAngle : MathHelper.WrapAngle(_feintAngle - MathHelper.Pi);
            NPC.rotation = MathHelper.Clamp(tilt * 0.28f, -0.32f, 0.32f) * (1f - t * 0.6f);

            bool midDashCancel = _p2CancelAtTick > 0 && _feintDashTicks == _p2CancelAtTick;
            if (midDashCancel)
            {
                ResonantNeedlePath(_feintStartPos, nextPos, false);
                RecordPhase2Scar(_feintStartPos, nextPos, isPalm: false, isReversal: true);
                NPC.Center = nextPos;
                NPC.velocity = Vector2.Zero;
                NPC.rotation = 0f;
                _isFeintDashing = false;
                _p2CancelAtTick = 0;

                _p2DashSurge = Math.Max(_p2DashSurge, 0.92f);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.42f, Volume = 0.68f }, nextPos);
                    EffectDrawing.SpawnParallaxNeedleWave(nextPos, 18, 8f, 28f,
                        Visuals.Palette.AmuletGold, Color.White, drag: 0.86f, minLife: 10, maxLife: 20, lengthScale: 1.15f);
                    ScreenPostProcessSystem.TriggerPixelSort(nextPos, 0.72f, _feintAngle + MathHelper.Pi, 0.14f, 0.22f, 0.22f);
                }

                float distToPlayer = Vector2.Distance(NPC.Center, target.Center);
                bool canStrikeNow = _p2CancelIntoStrike
                    && distToPlayer >= 200f
                    && rushTick < Phase2RushDurationTicks - (PalmStarLeadTicks + 14);

                if (canStrikeNow)
                {
                    _p2FeintsBeforeStrike = Main.rand.Next(2, 4);
                    BeginPhase2PalmStrike(target);
                }
                else
                {
                    LaunchPhase2RushDash(target, reverse180: true);
                }
                return;
            }

            if (_feintDashTicks >= _feintDashTotal)
            {
                ResonantNeedlePath(_feintStartPos, _feintEndPos, false);
                RecordPhase2Scar(_feintStartPos, _feintEndPos, isPalm: false, isReversal: false);
                _isFeintDashing = false;
                NPC.velocity = Vector2.Zero;
                NPC.rotation = 0f;

                if (--_p2FeintsBeforeStrike <= 0 && rushTick < Phase2RushDurationTicks - (PalmStarLeadTicks + 14))
                {
                    int maxFeints = rushTick >= Phase2Act3Tick ? 4 : 5;
                    _p2FeintsBeforeStrike = Main.rand.Next(2, maxFeints);
                    BeginPhase2PalmStrike(target);
                }
                else
                {
                    float revChance = rushTick >= Phase2Act3Tick ? 0.48f : 0.40f;
                    bool snapReverse = Main.rand.NextFloat() < revChance;
                    LaunchPhase2RushDash(target, reverse180: snapReverse);
                }
            }
            return;
        }

        LaunchPhase2RushDash(target, reverse180: false);
    }

    private void LaunchPhase2RushDash(Player target, bool reverse180)
    {
        ClearPhase2SectorLock();
        Vector2 start = NPC.Center;
        Vector2 dest;
        int rushTick = Phase2RushElapsed;

        if (reverse180)
        {
            float revAngle = _feintAngle + MathHelper.Pi + Main.rand.NextFloat(-0.34f, 0.34f);
            float revDist = Main.rand.NextFloat(300f, 470f);
            dest = start + revAngle.ToRotationVector2() * revDist;

            Vector2 rel = dest - target.Center;
            float len = rel.Length();
            if (len < 275f)
                dest = target.Center + (len > 4f ? rel / len : revAngle.ToRotationVector2()) * 310f;
            else if (len > 475f)
                dest = target.Center + (rel / len) * 440f;
        }
        else
        {
            float randomAngle = _p2LastAngle + MathHelper.Pi * Main.rand.NextFloat(0.45f, 1.55f);
            float ringDist = Main.rand.NextFloat(310f, 455f);
            dest = target.Center + randomAngle.ToRotationVector2() * ringDist;
        }

        _p2LastAngle = (dest - target.Center).SafeNormalize(Vector2.UnitX).ToRotation();

        _feintStartPos = start;
        _feintEndPos = dest;
        Vector2 delta = _feintEndPos - _feintStartPos;
        _feintAngle = delta.LengthSquared() > 4f
            ? delta.ToRotation()
            : (target.Center - start).SafeNormalize(Vector2.UnitX).ToRotation();

        int minDur = rushTick >= Phase2Act3Tick ? 7 : (rushTick >= Phase2Act2Tick ? 8 : 9);
        int maxDur = minDur + 4;
        float cancelChance = rushTick >= Phase2Act3Tick ? 0.68f : (rushTick >= Phase2Act2Tick ? 0.60f : 0.52f);

        _isFeintDashing = true;
        _feintDashTicks = 0;
        _feintDashTotal = Main.rand.Next(minDur, maxDur);
        _p2DashSurge = Math.Max(_p2DashSurge, 0.72f);

        if (!reverse180 && Main.rand.NextFloat() < cancelChance)
        {
            _p2CancelAtTick = Main.rand.Next(Math.Max(3, _feintDashTotal / 2 - 1), Math.Max(4, _feintDashTotal - 1));
            _p2CancelIntoStrike = _p2FeintsBeforeStrike <= 1 && Main.rand.NextFloat() < 0.58f;
        }
        else if (reverse180 && _p2FeintsBeforeStrike <= 1 && Main.rand.NextFloat() < 0.45f)
        {
            _p2CancelAtTick = Main.rand.Next(Math.Max(4, _feintDashTotal / 2), Math.Max(5, _feintDashTotal - 1));
            _p2CancelIntoStrike = true;
        }
        else
        {
            _p2CancelAtTick = 0;
            _p2CancelIntoStrike = false;
        }

        NPC.spriteDirection = delta.X >= 0f ? 1 : -1;
        NPC.damage = 0;
        SetAnimFrameDirect(MinaAnimState.SnapDash, 1);

        EmitSignatureDashLaunchVfx(_feintStartPos, _feintAngle, isSuddenStrike: false);
        NPC.netUpdate = true;
    }

    internal void DrawPhase2OverdriveArena(SpriteBatch sb, Matrix targetTransform)
    {
        if (IsPhase2Staggered)
        {
            EffectDrawing.DrawMinaStaggerAura(sb, NPC.Center, Phase2StaggerProgress, targetTransform);
            DrawActivePhase2Wave(sb, targetTransform);
            return;
        }

        if (!IsPhase2RushActive || Main.LocalPlayer is not { active: true } lp)
            return;

        Span<EffectDrawing.MinaDashScar> span = stackalloc EffectDrawing.MinaDashScar[_p2ScarCount];
        for (int i = 0; i < _p2ScarCount; i++)
        {
            ref readonly DashScarEntry e = ref _p2Scars[i];
            span[i] = new EffectDrawing.MinaDashScar(
                e.Start, e.End,
                Math.Clamp(e.Age / (float)Math.Max(1, e.MaxAge), 0f, 1f),
                e.IsPalm, e.IsReversal
            );
        }

        EffectDrawing.DrawMinaOverdriveArenaStage(
            sb: sb,
            playerWorld: lp.Center,
            driveProgress: Phase2DriveProgress,
            remainingRatio: Phase2RemainingRatio,
            opacity: Phase2CompassAlpha,
            dashSurge: _p2DashSurge,
            parryFlash: _p2ParryFlash,
            scars: span,
            transformMatrix: targetTransform
        );

        DrawActivePhase2Wave(sb, targetTransform);
    }

    private void DrawActivePhase2Wave(SpriteBatch sb, Matrix targetTransform)
    {
        if (_p2WaveAge < 0 || _p2WaveAge >= 46)
            return;

        float waveP = _p2WaveAge / 46f;
        var baseProfile = _p2WaveStyle switch
        {
            3 => EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
            {
                CoreColor = Color.White,
                MidColor = new Color(56, 222, 255),
                TrailColor = new Color(20, 82, 206)
            },
            2 => EffectDrawing.BurningShockwaveProfile.SeraphicGold,
            _ => EffectDrawing.BurningShockwaveProfile.RubyConstellation
        };

        var actWave = baseProfile with
        {
            StartRadiusPx = 30f,
            MaxRadiusPx = _p2WaveStyle >= 2 ? 1520f : 1280f,
            EdgeThicknessPx = _p2WaveStyle >= 2 ? 34f : 28f,
            TrailLengthPx = _p2WaveStyle >= 2 ? 360f : 310f,
            EdgeJaggednessPx = 28f,
            Seed = 11.7f + _p2WaveStyle * 5.3f
        };
        EffectDrawing.DrawBurningShockwave(sb, _p2WaveOrigin, waveP, actWave, opacity: 0.96f, transformMatrix: targetTransform);
    }

    private void DrawPhase2RushVisuals(SpriteBatch sb, Vector2 screenPos)
    {
        if ((IsPhase2RushActive || IsPhase2Staggered) && !MinaScenePass.IsDeferredToColoredPass)
            DrawPhase2OverdriveArena(sb, Main.GameViewMatrix.TransformationMatrix);
    }
}
