#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Mechanics.StarVessel;

/// <summary>
/// Единый профиль параметров формы сапфировой звезды, полноэкранной арены и парирования (30 парирований до пробоя).
/// </summary>
public sealed record StarVesselProfile(
    float HalfArenaWidthPx = 960f,
    float HalfArenaHeightPx = 540f,
    bool FullScreenArena = true,
    float ArenaPaddingPx = 18f,
    float MaxFollowSpeedPx = 60f,          // Высокая скорость мыши под быстрые коридоры и широкие свипы стен
    float FollowResponsiveness = 0.80f,
    float StopDeadzonePx = 1.25f,
    float GreenHitboxRadiusPx = 5.5f,      // Точный радиус зелёного круга-хитбокса внутри звезды
    float VisualStarRadiusPx = 20f,
    int MorphGraceTicks = 18,
    int ParryActiveTicks = 12,             // Активное окно парирования (~200 мс)
    int ParryCooldownTicks = 18,           // Быстрый КД при промахе (~300 мс)
    int ParrySuccessRefundTicks = 15,      // При успешном парировании КД почти мгновенный (3 тика) — идеально для ритм-коридора!
    int ParryGraceIFrames = 12,
    float ParryRadiusPx = 52f,
    int RequiredParriesToBreak = 30,       // Босс открывается после 30 парирований!
    float ParryCounterDamageRatio = 0.006f // ~0.6% MaxHP за каждое парирование (~18% за 30 парирований)
)
{
    public static StarVesselProfile Default { get; } = new();

    public Rectangle BuildArenaRect(Vector2 centerWorld)
    {
        float halfW = HalfArenaWidthPx;
        float halfH = HalfArenaHeightPx;

        if (FullScreenArena && !Main.dedServ && Main.screenWidth > 100 && Main.screenHeight > 100)
        {
            halfW = Main.screenWidth * 0.5f;
            halfH = Main.screenHeight * 0.5f;
        }

        int w = Math.Max(320, (int)MathF.Round(halfW * 2f));
        int h = Math.Max(200, (int)MathF.Round(halfH * 2f));
        return new Rectangle(
            (int)MathF.Round(centerWorld.X - w * 0.5f),
            (int)MathF.Round(centerWorld.Y - h * 0.5f),
            w,
            h
        );
    }
}
