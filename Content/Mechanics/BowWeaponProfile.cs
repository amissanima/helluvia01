#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public enum BowAmbientVfxKind : byte
{
    None = 0,
    GodOfLightningSparks = 1,
    AbyssalNadirCrossFlares = 2,
    CaelumSanctumGrace = 3,
    UmbralEclipseDarkness = 4,
    TenebrisHarpoonAbyss = 5,
    TartarusPyreEmbers = 6,
    EschatonSingularity = 7,
    StigmataBloodHeart = 8,
    NethermawEldritchEye = 9,
    NullweaverVoidRift = 10,
    PyroclastMagmaCore = 11,
    GelspireGelVials = 12,
    MainspringClockwork = 13,
    DuskfangShadowMist = 14,
    SightbreakerOpticLens = 15,
    SchismDualCross = 16,
    VesperaMoonlightGlass = 17,
    ChronoclaveTimeHourglass = 18,
    AphelionPulsarCore = 19,
    EpitaphBloodClone = 20,
    VerdantspireNatureGlow = 21,
    HarrowquillBloodHeart = 22,
    DreadwireShadowSpool = 23,
    BlightcoilIchorVials = 24,
    VerdictHolyHalo = 25,
    VoltstrideDynamoArcs = 26,
    NocturneFireflyLantern = 27,
    OssiarchSoulRibcage = 28,
    BenedictionChoirSunburst = 29,
    ArgentveilSilverFiligree = 30,
    MatinsMothLantern = 31,
    MournstarSingularityCore = 32,
    HyperionVortexCore = 33,
    CovenantSolarAstrolabe = 34,
    ExsanguineBloodGauge = 35,
    IonoclastPlasmaCore = 36,
    AetherionUnstableCore = 37,
    HecatombAbyssLegion = 38
}

public sealed record CaelumSanctumProfile(
    int MaxNeedleCrosses = 6,
    int NeedleSpawnIntervalTicks = 6,
    int ManaPerExtraNeedle = 5,
    int MaxLinkedEnemies = 6,
    int LinkDurationTicks = 600,
    float NeedleLaunchSpeed = 42f,
    float NeedleHomingRangePx = 1180f,
    float EchoSearchRadiusPx = 950f,
    string GrandCrossCooldownKey = "CaelumSanctum_GrandCross",
    string GrandCrossReadyLabel = "Grand Sanctuary Cross",
    int GrandCrossCooldownTicks = 1200,    // 20 сек КД на ПКМ
    int GrandCrossChargeTicks = 180,       // 3.0 сек обязательного полного заряда
    bool RequireFullChargeToFire = true,   // Нельзя выстрелить без полного заряда!
    int GrandCrossManaCost = 36,
    float SanctuaryRadiusPx = 700f,        // Область 700px
    int SanctuaryDurationTicks = 600,      // Ровно 10 сек святой области!
    float SanctuaryDamageReduction = 0.30f,// -30% входящего урона
    float SanctuaryFaithDamageBonus = 0.30f,// +30% святого урона (FaithDamage)
    int SeraphMarkDurationTicks = 3600,    // 1 минута (60 сек)
    int SeraphMarkMaxStacks = 5,           // До 5 стаков
    float SeraphMarkBonusPerStack = 0.10f  // +10% урона за стак (до +50%)
);

/// <summary>
/// Параметры Pre-Hardmode оккультного лука 3-го уровня корапта (Umbral Eclipse):
/// ЛКМ — ускоряющаяся 3D тёмная комета с лёгким наведением и взрывом 150px.
/// ПКМ — 4-секундный заряд мощного тёмного полуплазменного меча с алым ядром, тикающим уроном и +23% входящего урона.
/// </summary>
public sealed record UmbralEclipseProfile(
    float CometInitialSpeed = 6.2f,
    float CometMaxSpeed = 36.0f,
    float CometAccelRate = 1.118f,
    float CometHomingRangePx = 560f,       // Усиленный homing
    float CometHomingLerp = 0.085f,        // Более уверенное доведение
    int CometMaxRicochets = 1,             // 1 рикошет в бок -> в следующего или обратно в того же!
    float CometRicochetHomingRangePx = 680f,
    float CometRicochetHomingLerp = 0.145f,
    float CometBlastRadiusPx = 150f,
    int BladeFullChargeTicks = 240,        // 4.0 секунды полного заряда тёмного меча
    float BladeMinLengthPx = 162f,         // +20% длины клинка
    float BladeMaxLengthPx = 564f,         // +20% длины клинка (470 -> 564px)
    float BladeHitWidthPx = 44f,
    int BladeTickInterval = 7,             // Частый тикающий урон по всей длине
    float BladeMinDamageMult = 0.60f,
    float BladeMaxDamageMult = 2.28f,      // Очень высокий урон при полном заряде
    float MaxIncomingDamageVulnerability = 0.23f, // До +23% получаемого игроком урона во время поддержания ПКМ
    float CloseRangeDamageMult = 1.20f,    // +20% ДПС на максимально близкой дистанции!
    float MaxRangeDamageMult = 0.85f,      // -15% ДПС на максимальной дистанции!
    float CometCloseDistPx = 120f,
    float CometMaxDistPx = 720f
)
{
    public float EvaluateDistanceDamageMult(float distPx, float closeDistPx, float maxDistPx)
    {
        float t = Math.Clamp((distPx - closeDistPx) / MathF.Max(1f, maxDistPx - closeDistPx), 0f, 1f);
        return MathHelper.Lerp(CloseRangeDamageMult, MaxRangeDamageMult, t);
    }
}


/// <summary>
/// Параметры Post-Golem стрелкового лука с расходом маны (Tenebris Harpoon):
/// ЛКМ — сигнальный выстрел вверх, через 1.5с на точке курсора обрушивается сверхбыстрый дождь стрел.
/// ПКМ — телеграф лазера от точки нажатия ПКМ к курсору -> резкий рывок в стиле MinaBoss + выстрел тёмным гарпуном с гигантскими шипами.
/// </summary>
public sealed record TenebrisHarpoonProfile(
    int PortalOpenDelayTicks = 84,         // 1.4 сек задержка открытия 2.5D-портала ЛКМ!
    int PortalFireIntervalTicks = 3,       // Плотная непрерывная струя стрел (каждые 3 тика)
    int PortalArrowsPerBurst = 2,          // 2 стрелы за тик-залп разного разброса
    float PortalBaseManaPerSecond = 72f,   // x4 расход маны/сек на поддержание ЛКМ!
    float PortalManaGrowthPerSecond = 0.03f, // +3% стоимости каждую секунду поддержания!
    float PortalArrowSpeed = 30f,          // С extraUpdates=2 -> сверхбыстрая струя
    float PortalArrowDamageRatio = 0.58f,
    string DashHarpoonCooldownKey = "TenebrisHarpoon_DashHarpoon",
    string DashHarpoonReadyLabel = "Abyssal Harpoon",
    int DashHarpoonCooldownTicks = 180,    // 3.0 сек КД (масштабируется перками)
    int DashHarpoonManaCost = 90,          // Высокая стоимость маны на ПКМ!
    float MaxDashDistancePx = 1200f,       // Максимальная дистанция рывка к точке нажатия ПКМ
    float DashAvgSpeedPxPerTick = 96f,     // На 50% быстрее прежних 64px/тик!
    float DashEaseInPower = 2.75f,         // Ease-in: сначала медленно -> через мгновенье сверхбыстро!
    float HarpoonSpeed = 46f,
    float HarpoonDamageMultiplier = 3.25f,
    float HarpoonBarbLengthPx = 345f       // Абсурдно длинные шипы снизу головки гарпуна!
);

/// <summary>
/// Параметры Pre-Hardmode (Post-Skeletron) Ranged лука 1-го уровня коррапта (Tartarus Pyre):
/// ЛКМ — 0.4с заряд пентаграммы -> столб багрово-чёрного пламени со дна экрана +500px чуть выше курсора (1с, тики, 1-е касание = 100% крит +50% урона).
/// ПКМ — 0.9с заряд двойной пентаграммы -> моментальный пламя-лазер с высоким разовым уроном (меньше ДПС, чем ЛКМ),
///       навешивающий метку, к которой медленно двигаются столбы пламени с ЛКМ!
/// </summary>
public sealed record TartarusPyreProfile(
    int PillarChargeTicks = 84,            // 1.4 сек заряд пентаграммы на ЛКМ
    int PillarDurationTicks = 60,          // 1.0 сек жизни столба пламени
    int PillarTickInterval = 8,            // Тикающий урон столба
    float PillarWidthPx = 96f,
    float PillarAboveCursorPx = 115f,      // Бьёт чуть выше точки курсора
    float PillarBelowScreenPx = 500f,      // Стартует со дна экрана + 500px!
    float PillarFirstHitDamageMult = 1.50f,// 1-е касание: 100% КРИТ + 50% урона!
    float PillarTickDamageMult = 0.56f,    // Последующие тики
    float PillarTrackSpeedPx = 2.70f,      // +10% базовая скорость столба (2.45 -> 2.70) + скейл от MS игрока!
    float PillarMoveSpeedStepMs = 0.12f,   // Каждые 12% бонуса MS персонажа...
    float PillarMoveSpeedStepBonus = 0.05f,// ...дают +5% скорости столба!
    float FlameTongueDamageRatio = 0.30f,  // Языки огня из основного луча в остальных меченых: 30% урона!
    float FlameTongueMaxRangePx = 1480f,
    int LaserChargeTicks = 120,            // 2.0 сек заряд двойной пентаграммы на ПКМ
    float LaserRangePx = 1180f,
    float LaserHitWidthPx = 40f,
    float LaserDamageMultiplier = 2.45f,   // Прошивает насквозь всех врагов и стены, вешая метку на каждого!
    int MarkDurationTicks = 480            // 8.0 сек метка притяжения пламени
);


/// <summary>
/// Декларативный профиль под-класса Арбалетов (CustomCrossbowWeapon):
/// ЛКМ — долгое натяжение -> сверхбыстрый разовый болт с лёгкой отдачей, мелким выбросом игл и едва заметной волной.
/// ПКМ — долгая подготовка тройного залпа (можно заряжать вне боя!) -> при следующем нажатии мгновенная активация
///       серии из 3 болтов с телеграфом каждые 0.5 сек (1.5 сек итого).
/// </summary>
public sealed record CrossbowProfile(
    int LmbDrawTicks = 96,                 // 1.6 сек натяжения ЛКМ
    float LmbDamageMultiplier = 1.0f,
    float BoltBaseSpeed = 28f,             // С extraUpdates=2 -> сверхбыстрый полёт (84 px/тик)
    int RmbPrechargeTicks = 240,           // 4.0 сек подготовки тройного залпа (можно заряжать вне боя!)
    int RmbVolleyShots = 3,                // 3 болта в залпе
    int RmbIntervalTicks = 30,             // Каждые 0.5 сек телеграф + выстрел (1.5 сек за 3 болта)
    float RmbShotDamageMultiplier = 0.92f,
    int SmallNeedleScatterCount = 14,      // Небольшой выброс маленьких needle в разные стороны от игрока
    float SubtleShockwaveRadiusPx = 64f,   // Еле заметный прозрачный shockwave
    float SubtleShockwaveOpacity = 0.24f,
    float PlayerRecoilKick = 1.65f,        // Небольшая отдача персонажу
    float SubtleCameraShake = 1.75f        // Еле заметный шейк камеры
);


