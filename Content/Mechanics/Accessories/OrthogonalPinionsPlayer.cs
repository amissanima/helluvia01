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

public sealed class OrthogonalPinionsPlayer : ModPlayer
{
    internal struct TrailNode
    {
        public Vector2 WorldPos;
        public OrthogonalDirection Direction;
        public bool IsCorner;
        public int Age;
        public int MaxAge;
    }

    internal struct TurnSnapFx
    {
        public Vector2 WorldPos;
        public OrthogonalDirection FromDir;
        public OrthogonalDirection ToDir;
        public int Age;
        public int MaxAge;
    }

    private const int MaxTrailNodes = 26;

    private OrthogonalAxisSolver axisSolver;
    private OrthogonalDirection currentDir = OrthogonalDirection.None;
    private OrthogonalDirection previousDir = OrthogonalDirection.None;
    private bool controlActiveThisTick;
    private bool isHoveringMidair;
    private int turnAudioCooldown;
    private float visualWingTimer;

    private readonly List<TrailNode> trailNodes = new(MaxTrailNodes);
    private readonly List<TurnSnapFx> turnSnaps = new(8);

    public OrthogonalDirection CurrentDirection => currentDir;
    public bool IsOrthogonalControlActive => controlActiveThisTick;
    public bool IsHoveringMidair => isHoveringMidair;
    internal IReadOnlyList<TrailNode> TrailNodes => trailNodes;
    internal IReadOnlyList<TurnSnapFx> TurnSnaps => turnSnaps;
    internal bool HasActiveVisuals => trailNodes.Count > 0 || turnSnaps.Count > 0;

    internal OrthogonalPinionsProfile? ActiveProfile =>
        Player.GetModPlayer<AccessoryPlayer>().Get<OrthogonalPinionsProfile>();

    internal OrthogonalVisualProfile? VisibleVisual =>
        Player.GetModPlayer<AccessoryPlayer>().GetVisual<OrthogonalPinionsProfile>()?.Visual;

    public override void ResetEffects()
    {
        controlActiveThisTick = false;
        isHoveringMidair = false;
    }

    public override void UpdateDead() => ClearRuntimeState();
    public override void OnEnterWorld() => ClearRuntimeState();

    private void ClearRuntimeState()
    {
        axisSolver.Reset();
        currentDir = OrthogonalDirection.None;
        previousDir = OrthogonalDirection.None;
        controlActiveThisTick = false;
        isHoveringMidair = false;
        turnAudioCooldown = 0;
        trailNodes.Clear();
        turnSnaps.Clear();
    }

    public override void PostUpdateEquips()
    {
        var profile = ActiveProfile;
        if (profile is null)
            return;

        Player.noFallDmg = true;
        if (profile.Flight.InfiniteFlight || Player.empressBrooch)
            Player.wingTime = Player.wingTimeMax;
    }

    public override void PostUpdateRunSpeeds()
    {
        var profile = ActiveProfile;
        if (profile is null || !CanOverrideMovement())
            return;

        var cfg = profile.Flight;

        // Полностью убираем ванильное трение, плавный разгон и лимиты скорости.
        Player.maxRunSpeed = MathF.Max(Player.maxRunSpeed, cfg.HorizontalSpeed);
        Player.accRunSpeed = Player.maxRunSpeed;
        Player.maxFallSpeed = MathF.Max(Player.maxFallSpeed, cfg.VerticalSpeed);
        Player.runAcceleration = 0f;
        Player.runSlowdown = 0f;
        Player.jumpSpeedBoost = 0f;
    }

