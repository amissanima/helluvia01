#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.StarVessel;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.DepthProjection;

public enum DepthObstacleShape : byte
{
    Box = 0,       // Прямоугольная плита / колонна
    Ring = 1,      // Кольцо с безопасным центром
    BeamBar = 2    // Вращаемая полоса-балка
}

public sealed class DepthObstacle
{
    public bool Active;
    public DepthObstacleShape Shape;
    public Vector2 TargetWorldPos; // Точка на плоскости игрока (Z = 1.0)
    public Vector2 HalfExtents;    // Для Box/BeamBar: halfW, halfH; для Ring: outerR, innerSafeR
    public float Rotation;
    public float DepthZ;           // Спавн ~3.4 -> удар при 1.0 -> уход за камеру 0.24
    public float SpawnZ;
    public float ApproachSpeedZ;   // Уменьшение Z за тик
    public float HitBandZ;         // Полуширина окна контакта вокруг Z = 1.0
    public int Damage;
    public bool IsParryable;
    public bool WasParried;
    public int ParriedFadeTicks;
    public int SourceNpcIndex;

    public bool IsInImpactPlane => Active && !WasParried && MathF.Abs(DepthZ - 1f) <= HitBandZ;
    public bool CanBeParriedNow => Active && IsParryable && !WasParried && DepthZ is >= 0.84f and <= 1.24f;
}

public sealed class DepthObstacleSystem : ModSystem
{
    private const int MaxObstacles = 96;
    private static readonly DepthObstacle[] Pool = new DepthObstacle[MaxObstacles];
    private static readonly List<DepthObstacle> DrawScratch = new(MaxObstacles);

    static DepthObstacleSystem()
    {
        for (int i = 0; i < MaxObstacles; i++)
            Pool[i] = new DepthObstacle();
    }

    public override void OnWorldUnload() => ClearAll();
    public override void Unload() => ClearAll();

    public static void ClearAll()
    {
        for (int i = 0; i < MaxObstacles; i++)
            Pool[i].Active = false;
    }

    public static DepthObstacle? SpawnBox(
        Vector2 targetWorldPos,
        Vector2 halfExtents,
        float approachSpeedZ,
        int damage,
        int sourceNpcIndex,
        bool isParryable = false,
        float rotation = 0f,
        float spawnZ = 3.4f,
        float hitBandZ = 0.095f)
    {
        return SpawnInternal(DepthObstacleShape.Box, targetWorldPos, halfExtents, rotation,
            spawnZ, approachSpeedZ, hitBandZ, damage, isParryable, sourceNpcIndex);
    }

    public static DepthObstacle? SpawnRing(
        Vector2 targetWorldPos,
        float outerRadius,
        float innerSafeRadius,
        float approachSpeedZ,
        int damage,
        int sourceNpcIndex,
        bool isParryable = false,
        float spawnZ = 3.6f,
        float hitBandZ = 0.09f)
    {
        return SpawnInternal(DepthObstacleShape.Ring, targetWorldPos, new Vector2(outerRadius, innerSafeRadius), 0f,
            spawnZ, approachSpeedZ, hitBandZ, damage, isParryable, sourceNpcIndex);
    }

    public static DepthObstacle? SpawnBeamBar(
        Vector2 targetWorldPos,
        float halfLength,
        float halfThickness,
        float rotation,
        float approachSpeedZ,
        int damage,
        int sourceNpcIndex,
        bool isParryable = false,
        float spawnZ = 3.4f,
        float hitBandZ = 0.095f)
    {
        return SpawnInternal(DepthObstacleShape.BeamBar, targetWorldPos, new Vector2(halfLength, halfThickness), rotation,
            spawnZ, approachSpeedZ, hitBandZ, damage, isParryable, sourceNpcIndex);
    }

    private static DepthObstacle? SpawnInternal(
        DepthObstacleShape shape,
        Vector2 targetWorldPos,
        Vector2 halfExtents,
        float rotation,
        float spawnZ,
        float approachSpeedZ,
        float hitBandZ,
        int damage,
        bool isParryable,
        int sourceNpcIndex)
    {
        for (int i = 0; i < MaxObstacles; i++)
        {
            if (Pool[i].Active)
                continue;

            DepthObstacle o = Pool[i];
            o.Active = true;
            o.Shape = shape;
            o.TargetWorldPos = targetWorldPos;
            o.HalfExtents = halfExtents;
            o.Rotation = rotation;
            o.DepthZ = spawnZ;
            o.SpawnZ = spawnZ;
            o.ApproachSpeedZ = Math.Max(0.005f, approachSpeedZ);
            o.HitBandZ = hitBandZ;
            o.Damage = damage;
            o.IsParryable = isParryable;
            o.WasParried = false;
            o.ParriedFadeTicks = 0;
            o.SourceNpcIndex = sourceNpcIndex;
            return o;
        }
        return null;
    }