/// <summary>
/// Параметры ультимативного Post-DoG арбалета Eschaton (Post-Devourer of Gods / Pre-Yharon, RangedDamage):
/// ЛКМ — 0.95с заряд сингулярно-рельсового разлома -> пробивной рельсовый луч + релятивистский болт ->
///       схлопывание в Двойную Сверхновую.
/// ПКМ — "DIES IRAE: Judgment of the Final Horizon" (3-актовый кинематограф-апокалипсис, КД 35с):
///       Затмение + Гаргантюа -> канонада 7 небесных разломов -> Коллапс Вселенной и Сверхновая Судного Дня!
/// </summary>
public sealed record EschatonProfile(
    int LmbDrawTicks = 57,                  // 0.95 сек зарядки рельсового разлома ЛКМ
    float LmbRailRangePx = 1520f,
    float LmbRailHitWidthPx = 68f,
    float LmbRailDamageMult = 1.15f,
    float LmbBoltSpeed = 34f,               // extraUpdates = 3 -> 136 px/тик!
    float LmbBoltDamageMult = 1.55f,
    float LmbSupernovaRadiusPx = 350f,
    float LmbSupernovaDamageMult = 1.85f,
    string DiesIraeCooldownKey = "Eschaton_DiesIrae",
    string DiesIraeReadyLabel = "DIES IRAE",
    int DiesIraeCooldownTicks = 2100,       // 35 сек КД (масштабируется перками КД!)
    int DiesIraeTotalTicks = 330,           // 5.5 сек 3-актового кинематографического апокалипсиса
    float DiesIraePullRadiusPx = 620f,
    float DiesIraeRiftStrikeRadiusPx = 660f,
    float DiesIraeRiftDamageMult = 1.70f,
    float DiesIraeFinaleRadiusPx = 960f,
    float DiesIraeFinaleDamageMult = 7.50f
);


/// <summary>
/// Параметры Mid-Game (Post-Mech / Pre-Plantera) оккультного арбалета 4-го уровня коррапта (Stigmata):
/// ЛКМ — вбивает до 4 гвоздей во врага или прямо в пространстве в точке курсора, связывая врагов сетью кровавых цепей.
/// Связанные враги делят 30% урона, замедлены, наносят владельцу на 8% меньше урона; за каждую связанную цель
/// владелец получает +8% скорости передвижения и +4% урона; при гибели связанной цели по цепям летит душа (25% max HP).
/// ПКМ — EXCOMMUNICATION (цепи на 30% компактнее): бафф Blood Choir выдаётся только если внутри площади между гвоздями
/// есть враги (+2с и +3% скорости натяжения за каждого врага, +15% скорости передвижения, +22% Occult Damage).
/// </summary>
public sealed record StigmataProfile(
    int LmbDrawTicks = 43,                     // 0.72 сек базовое натяжение ЛКМ
    float NailSpeed = 30f,                     // extraUpdates=2 -> 90 px/тик
    int MaxActiveNails = 4,                    // До 4 гвоздей одновременно
    int NailEmbedDurationTicks = 540,          // 9.0 сек жизни вбитого гвоздя
    float MaxChainLinkDistancePx = 420f,       // Макс. дистанция сцепки цепью (+120px -> 420px!)
    int ChainTouchTickInterval = 14,           // Тик-урон при пересечении цепи врагом
    float ChainTouchDamageMult = 0.34f,
    float ChainEchoDamageMult = 0.30f,         // 30% эхо-урона при вбивании нового гвоздя
    float LinkedDamageShareRatio = 0.30f,      // Связанные враги делят 30% урона!
    float LinkedIncomingDamageReduction = 0.08f,// Связанные враги наносят владельцу на 8% меньше урона!
    float LinkedOwnerMoveSpeedPerTarget = 0.08f,// +8% скорости владельца за каждую связанную цель!
    float LinkedOwnerDamagePerTarget = 0.04f,  // +4% урона владельца за каждую связанную цель!
    float LinkedDeathSoulMaxHpRatio = 0.25f,   // Душа погибшего наносит 25% от своего max HP остальным связанным!
    string ExcommunicationCooldownKey = "Stigmata_Excommunication",
    string ExcommunicationReadyLabel = "EXCOMMUNICATION",
    int ExcommunicationCooldownTicks = 480,    // 8.0 сек КД (масштабируется перками!)
    float ExcommunicationNailSlashMult = 3.30f,// Урон взрыва ПКМ ×2 (1.65 -> 3.30) + 25% за каждого моба внутри!
    float ExcommunicationChainSnapMult = 1.15f,
    float FullCrucifixionFinaleMult = 5.70f,   // Добивающий 100% КРИТ при 4/4 гвоздях ×2 (2.85 -> 5.70) + 25% за моба внутри!
    float ExcommunicationBonusPerEnemyInside = 0.25f, // +25% к урону взрыва ПКМ за каждого моба внутри площади!
    float FullCrucifixionFinaleRadiusPx = 380f,
    int BloodChoirBaseDurationTicks = 240,     // 4.0 сек база + 2.0 сек за каждого врага внутри площади!
    int BloodChoirBonusTicksPerEnemy = 120,    // +2.0 сек за каждого врага внутри площади!
    float BloodChoirAttackSpeedBonus = 0.25f,  // Убирает зарядку арбалета и даёт +25% скорострельности!
    float BloodChoirBaseDrawSpeedBonus = 0.12f,
    float BloodChoirDrawSpeedPerEnemy = 0.03f,
    float BloodChoirMoveSpeedBonus = 0.15f,    // +15% скорости передвижения под Blood Choir!
    float BloodChoirOccultBonus = 0.22f,       // +22% Occult Damage
    float BloodChoirVulnerability = 0.12f      // +12% входящего урона игроку
);

/// <summary>
/// Параметры Late Pre-Hardmode (Post-Slime God / Pre-WoF) оккультного арбалета 3-го уровня коррапта (Nethermaw):
/// ЛКМ — 2.2с натяжение, тратит ману и Tendril Bolt -> медленный баллистический болт, при попадании в тайл
///       прорастающий гнездом багрово-чёрных щупалец (дальность 500px, мягкий Infernum-лайфстил с пределом).
/// ПКМ — 2.0с заряд, КД 15с -> Стрела-Метка на 18с: все щупальца бьют только помеченную цель на +20% быстрее,
///       +1 доп. щупальце за каждую метку и +3 HP/с реген за каждую метку в радиусе 700px!
/// </summary>
public sealed record NethermawProfile(
    int LmbChargeTicks = 132,                  // 2.2 сек натяжения ЛКМ
    int LmbManaCost = 28,                      // Немалый расход маны за выстрел
    float LmbBoltSpeed = 16.5f,                // Медленный тяжёлый баллистический полёт
    float LmbGravityPerTick = 0.28f,           // Выраженная баллистика дуги
    int MaxActiveNests = 4,                    // До 4 живых гнёзд на тайлах
    int NestDurationTicks = 840,               // 14.0 сек жизни гнезда
    int BaseTentaclesPerNest = 2,              // 2 базовых щупальца на гнездо
    float TentacleMaxReachPx = 500f,           // Макс. длина атаки щупалец 500px
    int TentacleBaseIntervalTicks = 30,        // Базовый интервал удара (0.50с)
    int TentacleMarkedIntervalTicks = 25,      // По метке: 30/25 = +20% скорости/ДПС!
    float TentacleDamageMult = 0.56f,
    float LifestealCapPerWindow = 12f,         // Infernum-предел: не более 12 HP за 5 сек окно
    float LifestealRegenPerSec = 2.4f,         // Восстановление капа (12 HP / 5с)
    string MarkCooldownKey = "Nethermaw_EldritchMark",
    string MarkReadyLabel = "Eldritch Brand",
    int MarkCooldownTicks = 900,               // 15.0 сек КД на ПКМ
    int MarkChargeTicks = 120,                 // 2.0 сек заряд ПКМ
    int MarkManaCost = 40,
    int MarkDurationTicks = 1080,              // 18.0 сек длительность метки
    int MarkMaxStacks = 5,                     // Стакается (при КД 15с / перках КД!)
    int MarkRegenHpPerSecPerStack = 3,         // +3 HP/с реген за каждую метку в радиусе 700px
    float MarkRegenRadiusPx = 700f
);


/// <summary>
/// Параметры Early Hardmode оккультного лука 2-го уровня коррапта (Nullweaver):
/// ЛКМ — сверхбыстрая стрельба тёмными иглами-стрелами; каждый 10-й выстрел взрывает цель 100% критом.
/// ПКМ — призывает оккультный портал на курсоре на 8с (150 маны, КД 11с с момента закрытия);
///       ЛКМ-стрелы, влетевшие в портал, открывают мини-порталы у всех врагов на экране (кроме сегментов червей)
///       и стреляют в них без промаха наводящимися иглами!
/// </summary>
public sealed record NullweaverProfile(
    int CritDetonationEveryNShots = 10,        // Каждый 10-й выстрел — взрыв 100% КРИТ!
    float CritExplosionRadiusPx = 155f,
    float CritExplosionDamageMult = 1.65f,
    string PortalCooldownKey = "Nullweaver_OccultPortal",
    string PortalReadyLabel = "Void Refraction Portal",
    int PortalManaCost = 150,                  // 150 маны за призыв портала
    int PortalDurationTicks = 480,             // 8.0 сек жизни портала
    int PortalCooldownAfterCloseTicks = 660,   // 11.0 сек КД строго С МОМЕНТА ЗАКРЫТИЯ портала!
    float PortalAbsorbRadiusPx = 74f,
    float RefractedDamageMult = 0.585f,
    int MaxRefractedTargetsPerArrow = 12
);

/// <summary>
/// Параметры Pre-Hardmode арбалета 1-го уровня коррапта с маной (Pyroclast):
/// ЛКМ — 1.2с заряд + мана -> мощный баллистический параболический фаербол (MinaCosmicPlanet.fxb),
///       взрывающийся на 400px при касании тайлов/врагов и накладывающий Hellfire Incineration (DOT).
/// ПКМ — 3.0с заряд, много маны (105 MP), КД 10с -> без доп. заряда выбрасывает 3 таких снаряда
///       с паузой 0.5с (радиус взрыва /2 = 200px, урон -25% = 0.75x).
/// </summary>
public sealed record PyroclastProfile(
    int LmbChargeTicks = 87,                   // 1.45 сек зарядки ЛКМ (+0.25с)
    int LmbManaCost = 24,
    float FireballLaunchSpeed = 16.5f,         // Мощная параболическая траектория
    float FireballGravity = 0.42f,
    float FireballUpwardLoft = 3.2f,
    float LmbExplosionRadiusPx = 400f,         // 400px взрыв ЛКМ!
    int HellfireDebuffTicks = 360,             // 6.0 сек Адского горения (DOT)
    string VolleyCooldownKey = "Pyroclast_MagmaVolley",
    string VolleyReadyLabel = "Pyroclast Salvo",
    int RmbChargeTicks = 180,                  // 3.0 сек зарядки ПКМ
    int RmbManaCost = 105,                     // МНОГО маны за тройной залп!
    int RmbCooldownTicks = 600,                // 10.0 сек КД ПКМ
    int RmbVolleyCount = 3,                    // 3 снаряда
    int RmbShotPauseTicks = 30,                // Пауза 0.5 сек между снарядами
    float RmbExplosionRadiusPx = 200f,         // Взрыв уменьшен в 2 раза (400 / 2 = 200px)
    float RmbDamageMultiplier = 0.75f,         // Урон уменьшен на 25%
    int LingeringZoneDurationTicks = 120,      // 2.0 сек остаточная зона магмы после взрыва!
    int LingeringZoneTickInterval = 12,        // 10 тиков за 2.0 сек!
    float LingeringZoneTotalDamageRatio = 1.00f// Суммарно 100% урона одного взрыва за 2 сек!
);


