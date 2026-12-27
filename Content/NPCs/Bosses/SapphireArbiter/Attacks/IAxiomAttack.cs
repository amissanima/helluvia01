#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Mechanics.StarVessel;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter.Attacks;

public interface IAxiomAttack
{
    bool IsFinished { get; }

    /// <summary>Опциональный множитель масштаба босса для визуального ухода в глубину Z (1.0 по умолчанию).</summary>
    float BossDepthScale => 1f;

    void Begin(Rectangle arena, StarBossOrbProfile orbs, AxiomPhaseTuning phase, int baseDamage, int bossNpcIndex);
    void Clear();
    void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast);
    Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena);

    bool TryGetCustomArenaObb(out Vector2 centerWorld, out Vector2 halfExtentsPx, out float rotationRad)
    {
        centerWorld = Vector2.Zero;
        halfExtentsPx = Vector2.Zero;
        rotationRad = 0f;
        return false;
    }

    bool TryParry(Player player, Vector2 prevCenter, Vector2 curCenter, float parryRadius, out StarParryResult result);
    void CheckCollisions(Player player, Vector2 prevCenter, float greenHitboxRadius);

    void DrawUnderlay(SpriteBatch sb);
    void DrawHazards(SpriteBatch sb);
}