    public override void PostUpdateProjectiles()
    {
        for (int i = 0; i < MaxObstacles; i++)
        {
            DepthObstacle o = Pool[i];
            if (!o.Active)
                continue;

            if (o.WasParried)
            {
                o.ParriedFadeTicks++;
                o.DepthZ += o.ApproachSpeedZ * 1.8f;
                if (o.ParriedFadeTicks >= 16)
                    o.Active = false;
                continue;
            }

            o.DepthZ -= o.ApproachSpeedZ;
            if (o.DepthZ <= 0.24f)
                o.Active = false;
        }
    }

    /// <summary>Проекция мировой точки с глубины Z на плоскость экрана (Z = 1.0 -> 1:1).</summary>
    public static Vector2 ProjectPoint(Vector2 worldPosAtZ1, float z, Vector2 arenaCenterWorld)
    {
        float safeZ = Math.Max(0.22f, z);
        return arenaCenterWorld + (worldPosAtZ1 - arenaCenterWorld) / safeZ;
    }

    public static bool TryParryObstacle(
        Player player,
        Vector2 prevCenter,
        Vector2 curCenter,
        float parryRadius,
        out StarParryResult result)
    {
        for (int i = 0; i < MaxObstacles; i++)
        {
            DepthObstacle o = Pool[i];
            if (!o.CanBeParriedNow)
                continue;

            if (IntersectsObstacle(o, prevCenter, curCenter, parryRadius))
            {
                o.WasParried = true;
                o.ParriedFadeTicks = 0;
                result = new StarParryResult(Consumed: true, ImpactWorldPos: curCenter, GaugeGain: 1, DamageScale: 1.15f);
                return true;
            }
        }

        result = default;
        return false;
    }

    public static void CheckPlayerCollisions(Player player, Vector2 prevCenter, float greenHitboxRadius)
    {
        if (player.immune || player.creativeGodMode || player.dead)
            return;

        for (int i = 0; i < MaxObstacles; i++)
        {
            DepthObstacle o = Pool[i];
            if (!o.IsInImpactPlane || o.Damage <= 0)
                continue;

            if (IntersectsObstacle(o, prevCenter, player.Center, greenHitboxRadius))
            {
                PlayerDeathReason reason = (uint)o.SourceNpcIndex < Main.maxNPCs
                    ? PlayerDeathReason.ByNPC(o.SourceNpcIndex)
                    : PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral($"{player.name} was crushed by a depth structure."));

                player.Hurt(reason, o.Damage, hitDirection: 0, dodgeable: false);
                return;
            }
        }
    }

    private static bool IntersectsObstacle(DepthObstacle o, Vector2 segA, Vector2 segB, float radius)
    {
        float dist = Vector2.Distance(segA, segB);
        int steps = Math.Max(1, (int)MathF.Ceiling(dist / Math.Max(2f, radius)));

        for (int s = 0; s <= steps; s++)
        {
            Vector2 p = Vector2.Lerp(segA, segB, s / (float)steps);
            if (PointCircleHitsShape(o, p, radius))
                return true;
        }
        return false;
    }

    private static bool PointCircleHitsShape(DepthObstacle o, Vector2 p, float r)
    {
        Vector2 rel = p - o.TargetWorldPos;
        if (MathF.Abs(o.Rotation) > 0.0001f)
            rel = rel.RotatedBy(-o.Rotation);

        switch (o.Shape)
        {
            case DepthObstacleShape.Ring:
            {
                float d = rel.Length();
                return d <= o.HalfExtents.X + r && d >= Math.Max(0f, o.HalfExtents.Y - r);
            }
            case DepthObstacleShape.Box:
            case DepthObstacleShape.BeamBar:
            default:
            {
                float cx = Math.Clamp(rel.X, -o.HalfExtents.X, o.HalfExtents.X);
                float cy = Math.Clamp(rel.Y, -o.HalfExtents.Y, o.HalfExtents.Y);
                float dx = rel.X - cx;
                float dy = rel.Y - cy;
                return dx * dx + dy * dy <= r * r;
            }
        }
    }

    internal static void DrawDepthLayer(SpriteBatch sb, Vector2 arenaCenterWorld, bool foregroundPass)
    {
        DrawScratch.Clear();
        for (int i = 0; i < MaxObstacles; i++)
        {
            DepthObstacle o = Pool[i];
            if (!o.Active)
                continue;

            bool isForeground = o.DepthZ <= 1.0f;
            if (isForeground == foregroundPass)
                DrawScratch.Add(o);
        }

        if (DrawScratch.Count == 0)
            return;

        DrawScratch.Sort((a, b) => b.DepthZ.CompareTo(a.DepthZ));

        for (int i = 0; i < DrawScratch.Count; i++)
            EffectDrawing.DrawDepthObstacle(sb, DrawScratch[i], arenaCenterWorld);
    }
}