/// <summary>
/// Параметры Post-Slime God (Pre-WoF) не-оккультного Ranged арбалета (Gelspire):
/// ЛКМ — 0.65с натяжение -> упругий гель-болт, рикошетящий до 4 раз от блоков и врагов
///       (+22% урона и ускорение за каждый отскок -> до +88% на 4-м рикошете!).
/// ПКМ — 0.45с быстрый выстрел, КД 8с -> Гель-Призма на 6с (в курсор или крепится к врагу):
///       каждый ЛКМ-болт сквозь призму расщепляется на 3 заряженных рикошетящих болта!
/// </summary>
public sealed record GelspireProfile(
    int LmbDrawTicks = 54,                     // 0.90 сек натяжения ЛКМ (+0.25с)
    float BoltBaseSpeed = 24f,                 // extraUpdates=1 -> 48 px/тик
    int MaxBounces = 6,                        // До 6 рикошетов (+2!)
    float DamageBonusPerBounce = 0.22f,        // +22% урона за каждый отскок (до +132%!)
    float SpeedMultPerBounce = 1.08f,
    float BounceHomingRadiusPx = 560f,
    string PrismCooldownKey = "Gelspire_Prism",
    string PrismReadyLabel = "Gel Prism",
    int PrismCooldownTicks = 1260,             // 21.0 сек КД на ПКМ (-2с!)
    int PrismDrawTicks = 72,                   // 1.20 сек зарядки ПКМ (+0.75с)
    int PrismDurationTicks = 360,              // 6.0 сек жизни призмы
    float PrismSplitRadiusPx = 56f,
    int PrismSplitBoltCount = 3,               // Расщепление на 3 болта
    float PrismSplitDamageRatio = 0.85f
);

/// <summary>
/// Параметры Post-Mech (Pre-Plantera) механического Ranged арбалета (Mainspring):
/// ЛКМ — 0.95с натяжение с золотым окном "Идеального Взвода" (65%–85%):
///       попадание в окно выпускает Перегруженный болт (+45% урона, 100% КРИТ, пробивает 3 врагов)
///       и даёт +1 стак Пружины (до 5 стаков, +10% скорости натяжения за стак на 5с).
/// ПКМ — "Срыв Пружины" (КД 7с, мгновенно без натяжения): срывает все стаки в очередь
///       из (2 + стаки) болтов (до 7 болтов за ~0.45с)!
/// </summary>
public sealed record MainspringProfile(
    int BaseFullDrawTicks = 57,                // 0.95 сек полное натяжение
    float MinReleaseRatio = 0.22f,             // Мин. натяжение для выстрела при отпускании
    float SweetSpotMinRatio = 0.61f,           // Начало золотого окна (61%)
    float SweetSpotMaxRatio = 0.87f,           // Конец золотого окна (87%)
    float MaxStackSweetSpotExpand = 0.035f,    // При 10 зарядах жёлтая зона расширяется на пару px с каждой стороны!
    float BoltSpeed = 30f,                     // extraUpdates=2 -> 90 px/тик
    float OverclockedDamageMult = 2.18f,       // +50% к урону заряженного выстрела (1.45 * 1.50 ≈ 2.18x)!
    int OverclockedPenetrate = -1,             // Пронзает ВСЕ цели!
    int MaxSpringStacks = 10,                  // До 10 зарядок Пружины!
    int LaserFullScaleStacks = 8,              // Финальный скейл 5× заряженных выстрелов достигается на 8 зарядах!
    float LaserEquivShotsAtFullScale = 5.0f,   // Равносильно 5 заряженным выстрелам на 8 зарядах!
    float LaserOverchargeBonusPerStack = 0.20f,// +20% сверху за 9-й заряд (6.0×) и ещё +20% за 10-й заряд (7.0×)!
    float LaserRangePx = 1680f,
    float LaserHitWidthPx = 56f,
    int SpringStackDurationTicks = 720,        // 12.0 сек жизни стаков (сбрасываются промахом или уроном!)
    float DrawSpeedBonusPerStack = 0.06f,      // +6% скорости натяжения за стак (до +60% на 10!)
    float MaxStackMoveSpeedBonus = 0.25f,      // При 10 зарядах: +25% скорости бега!
    float MaxStackDamageReduction = 0.50f,     // При 10 зарядах: -50% получаемого урона!
    string UnloadCooldownKey = "Mainspring_SpringUnload",
    string UnloadReadyLabel = "Mainspring Laser",
    int UnloadCooldownTicks = 420,             // 7.0 сек КД на ПКМ
    int UnloadBaseBolts = 2,
    int UnloadIntervalTicks = 4,
    float UnloadBoltDamageMult = 0.86f
)
{
    public float ResolveLaserEquivShots(int consumedStacks)
    {
        if (consumedStacks <= 0)
            return 0f;
        int fullAt = Math.Max(1, LaserFullScaleStacks);
        if (consumedStacks <= fullAt)
            return LaserEquivShotsAtFullScale * (consumedStacks / (float)fullAt);
        int extra = consumedStacks - fullAt; // +1 на 9 зарядах (+20%), +2 на 10 зарядах (+40%)
        return LaserEquivShotsAtFullScale * (1f + extra * LaserOverchargeBonusPerStack);
    }
}


/// <summary>
/// Параметры Pre-EoW Ranged лука 1-го уровня коррапта с расходом маны (Duskfang):
/// ЛКМ — обычная стрельба более тёмными стрелами с лёгким доворотом к врагам + 20% шанс выпустить ещё 2 стрелы по бокам.
/// ПКМ — механика TenebrisHarpoon (телеграф -> рывок к точке нажатия -> выстрел теневым гарпуном),
///       но со строгим ограничением дистанции 200px, более спокойным рывком, КД 7с и умеренной маной.
/// </summary>
public sealed record DuskfangProfile(
    int LmbManaCost = 4,                       // Умеренный расход маны на ЛКМ
    float LmbHomingRangePx = 480f,
    float LmbHomingLerp = 0.075f,              // Улучшенный плавный доворот к врагам
    float BonusSideArrowsChance = 0.20f,       // 20% шанс выпустить ещё 2 стрелы по бокам!
    float BonusSideArrowsSpreadRad = 0.145f,
    string DashCooldownKey = "Duskfang_ShadowDash",
    string DashReadyLabel = "Shadow Fang Dash",
    int RmbCooldownTicks = 420,                // 7.0 сек КД на ПКМ
    int RmbManaCost = 36,                      // Умеренный расход маны на ПКМ (меньше TenebrisHarpoon)
    float MaxDashDistancePx = 270f,            // Короткий тактический додж 270px!
    float DashAvgSpeedPxPerTick = 36f,         // Спокойнее, чем TenebrisHarpoon (96px/тик)
    float DashEaseInPower = 2.15f,
    float HarpoonSpeed = 30f,
    float HarpoonDamageMultiplier = 2.10f
);

/// <summary>
/// Параметры Post-EoW тактического Ranged лука с боевыми мишенями (Sightbreaker):
/// ЛКМ — быстрый баллистический снаряд.
/// Во время боя рядом с врагами появляются до 4 мишеней на экране (с безопасным отступом от краёв).
/// Каждая мишень работает ровно 1 выстрел: при попадании стрела усиливается, рикошетит в ближайшую цель
/// (приоритет — боссы) и взрывается по области 150px на 50% урона!
/// ПКМ — 1.0с подготовка -> выстрел во все мишени на экране одновременно (КД 16с, 100 маны).
/// </summary>
public sealed record SightbreakerProfile(
    float BallisticSpeed = 23f,
    float BallisticGravity = 0.22f,
    int MaxTargetsOnScreen = 4,                // Максимум 4 мишени на экране
    int TargetSpawnIntervalTicks = 68,
    int TargetLifetimeTicks = 600,
    float ScreenEdgeMarginX = 150f,            // Отступ от боковых краёв экрана
    float ScreenEdgeMarginY = 120f,            // Отступ от верхнего/нижнего края экрана
    float TargetHitRadiusPx = 42f,
    float EmpoweredDamageMult = 1.55f,         // Усиление стрелы при попадании в мишень
    float RicochetSearchRadiusPx = 1150f,
    float ExplosionRadiusPx = 150f,            // Взрыв по области 150px
    float ExplosionDamageRatio = 0.50f,        // 50% урона по области!
    string VolleyCooldownKey = "Sightbreaker_MultiLockVolley",
    string VolleyReadyLabel = "Sightbreaker Volley",
    int RmbPrepTicks = 60,                     // 1.0 сек подготовка ПКМ
    int RmbCooldownTicks = 960,                // 16.0 сек КД ПКМ
    int RmbManaCost = 100                      // 100 маны за залп по всем мишеням
);


/// <summary>
/// Параметры Hardmode оккультного арбалета 2-го уровня коррапта (Schism):
/// ЛКМ — 0.4с зарядка -> выпускает Чёрный или Красный крест-прожектайл (КД 0.8с, НЕЗАВИСИМЫЙ на каждую стойку!).
/// ПКМ — моментальная смена стойки без КД (Чёрная / Красная):
/// - Чёрная (Obsidian Vigil): +15% скорости, +5% поглощения урона, +13% хила от хилок, +20% flight time,
///   убийство моба создаёт взрыв в 100px!
/// - Красная (Crimson Zeal): -7% скорости, +5% получаемого урона, -13% хила с банок, +35% больше урона!
/// </summary>
public sealed record SchismProfile(
    int LmbChargeTicks = 24,                   // 0.4 сек зарядка выстрела
    int StanceLmbCooldownTicks = 48,           // 0.8 сек независимый КД ЛКМ для каждой стойки
    float BoltSpeed = 27f,                     // extraUpdates=2 -> резкий полёт креста
    float BlackMoveSpeedBonus = 0.15f,         // +15% скорости передвижения
    float BlackDamageReduction = 0.05f,        // 5% поглощение урона
    float BlackHealPotionBonus = 0.13f,        // +13% исцеления от хилок
    float BlackFlightTimeBonus = 0.20f,        // +20% flight time
    float BlackKillExplosionRadiusPx = 125f,   // Взрыв 125px (+25%) при убийстве моба
    float BlackKillExplosionDamageMult = 0.90f,
    float RedMoveSpeedPenalty = 0.07f,         // -7% скорости передвижения
    float RedIncomingDamagePenalty = 0.05f,    // +5% получаемого урона
    float RedHealPotionPenalty = 0.13f,        // -13% хила с банок
    float RedDamageMultiplier = 1.35f,         // +35% урона относительно Чёрной стойки
    float RedArmorPenRatio = 0.25f,            // Красный пробивает 25% брони!
    float RedCritChanceBonus = 25f,            // Красный имеет +25% шанса крита!
    float BlackToRedExplosionRadiusPx = 145f,  // Небольшой взрыв при выстреле Красным после Чёрного!
    float BlackToRedExplosionDamageMult = 1.50f,// 150% урона от выстрела!
    int BlackToRedPrimeTicks = 420             // Окно 7.0 сек на реализацию связки Чёрная -> Красная
);