    public override void PreUpdateMovement()
    {
        TickTransientVisuals();
        if (turnAudioCooldown > 0)
            turnAudioCooldown--;

        var profile = ActiveProfile;
        if (profile is null)
        {
            currentDir = OrthogonalDirection.None;
            previousDir = OrthogonalDirection.None;
            axisSolver.Reset();
            return;
        }

        var cfg = profile.Flight;
        var vis = VisibleVisual ?? profile.Visual;

        // Удалённые клиенты в мультиплеере не ломают сетевую интерполяцию и строят шлейф по наблюдаемой скорости.
        if (Player.whoAmI != Main.myPlayer)
        {
            UpdateRemoteVisualTracking(cfg, vis);
            return;
        }

        if (!CanOverrideMovement())
        {
            currentDir = OrthogonalDirection.None;
            axisSolver.Reset();
            return;
        }

        controlActiveThisTick = true;

        // 1. Считываем чистый кардинальный ввод ДО отключения ванильного прыжка.
        bool left = Player.controlLeft;
        bool right = Player.controlRight;
        bool up = Player.controlUp || Player.controlJump;
        bool down = Player.controlDown;

        bool grounded = IsOnSolidSurface();
        if (grounded && !up)
            Player.wingTime = Player.wingTimeMax;

        OrthogonalDirection resolved = axisSolver.Resolve(left, right, up, down, Main.GameUpdateCount);

        bool infiniteFuel = cfg.InfiniteFlight || Player.empressBrooch;
        bool hasFuel = infiniteFuel || Player.wingTime > 0f;

        Vector2 desiredVelocity;
        if (grounded)
        {
            // На земле: мгновенный бег влево/вправо, мгновенный вертикальный взлёт, или провал сквозь платформы по S.
            if (resolved == OrthogonalDirection.Up && !hasFuel)
                resolved = OrthogonalDirection.None;

            desiredVelocity = OrthogonalAxisSolver.ToVelocity(resolved, cfg.HorizontalSpeed, cfg.VerticalSpeed);

            if (resolved == OrthogonalDirection.Up && !infiniteFuel)
                Player.wingTime = MathF.Max(0f, Player.wingTime - 1f);
        }
        else if (hasFuel)
        {
            // В воздухе с энергией: абсолютный контроль по 4 осям и мгновенное мёртвое зависание без ввода.
            desiredVelocity = OrthogonalAxisSolver.ToVelocity(resolved, cfg.HorizontalSpeed, cfg.VerticalSpeed);
            isHoveringMidair = resolved == OrthogonalDirection.None;

            if (!infiniteFuel)
            {
                float drain = isHoveringMidair ? cfg.HoverFuelDrainPerTick : 1f;
                Player.wingTime = MathF.Max(0f, Player.wingTime - drain);
            }
        }
        else
        {
            // Энергия крыльев исчерпана: строго вертикальное падение (диагональ по-прежнему заблокирована).
            resolved = OrthogonalDirection.Down;
            desiredVelocity = new Vector2(0f, down ? cfg.VerticalSpeed : cfg.OutOfFuelFallSpeed);
        }

        // 2. Нейтрализуем гравитацию, ванильный прыжок, ботинки и крыльевой глайд.
        Player.gravity = 0f;
        Player.controlJump = false;
        Player.jump = 0;
        Player.rocketTime = 0;
        Player.fallStart = (int)(Player.position.Y / 16f);

        // 3. Защита от туннелирования сквозь тонкие 1-тайловые стены на экстремальной горизонтальной скорости,
        // при сохранении автоподъёма на 1-тайловые ступеньки по земле.
        Player.velocity = ApplyAntiTunnelGuard(desiredVelocity, grounded, down);

        // Обновляем поворот взгляда только если игрок не целится оружием.
        if (Player.itemAnimation <= 0)
        {
            if (resolved == OrthogonalDirection.Left) Player.direction = -1;
            else if (resolved == OrthogonalDirection.Right) Player.direction = 1;
        }

        // 4. Регистрируем строгие 90-градусные повороты и шлейф.
        previousDir = currentDir;
        currentDir = resolved;

        if (!Main.dedServ)
            RecordMotionVisuals(previousDir, currentDir, cfg, vis);
    }

