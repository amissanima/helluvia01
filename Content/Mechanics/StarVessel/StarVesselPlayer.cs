#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.DepthProjection;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.StarVessel;

public sealed class StarVesselPlayer : ModPlayer
{
    private const int TrailHistoryCapacity = 10;
    private readonly Vector2[] _trailPositions = new Vector2[TrailHistoryCapacity];
    private int _trailCount;

    private bool _wasStarForm;
    private bool _prevJumpHeld;
    private int _morphGraceTicks;
    private int _parryActiveTicks;
    private int _parryCooldownTicks;
    private int _parryGraceTicks;
    private int _parrySuccessFlashTicks;
    private float _morphVisualAlpha;
    private Vector2 _prevCenter;
    private Vector2 _visualVelocity;

    public bool IsStarFormActive { get; private set; }
    public bool IsParryWindowActive => _parryActiveTicks > 0;
    public float MorphVisualAlpha => _morphVisualAlpha;
    public Vector2 PreviousStarCenter => _prevCenter;

    public float ParryActiveRatio => ActiveProfile is { ParryActiveTicks: > 0 } p
        ? Math.Clamp(_parryActiveTicks / (float)p.ParryActiveTicks, 0f, 1f)
        : 0f;

    public float ParryCooldownRatio => ActiveProfile is { ParryCooldownTicks: > 0 } p
        ? Math.Clamp(_parryCooldownTicks / (float)p.ParryCooldownTicks, 0f, 1f)
        : 0f;

    public float ParrySuccessFlash01 => Math.Clamp(_parrySuccessFlashTicks / 14f, 0f, 1f);

    public StarVesselProfile? ActiveProfile => StarVesselArenaSystem.ActiveEncounter?.Profile;

    public static bool IsActiveFor(Player player) =>
        player.active && !player.dead && player.TryGetModPlayer(out StarVesselPlayer svp) && svp.IsStarFormActive;

    public static bool ShouldHideCursorFor(Player player) =>
        player.active
        && !player.dead
        && player.TryGetModPlayer(out StarVesselPlayer svp)
        && svp.IsStarFormActive
        && !svp.IsMenuBlockingCursor();

    private bool IsMenuBlockingCursor() =>
        Main.playerInventory
        || Main.drawingPlayerChat
        || Player.chest != -1
        || Player.talkNPC != -1
        || !string.IsNullOrEmpty(Main.npcChatText)
        || Main.ingameOptionsWindow
        || Main.mapFullscreen
        || Main.editSign
        || Main.editChest;

    public override void OnEnterWorld() => ResetAllState();
    public override void UpdateDead() => ResetAllState();

    private void ResetAllState()
    {
        IsStarFormActive = false;
        _wasStarForm = false;
        _prevJumpHeld = false;
        _morphGraceTicks = 0;
        _parryActiveTicks = 0;
        _parryCooldownTicks = 0;
        _parryGraceTicks = 0;
        _parrySuccessFlashTicks = 0;
        _morphVisualAlpha = 0f;
        _visualVelocity = Vector2.Zero;
        _trailCount = 0;
    }

    public override void ResetEffects()
    {
        IStarVesselEncounter? enc = StarVesselArenaSystem.ActiveEncounter;
        bool wantStar = enc is { IsEncounterActive: true, IsStarFormRequested: true }
            && Player.active && !Player.dead;

        IsStarFormActive = wantStar;

        if (_morphGraceTicks > 0) _morphGraceTicks--;
        if (_parryActiveTicks > 0) _parryActiveTicks--;
        if (_parryCooldownTicks > 0) _parryCooldownTicks--;
        if (_parryGraceTicks > 0) _parryGraceTicks--;
        if (_parrySuccessFlashTicks > 0) _parrySuccessFlashTicks--;

        if (wantStar && !_wasStarForm)
            OnEnterStarForm(enc!);
        else if (!wantStar && _wasStarForm)
            OnExitStarForm();

        _wasStarForm = wantStar;

        float targetAlpha = wantStar ? 1f : 0f;
        _morphVisualAlpha = MathHelper.Lerp(_morphVisualAlpha, targetAlpha, wantStar ? 0.28f : 0.22f);
        if (_morphVisualAlpha < 0.005f)
            _morphVisualAlpha = 0f;
    }