/// <summary>
/// Параметры Pre-Hardmode (Post-Skeletron / Dungeon) лунного витражного арбалета (Vespera):
/// ПКМ — ставит до 3 готических сапфировых зеркал (КД 1.5с, живут 10с), сами доворачиваются к врагам (приоритет боссам).
/// ЛКМ — 0.68с заряд -> лунный болт; при попадании в зеркало превращается в мгновенный луч лунного света,
///       рикошетящий цепочкой через все зеркала (+35% урона и +15 пробития брони за каждое зеркало!);
///       после 3-го зеркала — 100% КРИТ + взрыв лунным витражом и веер из 6 осколков!
/// </summary>
public sealed record VesperaProfile(
    int LmbDrawTicks = 41,                     // 0.68 сек зарядка ЛКМ
    float BoltSpeed = 24f,
    int MaxMirrors = 6,                        // До 6 бессрочных зеркал на системе зарядов!
    float MirrorHitRadiusPx = 46f,
    float MirrorTargetSearchPx = 1220f,
    float DamageBonusPerMirror = 0.05f,        // +5% урона за каждое отражённое зеркало
    int CritChanceBonusPerMirror = 5,          // +5% шанса крита за каждое отражённое зеркало
    float CritDamageBonusPerMirror = 0.03f,    // +3% крит-урона за каждое отражённое зеркало
    float FinalBeamHitWidthPx = 30f,
    float FullShatterRadiusPx = 185f,
    float FullShatterDamageMult = 0.72f,
    int FullShardCount = 6,
    float FullShardDamageRatio = 0.38f
);

/// <summary>
/// Параметры Late Hardmode (Post-Golem) часового алхимического арбалета (Chronoclave):
/// ЛКМ — 0.58с заряд -> мятно-золотой хроно-болт; запоминает до 6 последних точек выстрела на 12с.
/// ПКМ — 0.45с активация, КД 11с -> REWIND: все до 6 призрачных точек одновременно выстреливают
///       усиленными наводящимися хроно-болтами в курсор/босса, а в курсоре на 3.5с открывается Хроно-Купол (260px),
///       замедляющий обычных врагов и вешающий +18% получаемого урона (включая боссов, без поломки паттернов!).
/// </summary>
public sealed record ChronoclaveProfile(
    int LmbDrawTicks = 35,                     // 0.58 сек зарядка ЛКМ
    float BoltSpeed = 28f,
    int MaxStasisBolts = 15,                   // Максимум 15 болтов в стазисе!
    int MaxStasisSeconds = 6,                  // Максимум 6 сек усиления в стазисе!
    float DamageBonusPerStasisSec = 0.15f,     // +15% доп. урона за каждую секунду (до +90%)
    int CritChancePerStasisSec = 10,           // +10% шанса крита за каждую секунду (до +60%)
    float MoveSpeedPerStasisBolt = 0.03f       // +3% скорости бега за каждый болт в стазисе (до +45%)
);

/// <summary>
/// Параметры Endgame (Post-Moon Lord) оккультного пульсар-арбалета 3-го ранга коррапта (Aphelion):
/// Спин Пульсара (0..100%): ускоряет натяжение ЛКМ с 0.65с до 0.36с.
/// ЛКМ — орбитальный рельсовый болт (14 MP): после попадания выходит на орбиту цели на 3.5с (до 5 спутников),
///       прорезая цель на каждом обороте и накачивая +12% Спина!
/// ПКМ — 1.2с заряд, КД 18с, 140 MP -> APHELION: Gamma-Ray Burst: втягивает все орбитальные спутники в ядро
///       и выпускает управляемый 2200px релятивистский джет пульсара на 1.8с (100% КРИТ и Коллапс на 100% Спине)!
/// </summary>
public sealed record AphelionProfile(
    int BaseLmbDrawTicks = 156,                // 2.6 сек зарядка ЛКМ!
    int MinLmbDrawTicks = 156,                 // Фиксированная 2.6 сек зарядка ЛКМ!
    int LmbManaCost = 14,
    float BoltSpeed = 32f,
    int MaxOrbitalSatellites = 5,              // Макс. всего на арене (но СТРОГО 1 на одну цель!)
    int MaxOrbitalPerTarget = 1,               // СТРОГО 1 орбитальный снаряд на одну цель!
    int OrbitDurationTicks = 273,              // 4.55 сек (+30% длительности!)
    int OrbitCooldownReductionTicks = 120,     // Каждый 2-й тик урона срезает 2.0 сек КД ПКМ!
    float SpinGainPerOrbitPass = 12f,          // +12% Спина за оборот
    float OrbitPassDamageMult = 0.72f,
    string GammaCooldownKey = "Aphelion_GammaRayBurst",
    string GammaReadyLabel = "APHELION BURST",
    int GammaCooldownTicks = 1560,             // 26.0 сек КД ПКМ (+8 сек!)
    int GammaChargeTicks = 72,                 // 1.2 сек зарядка ПКМ
    int GammaManaCost = 140,                   // 140 маны
    int GammaBeamDurationTicks = 108,          // 1.8 сек управляемого джета
    float GammaBeamLengthPx = 2200f,
    int GammaBeamHitInterval = 6,
    float GammaBaseTickDamageMult = 0.85f,
    float GammaBonusPerSatellite = 0.22f,
    float GammaSpinMaxBonus = 0.55f,
    float FinaleCollapseRadiusPx = 420f,
    float FinaleCollapseDamageMult = 3.20f
);

/// <summary>
/// Параметры Post-Mechs мрачного готического лука 4-го ранга коррапта (Epitaph):
/// ПКМ (клик) — ставит идентичных тёмно-багровых клонов (до 3 на системе зарядов, радиус между клонами <= 500px).
/// ПКМ (зажатие) — сброс всех клонов (КД 4 сек).
/// ЛКМ (КД 2с, мана + Wraithbone Arrow; при 0 клонах не работает!) — меняется местами с клоном со взрывным визуалом
/// и 1-секундной чёрно-багровой нитью, а все клоны стреляют неотвратимыми хоминг-кометами!
/// </summary>
public sealed record EpitaphProfile(
    int MaxClones = 4,                         // До 4 активных клонов!
    float MaxCloneDistancePx = 850f,           // Макс. дистанция между клонами 850px (+200px)!
    int LmbManaCost = 18,
    int RmbManaCost = 80,                      // 80 маны на призыв клона!
    float CloneHoverRadiusPx = 19f,            // Хитбокс наведения мышки (в 2 раза меньше старого 74px круга -> диаметр 38px)!
    string TeleportCooldownKey = "Epitaph_CloneSwap",
    string TeleportReadyLabel = "Shadow Swap",
    int TeleportCooldownTicks = 120,           // 2.0 сек КД телепорта
    int ResetCooldownTicks = 240,              // 4.0 сек КД после сброса всех клонов
    float CometSpeed = 30f,
    float CometDamageMultiplier = 1.15f,
    float SwapExplosionRadiusPx = 165f,
    float SwapExplosionDamageMult = 0.95f,
    int TetherDurationTicks = 60               // 1.0 сек чёрно-багровая нить между точками обмена
);


/// <summary>
/// Параметры Pre-Hardmode природного Ranged лука с маной (Verdantspire):
/// ЛКМ — быстрая длинная природная стрела (травяной шлейф + листья).
/// ПКМ — ~5с зарядки мощного Powershot (сохраняется в конкретном экземпляре лука!),
///       затем за 1с производит мощнейший природный выстрел!
/// </summary>
public sealed record VerdantspireProfile(
    int LmbManaCost = 5,
    float LmbArrowSpeed = 19.5f,
    int RmbChargeTicks = 300,                  // 5.0 сек зарядка Powershot (сохраняется в луке!)
    int RmbChargeManaCost = 36,
    int RmbReleaseTicks = 60,                  // 1.0 сек доводка и выпуск готового Powershot!
    float PowershotSpeed = 30f,
    float PowershotDamageMult = 8.00f,         // За 6с цикла (5с + 1с) со 100% критом даёт ~80% от ДПС ЛКМ (-20% от ЛКМ)!
    float PowershotBlastRadiusPx = 220f,
    float ChargeMoveSpeedBonus = 0.25f         // +25% скорости передвижения во время зарядки Powershot!
);

/// <summary>
/// Параметры Mid-Hardmode оккультного лука 2-го ранга коррапта (Harrowquill):
/// ЛКМ — 0.6с зарядка -> веер из 5 проклятых игл-стрел, застревающих во врагах и стенах на 3с.
/// ПКМ — взрывает все существующие стрелы по области 150px, нанося 50% от обычного выстрела!
/// </summary>
public sealed record HarrowquillProfile(
    int LmbChargeTicks = 36,                   // 0.6 сек зарядка ЛКМ
    int FanArrowCount = 5,                     // Веер из 5 стрел
    float FanTotalSpreadRad = 0.42f,
    float ArrowSpeed = 24f,
    int EmbedDurationTicks = 90,              // ~3.0 сек торчат во врагах и стенах
    float DetonateRadiusPx = 150f,             // 150px взрыв каждой стрелы!
    float DetonateDamageRatio = 0.35f          // 50% от обычного выстрела!
);

/// <summary>
/// Параметры Post-Slime God Ranged арбалета 1-го ранга коррапта (Dreadwire):
/// ЛКМ — якорный болт, застревающий в тайлах; если рядом в радиусе 500px есть второй якорь, натягивается тёмная тетива.
/// ПКМ — выстреливает вверх и вниз сразу 2 болта, образующих тёмную тетиву.
/// До 3 ловушек (1+1 болтов); исчезают только если игрок выкинет арбалет.
/// Дебафф: +0.5%..+1.8% входящего Ranged/Occult урона за ловушку (скейл от RangedDamage игрока).
/// </summary>
public sealed record DreadwireProfile(
    int LmbDrawTicks = 30,                     // 0.50 сек быстрая постановка якоря
    float AnchorBoltSpeed = 24f,
    float MaxWireLengthPx = 600f,              // База 600px (+100px) + скейл от прогрессии!
    float WireLengthPerStagePx = 75f,          // +75px длины нити за каждую стадию прогрессии!
    int MaxActiveTraps = 5,                    // База 5 обычных ловушек (+2) + скейл от прогрессии!
    int ExtraTrapsPerStage = 1,                // +1 обычная ловушка за стадию прогрессии (до 10!)
    int MaxExplosiveTraps = 3,                 // Строгий максимум взрывных ловушек = 3!
    int WireHitTickInterval = 14,
    float WireDamageMult = 0.82f,              // Обычные ловушки-нити: +20% урона (0.68 -> 0.82)!
    float ExplosiveWireBonusMult = 1.69f,      // Взрывные ловушки (ПКМ): ещё +30% урона (1.30 * 1.30 = 1.69x от обычной нити)!
    float ExplosiveBlastRadiusPx = 230f,       // Неплохой радиус взрыва при активации!
    int DebuffDurationTicks = 360,             // 6.0 сек дебафф уязвимости
    float BaseVulnerabilityPerTrap = 0.005f,   // 0.5% база за ловушку
    float MaxVulnerabilityPerTrap = 0.018f,    // 1.8% при полном рейндж-билде!
    float FullBuildRangedBonusRef = 0.80f      // При +80% Ranged Damage игрока достигается ровно 1.8%!
);


