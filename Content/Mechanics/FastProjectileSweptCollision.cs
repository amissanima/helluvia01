#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Утилита непрерывной (swept) проверки хитбокса отрезка траектории, чтобы быстрые прожектайлы
/// не пролетали сквозь врагов между подшагами (extraUpdates / высокая velocity).
/// </summary>
public static class SweptCollisionHelper
{
    public static bool CheckSegmentHitbox(
        Vector2 prevCenter,
        Vector2 currentCenter,
        float sweepWidthPx,
        Rectangle targetHitbox)
    {
        Vector2 delta = currentCenter - prevCenter;
        float stepSq = delta.LengthSquared();
        if (stepSq < 4f || stepSq > 360f * 360f)
            return false;

        float colPoint = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            prevCenter,
            currentCenter,
            MathF.Max(8f, sweepWidthPx),
            ref colPoint
        );
    }
}

/// <summary>
/// Глобальная физика дружественных прожектайлов helluvia01:
/// 1. TileCollideStyle: сжимает ТАЙЛОВЫЙ хитбокс всех летящих снарядов до компактного центра 8x8,
///    чтобы широкие/длинные стрелы и болты не разбивались об пол/ступеньки при стрельбе вперёд
///    (при этом хитбокс попадания по врагам остаётся комфортным!).
/// 2. PreAI + Colliding: непрерывная (swept) проверка отрезка траектории от пролёта сквозь врагов.
/// </summary>
public sealed class FastProjectileSweptCollisionGlobal : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    private Vector2 _prevCenter;
    private bool _hasPrevCenter;

    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) =>
        entity.ModProjectile?.Mod?.Name == "helluvia01";

    public override bool TileCollideStyle(Projectile projectile, ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac)
    {
        if (projectile.friendly && projectile.tileCollide && projectile.ModProjectile != null && projectile.ModProjectile.ShouldUpdatePosition())
        {
            if (width > 8) width = 8;
            if (height > 8) height = 8;
            hitboxCenterFrac = new Vector2(0.5f, 0.5f);
        }
        return true;
    }

    public override bool PreAI(Projectile projectile)
    {
        if (projectile.friendly && projectile.ModProjectile != null && projectile.ModProjectile.ShouldUpdatePosition())
        {
            _prevCenter = projectile.Center;
            _hasPrevCenter = true;
        }
        else
        {
            _hasPrevCenter = false;
        }
        return true;
    }

    public override bool? Colliding(Projectile projectile, Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_hasPrevCenter || !projectile.friendly || projectile.ModProjectile == null)
            return null;
        if (!projectile.ModProjectile.ShouldUpdatePosition())
            return null;

        if (projHitbox.Intersects(targetHitbox))
            return null;

        Vector2 curCenter = projectile.Center;
        Vector2 delta = curCenter - _prevCenter;
        float stepSq = delta.LengthSquared();

        if (stepSq < 10f * 10f || stepSq > 340f * 340f)
            return null;

        float sweepWidth = MathF.Max(12f, MathF.Max(projHitbox.Width, projHitbox.Height));
        if (SweptCollisionHelper.CheckSegmentHitbox(_prevCenter, curCenter, sweepWidth, targetHitbox))
            return true;

        return null;
    }
}
