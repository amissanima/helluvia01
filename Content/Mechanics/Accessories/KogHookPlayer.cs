#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed class KogHookPlayer : ModPlayer
{
    internal struct HookImpactFx
    {
        public Vector2 WorldPos;
        public float Angle;
        public bool Unhookable;
        public int Age;
        public int MaxAge;
    }

    private KogHookState state = KogHookState.Idle;
    private Vector2 hookPos;
    private Vector2 hookDir = Vector2.UnitX;
    private int hookTick;

    private bool carryingMomentum;
    private int groundedTicks;
    private float vanillaMaxRunSpeed = 6f;

    private readonly List<HookImpactFx> impacts = new(6);

    public KogHookState State => state;
    public Vector2 HookPos => hookPos;
    public Vector2 HookDir => hookDir;
    public int HookTick => hookTick;
    public bool IsHookActive => state != KogHookState.Idle && state != KogHookState.Retracted;
    public bool IsHookGrabbed => state == KogHookState.Grabbed;
    public bool IsCarryingMomentum => carryingMomentum;
    internal IReadOnlyList<HookImpactFx> Impacts => impacts;
    internal bool HasActiveVisuals => IsHookActive || impacts.Count > 0;

    internal KogHookProfile? ActiveProfile =>
        Player.GetModPlayer<AccessoryPlayer>().Get<KogHookProfile>();

    internal KogHookVisualProfile ActiveVisual =>
        Player.GetModPlayer<AccessoryPlayer>().GetVisual<KogHookProfile>()?.Visual
        ?? ActiveProfile?.Visual
        ?? KogHookVisualProfile.Default;

    public float DurationRemainingRatio
    {
        get
        {
            var cfg = ActiveProfile?.Physics ?? KogHookProfile.Default.Physics;
            if (cfg.EndlessHook || state != KogHookState.Grabbed)
                return 1f;
            return Math.Clamp(1f - (hookTick / (float)Math.Max(1, cfg.HookDurationTicks)), 0f, 1f);
        }
    }

    public override void UpdateDead() => ResetHookState(sync: false);
    public override void OnEnterWorld() => ResetHookState(sync: false);

    public void ForceDetach()
    {
        if (state != KogHookState.Idle)
            TransitionState(KogHookState.Idle);
    }

    private void ResetHookState(bool sync)
    {
        state = KogHookState.Idle;
        hookPos = Player.Center;
        hookDir = Vector2.UnitX * Player.direction;
        hookTick = 0;
        carryingMomentum = false;
        groundedTicks = 0;
        impacts.Clear();

        if (sync)
            BroadcastState();
    }

    public override void PostUpdateRunSpeeds()
    {
        vanillaMaxRunSpeed = MathF.Max(Player.maxRunSpeed, 3f);

        var profile = ActiveProfile;
        if (profile is null)
            return;

        // Если игрок в дэше VectorOfPerdition — не мешаем его физике.
        if (Player.TryGetModPlayer(out VectorOfPerditionPlayer dash) && dash.IsDashing)
            return;

        bool overridePhysics = IsHookGrabbed || carryingMomentum;
        if (!overridePhysics)
            return;

        var cfg = profile.Physics;
        Player.maxFallSpeed = MathF.Max(Player.maxFallSpeed, cfg.MaxPreservedSpeed);
        Player.maxRunSpeed = MathF.Max(Player.maxRunSpeed, cfg.MaxPreservedSpeed);

        // Отключаем ванильное торможение и ускорение на этом тике:
        // горизонтальной физикой управляет точный DDNet SaturatedAdd в PreUpdateMovement.
        Player.runAcceleration = 0f;
        Player.runSlowdown = 0f;
    }

    public override void PreUpdateMovement()
    {
        TickImpactVisuals();

        var profile = ActiveProfile;
        if (profile is null)
        {
            if (state != KogHookState.Idle || carryingMomentum)
                ResetHookState(sync: Player.whoAmI == Main.myPlayer);
            return;
        }

        // Удалённые игроки в мультиплеере анимируют полёт/ретракт по синхронизированному состоянию.
        if (Player.whoAmI != Main.myPlayer)
        {
            SimulateRemoteVisualStep(profile.Physics);
            return;
        }

        if (!CanOperateHook())
        {
            if (state != KogHookState.Idle)
                TransitionState(KogHookState.Idle);
            carryingMomentum = false;
            return;
        }

        var cfg = profile.Physics;
        var vis = profile.Visual;

        // Синергия с VectorOfPerdition / AshenVector: старт дэша мгновенно отпускает крюк.
        if (Player.TryGetModPlayer(out VectorOfPerditionPlayer dash) && dash.IsDashing)
        {
            if (state != KogHookState.Idle)
                TransitionState(KogHookState.Idle);
            carryingMomentum = false;
            return;
        }

        bool hookHeld = KogHookKeybinds.HookKey is { Current: true };
        int moveDir = (Player.controlRight ? 1 : 0) - (Player.controlLeft ? 1 : 0);

        UpdateHookStateMachine(hookHeld, moveDir, cfg, vis);
        UpdateMomentumAndAirControl(moveDir, cfg);
    }

    private void UpdateHookStateMachine(
        bool hookHeld,
        int moveDir,
        KogHookPhysicsProfile cfg,
        KogHookVisualProfile vis)
    {
        // 1. Отпускание кнопки = мгновенный сброс в Idle (нулевой кулдаун переброса KoG).
        if (!hookHeld)
        {
            if (state != KogHookState.Idle)
                TransitionState(KogHookState.Idle);
            return;
        }

        // 2. Свежий запуск из Idle.
        if (state == KogHookState.Idle)
        {
            Vector2 aim = (Main.MouseWorld - Player.Center).SafeNormalize(Vector2.UnitX * Player.direction);
            hookDir = aim;
            hookPos = Player.Center;
            hookTick = 0;
            TransitionState(KogHookState.Flying);

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item1 with { Pitch = 0.45f, Volume = 0.55f }, Player.Center);

            // Как в DDNet, первый шаг полёта просчитывается сразу в тик запуска.
            AdvanceFlyingStep(cfg, vis);
            return;
        }

        // 3. Обновление активного состояния.
        switch (state)
        {
            case KogHookState.Flying:
                AdvanceFlyingStep(cfg, vis);
                break;

            case KogHookState.RetractStart:
                hookPos = Vector2.Lerp(hookPos, Player.Center, 0.55f);
                TransitionState(KogHookState.RetractEnd);
                break;

            case KogHookState.RetractEnd:
                hookPos = Player.Center;
                TransitionState(KogHookState.Retracted);
                break;

            case KogHookState.Retracted:
                hookPos = Player.Center;
                break;

            case KogHookState.Grabbed:
                UpdateGrabbedState(moveDir, cfg);
                break;
        }
    }

    private void AdvanceFlyingStep(KogHookPhysicsProfile cfg, KogHookVisualProfile vis)
    {
        Vector2 origin = Player.Center;
        Vector2 prevPos = hookPos;
        Vector2 nextPos = prevPos + hookDir * cfg.HookFireSpeed;

        bool reachedMaxLength = false;
        Vector2 fromPlayer = nextPos - origin;
        if (fromPlayer.LengthSquared() >= cfg.HookLengthPx * cfg.HookLengthPx)
        {
            nextPos = origin + fromPlayer.SafeNormalize(hookDir) * cfg.HookLengthPx;
            reachedMaxLength = true;
        }

        if (KogHookPhysics.RaycastSegment(prevPos, nextPos, cfg, out Vector2 hitPoint, out bool hitUnhookable))
        {
            hookPos = hitPoint;

            if (hitUnhookable)
            {
                SpawnImpactFeedback(hitPoint, hookDir.ToRotation(), unhookable: true, vis);
                TransitionState(KogHookState.RetractStart);
                return;
            }

            hookTick = 0;
            carryingMomentum = true;
            groundedTicks = 0;
            Player.fallStart = (int)(Player.position.Y / 16f);
            SpawnImpactFeedback(hitPoint, hookDir.ToRotation(), unhookable: false, vis);
            TransitionState(KogHookState.Grabbed);
            return;
        }

        hookPos = nextPos;
        if (reachedMaxLength)
            TransitionState(KogHookState.RetractStart);
    }

    private void UpdateGrabbedState(int moveDir, KogHookPhysicsProfile cfg)
    {
        // Проверка целостности блока под якорем (на случай разрушения/актуации).
        if (!KogHookPhysics.IsAnchorStillValid(hookPos, cfg))
        {
            TransitionState(KogHookState.RetractStart);
            return;
        }

        hookTick++;
        if (!cfg.EndlessHook && hookTick >= cfg.HookDurationTicks)
        {
            TransitionState(KogHookState.RetractStart);
            return;
        }

        // Если игрок улетел слишком далеко от якоря (телепорт / отбрасывание) — отцепляем.
        float breakLen = cfg.HookLengthPx * 1.45f;
        if (Vector2.DistanceSquared(Player.Center, hookPos) > breakLen * breakLen)
        {
            TransitionState(KogHookState.RetractStart);
            return;
        }

        Player.fallStart = (int)(Player.position.Y / 16f);
        Player.velocity = KogHookPhysics.ApplyGrabbedHookPull(
            Player.Center,
            hookPos,
            Player.velocity,
            moveDir,
            cfg);

        carryingMomentum = true;
        groundedTicks = 0;
    }

    private void UpdateMomentumAndAirControl(int moveDir, KogHookPhysicsProfile cfg)
    {
        bool onGround = IsEffectivelyGrounded();

        if (IsHookGrabbed)
        {
            Player.velocity = KogHookPhysics.ApplyAirControl(Player.velocity, moveDir, cfg);
            return;
        }

        if (!carryingMomentum)
            return;

        if (onGround)
        {
            groundedTicks++;
            // Короткое bhop-окно: если игрок прыгает сразу при касании земли, импульс сохраняется.
            if (groundedTicks > cfg.BhopGraceTicks)
            {
                carryingMomentum = false;
                return;
            }
        }
        else
        {
            groundedTicks = 0;
        }

        Player.velocity = KogHookPhysics.ApplyAirControl(Player.velocity, moveDir, cfg);

        // Как только горизонтальная скорость упала до обычного бега, плавно возвращаем ванильное управление.
        if (MathF.Abs(Player.velocity.X) <= vanillaMaxRunSpeed * 0.98f && onGround)
            carryingMomentum = false;
    }

    private bool IsEffectivelyGrounded()
    {
        if (MathF.Abs(Player.velocity.Y) > 0.05f)
            return false;

        Vector2 probePos = new(Player.position.X, Player.position.Y + Player.height + 1f);
        return Collision.SolidCollision(probePos, Player.width, 2);
    }

    private bool CanOperateHook()
    {
        return !Player.dead
            && !Player.ghost
            && !Player.mount.Active
            && !Player.pulley
            && !Player.frozen
            && !Player.stoned
            && !Player.webbed
            && Player.grappling[0] == -1;
    }

    private void SpawnImpactFeedback(Vector2 worldPos, float angle, bool unhookable, KogHookVisualProfile vis)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(
            unhookable
                ? SoundID.Tink with { Pitch = 0.25f, Volume = 0.7f }
                : SoundID.Dig with { Pitch = 0.55f, Volume = 0.65f },
            worldPos);

        impacts.Add(new HookImpactFx
        {
            WorldPos = worldPos,
            Angle = angle,
            Unhookable = unhookable,
            Age = 0,
            MaxAge = Math.Max(6, vis.ImpactFxTicks)
        });

        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: worldPos,
            count: unhookable ? vis.LatchBurstCount : Math.Max(4, vis.LatchBurstCount - 2),
            minSpeed: 4f,
            maxSpeed: unhookable ? 12f : 9.5f,
            glowColor: unhookable ? vis.UnhookableColor : vis.ChainColor,
            coreColor: vis.CoreColor,
            drag: 0.85f,
            minLife: 10,
            maxLife: 18,
            lengthScale: 0.62f,
            coneAngle: angle + MathHelper.Pi,
            coneSpread: 1.35f);
    }

    private void TickImpactVisuals()
    {
        for (int i = impacts.Count - 1; i >= 0; i--)
        {
            HookImpactFx fx = impacts[i];
            fx.Age++;
            if (fx.Age >= fx.MaxAge)
                impacts.RemoveAt(i);
            else
                impacts[i] = fx;
        }
    }

    private void SimulateRemoteVisualStep(KogHookPhysicsProfile cfg)
    {
        if (state == KogHookState.Flying)
        {
            Vector2 next = hookPos + hookDir * cfg.HookFireSpeed;
            Vector2 delta = next - Player.Center;
            if (delta.LengthSquared() > cfg.HookLengthPx * cfg.HookLengthPx)
                next = Player.Center + delta.SafeNormalize(hookDir) * cfg.HookLengthPx;
            hookPos = next;
        }
        else if (state == KogHookState.RetractStart || state == KogHookState.RetractEnd)
        {
            hookPos = Vector2.Lerp(hookPos, Player.Center, 0.55f);
        }
        else if (state == KogHookState.Grabbed)
        {
            hookTick++;
        }
    }

    private void TransitionState(KogHookState next)
    {
        if (state == next)
            return;

        state = next;
        BroadcastState();
    }

    private void BroadcastState()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            KogHookPackets.SendState(Player.whoAmI, state, hookPos, hookDir);
    }

    internal void ApplyRemoteState(KogHookState newState, Vector2 newPos, Vector2 newDir)
    {
        bool latchedNow = newState == KogHookState.Grabbed && state != KogHookState.Grabbed;
        state = newState;
        hookPos = newPos;
        hookDir = newDir.SafeNormalize(Vector2.UnitX);
        if (latchedNow)
        {
            hookTick = 0;
            SpawnImpactFeedback(hookPos, hookDir.ToRotation(), unhookable: false, ActiveVisual);
        }
    }
}