/// <summary>
/// Параметры Early Hardmode био-алхимического арбалета (Blightcoil):
/// ЛКМ — попадание по подсвеченному месту на боссе/крупном враге накапливает шкалу Инъекции (базовый ДПС слабоват).
/// ПКМ — при 100% шкале запускает Инъекцию на 12с: сжирает 0.5% max HP/с (в конце всё HP возвращается!),
///       ускоряет персонажа на +40%, убирает время зарядки и превращает ЛКМ в цикличный кроваво-бордовый лазер
///       (-45° -> +45°, затем +45° -> -45°), наносящий OccultDamage (+20% урона, тики, ~+200% общего ДПС)!
/// </summary>
public sealed record BlightcoilProfile(
    int LmbDrawTicks = 108,                    // 1.8 сек базовая зарядка ЛКМ!
    float BoltSpeed = 25f,
    float WeakspotHitRadiusPx = 44f,           // Подсвеченное место на боссе
    float GaugeGainPerWeakspot = 25f,          // 4 точных попадания по точке = 100% шкалы!
    int InjectionDurationTicks = 720,          // Базовый запас заряда Инъекции (в простое тратится на 50% медленнее -> до 24с!)
    float InjectionIdleDrainRate = 0.50f,      // -50% расход заряда в простое!
    float InjectionAttackDrainRate = 2.00f,    // Ускоренный расход заряда при атаке лазером!
    float HpDrainPerSecondRatio = 0.03f,       // 3% max HP каждую секунду (возвращается в конце!)
    float InjectionMoveSpeedBonus = 0.40f,     // +40% скорости передвижения!
    float LaserDamageBonus = 1.15f,            // Точечный лазер по 1 цели: +115% урона (2.15×)!
    int LaserChargeTicks = 12,                 // 0.20 сек натяжение точечного лазера вперёд!
    int LaserSweepTicks = 22,
    int LaserTickInterval = 5,
    float LaserLengthPx = 1120f,
    float LaserHitWidthPx = 28f,
    float LaserArmorPenRatio = 0.35f           // 35% пробития брони на точечном лазере!
);

/// <summary>
/// Параметры Early Hardmode святого арбалета 2-го ранга Праведности (Verdict, Consecrated):
/// Пассивно: при ношении в руках каждые 2с за спиной появляется святой болт (макс. 5).
///           Лук НЕ тратит святые болты на ЛКМ, но получаемый урон сжигает 2 святых болта!
/// ЛКМ: при 5/5 болтов превращает выстрел в почти-хитскан луч света с 2 тиками урона!
/// ПКМ (удержание): болты создают перед игроком направленный к курсору щит;
///      при попадании вражеского снаряда урон снижается на 70%, игрок получает +20% скорости на 5с
///      и +30% скорости восстановления святых болтов, а щит взрывается на осколки (3x урон всем врагам на экране)!
/// </summary>
public sealed record VerdictProfile(
    int LmbDrawTicks = 28,                     // 0.47 сек выстрел
    float BoltSpeed = 28f,
    int MaxHolyBolts = 5,                      // До 5 святых болтов за спиной
    int BaseBoltRegenTicks = 120,              // Каждые 2.0 сек появляется святой болт
    int BoltsLostOnDamage = 2,                 // Получаемый урон тратит 2 святых болта!
    float BeamRangePx = 1280f,
    float BeamHitWidthPx = 34f,
    int BeamSecondTickDelay = 5,               // 2 быстрых тика урона!
    float ShieldRadiusPx = 68f,
    float ShieldHalfArcRad = 1.05f,            // ±60° направленный к курсору щит!
    float ShieldDamageReduction = 0.70f,       // Снижение урона снаряда на 70%!
    float ShieldSpeedBuffBonus = 0.20f,        // +20% скорости передвижения на 5с
    int ShieldBuffDurationTicks = 300,         // 5.0 сек
    float ShieldRegenSpeedBonus = 0.30f,       // +30% к скорости восстановления святых болтов!
    float ShieldShatterDamageMult = 3.0f       // 3x обычного выстрела всем врагам в поле видимости!
);


/// <summary>
/// Параметры Post-Mechs тактического грозового Ranged арбалета (Voltstride):
/// ЛКМ — быстрый электрический болт с хорошим плавным хомингом.
/// ПКМ — резкий рывок ~200px в сторону зажатых WASD + мощный молниевый болт (+50% урона, без хоминга) в курсор!
/// </summary>
public sealed record VoltstrideProfile(
    int LmbDrawTicks = 24,                     // 0.40 сек быстрый тактический выстрел
    float LmbBoltSpeed = 24f,
    float LmbHomingRangePx = 620f,
    float LmbHomingLerp = 0.115f,              // Хороший уверенный хоминг!
    string DashCooldownKey = "Voltstride_StormDash",
    string DashReadyLabel = "Voltstride Dash",
    int RmbCooldownTicks = 180,                // 3.0 сек тактический КД на рывок + молниевый выстрел!
    int RmbManaCost = 60,                      // 60 маны на рывок + молниевый выстрел!
    float DashDistancePx = 200f,               // Рывок ~200px в сторону WASD!
    int DashDurationTicks = 8,                 // Резкий 8-тиковый блиц-рывок (25 px/тик!)
    float StormBoltSpeed = 32f,                // extraUpdates=2 -> 96 px/тик без хоминга!
    float StormBoltDamageMult = 1.50f,         // +50% урона!
    float StormBoltShockRadiusPx = 140f
);

/// <summary>
/// Параметры Mid-Hardmode оккультного арбалета 3-го ранга коррапта с маной (Nocturne, Apostate):
/// Пассивно: по экрану вокруг игрока летают чёрно-бордовые светлячки тьмы.
/// ЛКМ (1.2с заряд, мана): крест тьмы; при попадании в светлячка моментально разворачивается в врага
///      и летит на безумной скорости (с непрерывным swept-хитбоксом — никогда не пролетает сквозь мелкие цели!).
/// ПКМ (100 MP, КД 15с, 3.0с): создаёт под игроком детализированный столб чёрного пламени, сжигающий всё под ним,
///      и переводит игрока в плавное движение без трения и инерции на -40% скорости!
/// </summary>
public sealed record NocturneProfile(
    int LmbChargeTicks = 72,                   // 1.2 сек зарядка ЛКМ!
    int LmbManaCost = 14,
    float CrossBaseSpeed = 22f,
    float CrossHypersonicSpeed = 72f,          // Безумная скорость после попадания в светлячка!
    float CrossRedirectDamageMult = 1.45f,
    int MaxFirefliesOnScreen = 6,
    float FireflyCatchRadiusPx = 46f,
    string PillarCooldownKey = "Nocturne_BlackFlamePillar",
    string PillarReadyLabel = "Abyssal Pyre",
    int RmbCooldownTicks = 900,                // 15.0 сек КД!
    int RmbManaCost = 100,                     // 100 маны!
    int PillarDurationTicks = 180,             // 3.0 сек длительность!
    float PillarMoveSpeedFactor = 0.60f,       // -40% скорости, плавное движение без friction/accel!
    float PillarWidthPx = 132f,
    float PillarDepthPx = 780f,
    int PillarTickInterval = 6,
    float PillarTickDamageMult = 0.78f
);


/// <summary>
/// Параметры Post-Plantera оккультного якорно-цепного арбалета 3-го ранга коррапта (Ossiarch, Apostate):
/// ПКМ — запускает тяжёлый медленный кроваво-костный якорный крест с увесистой баллистикой;
///       при попадании во врага/босса привязывает персонажа кинетической оккультной цепью:
///       босс тянет персонажа за собой, W/S быстро меняют вертикаль, A/D подтягиваются к цели / удлиняют цепь
///       с сохранением углового момента (позволяет крутить «солнышко» на 360° вокруг босса!).
/// ЛКМ (0.65с заряд) — мощное костяное копьё: чем ближе игрок к цели, тем выше урон вплоть до +75%!
/// </summary>
public sealed record OssiarchProfile(
    int LmbDrawTicks = 39,                     // 0.65 сек заряд ЛКМ!
    float SpearSpeed = 30f,
    float MaxCloseBonus = 0.75f,               // До +75% урона вблизи!
    float CloseBonusFullDistPx = 165f,         // <= 165px = полные +75%!
    float CloseBonusZeroDistPx = 620f,         // >= 620px = 0% бонуса
    float AnchorLaunchSpeed = 14.8f,           // Медленный тяжёлый бросок якоря!
    float AnchorGravityPerTick = 0.36f,        // Увесистая тяжёлая баллистика!
    float AnchorUpwardLoft = 2.4f,
    float AnchorDamageMult = 1.35f,
    float MinRopeLengthPx = 80f,
    float MaxRopeLengthPx = 640f,
    float BreakRopeDistancePx = 1200f,
    float ChainSpeedFromPlayerMult = 1.42f,    // Прямой скейл скорости в цепи от скорости игрока!
    float ChainResponseLerp = 0.26f,           // Отзывчивость в верхней зелёной зоне!
    float RedZoneResponseLerp = 0.135f,        // Небольшая инерция в красной зоне (бока и низ)
    float RedZoneGravityPerTick = 0.38f,       // +- обычное притяжение гравитации в красной зоне!
    float RedZoneIdleDamp = 0.968f,            // Сохранение маятниковой инерции в красной зоне без инпута
    float ChainExtendSpeedRatio = 0.92f        // Скорость удлинения цепи при движении от врага
);

