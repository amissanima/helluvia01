#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.StarVessel;

public readonly record struct StarParryResult(
    bool Consumed,
    Vector2 ImpactWorldPos,
    int GaugeGain = 1,
    float DamageScale = 1f,
    float HealMaxHpRatio = 0f
);

public interface IStarParryable
{
    bool CanBeParriedNow { get; }
    Vector2 ParryCenterWorld { get; }
    float ParryCatchRadiusPx { get; }

    StarParryResult OnStarParried(Player player, Vector2 starCenterWorld);
}

/// <summary>
/// Контракт активного энкаунтера: чёрная арена (обычная или вращаемый OBB-прямоугольник),
/// переключение Star/Normal формы, шкала парирования и слои отрисовки.
/// </summary>
public interface IStarVesselEncounter
{
    int BossNpcIndex { get; }
    bool IsEncounterActive { get; }
    bool IsArenaLocked { get; }
    bool IsStarFormRequested { get; }
    bool IsBossVulnerable { get; }
    bool IsPhase2ColorSwap => false;

    Vector2 ArenaCenterWorld { get; }
    StarVesselProfile Profile { get; }

    int ParryProgress { get; }
    int ParryTarget { get; }
    float VulnerableRemainingRatio { get; }

    void NotifySuccessfulParry(Player player, StarParryResult result);

    /// <summary>
    /// Опционально возвращает вращаемую/масштабируемую арену (OBB) — используется, когда экран
    /// плавно переворачивается в стоячий прямоугольник и резко падает обратно.
    /// </summary>
    bool TryGetCustomArenaObb(out Vector2 centerWorld, out Vector2 halfExtentsPx, out float rotationRad)
    {
        centerWorld = ArenaCenterWorld;
        halfExtentsPx = Vector2.Zero;
        rotationRad = 0f;
        return false;
    }

    bool TryParryEncounterHazard(Player player, Vector2 prevCenter, Vector2 curCenter, float parryRadius, out StarParryResult result)
    {
        result = default;
        return false;
    }

    void CheckEncounterHazardCollisions(Player player, Vector2 prevCenter, float greenHitboxRadius) { }

    void DrawBossLayer(SpriteBatch sb) { }
    void DrawArenaUnderlay(SpriteBatch sb) { }
    void DrawArenaHazards(SpriteBatch sb) { }
}
