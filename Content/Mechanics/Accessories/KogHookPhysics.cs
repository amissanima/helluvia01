#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Accessories;

public enum KogHookState : byte
{
    Idle = 0,
    Flying = 1,
    RetractStart = 2,
    RetractEnd = 3,
    Retracted = 4,
    Grabbed = 5
}

/// <summary>
/// Чистая математика крюка и воздушного контроля DDNet/KoG + точечный swept-рейкаст по тайлам и скосам.
/// </summary>
public static class KogHookPhysics
{
    /// <summary>
    /// 1:1 копия DDNet SaturatedAdd: разгоняет до [min..max], но НЕ тормозит существующую сверхскорость.
    /// </summary>
    public static float SaturatedAdd(float min, float max, float current, float modifier)
    {
        if (modifier < 0f)
        {
            if (current < min)
                return current;

            current += modifier;
            if (current < min)
                current = min;
            return current;
        }

        if (current > max)
            return current;

        current += modifier;
        if (current > max)
            current = max;
        return current;
    }

    /// <summary>
    /// 1:1 копия логики тяги HOOK_GRABBED из CCharacterCore::Tick() (DDNet).
    /// </summary>
    public static Vector2 ApplyGrabbedHookPull(
        Vector2 playerCenter,
        Vector2 hookPos,
        Vector2 currentVelocity,
        int moveDirection,
        KogHookPhysicsProfile cfg)
    {
        Vector2 delta = hookPos - playerCenter;
        float distSq = delta.LengthSquared();
        if (distSq <= cfg.HookDeadzonePx * cfg.HookDeadzonePx)
            return currentVelocity;

        float dist = MathF.Sqrt(distSq);
        Vector2 hookVel = (delta / dist) * cfg.HookDragAccel;

        // В DDNet и Terraria ось Y направлена вниз: тяга вниз ослабляется до 30%.
        if (hookVel.Y > 0f)
            hookVel.Y *= cfg.DownwardPullFactor;

        // Горизонтальная тяга зависит от того, совпадает ли ввод A/D с направлением троса.
        if ((hookVel.X < 0f && moveDirection < 0) || (hookVel.X > 0f && moveDirection > 0))
            hookVel.X *= cfg.HorizontalWithInputFactor;
        else
            hookVel.X *= cfg.HorizontalAgainstInputFactor;

        Vector2 newVel = currentVelocity + hookVel;

        // Ключевое условие сохранения сверхскорости DDNet/KoG:
        // ускоряем до HookDragSpeed, либо позволяем менять вектор без потери модуля скорости.
        float newLenSq = newVel.LengthSquared();
        float dragLimitSq = cfg.HookDragSpeed * cfg.HookDragSpeed;
        float curLenSq = currentVelocity.LengthSquared();

        if (newLenSq < dragLimitSq || newLenSq < curLenSq)
            return ClampSpeed(newVel, cfg.MaxPreservedSpeed);

        return currentVelocity;
    }

    /// <summary>
    /// Воздушный контроль DDNet: A/D управляют через SaturatedAdd (сохраняя сверхскорость),
    /// а при нейтральном вводе применяется мягкое сопротивление воздуха.
    /// </summary>
    public static Vector2 ApplyAirControl(Vector2 currentVelocity, int moveDirection, KogHookPhysicsProfile cfg)
    {
        float vx = currentVelocity.X;
        if (moveDirection != 0)
        {
            vx = SaturatedAdd(
                -cfg.AirControlSpeed,
                cfg.AirControlSpeed,
                vx,
                moveDirection * cfg.AirControlAccel);
        }
        else
        {
            vx *= cfg.NeutralAirFriction;
        }

        return ClampSpeed(new Vector2(vx, currentVelocity.Y), cfg.MaxPreservedSpeed);
    }

    public static Vector2 ClampSpeed(Vector2 velocity, float maxSpeed)
    {
        float lenSq = velocity.LengthSquared();
        if (lenSq > maxSpeed * maxSpeed && lenSq > 0.0001f)
            return velocity * (maxSpeed / MathF.Sqrt(lenSq));

        return velocity;
    }

