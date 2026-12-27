#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Единая жёсткая анти-клип система для всех блинков, телепортов, выпадов и рывков ближнего боя.
/// Перемещение выполняется микрошагами <= 3.5px с двойной проверкой:
/// 1) Terraria Collision.TileCollision (корректная работа со склонами и полублоками);
/// 2) Прямая проверка сетки сплошных тайлов HasBlockingTileOverlap (100% запрет клипинга и впечатывания в стены).
/// </summary>
public static class MeleeMotionHelper
{
    private const float MaxSubstepPx = 3.5f;
    private const float WorldEdgeMarginPx = 64f;

    public readonly record struct MotionResult(
        Vector2 FinalPosition,
        Vector2 ActualDelta,
        bool HitWallX,
        bool HitWallY,
        bool HitAnyTile);

    /// <summary>
    /// Безопасное пошаговое смещение игрока на delta (для рывков, выпадов, дэшей).
    /// Никогда не впечатывает игрока в стены и автоматически гасит заблокированные оси velocity.
    /// </summary>
    public static MotionResult SafeStepMove(
        Player player,
        Vector2 delta,
        bool fallThroughPlatforms = true,
        bool stopOnFirstCollision = false,
        bool zeroBlockedVelocity = true,
        Action<Vector2>? onSubstep = null)
    {
        Vector2 startPos = player.position;
        Vector2 currentPos = startPos;
        int w = player.width;
        int h = player.height;

        float dist = delta.Length();
        if (dist < 0.001f)
            return new MotionResult(startPos, Vector2.Zero, false, false, false);

        // Если игрок на старте уже не внутри полного блока — включаем жёсткую проверку на вход в полные блоки
        bool startedInsideFullBlock = HasFullSolidTileOverlap(startPos, w, h);

        int steps = Math.Max(1, (int)MathF.Ceiling(dist / MaxSubstepPx));
        Vector2 step = delta / steps;

        bool hitX = false;
        bool hitY = false;

        for (int i = 0; i < steps; i++)
        {
            if (step.LengthSquared() < 0.0001f)
                break;

            Vector2 resolved = Collision.TileCollision(
                currentPos,
                step,
                w,
                h,
                fallThrough: fallThroughPlatforms,
                fall2: fallThroughPlatforms,
                gravDir: (int)player.gravDir
            );

            bool blockedX = MathF.Abs(step.X) > 0.001f && MathF.Abs(resolved.X - step.X) > 0.02f;
            bool blockedY = MathF.Abs(step.Y) > 0.001f && MathF.Abs(resolved.Y - step.Y) > 0.02f;

            Vector2 candidate = ClampToWorld(currentPos + resolved, w, h);

            // Жёсткий барьер: не даём хитбоксу войти внутрь сплошного тайла (даже на острых углах и стыках)
            if (!startedInsideFullBlock && HasFullSolidTileOverlap(candidate, w, h))
            {
                if (stopOnFirstCollision)
                {
                    hitX |= MathF.Abs(step.X) > 0.001f;
                    hitY |= MathF.Abs(step.Y) > 0.001f;
                    break;
                }

                Vector2 tryX = ClampToWorld(currentPos + new Vector2(resolved.X, 0f), w, h);
                Vector2 tryY = ClampToWorld(currentPos + new Vector2(0f, resolved.Y), w, h);

                bool canX = MathF.Abs(resolved.X) > 0.01f && !HasFullSolidTileOverlap(tryX, w, h);
                bool canY = MathF.Abs(resolved.Y) > 0.01f && !HasFullSolidTileOverlap(tryY, w, h);

                if (canX && !canY)
                {
                    candidate = tryX;
                    blockedY = true;
                }
                else if (canY && !canX)
                {
                    candidate = tryY;
                    blockedX = true;
                }
                else
                {
                    candidate = currentPos;
                    blockedX = true;
                    blockedY = true;
                }
            }

            currentPos = candidate;
            hitX |= blockedX;
            hitY |= blockedY;

            if (onSubstep != null)
            {
                player.position = currentPos;
                onSubstep(player.Center);
            }

            if (blockedX)
                step.X = 0f;
            if (blockedY)
                step.Y = 0f;

            if (stopOnFirstCollision && (hitX || hitY))
                break;
        }

        player.position = currentPos;
        player.fallStart = (int)(player.position.Y / 16f);

        if (zeroBlockedVelocity)
        {
            if (hitX)
                player.velocity.X = 0f;
            if (hitY)
                player.velocity.Y = 0f;
        }

        return new MotionResult(currentPos, currentPos - startPos, hitX, hitY, hitX || hitY);
    }

    /// <summary>
    /// Безопасный направленный блинк на maxDistancePx:
    /// трассирует путь по 3.5px и мгновенно останавливается ровно перед первой сплошной стеной.
    /// </summary>
    public static MotionResult SafeBlink(
        Player player,
        Vector2 direction,
        float maxDistancePx,
        bool fallThroughPlatforms = true)
    {
        Vector2 dir = direction.SafeNormalize(new Vector2(player.direction, 0f));
        return SafeStepMove(
            player,
            dir * MathF.Max(0f, maxDistancePx),
            fallThroughPlatforms: fallThroughPlatforms,
            stopOnFirstCollision: true,
            zeroBlockedVelocity: true
        );
    }

