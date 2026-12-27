#nullable enable
using System;
using System.IO;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using MonoMod.RuntimeDetour;
using Terraria;
using Terraria.DataStructures;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Microsoft.Xna.Framework.Graphics;
using helluvia01.Content.Particles;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed class MinaCommittedPalmPlayer : ModPlayer
{
    private const int Slot = ImmunityCooldownID.Bosses;
    private const int PreLaunchGraceTicks = 5;
    private const int EarlyDashMercyTicks = 8; // ~133 мс пощады за чуть ранний дэш в обычном состоянии, Красной и Чёрной сферах
    private static ulong _nextStrike;
    private readonly Dictionary<int, DashWindow> _windows = new();

    private ulong _lastDashTick;
    private int _lastDashSector = -1;

    private sealed class DashWindow(MinaTheWitchBoss boss, ulong sequence, byte allowedSectorMask, float toMinaAngle)
    {
        internal readonly MinaTheWitchBoss Boss = boss;
        internal readonly ulong Sequence = sequence;
        internal readonly byte AllowedSectorMask = allowedSectorMask; // 0 = обычный рывок; >0 = битовая маска допустимых секторов 0..7
        internal readonly float ToMinaAngle = toMinaAngle; // Точное направление ОТ игрока В СТОРОНУ Мины
        internal int Remaining = MinaTheWitchBoss.PalmPursuitTicks;
        internal bool Evaded;
        internal bool ResultReceived;
        internal float Angle;
    }

    private Hook? _immunityHook;
    [ThreadStatic] private static Player? _piercingPlayer;
    [ThreadStatic] private static PlayerDeathReason? _piercingSource;
    private delegate bool CheckImmunity(Player player, PlayerDeathReason source, int slot, bool dodgeable);

    public override void Load()
    {
        if (!Main.dedServ)
            _immunityHook = new Hook(typeof(PlayerLoader).GetMethod(nameof(PlayerLoader.ImmuneTo))!,
                (Func<CheckImmunity, Player, PlayerDeathReason, int, bool, bool>)CheckPalmImmunity);
    }

    public override void Unload() => _immunityHook?.Dispose();

    private static bool CheckPalmImmunity(CheckImmunity orig, Player player, PlayerDeathReason source, int slot, bool dodgeable)
    {
        if (ReferenceEquals(player, _piercingPlayer) && ReferenceEquals(source, _piercingSource) && slot == Slot && !dodgeable)
            return false;
        return orig(player, source, slot, dodgeable);
    }

    internal const int NormalParryClashTicks = 23;
    private const int Phase2ParryClashTicks = 25;

    private bool _parryClashActive;
    private bool _parryClashIsPhase2;
    private ulong _parryClashBirth;
    private Vector2 _parryClashOrigin;
    private float _parryClashToMinaAngle;
    private int _phase2ParryStreak;

    internal void ResetPhase2ParryStreak() => _phase2ParryStreak = 0;

    public override void OnEnterWorld()
    {
        _windows.Clear();
        _parryClashActive = false;
        _parryClashIsPhase2 = false;
        _phase2ParryStreak = 0;
        _lastDashTick = 0;
        _lastDashSector = -1;
    }

    private int CurrentParryDuration => _parryClashIsPhase2 ? Phase2ParryClashTicks : NormalParryClashTicks;

    private bool EvadeCueActive =>
        _parryClashActive && Main.GameUpdateCount - _parryClashBirth < (ulong)CurrentParryDuration &&
        Player.active && !Player.dead;

    internal static bool LocalEvadeCueActive => !Main.dedServ && !Main.gameMenu &&
        (Main.LocalPlayer.GetModPlayer<MinaCommittedPalmPlayer>().EvadeCueActive || FlawlessAdvancePlayer.LocalBurstActive);

    /// <summary>
    /// Единая тактильная отдача успешного парирования/блокирования рывка Мины
    /// (используется и в обычном бою, и в переходной фазе, и в Белой сфере; без black+red).
    /// </summary>
    internal static void EmitParryImpactFeedback(Vector2 originWorld, float toMinaAngle, bool isPhase2Transition, int streak = 1)
    {
        if (Main.dedServ)
            return;

        Vector2 recoilDir = -toMinaAngle.ToRotationVector2();
        float pitchUp = isPhase2Transition ? Math.Min(0.45f, Math.Max(0, streak - 1) * 0.08f) : 0f;
        Color flashCol = isPhase2Transition && streak >= 3 ? new Color(255, 214, 122) : new Color(128, 232, 255);

        // 1. Чёткий металлический звон + энергия отражения
        SoundEngine.PlaySound(SoundID.Item71 with { Volume = isPhase2Transition ? 0.84f : 0.72f, Pitch = (isPhase2Transition ? 0.22f : 0.30f) + pitchUp }, originWorld);
        SoundEngine.PlaySound(SoundID.Item29 with { Volume = isPhase2Transition ? 0.70f : 0.62f, Pitch = (isPhase2Transition ? 0.45f : 0.56f) + pitchUp }, originWorld);
        SoundEngine.PlaySound(SoundID.Tink with { Volume = isPhase2Transition ? 0.68f : 0.58f, Pitch = (isPhase2Transition ? 0.58f : 0.66f) + pitchUp }, originWorld);
        if (isPhase2Transition)
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.70f, Pitch = 0.30f + pitchUp }, originWorld);

        // 2. Короткий направленный толчок камеры по отдаче от блока
        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
            originWorld,
            recoilDir,
            strength: isPhase2Transition ? 13.5f : 8.5f,
            vibrationCyclesPerSecond: isPhase2Transition ? 17f : 18f,
            frames: isPhase2Transition ? 13 : 10,
            distanceFalloff: 2000f,
            uniqueIdentity: "MinaParryClash"
        ));

        // 3. Лёгкий оптический импульс кадра (чисто-лазурный/золотой, БЕЗ black+red!)
        ScreenPostProcessSystem.RequestSoftScreenFlash(flashCol, isPhase2Transition ? 0.16f : 0.11f, 1, isPhase2Transition ? 10 : 8, originWorld);
        ScreenPostProcessSystem.TriggerFisheye(originWorld, strength: isPhase2Transition ? -0.26f : -0.17f, radius: isPhase2Transition ? 0.96f : 0.86f, decay: 0.24f);
        ScreenPostProcessSystem.TriggerPixelSort(originWorld, strength: isPhase2Transition ? 0.74f : 0.38f, angle: toMinaAngle,
            threshold: isPhase2Transition ? 0.15f : 0.20f, streakLength: isPhase2Transition ? 0.21f : 0.12f, decay: isPhase2Transition ? 0.22f : 0.28f);

        if (isPhase2Transition)
            ScreenPostProcessSystem.TriggerEdgeDepth(originWorld, strength: 0.44f, radius: 1.15f, decay: 0.22f);

        // 4. Иглы и искры строго в боковые крылья и обратно к Мине
        EffectDrawing.SpawnMinaParryDeflectParticles(originWorld, toMinaAngle, isPhase2Transition, streak);
    }

    private void PlayEvadeCue(MinaTheWitchBoss? evadedBoss, float toMinaAngle)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer || Player.dead) return;

        Vector2 toMinaDir = toMinaAngle.ToRotationVector2();
        Vector2 clashOrigin = Player.Center + toMinaDir * 12f;

        // 1. Переходная 2-я фаза
        if (evadedBoss is { IsPhase2RushActive: true })
        {
            PlayPhase2ParryClash(evadedBoss, clashOrigin, toMinaAngle);
            return;
        }

        // 2. Усиленная контратака под баффом FLAWLESS ADVANCE
        if (evadedBoss is not null && Player.HasBuff<FlawlessAdvanceBuff>())
        {
            Player.GetModPlayer<FlawlessAdvancePlayer>().TriggerAzureParryCounter(evadedBoss, clashOrigin, toMinaAngle);
            return;
        }

        // 3. Постоянный эффект блокирования (эффектный, но легче переходной фазы и без black+red!)
        _parryClashActive = true;
        _parryClashIsPhase2 = false;
        _parryClashBirth = Main.GameUpdateCount;
        _parryClashOrigin = clashOrigin;
        _parryClashToMinaAngle = toMinaAngle;

        EmitParryImpactFeedback(clashOrigin, toMinaAngle, isPhase2Transition: false, streak: 1);
    }

    private void PlayPhase2ParryClash(MinaTheWitchBoss boss, Vector2 clashOrigin, float toMinaAngle)
    {
        _phase2ParryStreak++;
        _parryClashActive = true;
        _parryClashIsPhase2 = true;
        _parryClashBirth = Main.GameUpdateCount;
        _parryClashOrigin = clashOrigin;
        _parryClashToMinaAngle = toMinaAngle;

        boss.NotifyPhase2ParryClash(_parryClashOrigin, _phase2ParryStreak);
        EmitParryImpactFeedback(_parryClashOrigin, toMinaAngle, isPhase2Transition: true, streak: _phase2ParryStreak);

        Color clashCol = _phase2ParryStreak >= 3 ? new Color(255, 214, 112) : new Color(128, 232, 255);
        string label = _phase2ParryStreak >= 5
            ? $"OVERDRIVE x{_phase2ParryStreak}!"
            : (_phase2ParryStreak > 1 ? $"PARRY x{_phase2ParryStreak}!" : "PARRY!");
        CombatText.NewText(Player.Hitbox, clashCol, label, dramatic: _phase2ParryStreak >= 2);
    }

    internal static void DrawLocalEvadeCue(SpriteBatch sb, Matrix targetTransform)
    {
        if (!LocalEvadeCueActive) return;
        var cue = Main.LocalPlayer.GetModPlayer<MinaCommittedPalmPlayer>();

        if (cue._parryClashActive)
        {
            int dur = cue.CurrentParryDuration;
            ulong age = Main.GameUpdateCount - cue._parryClashBirth;
            if (age < (ulong)dur)
            {
                float p = age / (float)dur;
                EffectDrawing.DrawMinaParryClashImpact(
                    sb: sb,
                    originWorld: cue._parryClashOrigin,
                    toMinaAngle: cue._parryClashToMinaAngle,
                    progress: p,
                    streak: cue._parryClashIsPhase2 ? Math.Max(1, cue._phase2ParryStreak) : 1,
                    transformMatrix: targetTransform,
                    isPhase2Transition: cue._parryClashIsPhase2
                );
            }
        }

        FlawlessAdvancePlayer.DrawLocalAzureParry(sb, targetTransform);
    }

    internal static ulong Begin(MinaTheWitchBoss boss, Player victim, byte allowedSectorMask = 0)
    {
        ulong sequence = ++_nextStrike;
        if (Main.netMode == NetmodeID.SinglePlayer)
            victim.GetModPlayer<MinaCommittedPalmPlayer>().Open(boss, sequence, allowedSectorMask);
        else
            Send(boss, victim, global::helluvia01.ModPacketType.MinaPalmLaunch, sequence, allowedSectorMask: allowedSectorMask);
        return sequence;
    }

    internal static void Resolve(MinaTheWitchBoss boss, Player victim, ulong sequence, float angle)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            victim.GetModPlayer<MinaCommittedPalmPlayer>().AcceptImpact(boss, sequence, angle);
        else
            Send(boss, victim, global::helluvia01.ModPacketType.MinaCommittedPalm, sequence, angle: angle);
    }

    private static void Send(MinaTheWitchBoss boss, Player victim, global::helluvia01.ModPacketType kind,
        ulong sequence, float? angle = null, byte allowedSectorMask = 0)
    {
        var packet = boss.Mod.GetPacket();
        packet.Write((byte)kind);
        packet.Write(sequence);
        packet.Write((short)boss.NPC.whoAmI);
        packet.Write((byte)victim.whoAmI);
        if (angle is float direction)
            packet.Write(direction);
        else
            packet.Write(allowedSectorMask);
        packet.Send(victim.whoAmI);
    }

    internal static void Receive(BinaryReader reader, bool launch)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        ulong sequence = reader.ReadUInt64();
        int npc = reader.ReadInt16();
        int victim = reader.ReadByte();
        if (sequence == 0 || victim != Main.myPlayer || (uint)npc >= Main.maxNPCs ||
            !Main.npc[npc].active || Main.npc[npc].ModNPC is not MinaTheWitchBoss boss) return;
        var owner = Main.LocalPlayer.GetModPlayer<MinaCommittedPalmPlayer>();
        if (launch)
        {
            byte allowedSectorMask = reader.ReadByte();
            owner.Open(boss, sequence, allowedSectorMask);
        }
        else
        {
            float angle = reader.ReadSingle();
            if (float.IsFinite(angle) && MathF.Abs(angle) <= MathHelper.Pi)
                owner.AcceptImpact(boss, sequence, angle);
        }
    }

    private static bool SectorMatchesMask(byte mask, int sector) =>
        mask == 0 || (sector >= 0 && (mask & (1 << (sector & 7))) != 0);

    private void Open(MinaTheWitchBoss boss, ulong sequence, byte allowedSectorMask = 0)
    {
        int slot = boss.NPC.whoAmI;
        if (_windows.TryGetValue(slot, out var previous) && sequence <= previous.Sequence) return;

        Vector2 toBoss = boss.NPC.Center - Player.Center;
        float toMinaAngle = toBoss.LengthSquared() > 16f
            ? toBoss.ToRotation()
            : (boss.NPC.spriteDirection >= 0 ? MathHelper.Pi : 0f);

        var window = new DashWindow(boss, sequence, allowedSectorMask, toMinaAngle);

        if (!Player.dead && _lastDashTick != 0)
        {
            ulong dashAge = Main.GameUpdateCount - _lastDashTick;
            // Исправлен баг 1-й фазы: во время звёзд/созвездий Красной сферы (`boss.StarsOpen`)
            // сохраняем то же окно пощады `EarlyDashMercyTicks` — рывок Мины всегда честно блокируется!
            bool allowNormalMercy = allowedSectorMask == 0 && !boss.IsPhase2RushActive && !boss.IvorySkyActive;
            bool preLaunchEvade =
                (allowedSectorMask != 0 && dashAge <= PreLaunchGraceTicks && SectorMatchesMask(allowedSectorMask, _lastDashSector)) ||
                (allowNormalMercy && dashAge <= EarlyDashMercyTicks) ||
                (allowedSectorMask == 0 && Player.HasBuff<FlawlessAdvanceBuff>() && dashAge <= PreLaunchGraceTicks);

            if (preLaunchEvade)
            {
                window.Evaded = true;
                _lastDashTick = 0;
                PlayEvadeCue(boss, window.ToMinaAngle);
            }
        }

        _windows[slot] = window;
    }

    private void AcceptImpact(MinaTheWitchBoss boss, ulong sequence, float angle)
    {
        if (!_windows.TryGetValue(boss.NPC.whoAmI, out var window) || window.Sequence != sequence ||
            !ReferenceEquals(boss, window.Boss) || window.ResultReceived) return;
        window.ResultReceived = true;
        window.Angle = angle;
        if (window.Remaining == 0 && !window.Evaded)
            Apply(boss, angle);
    }

    internal bool ObserveDash(bool started, int dashSector = -1)
    {
        if (started && !Player.dead)
        {
            _lastDashTick = Main.GameUpdateCount;
            _lastDashSector = dashSector;
        }

        bool usedForPalm = false;
        bool newEvade = false;
        MinaTheWitchBoss? evadedBoss = null;
        float evadedToMinaAngle = 0f;

        foreach (var entry in _windows)
        {
            DashWindow window = entry.Value;
            if (window.Remaining == 0) continue;
            NPC npc = Main.npc[entry.Key];
            if (!npc.active || !ReferenceEquals(npc.ModNPC, window.Boss))
            {
                window.Remaining = 0;
                window.ResultReceived = true;
                continue;
            }
            if (started && !Player.dead)
            {
                if (SectorMatchesMask(window.AllowedSectorMask, dashSector))
                {
                    if (!window.Evaded)
                    {
                        newEvade = true;
                        evadedBoss = window.Boss;
                        evadedToMinaAngle = window.ToMinaAngle;
                    }
                    window.Evaded = usedForPalm = true;
                }
                else
                {
                    usedForPalm = true;
                }
            }
            if (--window.Remaining == 0 && window.ResultReceived && !window.Evaded)
                Apply(window.Boss, window.Angle);
        }
        if (newEvade) PlayEvadeCue(evadedBoss, evadedToMinaAngle);
        return usedForPalm;
    }

    private void Apply(MinaTheWitchBoss boss, float angle)
    {
        if (!Player.active || Player.dead || Player.creativeGodMode) return;
        _phase2ParryStreak = 0;
        if (boss.IsPhase2RushActive)
            boss.NotifyPhase2RushHit();

        Vector2 direction = angle.ToRotationVector2();
        PlayerDeathReason source = PlayerDeathReason.ByNPC(boss.NPC.whoAmI);
        int cooldown = Player.hurtCooldowns[Slot];
        double damage;
        var previousPlayer = _piercingPlayer;
        var previousSource = _piercingSource;
        try
        {
            _piercingPlayer = Player;
            _piercingSource = source;
            Player.hurtCooldowns[Slot] = 0;
            damage = Player.Hurt(source, Main.DamageVar(MinaBalanceProfile.Default.BasePalmStrikeDamage, -Player.luck),
                direction.X >= 0f ? 1 : -1, cooldownCounter: Slot, dodgeable: false);
        }
        finally
        {
            _piercingPlayer = previousPlayer;
            _piercingSource = previousSource;
            if (!Player.dead)
                Player.hurtCooldowns[Slot] = Math.Max(cooldown, Player.hurtCooldowns[Slot]);
        }
        if (damage <= 0) return;

        Player.GetModPlayer<FlawlessAdvancePlayer>().BreakOnPalmHit();
        ScreenPostProcessSystem.MinaImpact(false);
        boss.TriggerThroughPierceEruption(Player, direction, confirmedDashHit: true);
    }
}