    private void OnEnterStarForm(IStarVesselEncounter encounter)
    {
        _morphGraceTicks = encounter.Profile.MorphGraceTicks;
        _prevCenter = Player.Center;
        _visualVelocity = Vector2.Zero;
        _trailCount = 0;
        Player.RemoveAllGrapplingHooks();
        if (Player.mount.Active)
            Player.mount.Dismount(Player);

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.25f, Volume = 0.55f }, Player.Center);
    }

    private void OnExitStarForm()
    {
        _parryActiveTicks = 0;
        _trailCount = 0;
        Player.velocity *= 0.35f;
        Player.fallStart = (int)(Player.position.Y / 16f);

        if (Player.wingTimeMax > 0)
            Player.wingTime = Player.wingTimeMax;

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.25f, Volume = 0.45f }, Player.Center);
    }

    public override void SetControls()
    {
        if (!IsStarFormActive || Player.whoAmI != Main.myPlayer)
            return;

        bool jumpDown = Player.controlJump;
        bool jumpJustPressed = jumpDown && !_prevJumpHeld;
        _prevJumpHeld = jumpDown;

        if (jumpJustPressed && !IsMenuBlockingCursor())
            TryActivateParry();

        Player.controlLeft = false;
        Player.controlRight = false;
        Player.controlUp = false;
        Player.controlDown = false;
        Player.controlJump = false;
        Player.controlHook = false;
        Player.controlMount = false;
        Player.controlUseItem = false;
        Player.controlUseTile = false;
        Player.dashDelay = 6;
    }

    public override bool CanUseItem(Item item)
    {
        if (!IsStarFormActive)
            return base.CanUseItem(item);

        return item.healLife > 0 || item.healMana > 0 || item.buffType > 0;
    }

    public override void PreUpdateMovement()
    {
        IStarVesselEncounter? enc = StarVesselArenaSystem.ActiveEncounter;
        if (enc is null || !enc.IsEncounterActive || Player.dead)
            return;

        if (!IsStarFormActive)
        {
            if (enc.IsArenaLocked)
            {
                if (Player.wingTimeMax > 0) Player.wingTime = Player.wingTimeMax;
                if (Player.rocketTimeMax > 0) Player.rocketTime = Player.rocketTimeMax;
            }
            return;
        }

        _prevCenter = Player.Center;

        Player.gravity = 0f;
        Player.maxFallSpeed = 0f;
        Player.fallStart = (int)(Player.position.Y / 16f);
        Player.noFallDmg = true;
        Player.RemoveAllGrapplingHooks();
        if (Player.mount.Active)
            Player.mount.Dismount(Player);

        if (Player.whoAmI != Main.myPlayer)
            return;

        if (IsMenuBlockingCursor())
        {
            Player.velocity = Vector2.Zero;
            _visualVelocity = Vector2.Zero;
            return;
        }

        StarVesselProfile cfg = enc.Profile;
        Vector2 desiredTarget = ClampPointToEncounterBounds(Main.MouseWorld, enc, cfg.ArenaPaddingPx);

        Vector2 delta = desiredTarget - Player.Center;
        float dist = delta.Length();

        if (dist <= cfg.StopDeadzonePx)
        {
            Player.velocity = Vector2.Zero;
        }
        else
        {
            float desiredSpeed = Math.Min(dist, cfg.MaxFollowSpeedPx);
            Vector2 desiredVel = (delta / dist) * desiredSpeed;

            Player.velocity = dist <= cfg.MaxFollowSpeedPx * 0.78f
                ? desiredVel
                : Vector2.Lerp(Player.velocity, desiredVel, cfg.FollowResponsiveness);

            if (Player.velocity.LengthSquared() > cfg.MaxFollowSpeedPx * cfg.MaxFollowSpeedPx)
                Player.velocity = Vector2.Normalize(Player.velocity) * cfg.MaxFollowSpeedPx;
        }

        _visualVelocity = Player.velocity;
    }

    public override void PostUpdate()
    {
        IStarVesselEncounter? enc = StarVesselArenaSystem.ActiveEncounter;
        if (enc is not { IsArenaLocked: true } || !Player.active || Player.dead)
            return;

        EnforceArenaBounds(enc);

        if (IsStarFormActive)
        {
            for (int i = Math.Min(_trailCount, TrailHistoryCapacity - 1); i > 0; i--)
                _trailPositions[i] = _trailPositions[i - 1];
            _trailPositions[0] = Player.Center;
            if (_trailCount < TrailHistoryCapacity)
                _trailCount++;
        }

        if (!Main.dedServ && !IsStarFormActive)
            Lighting.AddLight(Player.Center, 1.15f, 1.25f, 1.35f);

        if (IsStarFormActive && Player.whoAmI == Main.myPlayer)
        {
            if (_parryActiveTicks > 0)
                ScanParryTargets(enc);

            if (_morphGraceTicks <= 0 && _parryGraceTicks <= 0)
            {
                DepthObstacleSystem.CheckPlayerCollisions(Player, _prevCenter, enc.Profile.GreenHitboxRadiusPx);
                enc.CheckEncounterHazardCollisions(Player, _prevCenter, enc.Profile.GreenHitboxRadiusPx);
            }
        }
    }

    private void EnforceArenaBounds(IStarVesselEncounter enc)
    {
        Vector2 center = Player.Center;
        Vector2 clamped = ClampPointToEncounterBounds(center, enc, enc.Profile.ArenaPaddingPx);

        if (Vector2.DistanceSquared(clamped, center) > 0.04f)
        {
            Player.Center = clamped;
            Player.velocity *= 0.25f;
            Player.fallStart = (int)(Player.position.Y / 16f);

            if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
                StarVesselArenaSystem.PulseBoundaryFlash();
        }
    }

    private static Vector2 ClampPointToEncounterBounds(Vector2 point, IStarVesselEncounter enc, float padding)
    {
        Rectangle screenArena = enc.Profile.BuildArenaRect(enc.ArenaCenterWorld);
        Vector2 res = point;

        if (enc.TryGetCustomArenaObb(out Vector2 obbCenter, out Vector2 obbHalf, out float obbRot))
        {
            // Для движущегося квадрата-клетки прижимаем кламп вплотную к стенке (6px),
            // чтобы игрок не мог вылететь наружу, но честно получал урон при касании краёв!
            bool isMovingCage = !enc.IsPhase2ColorSwap && obbHalf.X < screenArena.Width * 0.36f;
            float effectivePad = isMovingCage ? 6f : padding;
            Vector2 rel = (res - obbCenter).RotatedBy(-obbRot);
            float maxX = Math.Max(8f, obbHalf.X - effectivePad);
            float maxY = Math.Max(8f, obbHalf.Y - effectivePad);
            rel.X = Math.Clamp(rel.X, -maxX, maxX);
            rel.Y = Math.Clamp(rel.Y, -maxY, maxY);
            res = obbCenter + rel.RotatedBy(obbRot);
        }

        // Гарантируем, что звезда НИКОГДА не выйдет за видимый экран (даже когда полноразмерная арена повёрнута на 50°!)
        res.X = Math.Clamp(res.X, screenArena.Left + padding, screenArena.Right - padding);
        res.Y = Math.Clamp(res.Y, screenArena.Top + padding, screenArena.Bottom - padding);
        return res;
    }

    private void TryActivateParry()
    {
        if (ActiveProfile is not { } cfg || _parryCooldownTicks > 0 || _parryActiveTicks > 0)
            return;

        _parryActiveTicks = cfg.ParryActiveTicks;
        _parryCooldownTicks = cfg.ParryCooldownTicks;

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.55f, Volume = 0.45f }, Player.Center);
    }

    private void ScanParryTargets(IStarVesselEncounter enc)
    {
        float parryRadius = enc.Profile.ParryRadiusPx;

        if (enc.TryParryEncounterHazard(Player, _prevCenter, Player.Center, parryRadius, out StarParryResult encRes))
        {
            CommitSuccessfulParry(enc, encRes);
            return;
        }

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.ModProjectile is not IStarParryable { CanBeParriedNow: true } parryable)
                continue;

            float catchR = parryRadius + parryable.ParryCatchRadiusPx;
            if (DistancePointToSegmentSq(parryable.ParryCenterWorld, _prevCenter, Player.Center) <= catchR * catchR)
            {
                StarParryResult res = parryable.OnStarParried(Player, Player.Center);
                if (res.Consumed)
                {
                    CommitSuccessfulParry(enc, res);
                    return;
                }
            }
        }

        if (DepthObstacleSystem.TryParryObstacle(Player, _prevCenter, Player.Center, parryRadius, out StarParryResult zRes))
            CommitSuccessfulParry(enc, zRes);
    }

    private void CommitSuccessfulParry(IStarVesselEncounter enc, StarParryResult result)
    {
        StarVesselProfile cfg = enc.Profile;
        _parryActiveTicks = 0;
        _parryCooldownTicks = Math.Max(3, _parryCooldownTicks - cfg.ParrySuccessRefundTicks);
        _parryGraceTicks = Math.Max(_parryGraceTicks, cfg.ParryGraceIFrames);
        _parrySuccessFlashTicks = 14;

        if (result.HealMaxHpRatio > 0.001f)
        {
            int healAmt = Math.Max(1, (int)MathF.Round(Player.statLifeMax2 * result.HealMaxHpRatio));
            Player.Heal(healAmt);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.25f, Volume = 0.85f }, result.ImpactWorldPos);
        }

        enc.NotifySuccessfulParry(Player, result);
        StarVesselArenaSystem.PulseParryGaugeFlash();
        StarVesselArenaSystem.SpawnParryBurst(result.ImpactWorldPos);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.35f, Volume = 0.80f }, result.ImpactWorldPos);
            SoundEngine.PlaySound(SoundID.Tink with { Pitch = 0.65f, Volume = 0.72f }, result.ImpactWorldPos);
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.55f, Volume = 0.65f }, result.ImpactWorldPos);

            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                result.ImpactWorldPos,
                Main.rand.NextVector2Unit(),
                strength: 4.4f,
                vibrationCyclesPerSecond: 14f,
                frames: 9,
                distanceFalloff: 2000f,
                uniqueIdentity: "StarVesselParry"
            ));
        }
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (!IsStarFormActive || ActiveProfile is not { } cfg)
            return base.CanBeHitByProjectile(proj);

        if (_morphGraceTicks > 0 || _parryGraceTicks > 0)
            return false;

        if (_parryActiveTicks > 0 && proj.ModProjectile is IStarParryable { CanBeParriedNow: true })
            return false;

        return SweptCircleIntersectsRect(_prevCenter, Player.Center, cfg.GreenHitboxRadiusPx, proj.Hitbox);
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (!IsStarFormActive || ActiveProfile is not { } cfg)
            return base.CanBeHitByNPC(npc, ref cooldownSlot);

        if (_morphGraceTicks > 0 || _parryGraceTicks > 0)
            return false;

        return SweptCircleIntersectsRect(_prevCenter, Player.Center, cfg.GreenHitboxRadiusPx, npc.Hitbox);
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (!IsStarFormActive)
            return;

        foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
            layer.Hide();
    }

    internal void DrawStarVessel(SpriteBatch sb)
    {
        if (ActiveProfile is not { } cfg)
            return;

        bool crimsonPlayer = StarVesselArenaSystem.ActiveEncounter?.IsPhase2ColorSwap ?? false;

        if (_trailCount >= 2 && _morphVisualAlpha > 0.1f)
            EffectDrawing.DrawSapphireStarTrail(sb, _trailPositions.AsSpan(0, _trailCount), _morphVisualAlpha, crimsonPlayer);

        EffectDrawing.DrawSapphireStarVessel(
            sb,
            worldCenter: Player.Center,
            velocity: _visualVelocity,
            starRadiusPx: cfg.VisualStarRadiusPx,
            hitboxRadiusPx: cfg.GreenHitboxRadiusPx,
            alpha: _morphVisualAlpha,
            parryActive01: ParryActiveRatio,
            parryCooldown01: ParryCooldownRatio,
            parryFlash01: ParrySuccessFlash01,
            graceActive: _morphGraceTicks > 0 || _parryGraceTicks > 0,
            crimsonPlayerMode: crimsonPlayer
        );
    }

    internal static float DistancePointToSegmentSq(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq <= 0.0001f)
            return Vector2.DistanceSquared(p, a);

        float t = Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
        Vector2 closest = a + ab * t;
        return Vector2.DistanceSquared(p, closest);
    }

    internal static bool SweptCircleIntersectsRect(Vector2 segA, Vector2 segB, float radius, Rectangle rect)
    {
        float minX = Math.Min(segA.X, segB.X) - radius;
        float maxX = Math.Max(segA.X, segB.X) + radius;
        float minY = Math.Min(segA.Y, segB.Y) - radius;
        float maxY = Math.Max(segA.Y, segB.Y) + radius;

        if (maxX < rect.Left || minX > rect.Right || maxY < rect.Top || minY > rect.Bottom)
            return false;

        float dist = Vector2.Distance(segA, segB);
        int steps = Math.Max(1, (int)MathF.Ceiling(dist / Math.Max(2f, radius)));
        float rSq = radius * radius;

        for (int i = 0; i <= steps; i++)
        {
            Vector2 c = Vector2.Lerp(segA, segB, i / (float)steps);
            float cx = Math.Clamp(c.X, rect.Left, rect.Right);
            float cy = Math.Clamp(c.Y, rect.Top, rect.Bottom);
            float dx = c.X - cx;
            float dy = c.Y - cy;
            if (dx * dx + dy * dy <= rSq)
                return true;
        }
        return false;
    }

    internal static bool SweptCircleIntersectsBeam(Vector2 segA, Vector2 segB, float radius, Vector2 beamStart, Vector2 beamEnd, float beamHalfWidth)
    {
        float dist = Vector2.Distance(segA, segB);
        int steps = Math.Max(1, (int)MathF.Ceiling(dist / Math.Max(3f, radius)));
        float totalR = radius + beamHalfWidth;
        float totalRSq = totalR * totalR;

        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(segA, segB, i / (float)steps);
            if (DistancePointToSegmentSq(p, beamStart, beamEnd) <= totalRSq)
                return true;
        }
        return false;
    }
}