    public override void PostUpdate()
    {
        if (ActiveProfile is null || !controlActiveThisTick)
            return;

        // Драйвим кадры крыльев (4-кадровый лист) соответственно активной оси.
        visualWingTimer += 1f;
        if (IsOnSolidSurface() && currentDir == OrthogonalDirection.None)
        {
            Player.wingFrame = 0;
        }
        else if (OrthogonalAxisSolver.IsHorizontal(currentDir))
        {
            // Стреловидная жёсткая поза при гиперзвуковом горизонтальном полёте.
            Player.wingFrame = 2;
        }
        else if (OrthogonalAxisSolver.IsVertical(currentDir))
        {
            Player.wingFrame = 1 + ((int)(visualWingTimer / 3f) % 3);
        }
        else
        {
            // Плавный геометрический ритм зависания.
            Player.wingFrame = 1 + ((int)(visualWingTimer / 7f) % 2);
        }
    }

    private Vector2 ApplyAntiTunnelGuard(Vector2 desiredVel, bool grounded, bool fallThrough)
    {
        if (MathF.Abs(desiredVel.X) <= 16f)
            return desiredVel;

        // Если на земле перед игроком лишь 1-тайловая ступенька — отдаём шаг ванильному Collision.StepUp.
        Vector2 half = desiredVel * 0.5f;
        Vector2 step1 = Collision.TileCollision(
            Player.position, half, Player.width, Player.height,
            fallThrough, fallThrough, (int)Player.gravDir);

        if (grounded && MathF.Abs(step1.X - half.X) > 0.05f)
        {
            Vector2 raisedPos = new(Player.position.X, Player.position.Y - 16f);
            Vector2 raisedCheck = Collision.TileCollision(
                raisedPos, half, Player.width, Player.height,
                fallThrough, fallThrough, (int)Player.gravDir);
            if (MathF.Abs(raisedCheck.X - half.X) < 0.05f)
                return desiredVel;
        }

        Vector2 step2 = Collision.TileCollision(
            Player.position + step1, half, Player.width, Player.height,
            fallThrough, fallThrough, (int)Player.gravDir);

        return new Vector2(step1.X + step2.X, 0f);
    }

    private bool IsOnSolidSurface()
    {
        if (Player.velocity.Y < -0.05f)
            return false;

        Vector2 footPos = new(Player.position.X, Player.position.Y + Player.height + 1f);
        if (Collision.SolidCollision(footPos, Player.width, 2))
            return true;

        // Проверка стояния на платформах (solidTop), когда S не зажата.
        if (!Player.controlDown)
        {
            int leftTile = (int)MathF.Floor(Player.position.X / 16f);
            int rightTile = (int)MathF.Floor((Player.position.X + Player.width - 1f) / 16f);
            int footTileY = (int)MathF.Floor((Player.position.Y + Player.height + 1f) / 16f);

            for (int tx = leftTile; tx <= rightTile; tx++)
            {
                if (!WorldGen.InWorld(tx, footTileY, 1))
                    continue;
                Tile tile = Main.tile[tx, footTileY];
                if (tile.HasUnactuatedTile && Main.tileSolidTop[tile.TileType])
                {
                    float tileTopY = footTileY * 16f;
                    if (MathF.Abs((Player.position.Y + Player.height) - tileTopY) <= 2.5f)
                        return true;
                }
            }
        }

        return false;
    }

    private bool CanOverrideMovement()
    {
        if (Player.dead || Player.ghost || Player.mount.Active || Player.pulley ||
            Player.frozen || Player.stoned || Player.webbed || Player.grappling[0] != -1)
            return false;

        // Не конфликтуем с активным дэшем VectorOfPerdition / AshenVector.
        if (Player.TryGetModPlayer(out VectorOfPerditionPlayer dash) && dash.IsDashing)
            return false;

        return true;
    }