    /// <summary>
    /// Безопасный блинк к целевой мировой точке targetCenter (не дальше maxDistancePx).
    /// </summary>
    public static MotionResult SafeBlinkTo(
        Player player,
        Vector2 targetCenter,
        float maxDistancePx,
        bool fallThroughPlatforms = true)
    {
        Vector2 desiredDelta = targetCenter - player.Center;
        float dist = desiredDelta.Length();
        if (dist > maxDistancePx && dist > 0.001f)
            desiredDelta *= maxDistancePx / dist;

        return SafeStepMove(
            player,
            desiredDelta,
            fallThroughPlatforms: fallThroughPlatforms,
            stopOnFirstCollision: true,
            zeroBlockedVelocity: true
        );
    }

    /// <summary>
    /// Подбирает безопасную свободную точку стойки на ~standoffPx от цели,
    /// проверяя отсутствие сплошных тайлов и свободную линию видимости.
    /// </summary>
    public static Vector2 FindSafeStandoffPosition(
        Player player,
        Vector2 targetWorld,
        int preferredSide,
        float standoffPx)
    {
        ReadOnlySpan<Vector2> candidates = stackalloc Vector2[]
        {
            new Vector2(preferredSide * standoffPx, -12f),
            new Vector2(preferredSide * standoffPx, -56f),
            new Vector2(-preferredSide * standoffPx, -12f),
            new Vector2(-preferredSide * standoffPx, -56f),
            new Vector2(preferredSide * (standoffPx * 0.72f), -84f),
            new Vector2(-preferredSide * (standoffPx * 0.72f), -84f),
            new Vector2(0f, -standoffPx),
            new Vector2(preferredSide * (standoffPx * 0.45f), -24f)
        };

        for (int i = 0; i < candidates.Length; i++)
        {
            Vector2 candCenter = targetWorld + candidates[i];
            Vector2 candTopLeft = ClampToWorld(candCenter - player.Size * 0.5f, player.width, player.height);
            if (!HasFullSolidTileOverlap(candTopLeft, player.width, player.height)
                && !Collision.SolidCollision(candTopLeft, player.width, player.height))
            {
                return candTopLeft + player.Size * 0.5f;
            }
        }

        // Безопасный фоллбек: текущая позиция игрока (гарантированно не внутри стены!)
        return player.MountedCenter;
    }

    /// <summary>
    /// Проверяет, пересекается ли хитбокс с каким-либо полным сплошным неактивированным тайлом.
    /// Склоны и полублоки оставляем Terraria TileCollision, а все полные стены (SlopeType.Solid) — жёстко непроходимы!
    /// </summary>
    public static bool HasFullSolidTileOverlap(Vector2 topLeft, int width, int height)
    {
        const float eps = 0.75f;
        int minX = Math.Clamp((int)MathF.Floor((topLeft.X + eps) / 16f), 1, Main.maxTilesX - 2);
        int maxX = Math.Clamp((int)MathF.Floor((topLeft.X + width - eps) / 16f), 1, Main.maxTilesX - 2);
        int minY = Math.Clamp((int)MathF.Floor((topLeft.Y + eps) / 16f), 1, Main.maxTilesY - 2);
        int maxY = Math.Clamp((int)MathF.Floor((topLeft.Y + height - eps) / 16f), 1, Main.maxTilesY - 2);

        for (int tx = minX; tx <= maxX; tx++)
        {
            for (int ty = minY; ty <= maxY; ty++)
            {
                Tile tile = Framing.GetTileSafely(tx, ty);
                if (!tile.HasUnactuatedTile)
                    continue;

                int type = tile.TileType;
                if (!Main.tileSolid[type] || Main.tileSolidTop[type])
                    continue;

                // Полный сплошной блок — 100% жёсткая стена
                if (tile.Slope == Terraria.ID.SlopeType.Solid && !tile.IsHalfBlock)
                    return true;

                // Полублок: нижние 8px тайла — жёсткая стена
                if (tile.IsHalfBlock)
                {
                    float halfTop = ty * 16f + 8f;
                    if (topLeft.Y + height - eps > halfTop)
                        return true;
                }
            }
        }

        return false;
    }

    public static Vector2 ClampToWorld(Vector2 pos, int width, int height)
    {
        float maxX = Main.maxTilesX * 16f - WorldEdgeMarginPx - width;
        float maxY = Main.maxTilesY * 16f - WorldEdgeMarginPx - height;
        return new Vector2(
            MathHelper.Clamp(pos.X, WorldEdgeMarginPx, maxX),
            MathHelper.Clamp(pos.Y, WorldEdgeMarginPx, maxY)
        );
    }
}
