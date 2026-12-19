#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.Perks;

public sealed record ZenithMeridianProfile(
    int CooldownTicks = 390,                  // 6.5 сек перезарядки между лучами
    int TelegraphTicks = 39,                  // 0.65 сек прицельного телеграфа до схождения лучей
    int ActiveDurationTicks = 120,            // 2.0 сек активного жгучего столба
    int HitIntervalTicks = 6,                 // 10 тиков урона в секунду (каждые 6 тиков)
    int DpsWindowTicks = 120,                 // Окно расчёта чистого DPS оружия (2.0 сек)
    float DpsMultiplierPerSecond = 1.35f,     // 135% DPS в секунду по каждому лучу
    float CrossIntersectionDamageMult = 1.25f,// Бонус урона при попадании врага в перекрестие обоих лучей (Ранг 2)
    float MaxTickDamageWeaponMult = 6.5f,     // Потолок урона за 1 тик от базового урона активного оружия
    int MinimumBaseTickDamage = 18,           // Минимальный базовый урон тика до скейла от оружия
    float PlayerSelfBurnMaxHpPerSecond = 0.12f, // 12% от Max Life игрока в секунду (без i-frames)
    float BeamHalfWidthPx = 64f,              // Полуширина хитбокса вертикального луча (ширина = 128 px)
    float HorizontalBeamHalfHeightPx = 54f,   // Полувысота хитбокса горизонтального луча на 2-м уровне (высота = 108 px)
    float MaxGroundSearchPx = 1800f,          // Максимальная глубина поиска тайлов вниз от курсора
    float TrackingLerp = 0.14f,               // Инерция следования лучей за курсором
    int CombatTimeoutTicks = 240,             // 4.0 сек активности боя после нанесения/получения урона
    int ScorchCrackIntervalTicks = 6          // Интервал спавна выжженных трещин на тайлах под вертикальным лучом
);

public sealed record ZenithMeridianVisualProfile(
    float MinPillarHeightPx = 1280f,          // Минимальная высота вертикального столба от тайлов вверх в зенит
    float PillarBaseWidthPx = 128f,           // Ширина вертикального столба VolumetricRays (совпадает с хитбоксом)
    float HorizontalBeamThicknessPx = 108f,   // Толщина горизонтального луча на 2-м уровне (совпадает с хитбоксом)
    float PillarSpreadAngle = 0.14f,          // Угол раскрытия светового конуса
    float PillarRayDensity = 22f,             // Плотность лучей в VolumetricRays.fxb
    float ImpactRadialDiameterPx = 290f,      // Диаметр RadialRays в точке удара о тайлы
    float ZenithRadialDiameterPx = 220f,      // Диаметр RadialRays в точках разрыва на краях
    float IntersectionRadialDiameterPx = 250f,// Диаметр RadialRays в перекрестии двух лучей (Ранг 2)
    float GroundSealRadiusPx = 68f,           // Радиус перспективы оккультного круга на земле
    float ImpactFocusWarpStrength = 0.46f,    // Сила локального искажения пространства в точке удара
    float ImpactWarpRadiusPx = 260f,          // Радиус искажения вокруг фокуса
    float ActiveDesaturate = 0.34f            // Лёгкое выцветание мира во время работы орбитального луча
);

public sealed class ZenithMeridianPerk : PerkDefinition
{
    public static readonly ZenithMeridianProfile DefaultProfile = new();
    public static readonly ZenithMeridianVisualProfile DefaultVisualProfile = new();

    public override string DisplayName => "Pyre of the Zenith Meridian";

    public override PerkRarity Rarity => PerkRarity.Cataclysmic;

    public override string FlavorQuote =>
        "Draw the meridian across the firmament; at the second seal, the horizon itself bisects the altar.";

    public override IReadOnlyList<string> BoonLines =>
    [
        "Every 6.5s in combat, after a 0.65s telegraph, a wide zenith pillar descends to the ground beneath your cursor and tracks horizontally for 2.0s.",
        "Strikes 10 times per second for 135% of your recent 2s weapon DPS per second (270% total, ignoring enemy defense) and sears the terrain.",
        "Rank 2: Summons a second horizontal beam across the arena that tracks your cursor vertically, forming a scorching cross that deals 1.25x beam damage at the intersection."
    ];

    public override IReadOnlyList<string> TollLines =>
    [
        "Touching any active beam burns you for 12% of your Max Life per second without granting invulnerability frames.",
        "While active, heat distortion warps the air around the strike zone and drains color from the periphery."
    ];

    public override int MaxStacks => 2;

    public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
    {
        if (stacks <= 0)
            return ScreenDistortionProfile.None;

        ZenithMeridianPlayer zp = player.GetModPlayer<ZenithMeridianPlayer>();
        if (zp.State != ZenithMeridianPlayer.MeridianState.Active)
            return ScreenDistortionProfile.None;

        float envelope = zp.ActiveEnvelope;
        if (envelope <= 0.01f)
            return ScreenDistortionProfile.None;

        ZenithMeridianVisualProfile visual = DefaultVisualProfile;
        float rankScale = PerkStatPipeline.ResolveDownside(player, nameof(ZenithMeridianPerk), "Vision", stacks >= 2 ? 1.15f : 1f);

        return new ScreenDistortionProfile(
            Desaturate: visual.ActiveDesaturate * envelope * rankScale,
            WorldWarp: 0f,
            FocusWarp: 0f,
            Fisheye: 0f,
            BlindspotIntensity: 0.14f * envelope * rankScale,
            EdgeDepth: 0.12f * envelope * rankScale
        );
    }
}