    private void RecordMotionVisuals(
        OrthogonalDirection prev,
        OrthogonalDirection next,
        OrthogonalFlightProfile cfg,
        OrthogonalVisualProfile vis)
    {
        bool turned90 = OrthogonalAxisSolver.ArePerpendicular(prev, next);
        bool hardReversal =
            (prev == OrthogonalDirection.Left && next == OrthogonalDirection.Right) ||
            (prev == OrthogonalDirection.Right && next == OrthogonalDirection.Left) ||
            (prev == OrthogonalDirection.Up && next == OrthogonalDirection.Down) ||
            (prev == OrthogonalDirection.Down && next == OrthogonalDirection.Up);

        if (turned90 || hardReversal)
        {
            turnSnaps.Add(new TurnSnapFx
            {
                WorldPos = Player.Center,
                FromDir = prev,
                ToDir = next,
                Age = 0,
                MaxAge = Math.Max(6, vis.TurnSnapFxTicks)
            });

            if (turnAudioCooldown <= 0)
            {
                turnAudioCooldown = cfg.TurnAudioCooldownTicks;
                SoundEngine.PlaySound(
                    SoundID.Item15 with { Pitch = turned90 ? 0.65f : 0.35f, Volume = 0.28f },
                    Player.Center);
            }

            float rot = OrthogonalAxisSolver.ToRotation(next);
            Color burstCol = OrthogonalAxisSolver.IsVertical(next) ? vis.VerticalColor : vis.PrimaryColor;
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: Player.Center,
                count: Math.Max(3, vis.SnapBurstCount),
                minSpeed: 5f,
                maxSpeed: 13f,
                glowColor: burstCol,
                coreColor: vis.CoreColor,
                drag: 0.84f,
                minLife: 10,
                maxLife: 18,
                lengthScale: 0.68f,
                coneAngle: rot + MathHelper.Pi,
                coneSpread: 0.95f);
        }

        if (next != OrthogonalDirection.None)
        {
            if (trailNodes.Count > 0 &&
                Vector2.DistanceSquared(trailNodes[^1].WorldPos, Player.Center) >
                cfg.MaxTrailSegmentDistPx * cfg.MaxTrailSegmentDistPx)
            {
                trailNodes.Clear();
            }

            if (trailNodes.Count >= MaxTrailNodes)
                trailNodes.RemoveAt(0);

            trailNodes.Add(new TrailNode
            {
                WorldPos = Player.Center,
                Direction = next,
                IsCorner = turned90 || hardReversal,
                Age = 0,
                MaxAge = Math.Max(6, vis.TrailLifetimeTicks)
            });

            Color lightCol = OrthogonalAxisSolver.IsVertical(next) ? vis.VerticalColor : vis.PrimaryColor;
            Lighting.AddLight(Player.Center, lightCol.ToVector3() * 0.65f);
        }
    }

    private void UpdateRemoteVisualTracking(OrthogonalFlightProfile cfg, OrthogonalVisualProfile vis)
    {
        if (Main.dedServ)
            return;

        OrthogonalDirection observed = OrthogonalDirection.None;
        float ax = MathF.Abs(Player.velocity.X);
        float ay = MathF.Abs(Player.velocity.Y);
        if (ax > 2f || ay > 2f)
        {
            observed = ax >= ay
                ? (Player.velocity.X > 0f ? OrthogonalDirection.Right : OrthogonalDirection.Left)
                : (Player.velocity.Y > 0f ? OrthogonalDirection.Down : OrthogonalDirection.Up);
        }

        previousDir = currentDir;
        currentDir = observed;
        RecordMotionVisuals(previousDir, currentDir, cfg, vis);
    }

    private void TickTransientVisuals()
    {
        for (int i = trailNodes.Count - 1; i >= 0; i--)
        {
            TrailNode n = trailNodes[i];
            n.Age++;
            if (n.Age >= n.MaxAge) trailNodes.RemoveAt(i);
            else trailNodes[i] = n;
        }

        for (int i = turnSnaps.Count - 1; i >= 0; i--)
        {
            TurnSnapFx fx = turnSnaps[i];
            fx.Age++;
            if (fx.Age >= fx.MaxAge) turnSnaps.RemoveAt(i);
            else turnSnaps[i] = fx;
        }
    }
}