/// <summary>
/// Параметры Post-Plantera святого соборного лука 3-го ранга Праведности (Benediction, Sanctified, FaithDamageClass):
/// ЛКМ — органное копьё хора; каждое 2-е попадание призывает рядом с врагом 3D Небесный Колокол (до 3, живут 7с).
/// ПКМ (КД 7с) — Соборный Набат: обрушивает 3D-столбы органного света сквозь все колокола (230px взрыв);
///       при срыве 3/3 колоколов даёт +18% скорости на 4с и заряжает следующий ЛКМ тройным 100%-крит веером!
/// </summary>
public sealed record BenedictionProfile(
    int LmbManaCost = 50,                      // 50 маны на каждый клик ЛКМ!
    float BellOrbitRadPerTick = 0.072f,        // Быстрое вращение 3 ангельских сфер вокруг цели (~4.3 рад/с)!
    float BellClickRadiusPx = 44f,             // Отзывчивый радиус клика крестом по сфере
    string FreezeCooldownKey = "Benediction_ChimeStasis",
    string FreezeReadyLabel = "CHIME STASIS",
    int RmbManaCost = 200,                     // 200 маны на ПКМ!
    int RmbCooldownTicks = 1800,               // 30.0 сек КД на ПКМ!
    int RmbFreezeDurationTicks = 480,          // 8.0 сек остановки вращения сфер!
    float AttackComboRadiusPx = 440f,          // Область колоссального урона (W-W-A-G-W)
    float AttackComboDamageMult = 14.5f,       // Колоссальный урон 100% КРИТ!
    int BuffDurationTicks = 1200,              // 20.0 сек длительность гимнов!
    float AllyBuffRadiusPx = 2400f,            // Радиус наложения гимнов на союзников
    float DefenseDrBonus = 0.15f,              // +15% поглощения урона
    float DefenseArmorMult = 1.40f,            // +40% брони
    float AgileAttackSpeedBonus = 0.15f,       // +15% скорострельности
    float AgileMoveSpeedBonus = 0.25f,         // +25% скорости бега
    float AgileFlightTimeBonus = 0.40f,        // +40% flight time
    float AgileDashSpeedMult = 1.24f,          // Рывок быстрее и дальше
    float AgileDashCooldownReduction = 0.15f,  // -15% КД рывка
    float FaithPotionBonus = 0.25f,            // +25% HP и Маны с банок
    int FaithHpRegenPerSec = 6,                // +6 HP/сек реген
    int FaithManaRegenPerSec = 12,             // +12 Мана/сек реген
    float FaithPotionSicknessSpeedup = 0.10f   // Банки HP восстанавливаются на 10% быстрее!
);


/// <summary>
/// Параметры Pre-Mech грациозного серебряного Ranged-лука (Argentveil):
/// ЛКМ — быстрый сквозной стальной/серебряный снаряд; при попадании раскалывается на 2 осколка,
///       рикошетящих слегка назад и падающих вниз (50% урона).
/// ПКМ (открывается после 8с ношения лука в руках, КД 1.2с) — быстрый и длинный серебряный дэш:
///       проходит сквозь врагов БЕЗ контактного урона, сквозь прожектайлы с сохранением урона (+доп. фантом);
///       на старте дэша (и на конце, если прошёл сквозь врага!) появляются фантомы с луком (+35% урона игрока)!
/// </summary>
public sealed record ArgentveilProfile(
    float ArrowSpeed = 27f,
    float ShardDamageRatio = 0.50f,            // 2 рикошетящих осколка по 50% урона!
    int EquipWarmupTicks = 480,                // 8.0 сек ношения лука в руках для активации дэша!
    string DashCooldownKey = "Argentveil_PhantomDash",
    string DashReadyLabel = "ARGENTVEIL DASH",
    int DashCooldownTicks = 101,               // +40% КД ПКМ (~1.7 сек)!
    float DashSpeedPxPerTick = 24.5f,          // Чуть быстрее и сильнее стандартного Calamity-дэша (~294px за 12 тиков)!
    int DashDurationTicks = 12,
    float PhantomDamageMult = 1.35f,           // Фантомы наносят на +35% больше урона!
    float PhantomSearchRadiusPx = 1450f
);

/// <summary>
/// Параметры Pre-Hardmode (Post-Skeletron) святого серебряного арбалета 1-го ранга Праведности (Matins, Devout, FaithDamageClass):
/// ЛКМ (1.2с заряд) — большой серебряный святой крест; при касании тайла спавнит лунного мотылька (до 3, кружат в ~300px).
///      Попадание креста по мотыльку поглощает мотылька -> крест вспыхивает, резко ускоряется с потоком частиц назад
///      и взрывается при попадании в врага/тайл (100% КРИТ + 30% урона!).
///      Вражеский снаряд сквозь мотылька убивает мотылька, но наносит игроку на 15% меньше урона!
/// ПКМ (КД 40с, 5.0с) — широкий медленный грациозный святой луч, уходящий вверх за экран +200px и плывущий горизонтально!
/// </summary>
public sealed record MatinsProfile(
    int LmbDrawTicks = 72,                     // 1.2 сек зарядка ЛКМ!
    float CrossBaseSpeed = 19.5f,
    float CrossBoostedSpeed = 38f,             // Резкое ускорение после пробития мотылька!
    float EmpoweredDamageMult = 1.30f,         // +30% урона и 100% КРИТ!
    float EmpoweredBlastRadiusPx = 195f,
    int MaxActiveMoths = 3,                    // Максимум 3 живых мотылька
    float MothOrbitRadiusPx = 300f,            // Кружат возле персонажа на дистанции ~300px!
    float MothCatchRadiusPx = 38f,
    float MothProjectileDamageCut = 0.15f,     // Снаряд, прошедший через мотылька, наносит на 15% меньше урона!
    string BeamCooldownKey = "Matins_GracefulBeam",
    string BeamReadyLabel = "MATINS RADIANCE",
    int RmbCooldownTicks = 2400,               // 40.0 сек КД на ПКМ!
    int BeamDurationTicks = 300,               // 5.0 сек жизни луча!
    float BeamDriftSpeedPx = 2.45f,            // Медленное грациозное горизонтальное скольжение!
    float BeamWidthPx = 168f,
    float BeamAboveScreenPx = 200f,            // Уходит за верх экрана + 200px!
    int BeamTickInterval = 8,
    float BeamTickDamageMult = 0.72f
);


/// <summary>
/// Параметры Pre-Moon Lord (Lunar Pillars) оккультного лука 4-го ранга коррапта (Mournstar, Anathema):
/// ЛКМ (0.45с заряд) — пробивной багрово-фиолетовый шип умирающей звезды; каждое попадание наращивает
///       гравитационную массу на цели (до 5 стаков, 3D-кольца обломков и плазмы).
/// ПКМ (КД 9с) — EVENT COLLAPSE: открывает по бокам цели два встречных разлома AbyssWindow и схлопывает
///       массу внутрь гравитационными ножницами (+1 доп. 3D-разрез и залп хоминг-осколков за каждый стак!).
/// </summary>
public sealed record MournstarProfile(
    float ArrowSpeed = 31f,
    int TargetMin = 9,                         // Минимальное целевое число T из кураторского пула
    int TargetMax = 64,                        // Максимальное целевое число T (2^6 = 64 за 6 шагов!)
    int EquationDurationTicks = 960,           // 16.0 сек на решение уравнения на цели
    int HoldDetonateTicks = 21,                // ~0.35 сек удержания ПКМ для детонации!
    float ArrowSpamDamageRatio = 0.30f,        // Стрелы сами по себе слабые (30%) -> без математики лук бесполезен!
    float WrongOrOverloadDamageRatio = 0.30f,  // Ошибка (N != T или перегрузка N > T) -> 30% и сброс серии!
    float ProofBaseMultiplier = 4.60f,         // База Q.E.D. + скейл от числа шагов и величины T (7.8x..11.7x)!
    float ProofBonusPerOptimalStep = 0.70f,    // Награда за 5- и 6-шаговые уравнения!
    float ProofBonusPerTargetValue = 0.045f,   // Дополнительный скейл от величины T!
    float ProofArmorPenRatio = 0.50f,          // Игнор 50% брони на Q.E.D.!
    float ExtraStepPenalty = 0.40f,            // -40% за +1 лишний ход; >= +2 лишних ходов срывают Q.E.D.!
    int MaxProofStreak = 5,                    // До 5 идеальных Доказательств подряд!
    float StreakBonusPerStack = 0.35f,         // +35% за каждый стак серии (до +175% сверху!)
    float EvenBlastRadiusPx = 360f,            // Чётное T: широкий 360px AoE + -20% брони на 5с
    float EvenDefenseReduction = 0.20f,
    int EvenDebuffTicks = 300,
    float Div5DamageBonus = 0.40f,             // Делится на 5: +40% урона!
    float PrimeDelayedEchoRatio = 0.55f,       // Простое T: двойной отложенный импульс +55% (70% пробития брони) + 25% скорости!
    float PrimeArmorPenRatio = 0.70f,
    float PrimeSpeedBuffBonus = 0.25f,
    int PrimeSpeedBuffTicks = 240,
    float EchoSpearDamageRatio = 0.78f,        // 6 самонаводящихся копий пустоты при делении на 3!
    int[]? CuratedTargets = null               // Кураторский пул решаемых в бою уравнений (<= 6 шагов, без 7–8-шаговых монстров!)
)
{
    /// <summary>
    /// Кураторский пул чисел, которые реально быстро просчитать в бою через ×2 и +1 (строго 4–6 шагов):
    /// - 4 шага (быстрые): 9, 10, 12, 16;
    /// - 5 шагов (нетривиальные, но строго до 5 ходов): 11, 13, 14, 17, 18, 20, 24, 32;
    /// - 6 шагов (чисто раскладываются с конца за 1 сек: <= 2 нажатий +1):
    ///   * 19 (18+1), 21 (20+1 = 5×4+1), 22 (11×2), 25 (24+1), 26 (13×2), 28 (14×2);
    ///   * 33 (2^5+1), 34 (17×2), 36 (9×4), 40 (5×8), 48 (3×16), 64 (2^6).
    /// </summary>
    public static readonly int[] DefaultCuratedTargets =
    {
        9, 10, 12, 16,
        11, 13, 14, 17, 18, 20, 24, 32,
        19, 21, 22, 25, 26, 28,
        33, 34, 36, 40, 48, 64
    };

    public int[] ResolveTargetPool() =>
        CuratedTargets is { Length: > 0 } custom ? custom : DefaultCuratedTargets;
}

/// <summary>
/// Параметры Pre-Moon Lord (Vortex Pillar) вихревого Ranged-лука (Hyperion):
/// ЛКМ — быстрые гиперзвуковые бирюзовые плазменные стрелы; каждая 3-я стрела — пробивное Тахионное Копьё (+30% урона).
/// ПКМ (система зарядов: 2 заряда, 6с КД) — VORTEX RELAY: ставит в курсоре 3D-вихревой ретранслятор (живёт 8с);
///       дублирует каждый ЛКМ фокусированным лучом в ближайшую цель, а выстрел СКВОЗЬ ретранслятор расщепляется
///       в 3 гиперзвуковых луча (+35% урона, 20% пробития брони)!
/// </summary>
public sealed record HyperionProfile(
    float ArrowSpeed = 31f,
    int TachyonEveryNShots = 3,                // Каждая 3-я стрела — сверхзвуковое Тахионное Копьё!
    float TachyonDamageMult = 1.25f,
    int MaxActiveRelays = 3,                   // До 3 активных Призма-Реле на арене!
    int RelayDurationTicks = 720,              // 12.0 сек жизни реле
    float RelayHitRadiusPx = 46f,
    float MinRelaySpacingPx = 400f,            // Минимум 400px между реле!
    float LaserRangePx = 1680f,
    float LaserHitWidthPx = 44f,
    float FirstRelayDamageBonus = 1.00f,       // +100% урона от обычного ЛКМ (2.0x)!
    float ChainRelayBonusPerHop = 1.00f,       // Ещё +100% урона за каждое следующее реле + 100% КРИТ!
    int RelayRetriggerCooldownTicks = 10       // Анти-петля (0.17с)
);