    public static bool IsAnchorStillValid(Vector2 worldPoint, KogHookPhysicsProfile cfg)
    {
        // Проверяем крошечную окрестность вокруг точки касания на случай точной границы тайла.
        return TryClassifyPoint(worldPoint, cfg, out bool unhookable) && !unhookable
            || TryClassifyPoint(worldPoint + new Vector2(1.5f, 0f), cfg, out unhookable) && !unhookable
            || TryClassifyPoint(worldPoint + new Vector2(-1.5f, 0f), cfg, out unhookable) && !unhookable
            || TryClassifyPoint(worldPoint + new Vector2(0f, 1.5f), cfg, out unhookable) && !unhookable
            || TryClassifyPoint(worldPoint + new Vector2(0f, -1.5f), cfg, out unhookable) && !unhookable;
    }

    /// <summary>
    /// Точный swept-рейкаст с бинарным уточнением точки касания поверхности (поддержка полублоков и всех 4 скосов).
    /// </summary>
    public static bool RaycastSegment(
        Vector2 from,
        Vector2 to,
        KogHookPhysicsProfile cfg,
        out Vector2 hitPoint,
        out bool hitUnhookable)
    {
        hitPoint = to;
        hitUnhookable = false;

        Vector2 delta = to - from;
        float dist = delta.Length();
        if (dist <= 0.001f)
            return TryClassifyPoint(to, cfg, out hitUnhookable);

        int steps = Math.Max(1, (int)MathF.Ceiling(dist / Math.Max(1f, cfg.RaycastStepPx)));
        Vector2 prev = from;

        for (int i = 1; i <= steps; i++)
        {
            Vector2 probe = Vector2.Lerp(from, to, i / (float)steps);
            if (!TryClassifyPoint(probe, cfg, out bool unhookable))
            {
                prev = probe;
                continue;
            }

            // 5 шагов бинарного поиска дают точность < 0.15 px по грани блока/скоса.
            Vector2 lo = prev;
            Vector2 hi = probe;
            bool finalUnhookable = unhookable;

            for (int iter = 0; iter < 5; iter++)
            {
                Vector2 mid = (lo + hi) * 0.5f;
                if (TryClassifyPoint(mid, cfg, out bool midUnhookable))
                {
                    hi = mid;
                    finalUnhookable = midUnhookable;
                }
                else
                {
                    lo = mid;
                }
            }

            hitPoint = hi;
            hitUnhookable = finalUnhookable;
            return true;
        }

        return false;
    }

    private static bool TryClassifyPoint(Vector2 worldPos, KogHookPhysicsProfile cfg, out bool isUnhookable)
    {
        isUnhookable = false;

        int tx = (int)MathF.Floor(worldPos.X / 16f);
        int ty = (int)MathF.Floor(worldPos.Y / 16f);
        if (!WorldGen.InWorld(tx, ty, 1))
            return false;

        Tile tile = Main.tile[tx, ty];
        if (!tile.HasUnactuatedTile)
            return false;

        ushort type = tile.TileType;
        bool isSolid = Main.tileSolid[type];
        bool isPlatform = Main.tileSolidTop[type];

        if (!isSolid)
            return false;

        if (isPlatform && !cfg.AllowPlatformHook)
            return false;

        if (cfg.SpikesAreUnhookable && (type == TileID.Spikes || type == TileID.WoodenSpikes))
            isUnhookable = true;

        float lx = worldPos.X - tx * 16f;
        float ly = worldPos.Y - ty * 16f;

        if (tile.IsHalfBlock)
            return ly >= 8f;

        return tile.Slope switch
        {
            SlopeType.Solid => true,
            SlopeType.SlopeDownLeft => ly >= lx,
            SlopeType.SlopeDownRight => ly >= 16f - lx,
            SlopeType.SlopeUpLeft => ly <= 16f - lx,
            SlopeType.SlopeUpRight => ly <= lx,
            _ => true
        };
    }
}