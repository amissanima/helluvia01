#nullable enable
using System;
using System.IO;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using MonoMod.RuntimeDetour;
using Terraria;
using Terraria.DataStructures;
using Terraria.Audio;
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
    private static ulong _nextStrike;
    private readonly Dictionary<int, DashWindow> _windows = new();

    private ulong _lastDashTick;
    private int _lastDashSector = -1;

    private sealed class DashWindow(MinaTheWitchBoss boss, ulong sequence, byte allowedSectorMask)
    {
        internal readonly MinaTheWitchBoss Boss = boss;
        internal readonly ulong Sequence = sequence;
        internal readonly byte AllowedSectorMask = allowedSectorMask; // 0 = обычный рывок; >0 = битовая маска допустимых секторов 0..7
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

    private const int EvadeCueTicks = 17;
    private const int ParryClashTicks = 24;
    private bool _evadeCue;
    private ulong _evadeCueBirth;
    private Vector2 _evadeOrigin, _evadeAxis;

    private bool _parryClashActive;
    private ulong _parryClashBirth;
    private Vector2 _parryClashOrigin;
    private float _parryClashAngle;
    private int _phase2ParryStreak;

    internal void ResetPhase2ParryStreak() => _phase2ParryStreak = 0;

    public override void OnEnterWorld()
    {
        _windows.Clear();
        _evadeCue = false;
        _parryClashActive = false;
        _phase2ParryStreak = 0;
        _lastDashTick = 0;
        _lastDashSector = -1;
    }

    private bool EvadeCueActive =>
        ((_evadeCue && Main.GameUpdateCount - _evadeCueBirth < EvadeCueTicks) ||
         (_parryClashActive && Main.GameUpdateCount - _parryClashBirth < ParryClashTicks)) &&
        Player.active && !Player.dead;

    internal static bool LocalEvadeCueActive => !Main.dedServ && !Main.gameMenu &&
        (Main.LocalPlayer.GetModPlayer<MinaCommittedPalmPlayer>().EvadeCueActive || FlawlessAdvancePlayer.LocalBurstActive);

    private void PlayEvadeCue(MinaTheWitchBoss? evadedBoss = null)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer || Player.dead) return;
        _evadeCueBirth = Main.GameUpdateCount;
        _evadeCue = true;
        _evadeOrigin = Player.Center;
        _evadeAxis = Player.velocity.SafeNormalize(new Vector2(Player.direction, 0f));
        Color pearl = new(181, 221, 255);
        EffectDrawing.SpawnParallaxNeedleWave(_evadeOrigin, 10, 3f, 14f, pearl, Color.White,
            drag: 0.87f, minLife: 8, maxLife: 17, lengthScale: 0.78f,
            coneAngle: _evadeAxis.ToRotation() + MathHelper.Pi, coneSpread: 0.62f);
        SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.34f, Pitch = 0.58f }, _evadeOrigin);

        if (evadedBoss is { IsPhase2RushActive: true })
            PlayPhase2ParryClash(evadedBoss);
        else if (evadedBoss is not null && Player.HasBuff<FlawlessAdvanceBuff>())
            Player.GetModPlayer<FlawlessAdvancePlayer>().TriggerAzureParryCounter(evadedBoss, _evadeOrigin, _evadeAxis.ToRotation());
    }

    private void PlayPhase2ParryClash(MinaTheWitchBoss boss)
    {
        _phase2ParryStreak++;
        _parryClashActive = true;
        _parryClashBirth = Main.GameUpdateCount;
        _parryClashOrigin = Player.Center + _evadeAxis * 14f;
        _parryClashAngle = _evadeAxis.ToRotation();

        boss.NotifyPhase2ParryClash(_parryClashOrigin, _phase2ParryStreak);

        float pitchUp = Math.Min(0.45f, (_phase2ParryStreak - 1) * 0.08f);
        SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.72f, Pitch = 0.30f + pitchUp }, _parryClashOrigin);
        SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.85f, Pitch = 0.22f + pitchUp }, _parryClashOrigin);

        Color clashCol = _phase2ParryStreak >= 3 ? new Color(255, 214, 112) : new Color(128, 232, 255);
        EffectDrawing.SpawnParallaxNeedleWave(_parryClashOrigin, 28, 12f, 36f, clashCol, Color.White,
            drag: 0.88f, minLife: 12, maxLife: 24, lengthScale: 1.35f);

        ScreenPostProcessSystem.TriggerPixelSort(_parryClashOrigin, 0.80f, _parryClashAngle, 0.14f, 0.22f, 0.22f);
        ScreenPostProcessSystem.RequestSoftScreenFlash(clashCol, 0.18f, 1, 10, _parryClashOrigin);

        string label = _phase2ParryStreak >= 5
            ? $"OVERDRIVE x{_phase2ParryStreak}!"
            : (_phase2ParryStreak > 1 ? $"PARRY x{_phase2ParryStreak}!" : "PARRY!");
        CombatText.NewText(Player.Hitbox, clashCol, label, dramatic: _phase2ParryStreak >= 2);
    }

    internal static void DrawLocalEvadeCue(SpriteBatch sb, Matrix targetTransform)
    {
        if (!LocalEvadeCueActive) return;
        var cue = Main.LocalPlayer.GetModPlayer<MinaCommittedPalmPlayer>();

        if (cue._evadeCue && Main.GameUpdateCount - cue._evadeCueBirth < EvadeCueTicks)
        {
            float t = (Main.GameUpdateCount - cue._evadeCueBirth) / (float)EvadeCueTicks;
            float ease = 1f - (1f - t) * (1f - t);
            float fade = (1f - t) * (1f - t);
            Vector2 p = cue._evadeOrigin - Main.screenPosition + cue._evadeAxis * (16f * ease);
            float angle = cue._evadeAxis.ToRotation();
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            Color pearl = new(190, 229, 255);
            float diameter = 26f + 94f * ease;
            sb.Draw(ring, p, null, EffectDrawing.Emission(pearl, 0.55f * fade),
                angle, ring.Size() * 0.5f, new Vector2(diameter * 0.35f / ring.Width, diameter / ring.Height),
                SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(p, angle, 0.16f + 0.68f * t, 78f, 5f,
                new Color(30, 42, 72), pearl, Color.White, fade * 0.85f, 0.35f);
        }

        if (cue._parryClashActive && Main.GameUpdateCount - cue._parryClashBirth < ParryClashTicks)
        {
            float p = (Main.GameUpdateCount - cue._parryClashBirth) / (float)ParryClashTicks;
            EffectDrawing.DrawMinaParryClashImpact(
                sb, cue._parryClashOrigin, cue._parryClashAngle, p, Math.Max(1, cue._phase2ParryStreak), targetTransform
            );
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
        var window = new DashWindow(boss, sequence, allowedSectorMask);

        bool recentDash = !Player.dead && _lastDashTick != 0 && Main.GameUpdateCount - _lastDashTick <= PreLaunchGraceTicks;
        if (recentDash &&
            ((allowedSectorMask != 0 && SectorMatchesMask(allowedSectorMask, _lastDashSector)) ||
             (allowedSectorMask == 0 && Player.HasBuff<FlawlessAdvanceBuff>())))
        {
            window.Evaded = true;
            PlayEvadeCue(boss);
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
        if (newEvade) PlayEvadeCue(evadedBoss);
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

        // Palmhit снимает бафф FLAWLESS ADVANCE!
        Player.GetModPlayer<FlawlessAdvancePlayer>().BreakOnPalmHit();
        ScreenPostProcessSystem.MinaImpact(false);
        boss.TriggerThroughPierceEruption(Player, direction, confirmedDashHit: true);
    }
}