/// <summary>
/// Параметры Pre-Moon Lord (Solar/Stardust Pillars) святого арбалета 4-го ранга Праведности (Covenant, Exalted, FaithDamageClass):
/// Пассивно + ЛКМ (0.55с): вокруг игрока крутятся 3 золотых кольца 3D-астролябии; каждое точное попадание ЛКМ
///       выравнивает одно кольцо в единую плоскость (1 -> 2 -> 3).
/// ПКМ (при 3/3 выровненных кольцах) — SOLAR CONJUNCTION (5.0с):
///       призывает над целью Колесо Суда (3 сходящихся небесных луча), убирает задержку зарядки ЛКМ,
///       даёт 100% КРИТ пробивным копьям, +15% скорости/полёта и -12% входящего урона!
/// </summary>
public sealed record CovenantProfile(
    int LmbDrawTicks = 30,                     // 0.50 сек заряд ЛКМ!
    int LmbShotgunCount = 6,                   // Дробь из 6 святых крестов!
    float LmbBaseSpeed = 23f,
    float LmbShotgunDamageRatio = 0.44f,       // Сбалансированный урон 1 дробинки (взрывается через круги!)
    string RmbCooldownKey = "Covenant_ColossalCross",
    string RmbReadyLabel = "COLOSSAL CROSS",
    int RmbChargeTicks = 132,                  // 2.2 сек заряд ПКМ!
    int RmbCooldownTicks = 420,                // 7.0 сек КД на ПКМ (+2с)!
    int RmbManaCost = 200,                     // 200 маны на ПКМ!
    float RmbBaseSpeed = 21f,
    float RmbDamageMult = 4.25f,               // Огромный святой крест (тоже усиливается кругами!)
    float Circle1RadiusPx = 74f,
    float Circle2RadiusPx = 112f,
    float Circle3RadiusPx = 150f,
    float BaseCycleRatePerTick = 0.0042f,      // Круги +1.25 / +2.25 / +3.25 оборота -> сходятся раз в цикл: Право -> Низ -> Лево -> Верх!
    float Circle1SpeedMult = 1.50f,            // Круг 1: +50% скорости, +50% урона, пробивание!
    float Circle1DamageMult = 1.50f,
    float Circle2SpeedMult = 0.70f,            // Круг 2: -30% скорости, +150% урона (2.50x), 100% КРИТ!
    float Circle2DamageMult = 2.50f,
    float Circle3HomingRangePx = 1450f,        // Круг 3: 100% хоминг!
    int CircleKeepOutOfCombatTicks = 900       // 15 сек удержания кругов вне попаданий
);


/// <summary>
/// Параметры оккультного арбалета кровного самопожертвования 2-го ранга коррапта (Exsanguine, Heretic, Post-EoW/BoC):
/// - Динамический скейлинг от роста персонажа (statLifeMax2 + вехи мира) -> актуален на ЛЮБОЙ стадии игры!
/// - Чем ниже HP игрока, тем НАМНОГО выше урон (до 6.0x + 100% КРИТ + 45% пробития брони при <= 10% HP)!
/// - ЛКМ: чем ниже HP, тем дольше зарядка (0.55с при 100% HP -> 3.50с = 210 тиков при <= 10% HP)!
/// - ПКМ: мгновенный мощный выстрел, тратит 20% Max HP и НЕ даёт i-frames;
///        если у игрока активны i-frames -> спасают от потери 20% HP, но мгновенно отменяются!
/// </summary>
public sealed record ExsanguineProfile(
    float BaseReferenceDamage = 34f,           // База на 200 HP в Pre-HM -> скейлится с ростом персонажа!
    float MinChargeTicks = 33f,                // 0.55 сек при 100% HP
    float MaxChargeTicks = 210f,               // 3.50 сек при <= 10% HP!
    float FullHpDamageMult = 0.60f,            // 0.60x на 100% HP
    float LowHpBonusMult = 5.40f,              // +5.40x (итого 6.00x!) при <= 10% HP!
    float MissingHpCurvePower = 2.40f,         // Крутая экспонента: максимум на самом краю смерти!
    float LowHpCritThreshold = 0.12f,          // <= 12% HP -> 100% КРИТ + 45% пробитие брони!
    float LowHpArmorPenRatio = 0.45f,
    float BoltSpeed = 18f,
    float RmbMaxHpCostRatio = 0.20f,           // Тратит 20% Max HP (спасают i-frames, но сразу отменяются!)
    float RmbDamageMult = 0.92f,
    int RmbCooldownTicks = 36                  // 0.60с анти-даблклик КД (мгновенный выстрел!)
);



/// <summary>
/// Параметры Post-Providence плазменного арбалета с маной (Ionoclast):
/// ЛКМ (25 MP + болт): Длинный крупный плазменный болт со средним уроном для этапа;
/// ПКМ (50 MP, КД 2.0с): Небольшая плазменная граната по сильной навесной параболе недалеко от игрока.
/// Попадание ЛКМ-болта по маленькому хитбоксу гранаты вызывает мощнейший плазменный взрыв с огромным уроном!
/// </summary>
public sealed record IonoclastProfile(
    int LmbDrawTicks = 22,                     // 0.37 сек быстрый плазменный взвод ЛКМ
    int LmbManaCost = 25,                      // 25 маны за ЛКМ-болт
    float BoltSpeed = 30f,                     // extraUpdates=2 -> стремительный длинный плазменный болт
    int BoltPenetrate = 2,
    string GrenadeCooldownKey = "Ionoclast_PlasmaGrenade",
    string GrenadeReadyLabel = "Plasma Grenade",
    int RmbCooldownTicks = 66,                 // Быстрый 1.1 сек КД на ПКМ!
    int RmbManaCost = 50,                      // 50 маны за гранату
    float GrenadeLaunchSpeed = 15.2f,          // Быстрый и резкий навесной бросок!
    float GrenadeUpwardLoft = 7.0f,            // Выраженная высокая парабола-навес!
    float GrenadeGravityPerTick = 0.58f,       // Чёткая быстрая дуга недалеко от игрока
    int GrenadeLifetimeTicks = 150,            // 2.5 сек жизни гранаты (удобно ловить выстрелом)
    float GrenadeSkillshotHitRadiusPx = 22f,   // Маленький точный скиллшот-хитбокс для подрыва ЛКМ!
    float SkillshotBlastRadiusPx = 440f,       // Мощнейший плазменный взрыв!
    float SkillshotDamageMultiplier = 5.20f,   // Огромный урон (100% КРИТ + 35% пробитие брони!)
    float SkillshotArmorPenRatio = 0.35f,
    float MinorFizzleRadiusPx = 120f,
    float MinorFizzleDamageMult = 0.60f
);

/// <summary>
/// Параметры Pre-Providence процедурного энергетического лука с маной (Aetherion):
/// Сам лук является процедурным нестабильным воплощением дрожащей энергии (кастомный шейдер AetherionEnergyBow.fx).
/// ЛКМ (1.4с призыв лука + зарядка, 100 MP): Мощная энергетическая стрела с направленным вперёд взрывом,
/// от которого визуально всё улетает НАЗАД от мощной ударной волны!
/// ПКМ (КД 60с): Ставит на месте дрожащий синий плазменный крест (область 235px на 10с):
/// внутри области +20% скорости бега, +30% макс. маны, +25% скорости регена маны и +20% mana efficiency!
/// </summary>
public sealed record AetherionProfile(
    int SummonAndChargeTicks = 84,             // 1.4 сек на призыв лука и полную зарядку!
    int LmbManaCost = 100,                     // 100 маны за выстрел (80 маны внутри креста с 20% mana efficiency!)
    float ArrowSpeed = 36f,                    // extraUpdates=3 -> гиперзвуковая энергетическая стрела
    float ArrowDirectDamageMult = 1.65f,
    float BlastDamageMult = 1.45f,
    float BlastRadiusPx = 360f,
    float ForwardConeLengthPx = 460f,
    float ForwardConeWidthPx = 140f,
    float ArmorPenRatio = 0.30f,
    string CrossCooldownKey = "Aetherion_PlasmaCross",
    string CrossReadyLabel = "Aether Cross",
    int CrossCooldownTicks = 3600,             // 60.0 сек КД на ПКМ!
    int CrossDurationTicks = 600,              // 10.0 сек длительность области!
    float CrossAuraRadiusPx = 235f,            // Не слишком большая, чёткая тактическая область!
    float CrossMoveSpeedBonus = 0.20f,         // +20% скорости бега
    float CrossBonusManaRatio = 0.30f,         // +30% доп. маны
    float CrossManaRegenBonus = 0.25f,         // +25% скорости регена маны
    float CrossManaEfficiency = 0.20f          // 20% mana efficiency (manaCost *= 0.80f)!
);

/// <summary>
/// Параметры скейлинга скорости натяжения/зарядки лука или арбалета от Attack Speed игрока.
/// По умолчанию AttackSpeedWeight = 0.20f (+100% attack speed [×2 скорость стрельбы] -> +20% скорости зарядки).
/// </summary>

/// <summary>
/// Параметры Post-Ceaseless Void оккультного теневого лука 4-го ранга коррапта (Hecatomb, Anathema):
/// ЛКМ — мощное тёмное крест-копьё: стартует медленно, накапливая плавающую тень, затем резко ускоряется
/// до сверхзвуковой скорости и при попадании взрывается веером тёмных крест-копий во все стороны!
/// ПКМ — «ТЁМНЫЙ ЛЕГИОН» (1.5с заряд, КД 14с): вдоль всей высоты стены плавающей тени за спиной игрока
/// материализуются 9 теневых клонов, каждый из которых выпускает по 6 снарядов в секунду в сторону игрока,
/// покрывая весь экран сплошным теневым залпом!
/// </summary>
public sealed record HecatombProfile(
    float SpearInitialSpeed = 2.1f,          // extraUpdates=2 -> 6.3 px/тик: сначала медленный тяжёлый ход
    float SpearMaxSpeed = 29.0f,             // extraUpdates=2 -> 87 px/тик: затем мгновенный разгон до предела!
    int SpearSlowHoldTicks = 28,             // ~0.15с медленного накопления тени (в подшагах extraUpdates=2)
    int SpearAccelRampTicks = 24,            // Резкий экспоненциальный рывок до максимальной скорости
    float SpearDirectDamageMult = 1.25f,
    float SpearBlastRadiusPx = 155f,
    float SpearBlastDamageMult = 0.85f,
    int FragmentCount = 8,                   // Взрыв из 8 крест-копий во все стороны (360°)!
    float FragmentSpeed = 16.5f,
    float FragmentDamageMult = 0.42f,
    int FragmentLifeTicks = 34,
    float ArmorPenRatio = 0.30f,
    string LegionCooldownKey = "Hecatomb_DarkLegion",
    string LegionReadyLabel = "DARK LEGION",
    int LegionCooldownTicks = 840,           // 14.0 сек КД (скейлится перками OccultWeaponCooldownSystem)
    int LegionChargeTicks = 90,              // 1.5 сек зарядки ПКМ!
    int LegionDurationTicks = 150,           // 2.5 сек залпа (15 залпов x 9 клонов = 135 копий по всему экрану!)
    int LegionCloneCount = 9,                // 9 клонов вдоль всей высоты стены за спиной игрока
    int LegionFireIntervalTicks = 10,        // Ровно 6 снарядов в секунду от каждого клона (60 / 10 = 6/с)!
    float LegionWallBackOffsetPx = 360f,
    float LegionBoltSpeed = 24.5f,           // extraUpdates=2 -> 73.5 px/тик через весь экран
    float LegionBoltDamageMult = 0.34f
);

public sealed record BowChargeSpeedProfile(
    float AttackSpeedWeight = 0.20f,
    float MinSpeedMultiplier = 0.75f,
    float MaxSpeedMultiplier = 2.25f,
    int MinResolvedTicks = 6,
    bool ScaleRmbCharge = true
)
{
    public static readonly BowChargeSpeedProfile Default = new();
    public static readonly BowChargeSpeedProfile Disabled = new(AttackSpeedWeight: 0f);
}

public sealed record BowRecoilProfile(
    int BackwardNeedleCount = 26,
    float NeedleMinSpeed = 15f,
    float NeedleMaxSpeed = 42f,
    float NeedleDrag = 0.90f,
    int NeedleMinLife = 10,
    int NeedleMaxLife = 21,
    float NeedleLengthScale = 1.42f,
    float NeedleConeSpread = 0.96f,
    int CoreNeedleCount = 12,
    float ShockwaveRadiusPx = 104f,
    int ShockwaveDurationTicks = 16,
    int BackwardParticleCount = 18,
    float CameraPunchStrength = 6.0f,
    int CameraPunchFrames = 11,
    float PlayerVelocityKick = 2.25f,
    float FisheyeStrength = 0.16f,
    float PixelSortStrength = 0.30f,
    bool EmitFromMuzzle = false,
    bool EmitForward = false,
    bool DarkNeedles = false
);

public sealed record RevenantMarkProfile(
    int StacksBeforeHoming = 2,
    int MarkDurationTicks = 360,
    float HomingSearchRadiusPx = 1180f,
    float EmpoweredDamageMultiplier = 1.45f,
    float KillExplosionRadiusPx = 400f,
    float KillExplosionDamageMultiplier = 2.0f,
    Color? MarkPrimaryColor = null,
    Color? MarkAccentColor = null,
    Color? MarkCoreColor = null
);

public sealed record ChainLightningAltProfile(
    string CooldownKey = "CrimsonRevenant_ChainLightning",
    string ReadyLabel = "Revenant Chain",
    int BaseCooldownTicks = 300,
    float DamageMultiplier = 0.70f,
    int MaxChains = 5,
    float FirstTargetSearchRadiusPx = 780f,
    float ChainJumpRadiusPx = 420f,
    int DurationTicks = 22
);

public sealed record DepthVolleyProfile(
    int FlightTicksMin = 56,
    int FlightTicksMax = 66,
    float StartDepthZMin = 6.8f,
    float StartDepthZMax = 10.2f,
    float BehindPlayerDistMinPx = 240f,
    float BehindPlayerDistMaxPx = 560f,
    float BehindVerticalSpanPx = 380f,
    float ArcBulgeMinPx = 320f,
    float ArcBulgeMaxPx = 580f,
    float TargetAssistRadiusPx = 410f,
    float ImpactSplashRadiusPx = 152f,
    float ParallaxStrength = 0.42f
);

public sealed record NadirArrowFlightProfile(
    string CooldownKey = "AbyssalNadir_ArrowFlight",
    string ReadyLabel = "Abyssal Arrow Flight",
    int BaseCooldownTicks = 1200,
    float MaxRangePx = 1080f,
    float MinRangePx = 120f,
    int MinFlightTicks = 24,
    int MaxFlightTicks = 36,
    float ArcHeightMinPx = 150f,
    float ArcHeightMaxPx = 310f,
    float DamageReductionRatio = 0.30f,
    float ArrivalBlastRadiusPx = 220f,
    float ArrivalDamageMultiplier = 1.85f,
    float PathDamageMultiplier = 1.25f
);

/// <summary>
/// Параметры 2-секундного натяжения и параллаксного штормового разряда (God of Lightning).
/// </summary>
public sealed record LightningBowChargeProfile(
    int FullChargeTicks = 120,           // 2.0 сек полного натяжения
    float MaxStrikeRangePx = 1350f,
    float MagnetRadiusPx = 360f,         // Магнит к ближайшей цели у курсора
    float ChainRadiusPx = 800f,          // Цепная молния по ВСЕМ врагам в радиусе 800px
    float ChainDamageRatio = 0.60f,      // 60% урона по цепным целям
    float FullChargeDamageMultiplier = 2.65f,
    float MaxChargeShakeStrength = 3.2f,
    int ChargePixelSortIntervalTicks = 26,
    int StrikeDurationTicks = 34
);

/// <summary>
/// Параметры 3D штормового кольца ПКМ (God of Lightning).
/// </summary>
public sealed record StormRingAuraProfile(
    string CooldownKey = "GodOfLightning_StormRing",
    string ReadyLabel = "Storm Ring",
    int BaseCooldownTicks = 1440,        // 24 сек КД
    int BaseDurationTicks = 720,         // 12 сек длительность
    int HitDurationPenaltyTicks = 300,   // -5 сек за каждое попадание по игроку
    int ZapIntervalTicks = 40,           // Бьёт каждые 40 тиков
    float ZapRadiusPx = 300f,            // Враги ближе 300px
    float ZapDamageMultiplier = 0.65f,
    float DamageReductionRatio = 0.30f,  // -30% получаемого урона
    float RunSpeedBonus = 0.25f,         // +25% скорости бега
    float WingFlightBonus = 0.50f        // +50% времени полёта + полное восстановление при активации
);

public sealed record BowWeaponProfile : ModWeaponProfile, IHasScreenEffectScale
{
    public Func<int>? ConvertedProjectileType { get; init; }
    public Func<int>? CustomAmmoType { get; init; }
    public int AmmoType { get; init; } = AmmoID.Arrow;
    public int AmmoSaveChance { get; init; } = 0;
    public float ShootSpeed { get; init; } = 22f;
    public float MuzzleForwardOffset { get; init; } = 22f;
    public Vector2 HoldoutOffset { get; init; } = new(-6f, 0f);

    /// <summary>Стойка покоя лука в руках. По умолчанию — стандартная LowCradle для всех луков.</summary>
    public BowIdleStanceProfile? BowIdleStance { get; init; } = BowIdleStancePresets.LowCradle;
    public BowAmbientVfxKind AmbientVfx { get; init; } = BowAmbientVfxKind.None;
    public BowChargeSpeedProfile ChargeSpeed { get; init; } = BowChargeSpeedProfile.Default;

    public float ScreenEffectScale { get; init; } = 1.0f;

    public bool IsInstantBeam { get; init; } = false;
    public float BeamRangePx { get; init; } = 880f;
    public float BeamVisualScale { get; init; } = 0.85f;
    public int BeamDurationTicks { get; init; } = 22;
    public int EmpoweredBeamDurationTicks { get; init; } = 28;
    public float BeamHitWidthPx { get; init; } = 32f;
    public float EmpoweredBeamHitWidthPx { get; init; } = 46f;

    public Color PrimaryColor { get; init; } = new(235, 20, 48);
    public Color DarkColor { get; init; } = new(10, 1, 6);
    public Color AccentColor { get; init; } = new(255, 178, 64);
    public Color CoreColor { get; init; } = new(255, 232, 238);

    public SoundStyle? EmpoweredShootSound { get; init; }
    public BowRecoilProfile? Recoil { get; init; }
    public RevenantMarkProfile? RevenantMark { get; init; }
    public ChainLightningAltProfile? ChainLightningAlt { get; init; }
    public DepthVolleyProfile? DepthVolley { get; init; }
    public NadirArrowFlightProfile? ArrowFlightAlt { get; init; }
    public LightningBowChargeProfile? LightningCharge { get; init; }
    public StormRingAuraProfile? StormRingAlt { get; init; }
    public CaelumSanctumProfile? CaelumSanctum { get; init; }
    public UmbralEclipseProfile? UmbralEclipse { get; init; }
    public TenebrisHarpoonProfile? TenebrisHarpoon { get; init; }
    public TartarusPyreProfile? TartarusPyre { get; init; }
    public CrossbowProfile? Crossbow { get; init; }
    public EschatonProfile? Eschaton { get; init; }
    public StigmataProfile? Stigmata { get; init; }
    public NethermawProfile? Nethermaw { get; init; }
    public NullweaverProfile? Nullweaver { get; init; }
    public PyroclastProfile? Pyroclast { get; init; }
    public GelspireProfile? Gelspire { get; init; }
    public MainspringProfile? Mainspring { get; init; }
    public DuskfangProfile? Duskfang { get; init; }
    public SightbreakerProfile? Sightbreaker { get; init; }
    public SchismProfile? Schism { get; init; }
    public VesperaProfile? Vespera { get; init; }
    public ChronoclaveProfile? Chronoclave { get; init; }
    public ItemChargesProfile? Charges { get; init; }
    public AphelionProfile? Aphelion { get; init; }
    public EpitaphProfile? Epitaph { get; init; }
    public VerdantspireProfile? Verdantspire { get; init; }
    public HarrowquillProfile? Harrowquill { get; init; }
    public DreadwireProfile? Dreadwire { get; init; }
    public BlightcoilProfile? Blightcoil { get; init; }
    public VerdictProfile? Verdict { get; init; }
    public VoltstrideProfile? Voltstride { get; init; }
    public NocturneProfile? Nocturne { get; init; }
    public OssiarchProfile? Ossiarch { get; init; }
    public BenedictionProfile? Benediction { get; init; }
    public ArgentveilProfile? Argentveil { get; init; }
    public MatinsProfile? Matins { get; init; }
    public MournstarProfile? Mournstar { get; init; }
    public HyperionProfile? Hyperion { get; init; }
    public CovenantProfile? Covenant { get; init; }
    public ExsanguineProfile? Exsanguine { get; init; }
    public IonoclastProfile? Ionoclast { get; init; }
    public AetherionProfile? Aetherion { get; init; }
    public HecatombProfile? Hecatomb { get; init; }

    public float GetChargeSpeedMultiplier(Player? player, bool isRmb = false, Item? item = null) =>
        BowChargeSpeedSystem.GetChargeSpeedMultiplier(player, this, item, isRmb);

    public int ResolveChargeTicks(Player? player, int baseTicks, bool isRmb = false, Item? item = null, int minTicksOverride = -1) =>
        BowChargeSpeedSystem.ResolveChargeTicks(player, baseTicks, this, item, isRmb, minTicksOverride);

    public int ResolveAmmoType() =>
        CustomAmmoType is { } resolver ? resolver() : AmmoType;

    public int ResolveProjectileType(int fallbackAmmoProjectile) =>
        ConvertedProjectileType is { } resolver ? resolver() : fallbackAmmoProjectile;

    internal new static BowWeaponProfile? For(int type) =>
        ModWeaponProfile.For(type) as BowWeaponProfile;
}
