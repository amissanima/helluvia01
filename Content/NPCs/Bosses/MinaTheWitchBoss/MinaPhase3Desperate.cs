#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    // === КОНСТАНТЫ DESPERATE — ЭТАП 1 (АКТ 1: ОХОТА НА МИНУ НА 80% БЕЛОЙ АРЕНЕ!) ===
    private const float Phase3DesperateAct1Zoom = 0.80f;      // Отдаление экрана ровно на 80% для простора рывков и уворотов!
    private const int DesperateGodsIntroTotalTicks = 112;     // ~1.87 с: глухой белый Over-HUD + "THE GODS ARE WATCHING"
    private const int DesperateGodsIntroHoldTicks = 78;       // ~1.30 с полный белый экран поверх всего HUD
    private const int DesperateAct1HitsTarget = 5;            // 5 попаданий игрока по Мине -> переход в Акт 2!
    private const int DesperatePlayerDashTicks = 6;           // 6 тиков: молниеносный 1-в-1 рывок Мины от лица игрока!
    private const int DesperatePlayerSlideTicks = 4;          // 4 тика: инерционный проскок после рывка
    private const int DesperatePlayerDashCooldownTicks = 11;  // ~0.18 с КД — можно спамить сериями рывков как сама Мина!
    private const float DesperatePlayerDashDistancePx = 680f; // Длинный размашистый рывок через 80%-экран!
    private const float DesperateMinaMinPlayerDistPx = 150f;  // Насколько максимально близко к игроку может приземлиться рывок Мины (~150 px)
    private const float DesperateMinaDashMinScreenFrac = 0.22f; // Минимальная длина рывка: 22% ширины экрана (не топчется на месте!)
    private const float DesperateMinaDashMaxScreenFrac = 0.40f; // Максимальная длина рывка: ровно 40% ширины экрана!
    private const int DesperateMinaHoverMinTicks = 22;        // +6 тиков реже (было 16..30 -> 22..36)
    private const int DesperateMinaHoverMaxTicks = 36;
    private const int DesperatePierceImpactCharge = 8;        // 1-в-1 8 тиков компрессии PalmHit перед взрывом из спины!
    private const int DesperatePierceMaxLife = 52;            // 8 + 44 = 52 тика (полная длительность ThroughPierceEruption!)
    private const int DesperateAct1ClimaxHoldTicks = 90;      // 24 тика 5-й взрыв + 66 тиков параболический взлёт Мины-звезды вверх в 3D!
    private const int DesperateAct1MinaTransformTick = 24;
    // === КОНСТАНТЫ ЭТАПА 2 (АКТ 2: ГЛАЗА -> КОСМОС ГАРГАНТЮА -> БЕЛЫЙ ГЛИТЧ-ПОРТАЛ -> 3D-ЧЕРВОТОЧИНА) ===
    private const int DesperateAct2EyeFlashesTicks = 64;      // ~1.07 с: 3 резкие вспышки жутких глаз на белом фоне!
    private const int DesperateAct2CosmicChaseTicks = 450;    // 7.50 с: драйвовые увороты от лазеров + приближение к Гаргантюа!
    private const int DesperateAct2MinaVanishTicks = 10;      // ~0.17 с: короткая алая вспышка -> сразу открывается белый портал!
    private const int DesperateAct2WhitePortalTicks = 44;     // 0.73 с: появился -> сразу стремительно всасывает в трубу!
    private const int DesperateAct2SpinLeadTicks = 90;        // Ровно 1.50 с (90 тиков) до появления белого портала стартует ease-in вращение!
    private const float DesperateAct2SpinTargetRad = MathHelper.Pi; // Ровно 180° (Pi рад) по часовой стрелке к моменту влёта в белый портал!
    private const int DesperateAct3WormholeTicks = 204;       // 3.40 с: полёт по 3D-червоточине (1-я секунда — мощный спадающий PixelSort!)
    private const int DesperateAct3BlackPortalTicks = 88;     // 1.47 с: раскрытие -> взрывной EASE-IN разгон с растяжением и блюром всего вокруг!
    private const float DesperatePortalStartZ = 5.4f;         // Сразу виден и почти без задержки втягивает игрока!
    // === КОНСТАНТЫ ЭТАПА 3 (АКТ 3: "GET READY" -> ДУЭЛЬ ЗВЁЗД 10 ПАРИРОВАНИЙ -> 3D-СТОЛКНОВЕНИЕ -> ПОБЕДА!) ===
    private const int DesperateAct3GetReadyTicks = 96;        // 1.60 с: белая Over-HUD вспышка "GET READY" -> вылет в чёрную бездну!
    private const int DesperateAct3VoidChaseTicks = 68;       // 1.13 с: гиперскоростная погоня звёзд в Z-глубине сквозь глифы и созвездия!
    private const int DesperateAct3DuelClashesTarget = 15;    // Ровно 15 парирований с нарастающим бешеным темпом!
    private const int DesperateAct3DuelCounterTicks = 3;      // 3 тика (50 мс): молниеносный встречный бросок звёзд лоб-в-лоб!
    private const int DesperateAct3DuelClashHoldTicks = 14;   // 0.23 с -> ускоряется до 8 тиков (0.13 с) к 15-му удару!
    private const int DesperateAct3StarSplitTicks = 60;       // Ровно 1.00 с (60 тиков): синяя улетает влево, алая вправо!
    private const int DesperateAct3BallisticTicks = 78;       // 1.30 с: колоссальная звезда Мины летит справа сверху — невозможно не заметить!
    private const int DesperateAct3CollisionTicks = 18;       // 0.30 с: вылет синей звезды из левого нижнего угла -> 3D-удар!
    private const int DesperateAct3WhiteBlackClimaxTicks = 78;// 1.30 с: кристально-белый экран + чёрные игрок, Мина и её атака!
    private const int DesperateAct3VictoryWhiteoutTicks = 60; // Ровно 1.00 с (60 тиков) глухой белизны!
    private const int DesperateAct3VictoryReturnTicks = 120;  // Ровно 2.00 с (120 тиков) плавного возврата в мир -> босс повержен!
    private const float DesperatePortalEnterZ = 0.14f;        // Глубина прохождения сквозь порог портала
    private const float DesperateWormholeSpeedPerSec = 8.925f;// Ускорено ровно на +50% (5.95 × 1.5 = 8.925) при прежней длительности!
    private const int DesperateStarTrailCapacity = 54;        // Огромные бесшовные GPU-трейлы звёзд!
    private const int MaxDesperateAct3ClashBursts = 8;
    private const int MaxDesperateAct3Needles = 360;
    private const int MaxDesperateCosmicLasers = 32;
    private const int MaxDesperatePlayerSlashes = 8;
    private const int MaxDesperateLaunchPortals = 8;
    private const int MaxDesperatePierceEruptions = 4;

    private enum Phase3DesperateStage : byte
    {
        None = 0,
        Act1_GodsIntro = 1,
        Act1_HuntMina = 2,
        Act1_CompleteClimax = 3,
        Act2_EyeFlashes = 4,
        Act2_CosmicChase = 5,
        Act2_MinaVanish = 6,
        Act2_WhiteGlitchPortal = 7,
        Act3_EyesWormhole = 8,
        Act3_BlackGlitchPortal = 9,
        Act3_VoidIntroGetReady = 10,
        Act3_VoidChase = 11,
        Act3_StarDuel = 12,
        Act3_StarSplit = 13,
        Act3_FinalBallisticLunge = 14,
        Act3_Final3DCollision = 15,
        Act3_WhiteBlackClimax = 16,
        Act3_VictoryWhiteout = 17,
        Act3_VictoryReturnFade = 18,
        Act3_FailInstantKill = 19
    }

    private enum DesperateDuelSubState : byte
    {
        OrbitWait = 0,
        CrossTelegraph = 1,
        RamStrike = 2,
        CounterConverge = 3, // Игрок парировал -> встречная атака обеих звёзд в точку столкновения!
        ClashRecoil = 4      // 3D перпендикулярный взрыв + резкая BW + встряска -> разлёт!
    }

    private struct DesperateAct3ClashBurst
    {
        public Vector2 CenterNorm;
        public float DepthZ;
        public Vector2 ClashAxis2D;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private struct DesperateAct3Needle
    {
        public Vector2 PosNorm;
        public Vector2 VelNorm;
        public float DepthZ;
        public float VelZ;
        public float Drag;
        public float LengthScale;
        public int Age;
        public int MaxAge;
        public byte ColorKind;
    }

    private enum DesperateMinaEvasionState : byte
    {
        Hover = 0,
        EvasiveDash = 1,
        HitRecoil = 2
    }

    private struct DesperatePlayerSlash
    {
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public Vector2 ImpactWorld;
        public bool ConnectedHit;
        public int Age;
        public int MaxAge;
    }

    private struct DesperateLaunchPortal
    {
        public Vector2 OriginWorld;
        public float DashAngle;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private struct DesperatePierceEruption
    {
        public Vector2 ExitWorldPos;
        public Vector2 DashHitOriginWorld;
        public float ExitAngle;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private struct DesperateCosmicLaser
    {
        public Vector2 AnchorNorm;
        public Vector2 Dir2D;
        public Vector2 SafePocketNorm;
        public float DepthZ;
        public float SpeedZPerSec;
        public float ThicknessScale;
        public byte Kind;
        public float Seed;
        public bool PassedPlayer;
    }

    private bool _despInitialized;
    private Vector2 _despArenaCenter;
    private Phase3DesperateStage _despStage;
    private int _despStageTick;

    // Over-HUD оверлей (переиспользуется для "THE GODS ARE WATCHING", "GET READY" и финальной белой заливки!)
    private float _despOverHudWhiteAlpha;
    private float _despOverHudTextAlpha;
    private string _despOverHudText = string.Empty;
    private bool _despOverHudDarkTheme;

    // Акт 1: прогресс 5 попаданий + проявляющиеся лазурные глифы
    private int _despAct1Hits;
    private float _despHitPop01;
    private float _despGlyphRevealRatio;
    private float _despGlyphRevealTarget;
    private int _despGlyphCharOffset;
    private float _despAzureGlyphFlash;

    // Диагональный WASD грейс (4 тика) + защита от дублей ввода
    private int _despLastDiagSector = -1;
    private int _despLastDiagAge = 99;
    private ulong _despDashHandledUpdate;

    // Активный рывок САМОГО ИГРОКА (повторяет рывок Мины 1-в-1 и при попадании, и при промахе!)
    private bool _despPlayerDashing;
    private int _despPlayerDashTick;
    private int _despPlayerSlideTick;
    private int _despPlayerDashCooldown;
    private bool _despPlayerCurrentDashHit;
    private Vector2 _despPlayerDashStart;
    private Vector2 _despPlayerDashEnd;
    private Vector2 _despPlayerDashDir;
    private float _despPlayerDashAngle;

    // Хаотичные увороты Мины (пытается увернуться от игрока по всему 80%-экрану!)
    private DesperateMinaEvasionState _despMinaState;
    private int _despMinaStateTick;
    private int _despMinaStateDuration;
    private int _despMinaHitInvulnTicks;
    private int _despMinaReflexCooldown;
    private Vector2 _despMinaDashStart;
    private Vector2 _despMinaDashEnd;
    private float _despMinaDashAngle;
    private Vector2 _despMinaLastDashDir;
    private bool _despMinaDoubleFeintUsed;

    // VFX-буферы игрока (порталы запуска, росчерки, полные PalmHit ThroughPierce-взрывы!)
    private readonly DesperatePlayerSlash[] _despPlayerSlashes = new DesperatePlayerSlash[MaxDesperatePlayerSlashes];
    private int _despPlayerSlashCount;
    private readonly EffectDrawing.DesperatePlayerSlashSnapshot[] _despSlashSnapBuf = new EffectDrawing.DesperatePlayerSlashSnapshot[MaxDesperatePlayerSlashes];

    private readonly DesperateLaunchPortal[] _despLaunchPortals = new DesperateLaunchPortal[MaxDesperateLaunchPortals];
    private int _despLaunchPortalCount;
    private readonly EffectDrawing.DesperateLaunchPortalSnapshot[] _despPortalSnapBuf = new EffectDrawing.DesperateLaunchPortalSnapshot[MaxDesperateLaunchPortals];

    private readonly DesperatePierceEruption[] _despPierceEruptions = new DesperatePierceEruption[MaxDesperatePierceEruptions];
    private int _despPierceEruptionCount;
    private readonly EffectDrawing.DesperatePierceEruptionSnapshot[] _despPierceSnapBuf = new EffectDrawing.DesperatePierceEruptionSnapshot[MaxDesperatePierceEruptions];

    // Этап 2: состояние звёздного полёта, глаз, порталов и 3D-червоточины!
    private float _despFlightTime;
    private float _despEyeFlashAlpha;
    private int _despEyeFlashSeed;
    private Vector2 _despPlayerStarNorm;
    private Vector2 _despPlayerStarVel;
    private float _despPlayerStarZ;
    private Vector2 _despMinaStarNorm;
    private float _despMinaStarZ;
    private float _despMinaVanishFlash01;
    private float _despGargantuaApproach01;
    private float _despDread01;
    private float _despTubeSuction01;
    private int _despScreenSpinTick;
    private float _despScreenSpinAngle;
    private float _despScreenSpinZoom = 1f;
    private bool _despExplicitColorFlashActive;
    private bool _despMinaAscentActive;
    private Vector2 _despMinaAscentStartNorm;
    private float _despMinaAscentArcSide;

    // Этап 3: состояние Акта 3 (чёрная бездна, дуэль звёзд, финальное 3D-столкновение и победа!)
    private float _despAct3VoidZTravel;
    private float _despAct3VoidZSpeedNorm = 1f;
    private Vector2 _despAct3FlightDirNorm;
    private Vector2 _despAct3FlightDirGoal;
    private int _despAct3FlightTurnTimer;
    private float _despAct3GlyphRedFlash;
    private float _despAct3GlyphCyanFlash;
    private float _despAct3MinaAttackGlow01;
    private float _despAct3PlayerAttackGlow01;

    private DesperateDuelSubState _despDuelSubState;
    private int _despDuelStepTick;
    private int _despDuelWaitDuration;
    private int _despDuelCurrentTelegraphTicks = 28;
    private int _despDuelCurrentRamTicks = 5;
    private int _despDuelClashesDone;
    private float _despDuelOrbitAngle;
    private float _despDuelOrbitDir = 1f;
    private Vector2 _despDuelPairCenterNorm;
    private Vector2 _despDuelPairCenterGoal;
    private int _despDuelPairSnapTimer;
    private int _despDuelChoreoMode;
    private Vector2 _despMinaStarVel;

    private float _despDuelClashFlash01;
    private Vector2 _despDuelClashCenterNorm;
    private Vector2 _despDuelClashAxis2D = Vector2.UnitX;
    private Vector2 _despDuelPlayerConvergeStart;
    private Vector2 _despDuelMinaConvergeStart;
    private Vector2 _despDuelRamStartNorm;
    private Vector2 _despDuelRamEndNorm;
    private bool _despDuelParriedCurrent;
    private bool _despFailWasBallistic;
    private float _despClimaxSeed;
    private float _despAct3ScreenShakeMag;
    private Vector2 _despAct3ScreenShakeDir = Vector2.UnitX;
    private Vector2 _despAct3ScreenShakeOffset;
    private Vector2 _despFinalCollisionNorm;
    private Vector2 _despFinalMinaCollStartNorm;
    private float _despFinalMinaCollStartZ;
    private float _despFinalImpactAngleRad = -0.68f;

    private readonly DesperateAct3ClashBurst[] _despAct3ClashBursts = new DesperateAct3ClashBurst[MaxDesperateAct3ClashBursts];
    private int _despAct3ClashBurstCount;
    private readonly EffectDrawing.DesperateAct3ClashBurstSnapshot[] _despClashBurstSnapBuf = new EffectDrawing.DesperateAct3ClashBurstSnapshot[MaxDesperateAct3ClashBursts];

    private readonly DesperateAct3Needle[] _despAct3Needles = new DesperateAct3Needle[MaxDesperateAct3Needles];
    private int _despAct3NeedleCount;
    private readonly EffectDrawing.DesperateAct3NeedleSnapshot[] _despNeedleSnapBuf = new EffectDrawing.DesperateAct3NeedleSnapshot[MaxDesperateAct3Needles];
    private float _despPortalProgress01;
    private float _despPortalDepthZ;
    private float _despTunnelTravelDist;
    private float _despWormholeEndWorldZ;

    private readonly EffectDrawing.DesperateStarTrailPoint[] _despPlayerTrail = new EffectDrawing.DesperateStarTrailPoint[DesperateStarTrailCapacity];
    private int _despPlayerTrailCount;
    private readonly EffectDrawing.DesperateStarTrailPoint[] _despMinaTrail = new EffectDrawing.DesperateStarTrailPoint[DesperateStarTrailCapacity];
    private int _despMinaTrailCount;

    private readonly DesperateCosmicLaser[] _despCosmicLasers = new DesperateCosmicLaser[MaxDesperateCosmicLasers];
    private int _despCosmicLaserCount;
    private readonly EffectDrawing.DesperateCosmicLaserSnapshot[] _despLaserSnapBuf = new EffectDrawing.DesperateCosmicLaserSnapshot[MaxDesperateCosmicLasers];
    private int _despLaserWaveCooldown;
    private int _despLaserWaveIndex;
    private Vector2 _despDodgeTargetNorm;
    private Vector2 _despStarSpringVel;
    private float _despStarOrbitAngle;
    private float _despStarOrbitDir = 1f;
    private float _despStarDodgeFlash01;
    private float _despStarRollAngle;
    private int _despDodgeSfxCooldown;

    // === СВОЙСТВА СОСТОЯНИЯ DESPERATE ===
    internal bool IsPhase3DesperateActive => _state == BossPhaseState.Phase3Desperate_FinalAxiom;
    internal bool IsPhase3DesperateReady => IsPhase3DesperateActive && _despInitialized && _despArenaCenter != Vector2.Zero;
    internal bool IsPhase3DesperateCameraLocked => IsPhase3DesperateReady && _despStage != Phase3DesperateStage.Act3_VictoryReturnFade;
    internal bool IsPhase3DesperateLockingPlayer => IsPhase3DesperateReady && _despStage != Phase3DesperateStage.Act3_VictoryReturnFade;
    // Спрайты Мины и игрока скрываются во время звёздного полёта (Акт 2 + Червоточина + Дуэль звёзд),
    // но возвращаются в финальные 2 секунды (`Act3_VictoryReturnFade`) при плавном возврате в мир Terraria!
    internal bool IsPhase3DesperateStarFlightActive => IsPhase3DesperateReady
        && _despStage >= Phase3DesperateStage.Act2_CosmicChase
        && _despStage != Phase3DesperateStage.Act3_VictoryReturnFade;
    // Спрайт Мины скрывается СРАЗУ после 5-го удара в Акте 1 (когда она оборачивается алой звездой!)
    // и ОСТАЁТСЯ скрытым во время финального белого экрана и 2-секундного возврата в мир (уже исчезла!)
    internal bool IsMinaHiddenForPhase3Desperate => IsPhase3DesperateReady && (
        (_despStage == Phase3DesperateStage.Act1_CompleteClimax && _despMinaAscentActive)
        || _despStage >= Phase3DesperateStage.Act2_EyeFlashes
    );
    internal bool IsPhase3DesperateAnchorStrict => IsPhase3DesperateReady
        && (_despStage == Phase3DesperateStage.Act1_GodsIntro || IsPhase3DesperateStarFlightActive);
    internal bool IsPhase3DesperatePlayerDashingNow => IsPhase3DesperateReady && (_despPlayerDashing || _despPlayerSlideTick > 0);
    internal Vector2 Phase3DesperateArenaCenter => _despArenaCenter;

    private void ResetPhase3DesperateState()
    {
        _despInitialized = false;
        _despArenaCenter = Vector2.Zero;
        _despStage = Phase3DesperateStage.None;
        _despStageTick = 0;

        _despOverHudWhiteAlpha = 0f;
        _despOverHudTextAlpha = 0f;
        _despOverHudText = string.Empty;
        _despOverHudDarkTheme = false;

        _despAct1Hits = 0;
        _despHitPop01 = 0f;
        _despGlyphRevealRatio = 0f;
        _despGlyphRevealTarget = 0f;
        _despGlyphCharOffset = 0;
        _despAzureGlyphFlash = 0f;

        _despLastDiagSector = -1;
        _despLastDiagAge = 99;
        _despDashHandledUpdate = 0;

        _despPlayerDashing = false;
        _despPlayerDashTick = 0;
        _despPlayerSlideTick = 0;
        _despPlayerDashCooldown = 0;
        _despPlayerCurrentDashHit = false;

        _despMinaState = DesperateMinaEvasionState.Hover;
        _despMinaStateTick = 0;
        _despMinaStateDuration = 20;
        _despMinaHitInvulnTicks = 0;
        _despMinaReflexCooldown = 0;
        _despMinaLastDashDir = Vector2.Zero;
        _despMinaDoubleFeintUsed = false;

        _despPlayerSlashCount = 0;
        _despLaunchPortalCount = 0;
        _despPierceEruptionCount = 0;

        _despFlightTime = 0f;
        _despEyeFlashAlpha = 0f;
        _despEyeFlashSeed = 0;
        _despPlayerStarNorm = Vector2.Zero;
        _despPlayerStarVel = Vector2.Zero;
        _despPlayerStarZ = 0.85f;
        _despMinaStarNorm = Vector2.Zero;
        _despMinaStarZ = 1.65f;
        _despMinaVanishFlash01 = 0f;
        _despGargantuaApproach01 = 0f;
        _despDread01 = 0f;
        _despTubeSuction01 = 0f;
        _despScreenSpinTick = 0;
        _despScreenSpinAngle = 0f;
        _despScreenSpinZoom = 1f;
        _despExplicitColorFlashActive = false;
        _despMinaAscentActive = false;
        _despMinaAscentStartNorm = Vector2.Zero;
        _despMinaAscentArcSide = 1f;
        _despAct3VoidZTravel = 0f;
        _despAct3VoidZSpeedNorm = 1f;
        _despAct3FlightDirNorm = Vector2.Zero;
        _despAct3FlightDirGoal = Vector2.Zero;
        _despAct3FlightTurnTimer = 0;
        _despAct3GlyphRedFlash = 0f;
        _despAct3GlyphCyanFlash = 0f;
        _despAct3MinaAttackGlow01 = 0f;
        _despAct3PlayerAttackGlow01 = 0f;
        _despDuelSubState = DesperateDuelSubState.OrbitWait;
        _despDuelStepTick = 0;
        _despDuelWaitDuration = 48;
        _despDuelCurrentTelegraphTicks = 28;
        _despDuelCurrentRamTicks = 5;
        _despDuelClashesDone = 0;
        _despDuelOrbitAngle = -0.8f;
        _despDuelOrbitDir = 1f;
        _despDuelPairCenterNorm = Vector2.Zero;
        _despDuelPairCenterGoal = Vector2.Zero;
        _despDuelPairSnapTimer = 0;
        _despDuelChoreoMode = 0;
        _despMinaStarVel = Vector2.Zero;
        _despDuelClashFlash01 = 0f;
        _despDuelClashCenterNorm = Vector2.Zero;
        _despDuelClashAxis2D = Vector2.UnitX;
        _despDuelParriedCurrent = false;
        _despFailWasBallistic = false;
        _despClimaxSeed = 13.7f;
        _despAct3ScreenShakeMag = 0f;
        _despAct3ScreenShakeDir = Vector2.UnitX;
        _despAct3ScreenShakeOffset = Vector2.Zero;
        _despFinalCollisionNorm = new Vector2(0.14f, -0.06f);
        _despFinalImpactAngleRad = -0.68f;
        _despAct3ClashBurstCount = 0;
        _despAct3NeedleCount = 0;
        NPC.hide = false;
        _despPortalProgress01 = 0f;
        _despPortalDepthZ = DesperatePortalStartZ;
        _despTunnelTravelDist = 0f;
        _despWormholeEndWorldZ = 0f;
        _despPlayerTrailCount = 0;
        _despMinaTrailCount = 0;
        _despCosmicLaserCount = 0;
        _despLaserWaveCooldown = 0;
        _despLaserWaveIndex = 0;
        _despDodgeTargetNorm = Vector2.Zero;
        _despStarSpringVel = Vector2.Zero;
        _despStarOrbitAngle = -0.65f;
        _despStarOrbitDir = 1f;
        _despStarDodgeFlash01 = 0f;
        _despStarRollAngle = 0f;
        _despDodgeSfxCooldown = 0;
    }

    private void WritePhase3DesperateSync(BinaryWriter writer)
    {
        writer.Write(_despInitialized);
        writer.WriteVector2(_despArenaCenter);
        writer.Write((byte)_despStage);
        writer.Write(_despStageTick);
        writer.Write((byte)_despAct1Hits);
        writer.Write((byte)_despMinaState);
        writer.Write(_despGlyphCharOffset);
    }

    private void ReadPhase3DesperateSync(BinaryReader reader)
    {
        _despInitialized = reader.ReadBoolean();
        _despArenaCenter = reader.ReadVector2();
        _despStage = (Phase3DesperateStage)reader.ReadByte();
        _despStageTick = reader.ReadInt32();
        _despAct1Hits = reader.ReadByte();
        _despMinaState = (DesperateMinaEvasionState)reader.ReadByte();
        int netOffset = reader.ReadInt32();
        if (netOffset != _despGlyphCharOffset)
        {
            _despGlyphCharOffset = netOffset;
            _despAzureGlyphFlash = 1.0f;
        }
        _despGlyphRevealTarget = Math.Clamp(_despAct1Hits / (float)DesperateAct1HitsTarget, 0f, 1f);
    }

    // =========================================================================
    // ТОЧНЫЕ ГРАНИЦЫ 80%-ЭКРАНА DESPERATE (Matrix.Invert)
    // =========================================================================
    internal void GetDesperateScreenWorldBounds(
        float screenMarginX,
        float screenMarginY,
        out float minX,
        out float maxX,
        out float minY,
        out float maxY)
    {
        if (!Main.dedServ && Main.screenWidth > 64 && Main.screenHeight > 64)
        {
            Matrix view = Main.GameViewMatrix.TransformationMatrix;
            if (MathF.Abs(view.Determinant()) > 0.0001f)
            {
                Matrix invView = Matrix.Invert(view);
                float sx0 = Math.Clamp(screenMarginX, 0f, Main.screenWidth * 0.42f);
                float sx1 = Main.screenWidth - sx0;
                float sy0 = Math.Clamp(screenMarginY, 0f, Main.screenHeight * 0.42f);
                float sy1 = Main.screenHeight - sy0;

                Vector2 wTL = Vector2.Transform(new Vector2(sx0, sy0), invView) + Main.screenPosition;
                Vector2 wBR = Vector2.Transform(new Vector2(sx1, sy1), invView) + Main.screenPosition;

                minX = Math.Min(wTL.X, wBR.X);
                maxX = Math.Max(wTL.X, wBR.X);
                minY = Math.Min(wTL.Y, wBR.Y);
                maxY = Math.Max(wTL.Y, wBR.Y);
                return;
            }
        }

        const float srvHalfW = 1140f;
        const float srvHalfH = 640f;
        minX = _despArenaCenter.X - srvHalfW;
        maxX = _despArenaCenter.X + srvHalfW;
        minY = _despArenaCenter.Y - srvHalfH;
        maxY = _despArenaCenter.Y + srvHalfH;
    }

    internal void GetDesperateScreenHalfExtents(out float halfW, out float halfH)
    {
        GetDesperateScreenWorldBounds(0f, 0f, out float minX, out float maxX, out float minY, out float maxY);
        halfW = Math.Max(180f, (maxX - minX) * 0.5f);
        halfH = Math.Max(120f, (maxY - minY) * 0.5f);
    }

    private Vector2 ClampPointToDesperateScreen(Vector2 pos, float marginX = 56f, float marginY = 64f)
    {
        GetDesperateScreenWorldBounds(marginX, marginY, out float minX, out float maxX, out float minY, out float maxY);
        return new Vector2(Math.Clamp(pos.X, minX, maxX), Math.Clamp(pos.Y, minY, maxY));
    }

    private Vector2 ClipRayToDesperateScreen(Vector2 start, Vector2 dir, float maxDist, float marginX = 48f, float marginY = 54f)
    {
        GetDesperateScreenWorldBounds(marginX, marginY, out float minX, out float maxX, out float minY, out float maxY);
        Vector2 origin = new(Math.Clamp(start.X, minX, maxX), Math.Clamp(start.Y, minY, maxY));
        Vector2 d = dir.SafeNormalize(Vector2.UnitX);
        float tMax = Math.Max(1f, maxDist);

        if (d.X > 0.0001f) tMax = Math.Min(tMax, (maxX - origin.X) / d.X);
        else if (d.X < -0.0001f) tMax = Math.Min(tMax, (minX - origin.X) / d.X);

        if (d.Y > 0.0001f) tMax = Math.Min(tMax, (maxY - origin.Y) / d.Y);
        else if (d.Y < -0.0001f) tMax = Math.Min(tMax, (minY - origin.Y) / d.Y);

        tMax = Math.Max(0f, tMax);
        return new Vector2(
            Math.Clamp(origin.X + d.X * tMax, minX, maxX),
            Math.Clamp(origin.Y + d.Y * tMax, minY, maxY)
        );
    }

    // =========================================================================
    // ВХОД В DESPERATE (АКТ 1: "THE GODS ARE WATCHING" ПОВЕРХ HUD -> 80% БЕЛАЯ АРЕНА)
    // =========================================================================
    internal void BeginPhase3Desperate(Player target)
    {
        ResetPhase3DesperateState();
        ResetPhase3VoidState();
        ResetPhase2AbyssState(enteringPhase2: false);
        ResetPhase3TransitionState();
        ResetAttackTransientState();
        ClearTransientAttackProjectiles(includeWards: true);

        Vector2 rawCenter = (!Main.dedServ && Main.screenWidth > 64 && Main.screenHeight > 64)
            ? (Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f))
            : target.Center;

        float safeWorldPadX = (!Main.dedServ ? Main.screenWidth * 0.62f : 1140f) + 700f;
        float safeWorldPadY = (!Main.dedServ ? Main.screenHeight * 0.62f : 640f) + 700f;
        if (Main.rightWorld - Main.leftWorld > safeWorldPadX * 2f)
            rawCenter.X = Math.Clamp(rawCenter.X, Main.leftWorld + safeWorldPadX, Main.rightWorld - safeWorldPadX);
        if (Main.bottomWorld - Main.topWorld > safeWorldPadY * 2f)
            rawCenter.Y = Math.Clamp(rawCenter.Y, Main.topWorld + safeWorldPadY, Main.bottomWorld - safeWorldPadY);

        _despArenaCenter = rawCenter;
        _despInitialized = true;
        _despStage = Phase3DesperateStage.Act1_GodsIntro;
        _despStageTick = 0;

        _despOverHudWhiteAlpha = 1.0f;
        _despOverHudTextAlpha = 0f;
        _despOverHudText = "THE GODS ARE WATCHING";
        _despOverHudDarkTheme = false;

        NPC.life = 1;
        NPC.hide = false;
        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        NPC.rotation = 0f;
        NPC.velocity = Vector2.Zero;

        if (target.active && !target.dead)
        {
            target.Center = _despArenaCenter;
            target.oldPosition = target.position;
            target.velocity = Vector2.Zero;
            if (target.dashDelay > 0) target.dashDelay = 0;
            target.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(_despArenaCenter);
        }

        int startSec = Main.rand.Next(8);
        NPC.Center = _despArenaCenter + SectorUnitVector(startSec) * 340f;
        NPC.oldPosition = NPC.position;
        NPC.spriteDirection = _despArenaCenter.X >= NPC.Center.X ? 1 : -1;
        SetAnimState(MinaAnimState.Hover, forceRestart: true);

        _despMinaState = DesperateMinaEvasionState.Hover;
        _despMinaStateTick = 0;
        _despMinaStateDuration = 28;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.15f, Pitch = -0.58f }, _despArenaCenter);
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.85f, Pitch = -0.32f }, _despArenaCenter);
        }

        NPC.netUpdate = true;
    }

    internal void BeginPhase3DesperateAtStage2(Player target, bool startAtWormhole = false)
    {
        BeginPhase3Desperate(target);
        _despOverHudWhiteAlpha = 0f;
        _despOverHudTextAlpha = 0f;
        _despOverHudText = string.Empty;
        _despAct1Hits = DesperateAct1HitsTarget;
        _despGlyphRevealRatio = 1f;
        _despGlyphRevealTarget = 1f;

        if (startAtWormhole)
            EnterDesperateAct3EyesWormhole(target);
        else
            EnterDesperateAct2EyeFlashes(target);
    }

    internal void BeginPhase3DesperateAtAct3(Player target)
    {
        BeginPhase3Desperate(target);
        _despOverHudWhiteAlpha = 0f;
        _despOverHudTextAlpha = 0f;
        _despOverHudText = string.Empty;
        _despAct1Hits = DesperateAct1HitsTarget;
        _despGlyphRevealRatio = 1f;
        _despGlyphRevealTarget = 1f;
        EnterDesperateAct3VoidGetReady(target);
    }

    // =========================================================================
    // ГЛАВНЫЙ ЦИКЛ DESPERATE (АКТ 1: ОХОТА НА УВОРАЧИВАЮЩУЮСЯ МИНУ)
    // =========================================================================
    private void RunPhase3Desperate(Player target)
    {
        if (!_despInitialized || _despArenaCenter == Vector2.Zero)
            BeginPhase3Desperate(target);

        if (!_readyToDie)
        {
            NPC.life = 1;
            NPC.dontTakeDamage = true;
        }
        NPC.damage = 0;
        _despStageTick++;

        if (_despHitPop01 > 0f) _despHitPop01 = Math.Max(0f, _despHitPop01 - 0.08f);
        if (_despAzureGlyphFlash > 0f) _despAzureGlyphFlash = Math.Max(0f, _despAzureGlyphFlash - 0.042f);
        if (_despPlayerDashCooldown > 0) _despPlayerDashCooldown--;
        if (_despMinaHitInvulnTicks > 0) _despMinaHitInvulnTicks--;
        if (_despMinaReflexCooldown > 0) _despMinaReflexCooldown--;
        _despGlyphRevealRatio = MathHelper.Lerp(_despGlyphRevealRatio, _despGlyphRevealTarget, 0.14f);

        // Обновляем 4-тиковый буфер диагонального WASD
        if (!Main.dedServ && Main.LocalPlayer is { active: true, dead: false } lp)
        {
            int curHeld = GetSectorFromHeldWASD(lp);
            if (curHeld >= 0 && (curHeld & 1) == 1)
            {
                _despLastDiagSector = curHeld;
                _despLastDiagAge = 0;
            }
            else if (_despLastDiagAge < 60)
            {
                _despLastDiagAge++;
            }
        }

        // Тикаем все 3 буфера VFX игрока (росчерки, порталы запуска, полные ThroughPierce-взрывы!)
        TickDesperateVfxBuffers();

        switch (_despStage)
        {
            case Phase3DesperateStage.Act1_GodsIntro:
                TickDesperateAct1GodsIntro(target);
                break;

            case Phase3DesperateStage.Act1_HuntMina:
                TickDesperateAct1HuntMina(target);
                break;

            case Phase3DesperateStage.Act1_CompleteClimax:
                TickDesperateAct1CompleteClimax(target);
                break;

            case Phase3DesperateStage.Act2_EyeFlashes:
                TickDesperateAct2EyeFlashes(target);
                break;

            case Phase3DesperateStage.Act2_CosmicChase:
                TickDesperateAct2CosmicChase(target);
                break;

            case Phase3DesperateStage.Act2_MinaVanish:
                TickDesperateAct2MinaVanish(target);
                break;

            case Phase3DesperateStage.Act2_WhiteGlitchPortal:
                TickDesperateAct2WhiteGlitchPortal(target);
                break;

            case Phase3DesperateStage.Act3_EyesWormhole:
                TickDesperateAct3EyesWormhole(target);
                break;

            case Phase3DesperateStage.Act3_BlackGlitchPortal:
                TickDesperateAct3BlackGlitchPortal(target);
                break;

            case Phase3DesperateStage.Act3_VoidIntroGetReady:
                TickDesperateAct3VoidGetReady(target);
                break;

            case Phase3DesperateStage.Act3_VoidChase:
                TickDesperateAct3VoidChase(target);
                break;

            case Phase3DesperateStage.Act3_StarDuel:
                TickDesperateAct3StarDuel(target);
                break;

            case Phase3DesperateStage.Act3_StarSplit:
                TickDesperateAct3StarSplit(target);
                break;

            case Phase3DesperateStage.Act3_FinalBallisticLunge:
                TickDesperateAct3FinalBallisticLunge(target);
                break;

            case Phase3DesperateStage.Act3_Final3DCollision:
                TickDesperateAct3Final3DCollision(target);
                break;

            case Phase3DesperateStage.Act3_WhiteBlackClimax:
                TickDesperateAct3WhiteBlackClimax(target);
                break;

            case Phase3DesperateStage.Act3_VictoryWhiteout:
                TickDesperateAct3VictoryWhiteout(target);
                break;

            case Phase3DesperateStage.Act3_VictoryReturnFade:
                TickDesperateAct3VictoryReturnFade(target);
                break;

            case Phase3DesperateStage.Act3_FailInstantKill:
                TickDesperateAct3FailInstantKill(target);
                break;
        }
    }

    private void TickDesperateVfxBuffers()
    {
        // 1. Росчерки рывков
        for (int i = _despPlayerSlashCount - 1; i >= 0; i--)
        {
            _despPlayerSlashes[i].Age++;
            if (_despPlayerSlashes[i].Age >= _despPlayerSlashes[i].MaxAge)
                _despPlayerSlashes[i] = _despPlayerSlashes[--_despPlayerSlashCount];
        }

        // 2. Порталы запуска рывка (1-в-1 `MinaTransientVfxProjectile` Mode 0: в первые 6 тиков бьют сапфировые иглы и пыль назад!)
        for (int i = _despLaunchPortalCount - 1; i >= 0; i--)
        {
            ref DesperateLaunchPortal p = ref _despLaunchPortals[i];
            if (!Main.dedServ && p.Age <= 6)
            {
                float backAngle = p.DashAngle + MathHelper.Pi;
                Vector2 backDir = backAngle.ToRotationVector2();
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: p.OriginWorld + backDir * (p.Age * 6f),
                    count: 7,
                    minSpeed: 10f,
                    maxSpeed: 32f,
                    glowColor: new Color(20, 148, 255),
                    coreColor: Color.White,
                    drag: 0.88f,
                    minLife: 12,
                    maxLife: 24,
                    lengthScale: 1.25f,
                    coneAngle: backAngle,
                    coneSpread: 0.90f
                );

                for (int d = 0; d < 5; d++)
                {
                    Vector2 vel = backDir.RotatedByRandom(0.55f) * Main.rand.NextFloat(8f, 22f);
                    Dust dust = Dust.NewDustPerfect(
                        p.OriginWorld + Main.rand.NextVector2Circular(22f, 22f),
                        DustID.UltraBrightTorch, vel, 25,
                        d % 2 == 0 ? new Color(18, 128, 255) : new Color(128, 236, 255),
                        Main.rand.NextFloat(1.3f, 2.2f)
                    );
                    dust.noGravity = true;
                }
            }

            p.Age++;
            if (p.Age >= p.MaxAge)
                _despLaunchPortals[i] = _despLaunchPortals[--_despLaunchPortalCount];
        }

        // 3. Полный 1-в-1 `TickPierce` для каждого `palmHit` по Мине (8 тиков компрессии -> взрыв лазеров и молний из спины Мины!)
        for (int i = _despPierceEruptionCount - 1; i >= 0; i--)
        {
            ref DesperatePierceEruption e = ref _despPierceEruptions[i];
            Vector2 axis = e.ExitAngle.ToRotationVector2();

            // Во время 8 тиков компрессии точка пробития следует ровно за спиной Мины!
            if (e.Age <= DesperatePierceImpactCharge && NPC.active)
                e.ExitWorldPos = NPC.Center + axis * 32f;

            if (!Main.dedServ)
            {
                Vector2 at = e.ExitWorldPos;
                int tick = e.Age - DesperatePierceImpactCharge;
                Color azure = new(20, 148, 255);
                Color cyan = new(96, 232, 255);

                if (e.Age == 0)
                {
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.34f }, at);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, axis, 11f, 22f, 7, 2200f, "DespPlayerPrimer"));
                    EffectDrawing.SpawnParallaxNeedleWave(at, 19, 5f, 16f, azure, Color.White,
                        drag: 0.76f, minLife: 6, maxLife: 10, coneAngle: e.ExitAngle, coneSpread: 1.45f);
                }

                if (tick < 0)
                {
                    ScreenPostProcessSystem.RequestFocusWarp(at, 0.9f, powerScale: 0.17f, maxRadius: 0.13f);
                }
                else
                {
                    if (tick == 0)
                    {
                        MinaAudio.PlayOneShot(MinaCue.ThroughPierceHit, at);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, axis, 39f, 17f, 28, 2600f, "DespPlayerDischarge"));
                        ScreenPostProcessSystem.TriggerFisheye(at, -0.57f, 1.18f, 0.15f);
                        ScreenPostProcessSystem.RequestSoftScreenFlash(azure, 0.30f, 1, 12, at);
                        ScreenPostProcessSystem.TriggerImpactFrame(at, ticks: _despAct1Hits >= DesperateAct1HitsTarget ? 4 : 2, withDesaturate: false);
                        ScreenPostProcessSystem.TriggerBlackFlash(at, angle: e.ExitAngle, intensity: _despAct1Hits >= DesperateAct1HitsTarget ? 1.0f : 0.82f, durationTicks: _despAct1Hits >= DesperateAct1HitsTarget ? 16 : 10);

                        EffectDrawing.SpawnParallaxNeedleWave(at, 74, 25f, 78f, azure, cyan,
                            drag: 0.94f, minLife: 16, maxLife: 34, lengthScale: 2.1f, coneAngle: e.ExitAngle, coneSpread: 1.28f);
                        EffectDrawing.SpawnParallaxNeedleWave(at, 38, 45f, 106f, cyan, Color.White,
                            drag: 0.95f, minLife: 12, maxLife: 24, lengthScale: 2.7f, coneAngle: e.ExitAngle, coneSpread: 0.39f);
                    }

                    if (tick is 0 or 5 or 11)
                    {
                        Vector2 focus = at + axis * (24f + tick * 28f);
                        ScreenPostProcessSystem.TriggerPixelSort(focus, tick == 0 ? 1.0f : 0.76f, e.ExitAngle,
                            threshold: 0.065f, streakLength: tick == 0 ? 0.39f : 0.28f, decay: 0.16f);
                        if (tick > 0)
                        {
                            EffectDrawing.SpawnParallaxNeedleWave(focus, 20, 18f, 64f, azure, Color.White,
                                minLife: 10, maxLife: 21, lengthScale: 1.9f, coneAngle: e.ExitAngle, coneSpread: 0.91f);
                        }
                    }

                    if (tick < 14)
                    {
                        for (int d = 0; d < 5; d++)
                        {
                            Vector2 dir = axis.RotatedByRandom(0.58f);
                            Dust dust = Dust.NewDustPerfect(at + dir * (tick * 29f + 5f),
                                DustID.UltraBrightTorch,
                                dir * Main.rand.NextFloat(15f, 50f), 12,
                                d % 3 == 0 ? Color.White : (d % 2 == 0 ? cyan : azure),
                                Main.rand.NextFloat(1.4f, 3.0f));
                            dust.noGravity = true;
                        }
                    }
                }
            }

            e.Age++;
            if (e.Age >= e.MaxAge)
                _despPierceEruptions[i] = _despPierceEruptions[--_despPierceEruptionCount];
        }
    }

    private void TickDesperateAct1GodsIntro(Player target)
    {
        float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 3.4f) * 6f;
        NPC.Center = ClampPointToDesperateScreen(NPC.Center + new Vector2(0f, bob * 0.08f));
        NPC.velocity = Vector2.Zero;
        NPC.spriteDirection = _despArenaCenter.X >= NPC.Center.X ? 1 : -1;
        SetAnimState(MinaAnimState.Hover);

        if (_despStageTick <= DesperateGodsIntroHoldTicks)
        {
            _despOverHudWhiteAlpha = 1.0f;
            float textIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp((_despStageTick - 6) / 14f, 0f, 1f));
            float textOut = MathHelper.SmoothStep(1f, 0f, Math.Clamp((_despStageTick - (DesperateGodsIntroHoldTicks - 14)) / 14f, 0f, 1f));
            _despOverHudTextAlpha = textIn * textOut;
        }
        else
        {
            float fadeU = Math.Clamp((_despStageTick - DesperateGodsIntroHoldTicks) / (float)(DesperateGodsIntroTotalTicks - DesperateGodsIntroHoldTicks), 0f, 1f);
            _despOverHudWhiteAlpha = MathF.Pow(1f - fadeU, 1.5f);
            _despOverHudTextAlpha = 0f;
        }

        if (_despStageTick >= DesperateGodsIntroTotalTicks)
        {
            _despOverHudWhiteAlpha = 0f;
            _despOverHudTextAlpha = 0f;
            _despOverHudText = string.Empty;
            _despStage = Phase3DesperateStage.Act1_HuntMina;
            _despStageTick = 0;
            _despMinaState = DesperateMinaEvasionState.Hover;
            _despMinaStateTick = 0;
            _despMinaStateDuration = 28;
            NPC.netUpdate = true;
        }
    }

    // =========================================================================
    // АКТ 1: СВОБОДНАЯ ОХОТА НА МИНУ (ИГРОК ДЕЛАЕТ 1-В-1 РЫВКИ МИНЫ, МИНА ХАОТИЧНО УВОРАЧИВАЕТСЯ!)
    // =========================================================================
    private void TickDesperateAct1HuntMina(Player target)
    {
        // 1. Обновляем активный 1-в-1 рывок самого игрока (и проверяем пробитие Мины!)
        TickDesperateAct1PlayerDash(target);

        // 2. Обновляем хаотичные увороты Мины по всему 80%-экрану!
        TickDesperateAct1MinaEvasion(target);
    }

    internal void OnPhase3DesperateDashInput(Player player)
    {
        if (!IsPhase3DesperateReady || player.dead)
            return;

        if (_despDashHandledUpdate == Main.GameUpdateCount)
            return;
        _despDashHandledUpdate = Main.GameUpdateCount;

        if (_despStage == Phase3DesperateStage.Act3_StarDuel)
        {
            HandleDesperateAct3StarDuelDash(player);
            return;
        }

        if (_despStage == Phase3DesperateStage.Act3_FinalBallisticLunge)
        {
            HandleDesperateAct3FinalBallisticDash(player);
            return;
        }

        if (_despStage != Phase3DesperateStage.Act1_HuntMina)
            return;

        if (_despPlayerDashing || _despPlayerDashCooldown > 0)
            return;

        // Определяем выбранное игроком направление (W/A/S/D/WA/WD/SA/SD с 4-тиковым диагональным грейсом!)
        int heldSector = GetSectorFromHeldWASD(player);
        int chosenSector;
        if (heldSector >= 0)
        {
            // Если игрок только что отпустил одну из 2 диагональных клавиш в пределах 4 тиков, сохраняем диагональ!
            if ((heldSector & 1) == 0 && _despLastDiagSector >= 0 && _despLastDiagAge <= 4)
            {
                int diff = Math.Abs(heldSector - _despLastDiagSector);
                if (diff == 1 || diff == 7)
                    chosenSector = _despLastDiagSector;
                else
                    chosenSector = heldSector;
            }
            else
            {
                chosenSector = heldSector;
            }
        }
        else if (!Main.dedServ)
        {
            Vector2 toMouse = Main.MouseWorld - player.Center;
            chosenSector = toMouse.LengthSquared() > 16f
                ? GetSectorFromVector(toMouse)
                : (player.direction >= 0 ? 2 : 6);
        }
        else
        {
            chosenSector = player.direction >= 0 ? 2 : 6;
        }

        LaunchDesperatePlayerMinaDash(player, chosenSector);
    }

    /// <summary>
    /// Запускает 1-в-1 рывок Мины ОТ ЛИЦА ИГРОКА (в сапфирово-лазурно-белой палитре):
    /// одинаково мощный и при попадании, и при промахе — с порталом запуска, молниями из спины,
    /// разрывом пространства MinaRupture, иглами, PixelSort и Fisheye!
    /// </summary>
    private void LaunchDesperatePlayerMinaDash(Player player, int sector)
    {
        Vector2 start = ClampPointToDesperateScreen(player.Center, marginX: 38f, marginY: 46f);
        Vector2 dir = SectorUnitVector(sector);
        Vector2 end = ClipRayToDesperateScreen(start, dir, DesperatePlayerDashDistancePx, marginX: 38f, marginY: 46f);
        float dashAngle = dir.ToRotation();

        _despPlayerDashing = true;
        _despPlayerDashTick = 0;
        _despPlayerSlideTick = 0;
        _despPlayerDashCooldown = DesperatePlayerDashCooldownTicks;
        _despPlayerCurrentDashHit = false;
        _despPlayerDashStart = start;
        _despPlayerDashEnd = end;
        _despPlayerDashDir = dir;
        _despPlayerDashAngle = dashAngle;

        player.direction = dir.X >= 0f ? 1 : -1;
        player.GetModPlayer<MinaPhase3ScreenLockPlayer>().GrantVirtualDashParryProtection(18);

        // 1-в-1 ПОРТАЛ ЗАПУСКА МИНЫ (2.5D пентаграмма, 3D гироскоп, AbyssWindow, 16 лучей отдачи,
        // 4 каскадных 2.5D shockwave назад, CrimsonLightning + 3 UltraHDLightning ИЗ СПИНЫ ИГРОКА!)
        AddDesperateLaunchPortal(start, dashAngle, maxAge: 32);
        AddDesperatePlayerSlash(start, end, Vector2.Lerp(start, end, 0.5f), connectedHit: false, maxAge: 22);

        // 1-в-1 `EmitSignatureDashLaunchVfx` в сапфирово-лазурно-белой палитре!
        if (!Main.dedServ)
        {
            Vector2 backward = -dir;
            float backAngle = dashAngle + MathHelper.Pi;

            MinaAudio.PlayOneShot(MinaCue.SuddenStrikeLaunch, start);
            SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.96f, Pitch = 0.34f }, start);
            PulseCamera(start, backward, strength: 15.5f, vibrationCps: 18f, frames: 13);

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: start,
                count: 48,
                minSpeed: 14f,
                maxSpeed: 42f,
                glowColor: new Color(18, 128, 255),
                coreColor: Color.White,
                drag: 0.89f,
                minLife: 18,
                maxLife: 34,
                lengthScale: 1.48f,
                coneAngle: backAngle,
                coneSpread: 1.15f
            );
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: start,
                count: 26,
                minSpeed: 8f,
                maxSpeed: 28f,
                glowColor: new Color(92, 228, 255),
                coreColor: Color.White,
                drag: 0.86f,
                minLife: 14,
                maxLife: 24,
                lengthScale: 1.05f,
                coneAngle: backAngle,
                coneSpread: 1.55f
            );

            ScreenPostProcessSystem.TriggerPixelSort(
                worldCenter: start,
                strength: 0.82f,
                angle: backAngle,
                threshold: 0.12f,
                streakLength: 0.25f,
                decay: 0.16f
            );
            ScreenPostProcessSystem.TriggerFisheye(start, strength: -0.34f, radius: 1.05f, decay: 0.16f);
            ScreenPostProcessSystem.TriggerEdgeDepth(start, strength: 0.52f, radius: 1.22f, decay: 0.16f);

            for (int d = 0; d < 32; d++)
            {
                Vector2 sprayDir = backward.RotatedByRandom(0.72f);
                Dust dust = Dust.NewDustPerfect(
                    start + Main.rand.NextVector2Circular(18f, 18f),
                    DustID.UltraBrightTorch,
                    sprayDir * Main.rand.NextFloat(7f, 26f),
                    Alpha: 20,
                    newColor: d % 3 == 0 ? Color.White : (d % 2 == 0 ? new Color(24, 152, 255) : new Color(92, 228, 255)),
                    Scale: Main.rand.NextFloat(1.4f, 2.5f)
                );
                dust.noGravity = true;
            }
        }

        // Рефлекторный уворот Мины: если игрок бросился прямо на неё — иногда (35%) пытается выскользнуть боковым рывком (до 40% экрана)!
        if (_despMinaState == DesperateMinaEvasionState.Hover && _despMinaHitInvulnTicks <= 0 && _despMinaReflexCooldown <= 0)
        {
            Vector2 toMina = NPC.Center - start;
            float dist = toMina.Length();
            if (dist > 170f && Vector2.Dot(toMina / dist, dir) > 0.72f && Main.rand.NextFloat() < 0.35f)
            {
                _despMinaReflexCooldown = 56;
                _despMinaDoubleFeintUsed = false;
                LaunchDesperateMinaEvasiveDash(player, perpendicularDodgeDir: new Vector2(-dir.Y, dir.X) * (Main.rand.NextBool() ? 1f : -1f));
            }
        }
    }

    private void TickDesperateAct1PlayerDash(Player target)
    {
        if (_despPlayerDashing)
        {
            _despPlayerDashTick++;
            float u = Math.Clamp(_despPlayerDashTick / (float)DesperatePlayerDashTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.75f);

            Vector2 prevPos = target.Center;
            Vector2 nextPos = ClampPointToDesperateScreen(Vector2.Lerp(_despPlayerDashStart, _despPlayerDashEnd, ease), marginX: 38f, marginY: 46f);

            if (target.active && !target.dead)
            {
                target.Center = nextPos;
                target.velocity = nextPos - prevPos;
                target.fallStart = (int)(target.position.Y / 16f);
                target.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(nextPos);
            }

            // 1-в-1 разрыв пространства `MinaRupture` + направленный MotionBlur + иглы вдоль рывка!
            if (!Main.dedServ)
            {
                MinaRupture.Trace(_despPlayerDashStart, nextPos, palm: true);
                Vector2 velUv = Vector2.Clamp(-_despPlayerDashDir * 0.016f, new Vector2(-0.022f), new Vector2(0.022f));
                ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
                {
                    Active = true,
                    PlayerWorldCenter = nextPos,
                    VelocityUv = velUv,
                    MotionBlurStrength = 0.22f
                });

                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: Vector2.Lerp(prevPos, nextPos, 0.5f),
                    count: 5,
                    minSpeed: 4f,
                    maxSpeed: 16f,
                    glowColor: new Color(24, 152, 255),
                    coreColor: Color.White,
                    drag: 0.85f,
                    minLife: 8,
                    maxLife: 14,
                    lengthScale: 1.15f,
                    coneAngle: _despPlayerDashAngle + MathHelper.Pi,
                    coneSpread: 0.65f
                );
            }

            // Увеличенный отзывчивый хитбокс удара по Мине (120×136 AABB + ширина луча 94 px)!
            if (!_despPlayerCurrentDashHit && _despMinaHitInvulnTicks <= 0 && NPC.active)
            {
                float cp = 0f;
                bool hit = Collision.CheckAABBvLineCollision(
                        NPC.Center - new Vector2(60f, 68f),
                        new Vector2(120f, 136f),
                        prevPos,
                        nextPos,
                        94f,
                        ref cp
                    )
                    || Vector2.DistanceSquared(nextPos, NPC.Center) <= 94f * 94f;

                if (hit)
                    TriggerDesperatePlayerPalmHitOnMina(target);
            }

            if (_despPlayerDashTick >= DesperatePlayerDashTicks)
            {
                _despPlayerDashing = false;
                _despPlayerSlideTick = DesperatePlayerSlideTicks;
                if (target.active && !target.dead)
                    target.velocity = _despPlayerDashDir * 16f;
            }
            return;
        }

        if (_despPlayerSlideTick > 0)
        {
            _despPlayerSlideTick--;
            if (target.active && !target.dead)
            {
                Vector2 prevSlide = target.Center;
                target.velocity *= 0.72f;
                Vector2 clamped = ClampPointToDesperateScreen(target.Center + target.velocity, marginX: 38f, marginY: 46f);
                target.Center = clamped;
                target.fallStart = (int)(target.position.Y / 16f);
                target.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(clamped);

                // Короткое доводящее окно хитбокса на первых 2 тиках проскока (не обижает при касании на излёте!)
                if (_despPlayerSlideTick >= DesperatePlayerSlideTicks - 2
                    && _despStage == Phase3DesperateStage.Act1_HuntMina
                    && !_despPlayerCurrentDashHit
                    && _despMinaHitInvulnTicks <= 0
                    && NPC.active)
                {
                    float cp = 0f;
                    bool grazeHit = Collision.CheckAABBvLineCollision(
                            NPC.Center - new Vector2(60f, 68f),
                            new Vector2(120f, 136f),
                            prevSlide,
                            clamped,
                            94f,
                            ref cp
                        )
                        || Vector2.DistanceSquared(clamped, NPC.Center) <= 94f * 94f;
                    if (grazeHit)
                        TriggerDesperatePlayerPalmHitOnMina(target);
                }
            }
        }
    }

    /// <summary>
    /// ПОПАДАНИЕ ИГРОКА ПО МИНЕ: запускает 1-в-1 полный набор `palmHit` / `ThroughPierceEruption`
    /// (8 тиков компрессии + вспышка + лазеры + 17 лезвий + 5 гигантских молний из спины Мины + 8 shockwave-колец),
    /// проявляет очередную волну лазурных глифов и отбрасывает Мину!
    /// </summary>
    private void TriggerDesperatePlayerPalmHitOnMina(Player player)
    {
        _despPlayerCurrentDashHit = true;
        _despMinaHitInvulnTicks = 24;

        _despAct1Hits = Math.Min(DesperateAct1HitsTarget, _despAct1Hits + 1);
        _despHitPop01 = 1.0f;

        // Проявляем следующую волну лазурных глифов + яркая вспышка всех проявленных глифов!
        _despGlyphRevealTarget = Math.Clamp(_despAct1Hits / (float)DesperateAct1HitsTarget, 0f, 1f);
        _despGlyphCharOffset++;
        _despAzureGlyphFlash = 1.0f;

        // Обновляем последний росчерк как подтверждённый хит
        if (_despPlayerSlashCount > 0)
        {
            ref DesperatePlayerSlash sl = ref _despPlayerSlashes[_despPlayerSlashCount - 1];
            sl.ConnectedHit = true;
            sl.ImpactWorld = NPC.Center;
            sl.MaxAge = 34;
        }

        // ЗАПУСКАЕМ ПОЛНЫЙ 1-В-1 `palmHit` / `ThroughPierceEruption` ИЗ СПИНЫ МИНЫ!
        Vector2 exitWorld = NPC.Center + _despPlayerDashDir * 32f;
        AddDesperatePierceEruption(exitWorld, dashHitOrigin: NPC.Center, _despPlayerDashAngle);

        // Отбрасываем Мину в hit-recoil!
        _despMinaState = DesperateMinaEvasionState.HitRecoil;
        _despMinaStateTick = 0;
        _despMinaStateDuration = 26;
        NPC.velocity = _despPlayerDashDir * 26f;
        NPC.rotation = MathHelper.Clamp(_despPlayerDashDir.X * 0.40f, -0.40f, 0.40f);
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item37 with { Volume = 1.12f, Pitch = 0.24f + _despAct1Hits * 0.12f }, NPC.Center);
        }

        if (_despAct1Hits >= DesperateAct1HitsTarget)
        {
            _despStage = Phase3DesperateStage.Act1_CompleteClimax;
            _despStageTick = 0;
            _despAzureGlyphFlash = 1.0f;
            BroadcastLine("You turned my own axiom against me...?!", new Color(24, 152, 255));
        }

        NPC.netUpdate = true;
    }

    // =========================================================================
    // УСИЛЕННЫЕ РЫВКИ МИНЫ (ДЛИНА ДО 40% ЭКРАНА, НЕ БЛИЖЕ ~150 PX К ИГРОКУ, БЕЗ БЕГА ПО ТРЕУГОЛЬНИКУ!)
    // =========================================================================
    private void LaunchDesperateMinaEvasiveDash(Player target, Vector2? perpendicularDodgeDir = null, bool isDoubleFeintFollowup = false)
    {
        GetDesperateScreenWorldBounds(screenMarginX: 78f, screenMarginY: 86f, out float minX, out float maxX, out float minY, out float maxY);
        Vector2 screenCenter = new((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        float screenSpanW = Math.Max(600f, maxX - minX);
        float minDashPx = screenSpanW * DesperateMinaDashMinScreenFrac; // ~22% ширины экрана
        float maxDashPx = screenSpanW * DesperateMinaDashMaxScreenFrac; // ровно 40% ширины экрана!

        Vector2 awayFromPlayer = (NPC.Center - target.Center).SafeNormalize(Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2());
        Vector2 tangent = new(-awayFromPlayer.Y, awayFromPlayer.X);

        Vector2 bestDest = NPC.Center;
        float bestScore = float.NegativeInfinity;

        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector2 dir;
            float hopLen;

            if (attempt == 0 && perpendicularDodgeDir.HasValue)
            {
                dir = perpendicularDodgeDir.Value.SafeNormalize(tangent);
                hopLen = Main.rand.NextFloat(minDashPx * 1.15f, maxDashPx);
            }
            else if (attempt < 5)
            {
                // Фланговый обход вокруг игрока под рваным углом (как усиленные рывки 2-й фазы!)
                float side = Main.rand.NextBool() ? 1f : -1f;
                dir = (tangent * side + awayFromPlayer * Main.rand.NextFloat(-0.20f, 0.50f)).SafeNormalize(tangent);
                hopLen = Main.rand.NextFloat(minDashPx, maxDashPx);
            }
            else if (attempt < 8)
            {
                // Резкий слом траектории относительно прошлого рывка (особенно на двойном финте!)
                float baseAng = _despMinaLastDashDir.LengthSquared() > 0.01f
                    ? _despMinaLastDashDir.ToRotation()
                    : Main.rand.NextFloat(MathHelper.TwoPi);
                float turn = (Main.rand.NextBool() ? 1f : -1f) * Main.rand.NextFloat(0.95f, 2.05f);
                dir = (baseAng + turn).ToRotationVector2();
                hopLen = Main.rand.NextFloat(minDashPx, maxDashPx);
            }
            else
            {
                // Свободный случайный вектор в пределах 22%..40% экрана (мягко подтягивает от самых углов)
                Vector2 toMid = (screenCenter - NPC.Center).SafeNormalize(Vector2.UnitX);
                dir = (Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2() + toMid * 0.35f).SafeNormalize(Vector2.UnitX);
                hopLen = Main.rand.NextFloat(minDashPx, maxDashPx);
            }

            Vector2 cand = ClampPointToDesperateScreen(NPC.Center + dir * hopLen, marginX: 78f, marginY: 86f);
            Vector2 realDelta = cand - NPC.Center;
            float moveDist = realDelta.Length();
            if (moveDist < minDashPx * 0.65f)
                continue;

            // Жёсткий потолок: рывок Мины НИКОГДА не превышает 40% ширины экрана!
            if (moveDist > maxDashPx)
            {
                realDelta = Vector2.Normalize(realDelta) * maxDashPx;
                cand = NPC.Center + realDelta;
                moveDist = maxDashPx;
            }

            Vector2 moveDir = realDelta / moveDist;
            float playerDist = Vector2.Distance(cand, target.Center);

            // Максимально близко к игроку — в районе ~150 px (ближе жёстко штрафуем!),
            // держимся в сочной боевой дистанции 150..560 px от игрока!
            float score = moveDist * 0.55f;
            if (playerDist < DesperateMinaMinPlayerDistPx)
                score -= (DesperateMinaMinPlayerDistPx - playerDist) * 4.5f;
            else if (playerDist > 580f)
                score -= (playerDist - 580f) * 0.65f;
            else
                score += 110f;

            if (_despMinaLastDashDir.LengthSquared() > 0.01f)
            {
                float dot = Vector2.Dot(moveDir, _despMinaLastDashDir);
                // Штрафуем откат ровно назад (пинг-понг) и движение строго по старой линии
                if (dot < -0.72f) score -= 140f;
                else if (isDoubleFeintFollowup && MathF.Abs(dot) < 0.55f) score += 75f; // На двойном финте — резкий угол ~90°!
            }

            // Лёгкий бонус за отход от самых стенок, чтобы не застревать у границы
            float edgeClearX = Math.Min(cand.X - minX, maxX - cand.X);
            float edgeClearY = Math.Min(cand.Y - minY, maxY - cand.Y);
            if (edgeClearX < 40f || edgeClearY < 40f)
                score -= 55f;

            if (score > bestScore)
            {
                bestScore = score;
                bestDest = cand;
            }
        }

        _despMinaState = DesperateMinaEvasionState.EvasiveDash;
        _despMinaStateTick = 0;
        _despMinaStateDuration = Main.rand.Next(6, 9); // Быстрые, резкие 6–8 тиковые рывки до 40% экрана!
        _despMinaDashStart = NPC.Center;
        _despMinaDashEnd = bestDest;
        Vector2 delta = bestDest - NPC.Center;
        _despMinaLastDashDir = delta.LengthSquared() > 4f ? Vector2.Normalize(delta) : _despMinaLastDashDir;
        _despMinaDashAngle = delta.LengthSquared() > 4f ? delta.ToRotation() : (target.Center - NPC.Center).ToRotation();

        NPC.spriteDirection = delta.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.SnapDash, 1);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with
            {
                Volume = 0.54f,
                Pitch = Main.rand.NextFloat(0.45f, 0.88f),
                PitchVariance = 0f,
                MaxInstances = 2,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, NPC.Center);

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: NPC.Center,
                count: 16,
                minSpeed: 8f,
                maxSpeed: 26f,
                glowColor: Visuals.Palette.AmuletRuby,
                coreColor: Visuals.Palette.ObsidianVoid,
                drag: 0.87f,
                minLife: 9,
                maxLife: 16,
                lengthScale: 1.10f,
                coneAngle: _despMinaDashAngle + MathHelper.Pi,
                coneSpread: 0.90f
            );
        }

        NPC.netUpdate = true;
    }

    private void TickDesperateAct1MinaEvasion(Player target)
    {
        _despMinaStateTick++;

        switch (_despMinaState)
        {
            case DesperateMinaEvasionState.Hover:
            {
                float t = Main.GlobalTimeWrappedHourly;
                NPC.velocity *= 0.84f;
                Vector2 bob = new(MathF.Cos(t * 3.1f) * 1.6f, MathF.Sin(t * 3.8f) * 1.6f);
                NPC.Center = ClampPointToDesperateScreen(NPC.Center + NPC.velocity + bob, marginX: 74f, marginY: 82f);
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.24f);
                NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;
                SetAnimState(MinaAnimState.Hover);

                // На 6 тиков реже: ждём 22..36 тиков (и при близком сближении < 150 px — минимум 16 тиков!)
                bool tooClose = Vector2.DistanceSquared(NPC.Center, target.Center) < 150f * 150f && _despMinaStateTick >= 16;
                if (_despMinaStateTick >= _despMinaStateDuration || tooClose)
                {
                    _despMinaDoubleFeintUsed = false;
                    LaunchDesperateMinaEvasiveDash(target);
                }
                break;
            }

            case DesperateMinaEvasionState.EvasiveDash:
            {
                float u = Math.Clamp(_despMinaStateTick / (float)Math.Max(1, _despMinaStateDuration), 0f, 1f);
                float prevU = Math.Clamp((_despMinaStateTick - 1) / (float)Math.Max(1, _despMinaStateDuration), 0f, 1f);
                float ease = 1f - MathF.Pow(1f - u, 3.4f);
                float prevEase = 1f - MathF.Pow(1f - prevU, 3.4f);

                Vector2 prevPos = Vector2.Lerp(_despMinaDashStart, _despMinaDashEnd, prevEase);
                Vector2 nextPos = ClampPointToDesperateScreen(Vector2.Lerp(_despMinaDashStart, _despMinaDashEnd, ease), marginX: 74f, marginY: 82f);
                NPC.Center = nextPos;
                NPC.velocity = nextPos - prevPos;

                SetAnimFrameDirect(MinaAnimState.SnapDash, u < 0.35f ? 1 : (u < 0.80f ? 2 : 3));
                float tilt = NPC.spriteDirection == 1 ? _despMinaDashAngle : MathHelper.WrapAngle(_despMinaDashAngle - MathHelper.Pi);
                NPC.rotation = MathHelper.Clamp(tilt * 0.28f, -0.32f, 0.32f) * (1f - u * 0.5f);

                if (_despMinaStateTick >= _despMinaStateDuration)
                {
                    NPC.rotation = 0f;
                    // Фишка с двойным финтом (38%): резкий второй короткий рывок под углом ~90° (<= 150 px)!
                    if (!_despMinaDoubleFeintUsed && Main.rand.NextFloat() < 0.38f)
                    {
                        _despMinaDoubleFeintUsed = true;
                        LaunchDesperateMinaEvasiveDash(target, isDoubleFeintFollowup: true);
                    }
                    else
                    {
                        _despMinaDoubleFeintUsed = false;
                        _despMinaState = DesperateMinaEvasionState.Hover;
                        _despMinaStateTick = 0;
                        _despMinaStateDuration = Main.rand.Next(DesperateMinaHoverMinTicks, DesperateMinaHoverMaxTicks);
                    }
                }
                break;
            }

            case DesperateMinaEvasionState.HitRecoil:
            {
                NPC.velocity *= 0.84f;
                NPC.Center = ClampPointToDesperateScreen(NPC.Center + NPC.velocity, marginX: 74f, marginY: 82f);
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.14f);
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);

                if (_despMinaStateTick >= _despMinaStateDuration)
                {
                    NPC.rotation = 0f;
                    _despMinaDoubleFeintUsed = false;
                    LaunchDesperateMinaEvasiveDash(target);
                }
                break;
            }
        }
    }

    private void TickDesperateAct1CompleteClimax(Player target)
    {
        if (_despPlayerDashing || _despPlayerSlideTick > 0)
            TickDesperateAct1PlayerDash(target);

        if (_despStageTick < DesperateAct1MinaTransformTick)
        {
            NPC.velocity *= 0.86f;
            NPC.Center = ClampPointToDesperateScreen(NPC.Center + NPC.velocity, marginX: 74f, marginY: 82f);
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.18f);
            SetAnimState(MinaAnimState.Meditation);
            return;
        }

        // ТИК 24: Мина вспыхивает и оборачивается алой звездой, чтобы по 3D-параболе взмыть вверх в глубину!
        if (!_despMinaAscentActive)
        {
            _despMinaAscentActive = true;
            NPC.hide = true;
            NPC.velocity = Vector2.Zero;

            // Проецируем текущую мировую позицию Мины в нормализованные координаты экрана (-1..1)
            Vector2 startNorm = Vector2.Zero;
            if (!Main.dedServ && Main.screenWidth > 64 && Main.screenHeight > 64)
            {
                Vector2 sc = Vector2.Transform(NPC.Center - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
                Vector2 halfSc = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
                // Инвертируем проекцию ProjectDesperateStarPoint (0.36 * invZ при z = 0.95)
                float factor = 0.95f / 0.36f;
                startNorm = new Vector2(
                    Math.Clamp(((sc.X - halfSc.X) / Math.Max(1f, Main.screenWidth)) * factor, -1.25f, 1.25f),
                    Math.Clamp(((sc.Y - halfSc.Y) / Math.Max(1f, Main.screenHeight)) * factor, -1.05f, 1.05f)
                );
            }

            _despMinaAscentStartNorm = startNorm;
            _despMinaAscentArcSide = startNorm.X >= 0f ? -1f : 1f;
            _despMinaStarNorm = startNorm;
            _despMinaStarZ = 0.95f;
            _despMinaVanishFlash01 = 1.0f;
            _despMinaTrailCount = 0;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Volume = 1.10f, Pitch = 0.35f }, NPC.Center);
                SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.95f, Pitch = 0.25f }, NPC.Center);
                ScreenPostProcessSystem.TriggerImpactFrame(NPC.Center, ticks: 2, withDesaturate: false);
                ScreenPostProcessSystem.TriggerFisheye(NPC.Center, strength: -0.28f, radius: 0.95f, decay: 0.18f);
                PulseCamera(NPC.Center, -Vector2.UnitY, 16f, 20f, 12);
                EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 36, 12f, 44f,
                    new Color(255, 24, 58), Color.White, drag: 0.88f, minLife: 12, maxLife: 24, lengthScale: 1.45f);
            }
        }

        // ПАРАБОЛИЧЕСКИЙ ВЗЛЁТ ВВЕРХ В 3D-ГЛУБИНУ (тики 24..90):
        int flyTicks = DesperateAct1ClimaxHoldTicks - DesperateAct1MinaTransformTick;
        float p = Math.Clamp((_despStageTick - DesperateAct1MinaTransformTick) / (float)Math.Max(1, flyTicks), 0f, 1f);
        _despMinaVanishFlash01 = Math.Max(0f, 1f - p * 3.4f);

        // Дуга параболы в XY (лёгкий пружинный замах вниз в начале -> стремительный параболический рывок вверх!) + полёт в Z-глубину!
        float x = MathHelper.Lerp(_despMinaAscentStartNorm.X, _despMinaAscentArcSide * 0.35f, p)
            + MathF.Sin(p * MathHelper.Pi) * _despMinaAscentArcSide * 0.36f;
        float y = _despMinaAscentStartNorm.Y
            + 0.14f * MathF.Sin(p * MathHelper.Pi) * (1f - p)
            - (2.15f * p * p + 0.32f * p);
        float z = 0.95f + 5.75f * MathF.Pow(p, 1.52f);

        _despMinaStarNorm = new Vector2(x, y);
        _despMinaStarZ = z;
        PushStarTrail(_despMinaTrail, ref _despMinaTrailCount, _despMinaStarNorm, _despMinaStarZ, zDriftPerTick: 0.012f);

        if (_despStageTick >= DesperateAct1ClimaxHoldTicks)
        {
            _despMinaAscentActive = false;
            _despMinaTrailCount = 0;
            EnterDesperateAct2EyeFlashes(target);
        }
    }

    // =========================================================================
    // ЭТАП 2 — АКТ 2 (ВСПЫШКИ ЧЁРНЫХ ГЛАЗ -> КОСМОС ГАРГАНТЮА -> БЕЛЫЙ ГЛИТЧ-ПОРТАЛ)
    //           + АКТ 3 ЧАСТЬ 1 (3D-ЧЕРВОТОЧИНА ИЗ ЧЁРНЫХ ГЛАЗ -> ЧЁРНЫЙ ГЛИТЧ-ПОРТАЛ)
    // =========================================================================
    private static void PushStarTrail(
        EffectDrawing.DesperateStarTrailPoint[] buf,
        ref int count,
        Vector2 normPos,
        float depthZ,
        float zDriftPerTick)
    {
        if (count > 0 && Vector2.DistanceSquared(normPos, buf[0].NormPos) > 0.14f * 0.14f)
        {
            Vector2 midPos = (buf[0].NormPos + normPos) * 0.5f;
            float midZ = (buf[0].DepthZ + depthZ) * 0.5f;
            int midCount = Math.Min(count + 1, buf.Length);
            for (int i = midCount - 1; i > 0; i--)
                buf[i] = buf[i - 1];
            buf[0] = new EffectDrawing.DesperateStarTrailPoint(midPos, midZ);
            count = midCount;
        }

        int newCount = Math.Min(count + 1, buf.Length);
        for (int i = newCount - 1; i > 0; i--)
        {
            var prev = buf[i - 1];
            buf[i] = new EffectDrawing.DesperateStarTrailPoint(prev.NormPos * 1.013f, Math.Max(0.18f, prev.DepthZ - zDriftPerTick));
        }
        buf[0] = new EffectDrawing.DesperateStarTrailPoint(normPos, depthZ);
        count = newCount;
    }

    private void EnterDesperateAct2EyeFlashes(Player target)
    {
        _despStage = Phase3DesperateStage.Act2_EyeFlashes;
        NPC.hide = true;
        _despStageTick = 0;
        _despEyeFlashAlpha = 0f;
        _despEyeFlashSeed = 0;
        _despPlayerDashing = false;
        _despPlayerSlideTick = 0;
        NPC.netUpdate = true;
    }

    /// <summary>
    /// ЕДИНЫЙ ПЛАВНЫЙ МОНОТОННЫЙ ПОСТПРОЦЕССИНГ ПРИБЛИЖЕНИЯ К ГАРГАНТЮА И БЕЛОМУ ПОРТАЛУ:
    /// - Все искажения краёв (`Fisheye`, `EdgeDepth`, `WorldSpaceWarp`) стартуют строго с `0.0f` и
    ///   нарастают плавно по степенной кривой без единого скачка, сброса или рывка между стадиями!
    /// </summary>
    private void ApplyDesperateCosmicApproachPostProcess(float dread01, float portalSuction01, bool suppressRandomDuotone = false)
    {
        float d = Math.Clamp(dread01, 0f, 1f);
        float s = Math.Clamp(portalSuction01, 0f, 1f);
        _despDread01 = d;
        _despTubeSuction01 = s;

        if (Main.dedServ || (d <= 0.005f && s <= 0.005f))
            return;

        // Строго непрерывные монотонные кривые от 0.0f (никаких стартовых скачков 0 -> 0.42!)
        float smoothD = d * d;
        float suctionCurve = s * s * (3f - 2f * s);

        // При втягивании в белый портал — мощнейшее трубное растяжение + сильный MotionBlur (прямо как перед чёрным порталом!)
        float worldWarp = 0.44f * smoothD + 0.42f * suctionCurve;
        float revFisheye = -(0.68f * smoothD + 1.28f * suctionCurve);
        float edgeDepth = 0.62f * smoothD + 1.44f * suctionCurve;
        float chroma = 0.28f * smoothD + 0.26f * suctionCurve;

        if (worldWarp > 0.01f)
        {
            ScreenPostProcessSystem.RequestWorldSpaceWarp(
                _despArenaCenter,
                strength: worldWarp,
                powerScale: 0.24f,
                maxRadius: 1.00f,
                chroma: chroma,
                rise: 0.24f,
                fall: 0.14f
            );
        }

        if (MathF.Abs(revFisheye) > 0.01f)
            ScreenPostProcessSystem.TriggerFisheye(_despArenaCenter, strength: revFisheye, radius: 1.16f, decay: 0.14f);

        if (edgeDepth > 0.01f)
            ScreenPostProcessSystem.TriggerEdgeDepth(_despArenaCenter, strength: edgeDepth, radius: 1.26f, decay: 0.14f);

        if (suctionCurve > 0.01f)
        {
            ScreenPostProcessSystem.RequestFocusWarp(_despArenaCenter, strength: 0.98f * suctionCurve, powerScale: 0.46f * suctionCurve, maxRadius: 1.02f);
            // Небольшой стильный PixelSort во время втягивания в белый портал!
            if (_despStageTick % 3 == 0)
            {
                ScreenPostProcessSystem.TriggerPixelSort(
                    _despArenaCenter,
                    strength: 0.34f + 0.34f * suctionCurve,
                    angle: _despScreenSpinAngle,
                    threshold: 0.14f,
                    streakLength: 0.13f + 0.13f * suctionCurve,
                    decay: 0.24f
                );
            }
        }

        Vector2 radialBlurUv = Vector2.Clamp(-_despPlayerStarVel * 0.40f, new Vector2(-0.018f), new Vector2(0.018f));
        ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
        {
            Active = true,
            PlayerWorldCenter = _despArenaCenter,
            VelocityUv = radialBlurUv + new Vector2(0f, -(0.005f + 0.014f * smoothD + 0.042f * suctionCurve)),
            MotionBlurStrength = 0.08f + 0.20f * smoothD + 0.44f * suctionCurve
        });

        // Нарастающий GPU-фликер (тоже строго плавно от 0!)
        float flickerInt = 0.95f * smoothD + 0.25f * suctionCurve;
        if (flickerInt > 0.02f)
        {
            ScreenPostProcessSystem.RequestScreenFlicker(
                intensity: flickerInt,
                frequencyHz: 10f + 22f * d + 8f * s,
                exposureBoost: 0.56f * smoothD + 0.20f * suctionCurve,
                vignetteBias: 0.58f * smoothD + 0.28f * suctionCurve,
                tint: Color.Lerp(new Color(235, 240, 255), new Color(255, 194, 198), d)
            );
        }

        // Редкий дуотон-фликер только на высокой тревоге, пока нет явных цветных вспышек и портала
        if (!suppressRandomDuotone && s <= 0.01f && d > 0.62f && _despStageTick % Math.Max(14, (int)(28 - 12 * d)) == 0)
        {
            ScreenPostProcessSystem.TriggerDuotoneFlicker(
                bgColor: Color.Black,
                fgColor: d > 0.82f ? new Color(255, 42, 72) : new Color(255, 224, 212),
                durationTicks: 4,
                pulsePeriod: 2,
                threshold: 0.14f,
                contrast: 22f
            );
        }

        if (_despStageTick % 2 == 0)
        {
            float shakeStr = 18.5f * smoothD + 5.5f * suctionCurve;
            if (shakeStr > 0.4f)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    _despArenaCenter,
                    Main.rand.NextVector2CircularEdge(1f, 1f),
                    shakeStr,
                    14f + 12f * d + 8f * s,
                    5,
                    2800f,
                    "DespGargantuaDread"
                ));
            }
        }

        if (d > 0.35f && _despStageTick % 46 == 0)
        {
            SoundEngine.PlaySound(SoundID.Item119 with
            {
                Volume = 0.50f + 0.55f * d,
                Pitch = -0.42f - 0.38f * d,
                PitchVariance = 0f
            }, _despArenaCenter);
        }
    }

    /// <summary>
    /// Во время уворотов от лазеров:
    /// 3× BLACK+RED (по 20 тиков), 2× INVERT (по 14 тиков), 2× WHITE+BLACK (по 20 тиков).
    /// Завершаются ДО начала финального вращения (тик 355 < 370), чтобы в момент вращения и белого портала
    /// Гаргантюа оставалась в одном слое без единого скачка!
    /// </summary>
    private bool ApplyDesperateLaserDodgeColorFlashes(int tick)
    {
        // 3 сочных вспышки BLACK+RED (по 20 тиков = 0.33 с)
        if (tick is (>= 52 and <= 71) or (>= 116 and <= 135) or (>= 180 and <= 199))
        {
            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.RequestSustainedDuotone(
                    bgColor: Color.Black,
                    fgColor: new Color(255, 14, 42),
                    intensity: 1.0f,
                    shadowFloor: 0.015f,
                    highlightCeil: 0.22f,
                    edgeAccent: 0.72f,
                    snapIn: true
                );
                ScreenPostProcessSystem.RequestScreenFlicker(
                    intensity: 0.55f,
                    frequencyHz: 18f,
                    exposureBoost: 0.48f,
                    vignetteBias: 0.25f,
                    tint: new Color(255, 64, 82)
                );
                if (tick is 52 or 116 or 180)
                    SoundEngine.PlaySound(SoundID.Item74 with { Volume = 0.82f, Pitch = 0.28f }, _despArenaCenter);
            }
            return true;
        }

        // 2 резких удара INVERT (по 14 тиков)
        if (tick is (>= 236 and <= 249) or (>= 270 and <= 283))
        {
            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.TriggerImpactFrame(_despArenaCenter, ticks: 2, withDesaturate: false);
                if (tick is 236 or 270)
                    SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.82f, Pitch = 0.42f }, _despArenaCenter);
            }
            return true;
        }

        // 2 вспышки WHITE+BLACK (по 20 тиков — заканчиваются на тике 355, до старта вращения!)
        if (tick is (>= 304 and <= 323) or (>= 336 and <= 355))
        {
            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.RequestSustainedDuotone(
                    bgColor: Color.White,
                    fgColor: Color.Black,
                    intensity: 1.0f,
                    shadowFloor: 0.02f,
                    highlightCeil: 0.24f,
                    edgeAccent: 0.65f,
                    snapIn: true
                );
                if (tick is 304 or 336)
                    SoundEngine.PlaySound(SoundID.Tink with { Volume = 0.96f, Pitch = 0.68f }, _despArenaCenter);
            }
            return true;
        }

        return false;
    }

    /// <summary>
    /// Плавное позднее гравитационное натяжение при влёте в стоячий ЧЁРНЫЙ портал (стартует строго с `0.0f`!).
    /// </summary>
    private void ApplyDesperateBlackPortalStretchPostProcess(float suction01)
    {
        float s = Math.Clamp(suction01, 0f, 1f);
        _despTubeSuction01 = s;
        if (Main.dedServ || s <= 0.005f)
            return;

        // Сильный ease-in разгон растяжения и радиального блюра ВСЕГО мира (кроме стоячего чёрного портала в PostFx!)
        float curve = MathF.Pow(s, 1.85f);
        ScreenPostProcessSystem.RequestWorldSpaceWarp(
            _despArenaCenter,
            strength: 0.65f * curve,
            powerScale: 0.24f,
            maxRadius: 1.00f,
            chroma: 0.32f * curve,
            rise: 0.28f,
            fall: 0.16f
        );
        ScreenPostProcessSystem.TriggerFisheye(_despArenaCenter, strength: -1.85f * curve, radius: 1.16f, decay: 0.14f);
        ScreenPostProcessSystem.TriggerEdgeDepth(_despArenaCenter, strength: 1.92f * curve, radius: 1.26f, decay: 0.14f);
        ScreenPostProcessSystem.RequestFocusWarp(_despArenaCenter, strength: 0.96f * curve, powerScale: 0.44f * curve, maxRadius: 1.02f);

        // Мощный радиальный блюр скорости (до 0.62f!)
        ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
        {
            Active = true,
            PlayerWorldCenter = _despArenaCenter,
            VelocityUv = new Vector2(0f, -0.048f * curve),
            MotionBlurStrength = 0.62f * curve
        });

        if (_despStageTick % 2 == 0)
        {
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                _despArenaCenter,
                Main.rand.NextVector2CircularEdge(1f, 1f),
                22.0f * curve,
                22f + 14f * curve,
                4,
                2800f,
                "DespBlackPortalTube"
            ));
        }
    }

    /// <summary>
    /// Вращение экрана по часовой стрелке с чистым ease-in (`t^2` для zoom и `t^2.15` для угловой скорости!),
    /// стартующее за 1.50 с (90 тиков) до белого портала и достигающее пика прямо в момент влёта —
    /// без резкого первоначального скачка краёв!
    /// </summary>
    private void TickDesperateClockwisePortalSpin()
    {
        int totalSpinTicks = DesperateAct2SpinLeadTicks + DesperateAct2WhitePortalTicks;
        _despScreenSpinTick++;
        float spinT = Math.Clamp(_despScreenSpinTick / (float)Math.Max(1, totalSpinTicks), 0f, 1f);

        // Точный ease-in поворот по часовой стрелке ровно до 180° (MathHelper.Pi) прямо в момент влёта в белый портал!
        _despScreenSpinAngle = DesperateAct2SpinTargetRad * MathF.Pow(spinT, 2.20f);

        // Плавный ease-in zoom (t^2 — нулевой рывок на старте, закрывает углы при проходе 90° -> 180°!)
        _despScreenSpinZoom = 1.0f + 0.58f * (spinT * spinT);

        if (!Main.dedServ)
        {
            float blendIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(spinT / 0.20f, 0f, 1f));
            ScreenPostProcessSystem.RequestScreenTiltVortex(
                intensity: blendIn,
                tiltAngleRad: -_despScreenSpinAngle,
                arcBend: 0f,
                swirlAngleRad: -0.24f * spinT * spinT,
                zoom: _despScreenSpinZoom,
                chroma: 0.24f * spinT * spinT
            );
        }
    }

    private void TickDesperateAct2EyeFlashes(Player target)
    {
        NPC.velocity *= 0.88f;
        NPC.Center = ClampPointToDesperateScreen(NPC.Center + NPC.velocity, marginX: 74f, marginY: 82f);
        SetAnimState(MinaAnimState.Meditation);

        // 3 резкие вспышки множества натуральных чёрных глаз на кристально-белом фоне!
        int t = _despStageTick;
        if (t == 8 || t == 28 || t == 50)
        {
            _despEyeFlashSeed++;
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Volume = 0.92f, Pitch = -0.45f - _despEyeFlashSeed * 0.12f }, _despArenaCenter);
                ScreenPostProcessSystem.RequestScreenFlicker(0.85f, frequencyHz: 24f, exposureBoost: 0.35f, vignetteBias: 0.45f, tint: Color.White);
                PulseCamera(_despArenaCenter, Vector2.UnitY, 10f, 18f, 8);
            }
        }

        _despEyeFlashAlpha =
            (t is >= 8 and <= 20) ? MathF.Sin(((t - 8) / 12f) * MathHelper.Pi) :
            (t is >= 28 and <= 42) ? MathF.Sin(((t - 28) / 14f) * MathHelper.Pi) :
            (t is >= 50 and <= 65) ? MathF.Sin(((t - 50) / 15f) * MathHelper.Pi) : 0f;

        if (_despStageTick >= DesperateAct2EyeFlashesTicks)
            EnterDesperateAct2CosmicChase(target);
    }

    private void EnterDesperateAct2CosmicChase(Player target)
    {
        _despStage = Phase3DesperateStage.Act2_CosmicChase;
        _despStageTick = 0;
        _despFlightTime = 0f;
        _despEyeFlashAlpha = 0f;
        _despGargantuaApproach01 = 0f;
        _despDread01 = 0f;
        _despTubeSuction01 = 0f;
        _despScreenSpinTick = 0;
        _despScreenSpinAngle = 0f;
        _despScreenSpinZoom = 1f;
        _despMinaVanishFlash01 = 0f;
        _despPortalProgress01 = 0f;
        _despPortalDepthZ = DesperatePortalStartZ;

        _despPlayerStarNorm = new Vector2(-0.18f, 0.24f);
        _despPlayerStarVel = Vector2.Zero;
        _despPlayerStarZ = 0.88f;
        _despMinaStarNorm = new Vector2(0.16f, -0.14f);
        _despMinaStarZ = 1.45f;
        _despPlayerTrailCount = 0;
        _despMinaTrailCount = 0;

        _despCosmicLaserCount = 0;
        _despLaserWaveCooldown = 14;
        _despLaserWaveIndex = 0;
        _despDodgeTargetNorm = new Vector2(-0.18f, 0.24f);
        _despStarSpringVel = new Vector2(0.018f, -0.012f);
        _despStarOrbitAngle = -0.65f;
        _despStarOrbitDir = 1f;
        _despStarDodgeFlash01 = 0f;
        _despStarRollAngle = 0f;
        _despDodgeSfxCooldown = 0;

        NPC.Center = _despArenaCenter;
        NPC.velocity = Vector2.Zero;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.18f, Pitch = -0.25f }, _despArenaCenter);
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.05f, Pitch = 0.15f }, _despArenaCenter);
            ScreenPostProcessSystem.TriggerImpactFrame(_despArenaCenter, ticks: 3, withDesaturate: false);
            ScreenPostProcessSystem.TriggerFisheye(_despArenaCenter, strength: -0.14f, radius: 1.10f, decay: 0.22f);
        }

        NPC.netUpdate = true;
    }

    private void AddDesperateCosmicLaser(Vector2 anchorNorm, Vector2 dir2D, Vector2 safePocketNorm, float startZ, float speedZ, float thick, byte kind)
    {
        if (_despCosmicLaserCount >= MaxDesperateCosmicLasers)
        {
            int closest = 0;
            for (int i = 1; i < _despCosmicLaserCount; i++)
                if (_despCosmicLasers[i].DepthZ < _despCosmicLasers[closest].DepthZ) closest = i;
            _despCosmicLasers[closest] = _despCosmicLasers[--_despCosmicLaserCount];
        }

        _despCosmicLasers[_despCosmicLaserCount++] = new DesperateCosmicLaser
        {
            AnchorNorm = anchorNorm,
            Dir2D = dir2D.SafeNormalize(Vector2.UnitX),
            SafePocketNorm = safePocketNorm,
            DepthZ = startZ,
            SpeedZPerSec = speedZ,
            ThicknessScale = thick,
            Kind = kind,
            Seed = Main.rand.NextFloat(100f),
            PassedPlayer = false
        };
    }

    /// <summary>
    /// Генерирует зрелищную волну 3D-лазеров и препятствий:
    /// - В начале погони: резкие алые рассечения и параллельные коридоры;
    /// - Ближе к Гаргантюа и порталу: безумные многолучевые клетки, перекрёстки и солнечные вспышки,
    ///   сквозь которые синяя звезда филигранно проскакивает на предельной скорости!
    /// </summary>
    private void SpawnDesperateCosmicLaserWave(float intensity01, bool forceCenterEnd = false)
    {
        int wave = _despLaserWaveIndex++;

        // 3 РАЗНЫХ СТИЛЯ ТРАЕКТОРИИ ПО МЕРЕ ПРИБЛИЖЕНИЯ К ГАРГАНТЮА (никаких однотипных прямых рывков!):
        // - 0..34%: широкий грациозный слалом S-дугами слева направо;
        // - 34..72%: орбитальный гравитационный слингшот по окружности вокруг растущего горизонта Гаргантюа;
        // - 72..100%: стремительный спиральный штопор у самого края горизонта с резкой сменой вращения!
        Vector2 safe;
        if (forceCenterEnd)
        {
            float a = _despStarOrbitAngle + _despStarOrbitDir * 1.35f;
            _despStarOrbitAngle = a;
            safe = new Vector2(MathF.Cos(a) * 0.15f, MathF.Sin(a) * 0.13f);
        }
        else if (intensity01 < 0.36f)
        {
            // Фаза 1: Широкие плавные дуги-восьмёрки по горизонтали
            float side = (wave & 1) == 0 ? 1f : -1f;
            safe = new Vector2(
                side * Main.rand.NextFloat(0.28f, 0.50f),
                MathF.Sin(wave * 1.45f) * 0.34f
            );
            _despStarOrbitAngle = safe.ToRotation();
        }
        else if (intensity01 < 0.74f)
        {
            // Фаза 2: Орбитальный слингшот вокруг чёрной дыры (дуги по касательной 115°–155°!)
            if (wave % 4 == 0) _despStarOrbitDir = -_despStarOrbitDir;
            _despStarOrbitAngle += _despStarOrbitDir * Main.rand.NextFloat(1.95f, 2.55f);
            float orbitR = MathHelper.Lerp(0.46f, 0.60f, (intensity01 - 0.36f) / 0.38f);
            safe = new Vector2(MathF.Cos(_despStarOrbitAngle) * orbitR, MathF.Sin(_despStarOrbitAngle) * orbitR * 0.82f);
        }
        else
        {
            // Фаза 3: У самого горизонта — жёсткий вихревой штопор по спирали с резкими виражами!
            _despStarOrbitAngle += _despStarOrbitDir * Main.rand.NextFloat(1.35f, 1.90f);
            float spiralR = (wave & 1) == 0 ? Main.rand.NextFloat(0.26f, 0.38f) : Main.rand.NextFloat(0.52f, 0.64f);
            safe = new Vector2(MathF.Cos(_despStarOrbitAngle) * spiralR, MathF.Sin(_despStarOrbitAngle) * spiralR * 0.84f);
        }

        _despDodgeTargetNorm = safe;

        float startZ = MathHelper.Lerp(8.8f, 9.6f, intensity01);
        float speedZ = MathHelper.Lerp(11.8f, 17.5f, intensity01);
        float gapHalf = MathHelper.Lerp(0.24f, 0.165f, intensity01); // Чем ближе к дыре — тем теснее и зрелищнее щель!

        int pattern = intensity01 < 0.42f
            ? (wave % 2)               // 0: Twin corridor, 1: Diagonal razor slice
            : (intensity01 < 0.78f
                ? (wave % 3)           // + 2: X-cross ambush
                : (1 + (wave % 3)));   // Близко к Гаргантюа: X-cross, 3-лучевой треугольник-клетка, 4-лучевая решётка!

        byte primaryKind = intensity01 > 0.68f ? (byte)1 : (byte)0;

        switch (pattern)
        {
            case 0:
            {
                // Параллельный лазерный коридор: 2 мощных луча проносятся прямо по бокам от звезды!
                float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 dir = ang.ToRotationVector2();
                Vector2 perp = new(-dir.Y, dir.X);
                AddDesperateCosmicLaser(safe + perp * gapHalf, dir, safe, startZ, speedZ, 1.10f, primaryKind);
                AddDesperateCosmicLaser(safe - perp * gapHalf, dir, safe, startZ + 0.25f, speedZ, 1.10f, primaryKind);
                break;
            }
            case 1:
            {
                // Косой алый перекрёсток (X-ножницы), сходящийся прямо вокруг безопасного кармана!
                float ang = Main.rand.NextFloat(0.25f, 1.30f);
                Vector2 d1 = ang.ToRotationVector2();
                Vector2 d2 = (ang + MathHelper.PiOver2 + Main.rand.NextFloat(-0.22f, 0.22f)).ToRotationVector2();
                Vector2 p1 = new(-d1.Y, d1.X);
                Vector2 p2 = new(-d2.Y, d2.X);
                float s1 = Main.rand.NextBool() ? 1f : -1f;
                float s2 = Main.rand.NextBool() ? 1f : -1f;
                AddDesperateCosmicLaser(safe + p1 * (gapHalf * s1), d1, safe, startZ, speedZ, 1.15f, primaryKind);
                AddDesperateCosmicLaser(safe + p2 * (gapHalf * s2), d2, safe, startZ + 0.18f, speedZ, 1.15f, 2);
                if (intensity01 > 0.55f)
                    AddDesperateCosmicLaser(safe - p1 * (gapHalf * 1.45f * s1), d1, safe, startZ + 0.42f, speedZ, 0.95f, 0);
                break;
            }
            case 2:
            {
                // 3-лучевая треугольная лазерная ловушка (невероятный проскок сквозь узкий просвет!)
                float baseAng = Main.rand.NextFloat(MathHelper.TwoPi);
                for (int k = 0; k < 3; k++)
                {
                    float a = baseAng + k * (MathHelper.TwoPi / 3f);
                    Vector2 dir = a.ToRotationVector2();
                    Vector2 perp = new(-dir.Y, dir.X);
                    AddDesperateCosmicLaser(safe + perp * gapHalf, dir, safe, startZ + k * 0.14f, speedZ, 1.08f, k == 0 ? (byte)1 : (byte)2);
                }
                break;
            }
            default:
            {
                // 4-лучевая клетка Гаргантюа (максимальный накал перед самым порталом!)
                float baseAng = Main.rand.NextFloat(MathHelper.PiOver4);
                Vector2 d1 = baseAng.ToRotationVector2();
                Vector2 d2 = (baseAng + MathHelper.PiOver2).ToRotationVector2();
                Vector2 p1 = new(-d1.Y, d1.X);
                Vector2 p2 = new(-d2.Y, d2.X);
                AddDesperateCosmicLaser(safe + p1 * gapHalf, d1, safe, startZ, speedZ, 1.05f, 1);
                AddDesperateCosmicLaser(safe - p1 * gapHalf, d1, safe, startZ + 0.10f, speedZ, 1.05f, 1);
                AddDesperateCosmicLaser(safe + p2 * gapHalf, d2, safe, startZ + 0.22f, speedZ, 1.05f, 2);
                AddDesperateCosmicLaser(safe - p2 * gapHalf, d2, safe, startZ + 0.32f, speedZ, 1.05f, 2);
                break;
            }
        }

        if (!Main.dedServ && _despDodgeSfxCooldown <= 0)
        {
            _despDodgeSfxCooldown = 12;
            SoundEngine.PlaySound(SoundID.Item122 with
            {
                Volume = 0.42f + 0.26f * intensity01,
                Pitch = 0.30f + 0.45f * intensity01,
                PitchVariance = 0.08f,
                MaxInstances = 2,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, _despArenaCenter);
        }
    }

    /// <summary>
    /// Обновляет поток 3D-лазеров и управляет зрелищными авто-уворотами синей звезды сквозь зазоры!
    /// </summary>
    private void TickDesperateCosmicLasersAndAutoDodge(float intensity01, bool allowSpawning, float magnetToCenter01, float userSteerWeight)
    {
        const float dt = 1f / 60f;
        if (_despStarDodgeFlash01 > 0f) _despStarDodgeFlash01 = Math.Max(0f, _despStarDodgeFlash01 - 0.10f);
        if (_despDodgeSfxCooldown > 0) _despDodgeSfxCooldown--;

        if (allowSpawning)
        {
            if (--_despLaserWaveCooldown <= 0)
            {
                SpawnDesperateCosmicLaserWave(intensity01, forceCenterEnd: magnetToCenter01 > 0.25f);
                _despLaserWaveCooldown = intensity01 < 0.42f
                    ? Main.rand.Next(13, 18)
                    : (intensity01 < 0.78f ? Main.rand.Next(9, 13) : Main.rand.Next(6, 10));
            }
        }

        // Ищем ближайший приближающийся к плоскости игрока лазер, чтобы звезда заранее и резко нырнула в его безопасный карман!
        Vector2 activeDodgeGoal = _despDodgeTargetNorm;
        float nearestUpcomingZ = float.MaxValue;
        bool triggeredNearMiss = false;

        for (int i = _despCosmicLaserCount - 1; i >= 0; i--)
        {
            ref DesperateCosmicLaser l = ref _despCosmicLasers[i];
            float prevZ = l.DepthZ;
            l.DepthZ -= l.SpeedZPerSec * dt;

            // Момент филигранного проскока сквозь плоскость игрока!
            if (!l.PassedPlayer && prevZ >= _despPlayerStarZ && l.DepthZ < _despPlayerStarZ)
            {
                l.PassedPlayer = true;
                triggeredNearMiss = true;
            }

            if (l.DepthZ >= _despPlayerStarZ - 0.05f && l.DepthZ < _despPlayerStarZ + 4.8f && l.DepthZ < nearestUpcomingZ)
            {
                nearestUpcomingZ = l.DepthZ;
                activeDodgeGoal = l.SafePocketNorm;
            }

            if (l.DepthZ <= 0.08f)
                _despCosmicLasers[i] = _despCosmicLasers[--_despCosmicLaserCount];
        }

        if (triggeredNearMiss)
        {
            _despStarDodgeFlash01 = 1.0f;
            if (!Main.dedServ && _despDodgeSfxCooldown <= 2)
            {
                _despDodgeSfxCooldown = 9;
                SoundEngine.PlaySound(SoundID.Item71 with
                {
                    Volume = 0.56f,
                    Pitch = Main.rand.NextFloat(0.45f, 0.92f),
                    PitchVariance = 0f,
                    MaxInstances = 2,
                    SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
                }, _despArenaCenter);
                PulseCamera(_despArenaCenter, Main.rand.NextVector2CircularEdge(1f, 1f), 5.5f + 5.0f * intensity01, 20f, 5);
            }
        }

        // Лёгкое живое подруливание игрока поверх кинематографичных авто-уворотов
        Vector2 steer = Vector2.Zero;
        if (userSteerWeight > 0.02f && !Main.dedServ && Main.LocalPlayer is { active: true } lp)
        {
            if (lp.controlLeft) steer.X -= 1f;
            if (lp.controlRight) steer.X += 1f;
            if (lp.controlUp) steer.Y -= 1f;
            if (lp.controlDown) steer.Y += 1f;
            if (steer.LengthSquared() > 1f) steer.Normalize();
        }

        // Живая криволинейная физика полёта (меняется по мере приближения к чёрной дыре — никаких однотипных рывков!):
        float ft = _despFlightTime;
        Vector2 weaveOffset;
        if (intensity01 < 0.36f)
        {
            // Фаза 1: Плавная широкая восьмёрка (слалом)
            weaveOffset = new Vector2(MathF.Sin(ft * 2.4f) * 0.08f, MathF.Sin(ft * 4.8f) * 0.09f);
        }
        else if (intensity01 < 0.74f)
        {
            // Фаза 2: Орбитальное скольжение вокруг края горизонта
            float wAng = ft * 3.8f * _despStarOrbitDir;
            weaveOffset = new Vector2(MathF.Cos(wAng) * 0.07f, MathF.Sin(wAng) * 0.07f);
        }
        else
        {
            // Фаза 3: У горизонта — высокоскоростная спираль-штопор + сопротивление гравитации дыры!
            float corkAng = ft * 9.2f * _despStarOrbitDir;
            weaveOffset = new Vector2(MathF.Cos(corkAng) * 0.085f, MathF.Sin(corkAng) * 0.075f);
        }

        Vector2 rawGoal = activeDodgeGoal + weaveOffset * (1f - magnetToCenter01) + steer * (0.14f * userSteerWeight);
        Vector2 desiredPos = Vector2.Lerp(rawGoal, Vector2.Zero, magnetToCenter01);
        Vector2 prevPos = _despPlayerStarNorm;

        // Пружинная криволинейная динамика: добавляем касательную дугу (curved banking!) чтобы звезда шла по дугам, а не по прямым!
        Vector2 toGoal = desiredPos - _despPlayerStarNorm;
        float distToGoal = toGoal.Length();
        Vector2 curvePush = Vector2.Zero;
        if (distToGoal > 0.04f && magnetToCenter01 < 0.75f)
        {
            Vector2 perp = new(-toGoal.Y / distToGoal, toGoal.X / distToGoal);
            float arcStrength = intensity01 < 0.36f ? 0.085f : (intensity01 < 0.74f ? 0.145f : 0.115f);
            curvePush = perp * (_despStarOrbitDir * Math.Min(distToGoal, 0.55f) * arcStrength * (1f - magnetToCenter01));
        }

        // При приближении к чёрной дыре чувствуется лёгкая закручивающая гравитационная тяга к центру!
        Vector2 gravSwirl = Vector2.Zero;
        if (intensity01 > 0.45f && magnetToCenter01 < 0.65f)
        {
            float rStar = _despPlayerStarNorm.Length();
            if (rStar > 0.08f)
            {
                Vector2 tang = new(-_despPlayerStarNorm.Y / rStar, _despPlayerStarNorm.X / rStar);
                float gFactor = (intensity01 - 0.45f) / 0.55f;
                gravSwirl = tang * (_despStarOrbitDir * 0.011f * gFactor) - (_despPlayerStarNorm / rStar) * (0.005f * gFactor);
            }
        }

        float stiffness = MathHelper.Lerp(0.115f, 0.215f, intensity01) + 0.16f * magnetToCenter01;
        float damping = MathHelper.Lerp(0.74f, 0.64f, intensity01) * (1f - 0.22f * magnetToCenter01);
        _despStarSpringVel = _despStarSpringVel * damping + toGoal * stiffness + curvePush + gravSwirl;
        float maxStep = MathHelper.Lerp(0.085f, 0.145f, intensity01);
        if (_despStarSpringVel.LengthSquared() > maxStep * maxStep)
            _despStarSpringVel = Vector2.Normalize(_despStarSpringVel) * maxStep;

        _despPlayerStarNorm = Vector2.Clamp(_despPlayerStarNorm + _despStarSpringVel, new Vector2(-0.74f, -0.68f), new Vector2(0.74f, 0.68f));
        _despPlayerStarVel = _despPlayerStarNorm - prevPos;
        _despStarRollAngle = MathHelper.Lerp(_despStarRollAngle, MathHelper.Clamp(_despPlayerStarVel.X * 16f + _despStarOrbitDir * 0.22f * intensity01, -1.15f, 1.15f), 0.24f);
    }

    private void TickDesperateAct2CosmicChase(Player target)
    {
        _despFlightTime += 1f / 60f;
        float u = Math.Clamp(_despStageTick / (float)DesperateAct2CosmicChaseTicks, 0f, 1f);
        _despGargantuaApproach01 = MathHelper.SmoothStep(0f, 0.90f, u);

        float dread = MathHelper.SmoothStep(0f, 1f, Math.Clamp((u - 0.10f) / 0.90f, 0f, 1f));
        _despExplicitColorFlashActive = ApplyDesperateLaserDodgeColorFlashes(_despStageTick);
        ApplyDesperateCosmicApproachPostProcess(dread, portalSuction01: 0f, suppressRandomDuotone: _despExplicitColorFlashActive);

        // За 1.50 секунды (90 тиков) до появления белого портала экран начинает плавно крутиться по часовой стрелке!
        int spinStartInChase = DesperateAct2CosmicChaseTicks + DesperateAct2MinaVanishTicks - DesperateAct2SpinLeadTicks;
        if (_despStageTick >= spinStartInChase)
            TickDesperateClockwisePortalSpin();

        float ft = _despFlightTime;
        _despMinaStarNorm = new Vector2(
            MathF.Sin(ft * 3.1f) * 0.44f * (1f - u * 0.56f),
            -0.06f + MathF.Cos(ft * 3.7f) * 0.28f * (1f - u * 0.56f)
        );
        _despMinaStarZ = MathHelper.Lerp(1.35f, 3.20f, MathF.Pow(u, 1.25f));
        _despPlayerStarZ = MathHelper.Lerp(0.88f, 1.04f, u);

        // Поток 3D-лазеров + зрелищные авто-увороты синей звезды (интенсивность нарастает к Гаргантюа!)
        TickDesperateCosmicLasersAndAutoDodge(
            intensity01: Math.Clamp(0.18f + 0.82f * u, 0f, 1f),
            allowSpawning: true,
            magnetToCenter01: 0f,
            userSteerWeight: 0.70f
        );

        PushStarTrail(_despMinaTrail, ref _despMinaTrailCount, _despMinaStarNorm, _despMinaStarZ, zDriftPerTick: 0.062f);
        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.048f);

        if (_despStageTick >= DesperateAct2CosmicChaseTicks)
        {
            _despStage = Phase3DesperateStage.Act2_MinaVanish;
            _despStageTick = 0;
            _despMinaVanishFlash01 = 1.0f;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.15f, Pitch = 0.28f }, _despArenaCenter);
                SoundEngine.PlaySound(SoundID.Item122 with { Volume = 1.05f, Pitch = 0.42f }, _despArenaCenter);
                ScreenPostProcessSystem.TriggerImpactFrame(_despArenaCenter, ticks: 3, withDesaturate: false);
                ScreenPostProcessSystem.TriggerPixelSort(_despArenaCenter, 0.88f, 0f, 0.14f, 0.26f, 0.18f);
                PulseCamera(_despArenaCenter, Vector2.UnitX, 18f, 20f, 14);
            }
            NPC.netUpdate = true;
        }
    }

    private void TickDesperateAct2MinaVanish(Player target)
    {
        _despFlightTime += 1f / 60f;
        _despMinaVanishFlash01 = Math.Max(0f, 1f - _despStageTick / (float)DesperateAct2MinaVanishTicks);
        _despGargantuaApproach01 = MathHelper.Lerp(_despGargantuaApproach01, 0.96f, 0.05f);

        _despExplicitColorFlashActive = false;
        ApplyDesperateCosmicApproachPostProcess(dread01: 1.0f, portalSuction01: 0f, suppressRandomDuotone: true);
        TickDesperateClockwisePortalSpin();
        TickDesperateCosmicLasersAndAutoDodge(
            intensity01: 0.95f,
            allowSpawning: true,
            magnetToCenter01: 0.08f,
            userSteerWeight: 0.55f
        );
        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.052f);

        if (_despStageTick >= DesperateAct2MinaVanishTicks)
        {
            _despStage = Phase3DesperateStage.Act2_WhiteGlitchPortal;
            _despStageTick = 0;
            _despPortalProgress01 = 0f;
            _despPortalDepthZ = DesperatePortalStartZ;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Volume = 0.95f, Pitch = 0.52f }, _despArenaCenter);
            }
            NPC.netUpdate = true;
        }
    }

    private void TickDesperateAct2WhiteGlitchPortal(Player target)
    {
        _despFlightTime += 1f / 60f;
        float u = Math.Clamp(_despStageTick / (float)DesperateAct2WhitePortalTicks, 0f, 1f);
        _despPortalProgress01 = u;

        // МОЛНИЕНОСНОЕ ВСАСЫВАНИЕ В БЕЛЫЙ ПОРТАЛ (44 тика = 0.73 с — появился и СРАЗУ стремительно всосал!):
        // 0..8% (~3 тика = 0.05 с): вспыхнул-открылся (5.4 -> 4.9);
        // 8..100% (~0.68 с): немедленный мощный ease-in рывок (t^1.55) с трубным растяжением, сильным блюром и 180°!
        if (u < 0.08f)
        {
            float t0 = u / 0.08f;
            float s0 = t0 * t0 * (3f - 2f * t0);
            _despPortalDepthZ = MathHelper.Lerp(DesperatePortalStartZ, 4.9f, s0);
        }
        else
        {
            float t1 = (u - 0.08f) / 0.92f;
            _despPortalDepthZ = MathHelper.Lerp(4.9f, DesperatePortalEnterZ, MathF.Pow(t1, 1.55f));
        }

        _despGargantuaApproach01 = MathHelper.Lerp(0.96f, 1.18f, MathF.Pow(u, 0.75f));

        // Сильное втягивание (трубное растяжение + сильный MotionBlur + PixelSort) с самых первых кадров (u > 0.06)!
        _despExplicitColorFlashActive = false;
        float lateSuction = u <= 0.06f ? 0f : MathF.Pow(Math.Clamp((u - 0.06f) / 0.94f, 0f, 1f), 1.25f);
        ApplyDesperateCosmicApproachPostProcess(dread01: 1.0f, portalSuction01: lateSuction, suppressRandomDuotone: true);

        // Прокрутка по часовой стрелке ровно до 180° на влёте в портал!
        TickDesperateClockwisePortalSpin();

        float controlWeight = Math.Clamp(1f - u / 0.16f, 0f, 1f);
        float magnetWeight = u <= 0.08f ? 0f : MathF.Pow(Math.Clamp((u - 0.08f) / 0.50f, 0f, 1f), 1.35f);
        _despPlayerStarZ = MathHelper.Lerp(1.02f, 0.66f, MathF.Pow(u, 1.45f));

        TickDesperateCosmicLasersAndAutoDodge(
            intensity01: 1.0f,
            allowSpawning: u < 0.12f,
            magnetToCenter01: magnetWeight,
            userSteerWeight: controlWeight
        );

        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.058f + 0.045f * lateSuction);

        if (_despStageTick >= DesperateAct2WhitePortalTicks)
            EnterDesperateAct3EyesWormhole(target);
    }

    private void EnterDesperateAct3EyesWormhole(Player target)
    {
        _despStage = Phase3DesperateStage.Act3_EyesWormhole;
        _despStageTick = 0;
        _despFlightTime = 0f;
        _despTunnelTravelDist = 0f;
        _despWormholeEndWorldZ = 0f;
        _despPortalProgress01 = 0f;
        _despPortalDepthZ = DesperatePortalStartZ;
        _despDread01 = 0f;
        _despTubeSuction01 = 0f;
        _despPlayerStarNorm = Vector2.Zero;
        _despPlayerStarVel = Vector2.Zero;
        _despPlayerStarZ = 0.82f;
        _despPlayerTrailCount = 0;
        _despCosmicLaserCount = 0;
        _despStarDodgeFlash01 = 0f;
        _despStarRollAngle = 0f;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.05f, Pitch = 0.45f }, _despArenaCenter);
            ScreenPostProcessSystem.TriggerFisheye(_despArenaCenter, strength: -0.35f, radius: 1.05f, decay: 0.18f);
        }

        NPC.netUpdate = true;
    }

    private void TickDesperateAct3EyesWormhole(Player target)
    {
        const float dt = 1f / 60f;
        _despFlightTime += dt;
        _despTunnelTravelDist += DesperateWormholeSpeedPerSec * dt;
        float ft = _despFlightTime;

        // Первую секунду (60 тиков) червоточины — МОЩНЫЙ PixelSort, который быстро спадает!
        if (!Main.dedServ && _despStageTick <= 60)
        {
            float psT = Math.Clamp(_despStageTick / 60f, 0f, 1f);
            float psDecay = MathF.Pow(1f - psT, 2.4f);
            if (psDecay > 0.02f)
            {
                ScreenPostProcessSystem.TriggerPixelSort(
                    _despArenaCenter,
                    strength: 1.40f * psDecay,
                    angle: MathHelper.PiOver2,
                    threshold: 0.06f,
                    streakLength: 0.44f * psDecay,
                    decay: 0.26f
                );
            }
        }

        _despPlayerStarNorm = new Vector2(MathF.Sin(ft * 2.2f) * 0.12f, MathF.Cos(ft * 1.8f) * 0.09f);
        _despPlayerStarZ = 0.82f;
        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.036f);

        if (_despStageTick >= DesperateAct3WormholeTicks)
        {
            _despStage = Phase3DesperateStage.Act3_BlackGlitchPortal;
            _despStageTick = 0;
            _despPortalProgress01 = 0f;

            // ФИКСИРУЕМ ФИЗИЧЕСКИЙ КОНЕЦ ЧЕРВОТОЧИНЫ точным дискретным суммированием скорости EASE-IN
            // (0..25% — ровный крейсерский полёт пока дверь раскрывается; 25..100% — взрывной разгон до 3.65×!)
            float exactDistToEnd = 0f;
            for (int st = 1; st <= DesperateAct3BlackPortalTicks; st++)
            {
                float su = st / (float)DesperateAct3BlackPortalTicks;
                float mult = EvalBlackPortalEaseInSpeedMult(su);
                exactDistToEnd += DesperateWormholeSpeedPerSec * mult * (1f / 60f);
            }
            _despWormholeEndWorldZ = _despTunnelTravelDist + exactDistToEnd + DesperatePortalEnterZ;
            _despPortalDepthZ = _despWormholeEndWorldZ - _despTunnelTravelDist;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.05f, Pitch = -0.52f }, _despArenaCenter);
            }
            NPC.netUpdate = true;
        }
    }

    private static float EvalBlackPortalEaseInSpeedMult(float u)
    {
        if (u < 0.25f)
            return 1.0f;
        float t = (u - 0.25f) / 0.75f;
        return 1.0f + 2.65f * MathF.Pow(t, 2.30f);
    }

    private void TickDesperateAct3BlackGlitchPortal(Player target)
    {
        const float dt = 1f / 60f;
        _despFlightTime += dt;

        float u = Math.Clamp(_despStageTick / (float)DesperateAct3BlackPortalTicks, 0f, 1f);
        // После раскрытия (u >= 0.25) скорость взрывно нарастает через EASE-IN до 3.65×, втягивая игрока в чёрный портал!
        float speedAccel = EvalBlackPortalEaseInSpeedMult(u);
        _despTunnelTravelDist += DesperateWormholeSpeedPerSec * speedAccel * dt;

        _despPortalProgress01 = u;
        _despPortalDepthZ = Math.Max(DesperatePortalEnterZ, _despWormholeEndWorldZ - _despTunnelTravelDist);

        // Растяжение и сильный радиальный блюр ВСЕГО кроме чёрного портала включаются синхронно с ease-in разгоном (u > 0.34)!
        float lateSuction = u <= 0.34f ? 0f : Math.Clamp((u - 0.34f) / 0.66f, 0f, 1f);
        if (lateSuction > 0.005f)
            ApplyDesperateBlackPortalStretchPostProcess(lateSuction);
        else
            _despTubeSuction01 = 0f;

        float pullLerp = u <= 0.25f ? 0.10f : MathHelper.Lerp(0.14f, 0.38f, (u - 0.25f) / 0.75f);
        _despPlayerStarNorm = Vector2.Lerp(_despPlayerStarNorm, Vector2.Zero, pullLerp);
        _despPlayerStarZ = MathHelper.Lerp(0.82f, 0.62f, MathF.Pow(u, 2.1f));
        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.044f + 0.052f * lateSuction);

        if (_despStageTick >= DesperateAct3BlackPortalTicks)
        {
            _despTubeSuction01 = 0f;
            EnterDesperateAct3VoidGetReady(target);
        }
    }

    // =========================================================================
    // ЭТАП 3 — ПЕРВЫЙ ПРОТОТИП АКТА 3:
    //   1) Белая Over-HUD вспышка "GET READY" -> вылет в чёрную бездну 3-й фазы (180 глифов + созвездия)
    //   2) Погоня звёзд в Z-глубину -> Дуэль звёзд (6 таранов с разным таймингом, instant-kill за промах)
    //   3) Разлёт влево/вправо -> 1.0 с пауза -> баллистический рывок Мины из глубины
    //   4) Dash input -> вылет синей звезды из левого нижнего угла -> 3D-столкновение ->
    //      кристально-белый экран с чёрными силуэтами и эффектами её же атаки
    //   5) 1.0 с глухой белизны -> 2.0 с плавного возврата в мир -> босс повержен!
    // =========================================================================
    // 15 раундов дуэли звёзд с БЕШЕНЫМ нарастающим темпом (от 517 мс на 1-м ударе до 333 мс и шквальных 8-тиковых пауз к 15-му!):
    private static readonly int[] Act3DuelWaitSchedule      = [34, 24, 30, 20, 26, 18, 22, 15, 19, 13, 16, 11, 14, 10,  8];
    private static readonly int[] Act3DuelTelegraphSchedule = [26, 25, 24, 23, 22, 22, 21, 20, 20, 19, 19, 18, 18, 17, 17];
    private static readonly int[] Act3DuelRamSchedule       = [ 5,  5,  5,  5,  5,  4,  4,  4,  4,  4,  4,  4,  3,  3,  3];

    /// <summary>
    /// Пункты 2, 5, 6: Огромный бело-красный выброс 3D ParallaxNeedles (120 игл на каждый клэш!):
    /// - 35% бьют В СТОРОНУ МИНЫ (+axis конус — сила контратаки игрока!);
    /// - 35% бьют В СТОРОНУ ИГРОКА (-axis конус — сила удара Мины!);
    /// - 30% разлетаются в 3D-перпендикулярном кольце (прямо на камеру, в глубину и в стороны!).
    /// </summary>
    private void SpawnDesperateAct3ClashParallaxNeedles(Vector2 centerNorm, float depthZ, Vector2 clashAxis2D, int count = 120)
    {
        Vector2 axis = clashAxis2D.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-axis.Y, axis.X);

        int towardMinaCut = (count * 35) / 100;
        int towardPlayerCut = (count * 70) / 100;

        for (int i = 0; i < count; i++)
        {
            if (_despAct3NeedleCount >= MaxDesperateAct3Needles)
                _despAct3Needles[Main.rand.Next(_despAct3NeedleCount)] = _despAct3Needles[--_despAct3NeedleCount];

            Vector2 vel2D;
            float velZ;
            float lenScale;
            int maxAge;

            if (i < towardMinaCut)
            {
                // 35%: Мощный конус игл В СТОРОНУ МИНЫ (+axis)!
                Vector2 dir = axis.RotatedBy(Main.rand.NextFloat(-0.54f, 0.54f));
                vel2D = dir * Main.rand.NextFloat(0.062f, 0.165f);
                velZ = Main.rand.NextFloat(-0.026f, 0.024f);
                lenScale = Main.rand.NextFloat(1.30f, 2.45f);
                maxAge = Main.rand.Next(20, 34);
            }
            else if (i < towardPlayerCut)
            {
                // 35%: Мощный встречный конус игл В СТОРОНУ ИГРОКА (-axis)!
                Vector2 dir = (-axis).RotatedBy(Main.rand.NextFloat(-0.54f, 0.54f));
                vel2D = dir * Main.rand.NextFloat(0.062f, 0.165f);
                velZ = Main.rand.NextFloat(-0.032f, 0.018f);
                lenScale = Main.rand.NextFloat(1.30f, 2.45f);
                maxAge = Main.rand.Next(20, 34);
            }
            else
            {
                // 30%: 3D-перпендикулярный веер (на камеру, в глубину и далеко по бокам!)
                float theta = Main.rand.NextFloat(MathHelper.TwoPi);
                float cosT = MathF.Cos(theta);
                float sinT = MathF.Sin(theta);
                float speed = Main.rand.NextFloat(0.045f, 0.135f);
                vel2D = perp * (cosT * speed) + axis * (sinT * speed * 0.24f + Main.rand.NextFloat(-0.020f, 0.020f));
                velZ = -sinT * Main.rand.NextFloat(0.022f, 0.056f);
                lenScale = Main.rand.NextFloat(1.15f, 2.25f);
                maxAge = Main.rand.Next(22, 36);
            }

            _despAct3Needles[_despAct3NeedleCount++] = new DesperateAct3Needle
            {
                PosNorm = centerNorm + vel2D * Main.rand.NextFloat(0.12f, 0.45f),
                VelNorm = vel2D,
                DepthZ = Math.Max(0.22f, depthZ + Main.rand.NextFloat(-0.06f, 0.06f)),
                VelZ = velZ,
                Drag = Main.rand.NextFloat(0.90f, 0.955f),
                LengthScale = lenScale,
                Age = 0,
                MaxAge = maxAge,
                ColorKind = (byte)((i % 5) < 3 ? 0 : ((i % 5) == 3 ? 1 : 2)) // 60% чисто-белых, 20% алых, 20% бело-алых!
            };
        }
    }

    private void AddDesperateAct3ClashBurst(Vector2 centerNorm, float depthZ, Vector2 clashAxis2D, int maxAge = 28)
    {
        if (_despAct3ClashBurstCount >= MaxDesperateAct3ClashBursts)
        {
            int oldest = 0;
            for (int i = 1; i < _despAct3ClashBurstCount; i++)
                if (_despAct3ClashBursts[i].Age > _despAct3ClashBursts[oldest].Age) oldest = i;
            _despAct3ClashBursts[oldest] = _despAct3ClashBursts[--_despAct3ClashBurstCount];
        }

        _despAct3ClashBursts[_despAct3ClashBurstCount++] = new DesperateAct3ClashBurst
        {
            CenterNorm = centerNorm,
            DepthZ = depthZ,
            ClashAxis2D = clashAxis2D.SafeNormalize(Vector2.UnitX),
            Age = 0,
            MaxAge = maxAge,
            Seed = Main.rand.NextFloat(100f)
        };
    }

    private void TriggerDesperateAct3ScreenShake(float magnitudePx, Vector2 direction)
    {
        _despAct3ScreenShakeMag = Math.Max(_despAct3ScreenShakeMag, magnitudePx);
        _despAct3ScreenShakeDir = direction.SafeNormalize(Vector2.UnitX);
    }

    private void TickDesperateAct3ScreenShake()
    {
        if (_despAct3ScreenShakeMag <= 0.35f)
        {
            _despAct3ScreenShakeMag = 0f;
            _despAct3ScreenShakeOffset = Vector2.Zero;
            return;
        }

        // Высокочастотная ударная тряска + направленный отбой вдоль оси столкновения!
        float sign = (_despStageTick & 1) == 0 ? 1f : -1f;
        Vector2 jitter = Main.rand.NextVector2CircularEdge(1f, 1f) * (_despAct3ScreenShakeMag * 0.55f);
        Vector2 kick = _despAct3ScreenShakeDir * (sign * _despAct3ScreenShakeMag * 0.65f);
        _despAct3ScreenShakeOffset = jitter + kick;
        _despAct3ScreenShakeMag *= 0.80f;
    }

    private void TickDesperateAct3ClashBursts()
    {
        TickDesperateAct3ScreenShake();

        for (int i = _despAct3ClashBurstCount - 1; i >= 0; i--)
        {
            _despAct3ClashBursts[i].Age++;
            if (_despAct3ClashBursts[i].Age >= _despAct3ClashBursts[i].MaxAge)
                _despAct3ClashBursts[i] = _despAct3ClashBursts[--_despAct3ClashBurstCount];
        }

        for (int i = _despAct3NeedleCount - 1; i >= 0; i--)
        {
            ref DesperateAct3Needle n = ref _despAct3Needles[i];
            n.PosNorm += n.VelNorm;
            n.DepthZ = Math.Max(0.14f, n.DepthZ + n.VelZ);
            n.VelNorm *= n.Drag;
            n.VelZ *= n.Drag;
            n.Age++;
            if (n.Age >= n.MaxAge)
                _despAct3Needles[i] = _despAct3Needles[--_despAct3NeedleCount];
        }
    }

    /// <summary>
    /// Периодическая смена 3D-вектора полёта сквозь чёрную бездну (влево/вправо/вверх/вниз как в червоточине!)
    /// + лёгкий крен камеры в сторону виража + гиперскоростной MotionBlur/EdgeDepth!
    /// </summary>
    private void TickDesperateAct3FlightVectorAndBlur(float targetSpeedNorm, float tempo01, bool allowBankTilt = true)
    {
        const float dt = 1f / 60f;

        if (--_despAct3FlightTurnTimer <= 0)
        {
            // Выбираем смелый новый вектор поворота: влево-вверх, вправо-вниз, резко влево, резко вверх и т.д.!
            float ang = Main.rand.NextFloat(MathHelper.TwoPi);
            float mag = Main.rand.NextFloat(0.55f, 0.95f);
            Vector2 cand = new(MathF.Cos(ang) * mag, MathF.Sin(ang) * mag * 0.85f);
            // Гарантируем ощутимую смену направления от текущего вектора!
            if (Vector2.DistanceSquared(cand, _despAct3FlightDirGoal) < 0.65f * 0.65f)
                cand = -_despAct3FlightDirGoal + new Vector2(Main.rand.NextFloat(-0.35f, 0.35f), Main.rand.NextFloat(-0.35f, 0.35f));
            _despAct3FlightDirGoal = Vector2.Clamp(cand, new Vector2(-1f, -0.90f), new Vector2(1f, 0.90f));
            _despAct3FlightTurnTimer = Main.rand.Next(56, 94);
        }

        _despAct3FlightDirNorm = Vector2.Lerp(_despAct3FlightDirNorm, _despAct3FlightDirGoal, 0.048f);
        _despAct3VoidZSpeedNorm = MathHelper.Lerp(_despAct3VoidZSpeedNorm, targetSpeedNorm, 0.16f);

        // ОЧЕНЬ СИЛЬНАЯ Z-скорость (до ~28/с на высоком темпе!), плавно тормозит при атаке Мины!
        float zSpeedPerSec = 22.5f * _despAct3VoidZSpeedNorm * (1.0f + 0.65f * tempo01);
        _despAct3VoidZTravel += zSpeedPerSec * dt;

        if (!Main.dedServ)
        {
            // Направленный радиальный blur скорости по Z + EdgeDepth для настоящего драйва!
            float blurAmp = Math.Clamp((_despAct3VoidZSpeedNorm - 0.30f) * (0.28f + 0.16f * tempo01), 0f, 0.46f);
            if (blurAmp > 0.02f)
            {
                ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
                {
                    Active = true,
                    PlayerWorldCenter = _despArenaCenter,
                    VelocityUv = new Vector2(-_despAct3FlightDirNorm.X * 0.014f, -_despAct3FlightDirNorm.Y * 0.014f - 0.010f * _despAct3VoidZSpeedNorm),
                    MotionBlurStrength = blurAmp
                });
                ScreenPostProcessSystem.TriggerEdgeDepth(_despArenaCenter, strength: 0.24f + 0.54f * blurAmp, radius: 1.24f, decay: 0.22f);
            }

            // Лёгкий кинематографический крен камеры в сторону поворота полёта (усиливает чувство 3D-виража!)
            if (allowBankTilt && MathF.Abs(_despAct3FlightDirNorm.X) > 0.04f)
            {
                float bankRad = -_despAct3FlightDirNorm.X * (0.075f + 0.035f * tempo01);
                ScreenPostProcessSystem.RequestScreenTiltVortex(
                    intensity: 0.72f,
                    tiltAngleRad: bankRad,
                    arcBend: 0f,
                    swirlAngleRad: 0f,
                    zoom: 1.08f + 0.04f * tempo01,
                    chroma: 0.08f * _despAct3VoidZSpeedNorm
                );
            }
        }
    }

    private void EnterDesperateAct3VoidGetReady(Player target)
    {
        _despStage = Phase3DesperateStage.Act3_VoidIntroGetReady;
        _despStageTick = 0;
        _despFlightTime = 0f;
        _despAct3VoidZTravel = 0f;
        _despAct3VoidZSpeedNorm = 1.25f;
        _despAct3FlightDirNorm = new Vector2(0.35f, -0.20f);
        _despAct3FlightDirGoal = new Vector2(-0.72f, -0.35f);
        _despAct3FlightTurnTimer = 85;
        _despAct3GlyphRedFlash = 0f;
        _despAct3GlyphCyanFlash = 0f;
        _despAct3MinaAttackGlow01 = 0f;
        _despAct3PlayerAttackGlow01 = 0f;
        _despTubeSuction01 = 0f;
        _despDread01 = 0f;
        _despScreenSpinAngle = 0f;
        _despScreenSpinZoom = 1f;
        _despCosmicLaserCount = 0;
        _despAct3ClashBurstCount = 0;
        _despAct3NeedleCount = 0;

        // После влёта в чёрный портал червоточины: ПОЛНОСТЬЮ ЧЁРНЫЙ экран поверх HUD + БЕЛЫЙ текст "GET READY"!
        _despOverHudWhiteAlpha = 1.0f;
        _despOverHudTextAlpha = 0f;
        _despOverHudText = "GET READY";
        _despOverHudDarkTheme = true;

        _despPlayerStarNorm = new Vector2(-0.24f, 0.24f);
        _despPlayerStarZ = 0.86f;
        _despStarSpringVel = Vector2.Zero;
        _despMinaStarNorm = new Vector2(0.24f, -0.22f);
        _despMinaStarZ = 1.45f;
        _despMinaStarVel = Vector2.Zero;
        _despPlayerTrailCount = 0;
        _despMinaTrailCount = 0;

        _despDuelClashesDone = 0;
        _despDuelClashFlash01 = 0f;
        _despDuelSubState = DesperateDuelSubState.OrbitWait;
        _despDuelStepTick = 0;
        _despDuelParriedCurrent = false;
        _despDuelPairCenterNorm = Vector2.Zero;
        _despDuelPairCenterGoal = new Vector2(-0.26f, -0.18f);
        _despDuelPairSnapTimer = 24;
        _despDuelOrbitDir = 1f;
        _despDuelChoreoMode = 0;

        NPC.hide = true;
        NPC.Center = _despArenaCenter;
        NPC.velocity = Vector2.Zero;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.15f, Pitch = -0.35f }, _despArenaCenter);
            SoundEngine.PlaySound(SoundID.Tink with { Volume = 1.10f, Pitch = 0.52f }, _despArenaCenter);
        }

        NPC.netUpdate = true;
    }

    private void TickDesperateAct3VoidGetReady(Player target)
    {
        const float dt = 1f / 60f;
        _despFlightTime += dt;
        TickDesperateAct3ClashBursts();
        TickDesperateAct3FlightVectorAndBlur(targetSpeedNorm: 1.25f, tempo01: 0.1f, allowBankTilt: false);

        const int holdTicks = 60;
        if (_despStageTick <= holdTicks)
        {
            _despOverHudWhiteAlpha = 1.0f;
            float tIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp((_despStageTick - 4) / 10f, 0f, 1f));
            float tOut = MathHelper.SmoothStep(1f, 0f, Math.Clamp((_despStageTick - (holdTicks - 12)) / 12f, 0f, 1f));
            _despOverHudTextAlpha = tIn * tOut;
        }
        else
        {
            float fadeU = Math.Clamp((_despStageTick - holdTicks) / (float)(DesperateAct3GetReadyTicks - holdTicks), 0f, 1f);
            _despOverHudWhiteAlpha = MathF.Pow(1f - fadeU, 1.55f);
            _despOverHudTextAlpha = 0f;
        }

        float ft = _despFlightTime;
        _despMinaStarNorm = new Vector2(MathF.Cos(ft * 4.2f) * 0.36f, MathF.Sin(ft * 4.2f) * 0.24f);
        _despMinaStarZ = 1.35f;
        _despPlayerStarNorm = new Vector2(-MathF.Cos(ft * 4.2f) * 0.32f, -MathF.Sin(ft * 4.2f) * 0.22f);
        _despPlayerStarZ = 0.88f;

        PushStarTrail(_despMinaTrail, ref _despMinaTrailCount, _despMinaStarNorm, _despMinaStarZ, zDriftPerTick: 0.055f);
        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.048f);

        if (_despStageTick >= DesperateAct3GetReadyTicks)
        {
            _despOverHudWhiteAlpha = 0f;
            _despOverHudTextAlpha = 0f;
            _despOverHudText = string.Empty;
            _despStage = Phase3DesperateStage.Act3_VoidChase;
            _despStageTick = 0;
            NPC.netUpdate = true;
        }
    }

    private void TickDesperateAct3VoidChase(Player target)
    {
        const float dt = 1f / 60f;
        _despFlightTime += dt;
        TickDesperateAct3ClashBursts();
        float u = Math.Clamp(_despStageTick / (float)DesperateAct3VoidChaseTicks, 0f, 1f);
        TickDesperateAct3FlightVectorAndBlur(targetSpeedNorm: 1.55f, tempo01: 0.25f, allowBankTilt: true);

        float ft = _despFlightTime;
        // Двойная спиральная погоня на бешеной Z-скорости с резкими диагональными перебросами!
        float swirlA = ft * 6.2f;
        Vector2 drift = new(MathF.Sin(ft * 2.6f) * 0.34f, MathF.Cos(ft * 2.1f) * 0.24f);
        _despMinaStarNorm = Vector2.Lerp(_despMinaStarNorm, drift + new Vector2(MathF.Cos(swirlA) * 0.38f, MathF.Sin(swirlA) * 0.26f), 0.18f);
        _despMinaStarZ = u < 0.55f
            ? MathHelper.Lerp(1.35f, 2.35f, u / 0.55f)
            : MathHelper.Lerp(2.35f, 0.98f, (u - 0.55f) / 0.45f);

        _despPlayerStarNorm = Vector2.Lerp(_despPlayerStarNorm, drift - new Vector2(MathF.Cos(swirlA) * 0.30f, MathF.Sin(swirlA) * 0.22f), 0.16f);
        _despPlayerStarZ = MathHelper.Lerp(0.88f, 0.92f, u);

        PushStarTrail(_despMinaTrail, ref _despMinaTrailCount, _despMinaStarNorm, _despMinaStarZ, zDriftPerTick: 0.068f);
        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.056f);

        if (_despStageTick >= DesperateAct3VoidChaseTicks)
        {
            _despStage = Phase3DesperateStage.Act3_StarDuel;
            _despStageTick = 0;
            _despDuelClashesDone = 0;
            _despDuelOrbitAngle = -MathHelper.PiOver2 + 0.45f;
            StartDesperateDuelOrbitWait();
            NPC.netUpdate = true;
        }
    }

    private void StartDesperateDuelOrbitWait()
    {
        _despDuelSubState = DesperateDuelSubState.OrbitWait;
        _despDuelStepTick = 0;
        _despDuelParriedCurrent = false;
        int idx = Math.Clamp(_despDuelClashesDone, 0, Act3DuelWaitSchedule.Length - 1);
        _despDuelWaitDuration = Act3DuelWaitSchedule[idx];
        _despDuelCurrentTelegraphTicks = Act3DuelTelegraphSchedule[idx];
        _despDuelCurrentRamTicks = Act3DuelRamSchedule[idx];
        _despDuelChoreoMode = _despDuelClashesDone % 4;
        if (_despDuelClashesDone % 2 == 1)
            _despDuelOrbitDir = -_despDuelOrbitDir;
        PickNextDuelPairSnapTarget();
    }

    private void PickNextDuelPairSnapTarget()
    {
        // Срывы пары звёзд по диагоналям экрана (лево-верх / право-низ / право-верх / лево-низ), без хаотичной тряски!
        int quad = Main.rand.Next(4);
        Vector2 target = quad switch
        {
            0 => new Vector2(-0.32f, -0.24f), // Лево-вверх
            1 => new Vector2(+0.32f, +0.24f), // Право-вниз
            2 => new Vector2(+0.32f, -0.24f), // Право-вверх
            _ => new Vector2(-0.32f, +0.24f)  // Лево-низ
        };
        if (Vector2.DistanceSquared(target, _despDuelPairCenterGoal) < 0.16f)
            target = -_despDuelPairCenterGoal;

        _despDuelPairCenterGoal = target;
        _despDuelPairSnapTimer = Main.rand.Next(13, 22);
    }

    private void TickDesperateAct3StarDuel(Player target)
    {
        const float dt = 1f / 60f;
        _despFlightTime += dt;
        _despDuelStepTick++;
        TickDesperateAct3ClashBursts();

        float tempo01 = Math.Clamp(_despDuelClashesDone / (float)Math.Max(1, DesperateAct3DuelClashesTarget - 1), 0f, 1f);
        if (_despAct3GlyphRedFlash > 0f) _despAct3GlyphRedFlash = Math.Max(0f, _despAct3GlyphRedFlash - 0.055f);
        if (_despAct3GlyphCyanFlash > 0f) _despAct3GlyphCyanFlash = Math.Max(0f, _despAct3GlyphCyanFlash - 0.055f);
        if (_despDuelClashFlash01 > 0f) _despDuelClashFlash01 = Math.Max(0f, _despDuelClashFlash01 - 0.065f);
        if (_despAct3PlayerAttackGlow01 > 0f) _despAct3PlayerAttackGlow01 = Math.Max(0f, _despAct3PlayerAttackGlow01 - 0.08f);

        // ОЧЕНЬ СИЛЬНАЯ Z-скорость в полёте, которая драматично ЗАМЕДЛЯЕТСЯ в момент красной атаки Мины!
        float desiredZSpeed = _despDuelSubState switch
        {
            DesperateDuelSubState.CrossTelegraph => 0.38f, // Замедление мира при атаке звёздочки!
            DesperateDuelSubState.RamStrike => 0.48f,
            DesperateDuelSubState.CounterConverge => 0.32f,
            DesperateDuelSubState.ClashRecoil => _despDuelStepTick <= 4 ? 0.25f : 1.65f,
            _ => 1.48f + 0.65f * tempo01 // Бешеная гиперскорость Z во время кружения и виражей!
        };
        TickDesperateAct3FlightVectorAndBlur(desiredZSpeed, tempo01, allowBankTilt: _despDuelSubState != DesperateDuelSubState.ClashRecoil);

        // Плавное свечение Мины при атаке
        float targetMinaGlow = _despDuelSubState is DesperateDuelSubState.CrossTelegraph or DesperateDuelSubState.RamStrike or DesperateDuelSubState.CounterConverge
            ? 1.0f
            : 0f;
        _despAct3MinaAttackGlow01 = MathHelper.Lerp(_despAct3MinaAttackGlow01, targetMinaGlow, targetMinaGlow > _despAct3MinaAttackGlow01 ? 0.36f : 0.16f);

        // Живой микро-драйв камеры на высоком темпе
        if (!Main.dedServ && _despDuelSubState == DesperateDuelSubState.OrbitWait && _despStageTick % 4 == 0 && tempo01 > 0.25f)
            PulseCamera(_despArenaCenter, Main.rand.NextVector2CircularEdge(1f, 1f), 1.4f + 3.2f * tempo01, 18f, 3);

        switch (_despDuelSubState)
        {
            case DesperateDuelSubState.OrbitWait:
            {
                // ХОРЕОГРАФИЯ 2 ЗВЁЗД: кружатся друг вокруг друга, резко срываются по диагоналям экрана
                // (лево-вверх / право-вниз), переплетаются двойной спиралью по Z — живо, но читаемо!
                if (--_despDuelPairSnapTimer <= 0)
                    PickNextDuelPairSnapTarget();

                _despDuelPairCenterNorm = Vector2.Lerp(_despDuelPairCenterNorm, _despDuelPairCenterGoal, 0.13f + 0.05f * tempo01);
                float angularSpeed = (6.4f + 5.2f * tempo01) * _despDuelOrbitDir;
                _despDuelOrbitAngle += angularSpeed * dt;

                Vector2 playerGoal;
                Vector2 minaGoal;
                float playerZGoal = 0.88f;
                float minaZGoal = 0.98f;

                switch (_despDuelChoreoMode)
                {
                    case 0:
                    {
                        // Паттерн 0: Тесная двойная орбита (звёзды кружатся друг в друге), пока центр пары срывается по диагоналям!
                        float rx = 0.28f + 0.06f * MathF.Sin(_despFlightTime * 5.2f);
                        float ry = 0.22f + 0.05f * MathF.Cos(_despFlightTime * 4.8f);
                        Vector2 off = new(MathF.Cos(_despDuelOrbitAngle) * rx, MathF.Sin(_despDuelOrbitAngle) * ry);
                        playerGoal = _despDuelPairCenterNorm - off;
                        minaGoal = _despDuelPairCenterNorm + off;
                        playerZGoal = 0.86f + 0.12f * MathF.Sin(_despDuelOrbitAngle);
                        minaZGoal = 0.96f - 0.12f * MathF.Sin(_despDuelOrbitAngle);
                        break;
                    }
                    case 1:
                    {
                        // Паттерн 1: Диагональный кросс-рывок по всему экрану (лево-вверх <-> право-вниз с перехлёстом!)
                        float swing = MathF.Sin(_despDuelOrbitAngle * 0.85f);
                        Vector2 diagAxis = _despDuelPairCenterGoal.X * _despDuelPairCenterGoal.Y >= 0f
                            ? new Vector2(0.56f, 0.40f)
                            : new Vector2(0.56f, -0.40f);
                        Vector2 crossPerp = new(-diagAxis.Y * 0.42f, diagAxis.X * 0.42f);
                        float arc = MathF.Cos(_despDuelOrbitAngle * 0.85f);
                        playerGoal = -diagAxis * swing + crossPerp * arc;
                        minaGoal = diagAxis * swing - crossPerp * arc;
                        playerZGoal = 0.84f + 0.14f * arc;
                        minaZGoal = 0.96f - 0.14f * arc;
                        break;
                    }
                    case 2:
                    {
                        // Паттерн 2: Спиральная восьмёрка (Лиссажу) с обменом глубиной Z!
                        float a = _despDuelOrbitAngle * 0.95f;
                        playerGoal = _despDuelPairCenterNorm * 0.55f + new Vector2(MathF.Sin(a) * 0.44f, MathF.Sin(a * 2f) * 0.28f);
                        minaGoal = _despDuelPairCenterNorm * 0.55f + new Vector2(MathF.Sin(a + MathHelper.Pi) * 0.44f, MathF.Sin((a + MathHelper.Pi) * 2f) * 0.28f);
                        playerZGoal = 0.86f + 0.18f * MathF.Cos(a);
                        minaZGoal = 0.98f - 0.18f * MathF.Cos(a);
                        break;
                    }
                    default:
                    {
                        // Паттерн 3: Хищные встречные фланговые срывы через центр
                        float pulse = MathF.Cos(_despDuelOrbitAngle * 1.1f);
                        Vector2 rad = new(MathF.Cos(_despDuelOrbitAngle * 0.55f), MathF.Sin(_despDuelOrbitAngle * 0.55f) * 0.78f);
                        playerGoal = _despDuelPairCenterNorm * 0.45f - rad * (0.20f + 0.30f * MathF.Abs(pulse));
                        minaGoal = _despDuelPairCenterNorm * 0.45f + rad * (0.24f + 0.34f * MathF.Abs(pulse));
                        playerZGoal = 0.85f;
                        minaZGoal = 0.98f + 0.14f * pulse;
                        break;
                    }
                }

                // Пружинно-плавные, но хлёсткие перебросы звёзд (динамично и без дёрганого шума!)
                Vector2 pClamp = Vector2.Clamp(playerGoal, new Vector2(-0.68f, -0.58f), new Vector2(0.68f, 0.58f));
                Vector2 mClamp = Vector2.Clamp(minaGoal, new Vector2(-0.72f, -0.62f), new Vector2(0.72f, 0.62f));
                _despStarSpringVel = _despStarSpringVel * 0.64f + (pClamp - _despPlayerStarNorm) * 0.26f;
                _despMinaStarVel = _despMinaStarVel * 0.64f + (mClamp - _despMinaStarNorm) * 0.26f;

                _despPlayerStarNorm = Vector2.Clamp(_despPlayerStarNorm + _despStarSpringVel, new Vector2(-0.72f, -0.62f), new Vector2(0.72f, 0.62f));
                _despMinaStarNorm = Vector2.Clamp(_despMinaStarNorm + _despMinaStarVel, new Vector2(-0.76f, -0.66f), new Vector2(0.76f, 0.66f));
                _despPlayerStarZ = MathHelper.Lerp(_despPlayerStarZ, playerZGoal, 0.16f);
                _despMinaStarZ = MathHelper.Lerp(_despMinaStarZ, minaZGoal, 0.16f);

                if (_despDuelStepTick >= _despDuelWaitDuration)
                {
                    // ЗАЖИГАЕМ ЯРЧАЙШИЙ КРАСНЫЙ КРЕСТ + ОГНЕННО-АЛОЕ СИЯНИЕ МИНЫ!
                    _despDuelSubState = DesperateDuelSubState.CrossTelegraph;
                    _despDuelStepTick = 0;
                    _despDuelParriedCurrent = false;
                    // Разводим звёзды чуть пошире если они были вплотную, чтобы линия тарана читалась кристально!
                    Vector2 sep = _despMinaStarNorm - _despPlayerStarNorm;
                    if (sep.Length() < 0.34f)
                        _despMinaStarNorm = Vector2.Clamp(_despPlayerStarNorm + sep.SafeNormalize(new Vector2(0.7f, -0.7f)) * 0.46f, new Vector2(-0.72f, -0.62f), new Vector2(0.72f, 0.62f));
                    _despDuelRamStartNorm = _despMinaStarNorm;
                    _despAct3GlyphRedFlash = 1.0f;
                    _despAct3MinaAttackGlow01 = 1.0f;
                    _despGlyphCharOffset++;

                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Tink with
                        {
                            Volume = 1.15f,
                            Pitch = 0.50f + tempo01 * 0.45f,
                            PitchVariance = 0f,
                            MaxInstances = 1,
                            SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
                        }, _despArenaCenter);
                        SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.96f, Pitch = 0.48f + tempo01 * 0.25f }, _despArenaCenter);
                        ScreenPostProcessSystem.RequestFocusWarp(_despArenaCenter, 0.58f, powerScale: 0.15f, maxRadius: 0.48f);
                    }
                }
                break;
            }

            case DesperateDuelSubState.CrossTelegraph:
            {
                // Мир слегка замедляется, Мина-звезда пылает ослепительно красным и оттягивается назад в замах!
                float u = Math.Clamp(_despDuelStepTick / (float)Math.Max(1, _despDuelCurrentTelegraphTicks), 0f, 1f);
                Vector2 away = (_despDuelRamStartNorm - _despPlayerStarNorm).SafeNormalize(-Vector2.UnitY);
                _despMinaStarNorm = _despDuelRamStartNorm + away * (MathF.Sin(u * MathHelper.PiOver2) * 0.14f);
                _despMinaStarZ = MathHelper.Lerp(_despMinaStarZ, 0.96f, 0.18f);

                // Синяя звезда напряжённо замедляется на позиции, готовясь к встречному удару
                _despStarSpringVel *= 0.78f;
                _despPlayerStarNorm = Vector2.Clamp(_despPlayerStarNorm + _despStarSpringVel * 0.35f, new Vector2(-0.68f, -0.58f), new Vector2(0.68f, 0.58f));
                _despPlayerStarZ = MathHelper.Lerp(_despPlayerStarZ, 0.88f, 0.18f);

                if (_despDuelStepTick >= _despDuelCurrentTelegraphTicks)
                {
                    _despDuelSubState = DesperateDuelSubState.RamStrike;
                    _despDuelStepTick = 0;
                    _despDuelRamStartNorm = _despMinaStarNorm;
                    Vector2 ramDir = (_despPlayerStarNorm - _despDuelRamStartNorm).SafeNormalize(Vector2.UnitY);
                    _despDuelRamEndNorm = _despPlayerStarNorm + ramDir * 0.36f;

                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item71 with { Volume = 1.0f, Pitch = 0.36f + tempo01 * 0.28f }, _despArenaCenter);
                }
                break;
            }

            case DesperateDuelSubState.RamStrike:
            {
                float u = Math.Clamp(_despDuelStepTick / (float)Math.Max(1, _despDuelCurrentRamTicks), 0f, 1f);
                _despMinaStarNorm = Vector2.Lerp(_despDuelRamStartNorm, _despDuelRamEndNorm, MathF.Pow(u, 0.78f));
                _despMinaStarZ = MathHelper.Lerp(_despMinaStarZ, _despPlayerStarZ, 0.35f);

                if (_despDuelStepTick >= _despDuelCurrentRamTicks && !_despDuelParriedCurrent)
                {
                    TriggerDesperateAct3InstantKill(target, "TOO SLOW!", fromBallistic: false);
                    return;
                }
                break;
            }

            case DesperateDuelSubState.CounterConverge:
            {
                // ПАРИРОВАНИЕ: ИГРОК ТОЖЕ АТАКУЕТ! Синяя и алая звёзды стремительно несутся навстречу друг другу в точку удара!
                float u = Math.Clamp(_despDuelStepTick / (float)DesperateAct3DuelCounterTicks, 0f, 1f);
                float ease = MathF.Pow(u, 0.85f);

                _despPlayerStarNorm = Vector2.Lerp(_despDuelPlayerConvergeStart, _despDuelClashCenterNorm, ease);
                _despMinaStarNorm = Vector2.Lerp(_despDuelMinaConvergeStart, _despDuelClashCenterNorm, ease);
                _despPlayerStarZ = MathHelper.Lerp(_despPlayerStarZ, 0.88f, 0.35f);
                _despMinaStarZ = MathHelper.Lerp(_despMinaStarZ, 0.88f, 0.35f);
                _despAct3PlayerAttackGlow01 = 1.0f;

                if (_despDuelStepTick >= DesperateAct3DuelCounterTicks)
                {
                    // МОМЕНТ СТОЛКНОВЕНИЯ ЗВЁЗД!
                    // 3D-перпендикулярный shockwave + 42 3D-партикла перпендикулярно линии удара + резкая BW + встряска экрана!
                    _despDuelSubState = DesperateDuelSubState.ClashRecoil;
                    _despDuelStepTick = 0;
                    _despDuelClashFlash01 = 1.0f;
                    _despAct3GlyphRedFlash = 1.0f;
                    _despAct3GlyphCyanFlash = 0f;
                    _despGlyphCharOffset++;

                    AddDesperateAct3ClashBurst(_despDuelClashCenterNorm, 0.88f, _despDuelClashAxis2D, maxAge: 40);
                    SpawnDesperateAct3ClashParallaxNeedles(_despDuelClashCenterNorm, 0.88f, _despDuelClashAxis2D, count: 120);

                    // Резко разворачиваем вектор полёта на каждом 2-м клэше для бешеного драйва!
                    if (_despDuelClashesDone % 2 == 0)
                        _despAct3FlightTurnTimer = 1;

                    // Задаём мощные противоположные скорости разлёта обеих звёзд!
                    Vector2 recoilDir = _despDuelClashAxis2D.SafeNormalize(Vector2.UnitX);
                    Vector2 perpKick = new Vector2(-recoilDir.Y, recoilDir.X) * (_despDuelOrbitDir * 0.055f);
                    _despStarSpringVel = -recoilDir * 0.145f - perpKick;
                    _despMinaStarVel = recoilDir * 0.155f + perpKick;
                    _despDuelOrbitAngle = recoilDir.ToRotation() + _despDuelOrbitDir * 0.75f;

                    if (!Main.dedServ)
                    {
                        float pitch = MathHelper.Lerp(0.22f, 0.96f, (_despDuelClashesDone - 1) / (float)Math.Max(1, DesperateAct3DuelClashesTarget - 1));
                        SoundEngine.PlaySound(SoundID.Item37 with { Volume = 1.18f, Pitch = pitch }, _despArenaCenter);
                        SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.92f, Pitch = 0.18f + pitch * 0.35f }, _despArenaCenter);
                        SoundEngine.PlaySound(SoundID.Tink with { Volume = 1.08f, Pitch = pitch + 0.15f }, _despArenaCenter);

                        // РЕЗКАЯ BW-ВСПЫШКА + ImpactFrame + Фишай + PixelSort + мощная встряска экрана!
                        ScreenPostProcessSystem.RequestSustainedDuotone(
                            bgColor: Color.Black,
                            fgColor: Color.White,
                            intensity: 1.0f,
                            shadowFloor: 0.08f,
                            highlightCeil: 0.42f,
                            edgeAccent: 0.58f,
                            snapIn: true
                        );
                        ScreenPostProcessSystem.TriggerImpactFrame(_despArenaCenter, ticks: 2, withDesaturate: false);
                        ScreenPostProcessSystem.TriggerBlackFlash(_despArenaCenter, angle: _despDuelClashAxis2D.ToRotation() + MathHelper.PiOver2, intensity: 1.0f, durationTicks: 12);
                        ScreenPostProcessSystem.RequestSoftScreenFlash(
                            (_despDuelClashesDone % 3 != 2) ? Color.White : new Color(255, 28, 58),
                            0.46f, 1, 10, _despArenaCenter
                        );
                        ScreenPostProcessSystem.TriggerFisheye(_despArenaCenter, strength: -0.58f, radius: 1.14f, decay: 0.16f);
                        ScreenPostProcessSystem.TriggerPixelSort(_despArenaCenter, 1.08f, _despDuelClashAxis2D.ToRotation() + MathHelper.PiOver2, 0.08f, 0.34f, 0.18f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            _despArenaCenter, _despDuelClashAxis2D, 32f + 12f * tempo01, 24f, 15, 2800f, "DespStarClash"
                        ));
                        TriggerDesperateAct3ScreenShake(36f + 14f * tempo01, _despDuelClashAxis2D);
                    }
                    NPC.netUpdate = true;
                }
                break;
            }

            case DesperateDuelSubState.ClashRecoil:
            {
                // Первые 4 тика держим резкую контрастную BW-вспышку удара!
                if (!Main.dedServ && _despDuelStepTick <= 4)
                {
                    ScreenPostProcessSystem.RequestSustainedDuotone(
                        bgColor: Color.Black,
                        fgColor: Color.White,
                        intensity: 1.0f,
                        shadowFloor: 0.08f,
                        highlightCeil: 0.42f,
                        edgeAccent: 0.58f,
                        snapIn: true
                    );
                }

                // Обе звезды с мощной инерцией разлетаются в противоположные стороны и выходят обратно на вираж!
                _despStarSpringVel *= 0.84f;
                _despMinaStarVel *= 0.84f;
                _despPlayerStarNorm = Vector2.Clamp(_despPlayerStarNorm + _despStarSpringVel, new Vector2(-0.72f, -0.62f), new Vector2(0.72f, 0.62f));
                _despMinaStarNorm = Vector2.Clamp(_despMinaStarNorm + _despMinaStarVel, new Vector2(-0.76f, -0.66f), new Vector2(0.76f, 0.66f));
                _despMinaStarZ = MathHelper.Lerp(_despMinaStarZ, 1.08f, 0.12f);

                // По мере роста темпа пауза после отскока тоже чуть ускоряется (18 -> 13 тиков)
                int recoilHold = Math.Max(8, DesperateAct3DuelClashHoldTicks - (_despDuelClashesDone * 6) / Math.Max(1, DesperateAct3DuelClashesTarget));
                if (_despDuelStepTick >= recoilHold)
                {
                    if (_despDuelClashesDone >= DesperateAct3DuelClashesTarget)
                    {
                        // ВСЕ 10 ПАРИРОВАНИЙ ВЗЯТЫ -> РАЗЛЁТ ЗВЁЗД (СИНЯЯ ВЛЕВО, АЛАЯ ВПРАВО)!
                        _despStage = Phase3DesperateStage.Act3_StarSplit;
                        _despStageTick = 0;
                        _despDuelClashFlash01 = 1.0f;
                        _despDuelClashCenterNorm = (_despPlayerStarNorm + _despMinaStarNorm) * 0.5f;
                        AddDesperateAct3ClashBurst(_despDuelClashCenterNorm, 0.88f, Vector2.UnitX, maxAge: 46);
                        SpawnDesperateAct3ClashParallaxNeedles(_despDuelClashCenterNorm, 0.88f, Vector2.UnitX, count: 170);

                        if (!Main.dedServ)
                        {
                            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.20f, Pitch = 0.06f }, _despArenaCenter);
                            ScreenPostProcessSystem.TriggerImpactFrame(_despArenaCenter, ticks: 3, withDesaturate: false);
                            ScreenPostProcessSystem.TriggerBlackFlash(_despArenaCenter, angle: 0f, intensity: 0.98f, durationTicks: 16);
                            PulseCamera(_despArenaCenter, Vector2.UnitX, 24f, 22f, 16);
                        }
                        NPC.netUpdate = true;
                        return;
                    }

                    StartDesperateDuelOrbitWait();
                }
                break;
            }
        }

        float trailDrift = 0.036f + 0.032f * _despAct3VoidZSpeedNorm;
        PushStarTrail(_despMinaTrail, ref _despMinaTrailCount, _despMinaStarNorm, _despMinaStarZ, zDriftPerTick: trailDrift);
        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: trailDrift * 0.90f);
    }

    private void HandleDesperateAct3StarDuelDash(Player player)
    {
        if (_despDuelSubState is DesperateDuelSubState.CrossTelegraph or DesperateDuelSubState.RamStrike)
        {
            if (_despDuelParriedCurrent)
                return;

            _despDuelParriedCurrent = true;
            _despDuelClashesDone = Math.Min(DesperateAct3DuelClashesTarget, _despDuelClashesDone + 1);
            // Запускаем встречную контратаку игрока -> обе звезды врезаются друг в друга!
            _despDuelSubState = DesperateDuelSubState.CounterConverge;
            _despDuelStepTick = 0;
            _despDuelPlayerConvergeStart = _despPlayerStarNorm;
            _despDuelMinaConvergeStart = _despMinaStarNorm;
            _despDuelClashCenterNorm = Vector2.Lerp(_despPlayerStarNorm, _despMinaStarNorm, 0.50f);
            _despDuelClashAxis2D = (_despMinaStarNorm - _despPlayerStarNorm).SafeNormalize(Vector2.UnitX);
            _despAct3PlayerAttackGlow01 = 1.0f;

            player.GetModPlayer<MinaPhase3ScreenLockPlayer>().GrantVirtualDashParryProtection(26);

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.92f, Pitch = 0.62f }, _despArenaCenter);

            NPC.netUpdate = true;
            return;
        }

        // Фальстарт вне красного креста (после короткого грейса 10 тиков) -> Instant-Kill!
        if (_despDuelSubState == DesperateDuelSubState.OrbitWait && _despDuelStepTick > 10)
            TriggerDesperateAct3InstantKill(player, "TOO EARLY!", fromBallistic: false);
    }

    private void TickDesperateAct3StarSplit(Player target)
    {
        const float dt = 1f / 60f;
        _despFlightTime += dt;
        TickDesperateAct3ClashBursts();
        _despAct3MinaAttackGlow01 = Math.Max(0f, _despAct3MinaAttackGlow01 - 0.08f);
        _despAct3PlayerAttackGlow01 = Math.Max(0f, _despAct3PlayerAttackGlow01 - 0.08f);
        _despAct3VoidZTravel += 1.4f * dt;
        if (_despDuelClashFlash01 > 0f) _despDuelClashFlash01 = Math.Max(0f, _despDuelClashFlash01 - 0.055f);
        if (_despAct3GlyphCyanFlash > 0f) _despAct3GlyphCyanFlash = Math.Max(0f, _despAct3GlyphCyanFlash - 0.05f);

        // Ровно 1.0 с (60 тиков): синяя звезда игрока стремительно улетает ВЛЕВО, алая Мины — ВПРАВО!
        float u = Math.Clamp(_despStageTick / (float)DesperateAct3StarSplitTicks, 0f, 1f);
        float fly = MathF.Pow(u, 1.35f);

        _despPlayerStarNorm = Vector2.Lerp(_despPlayerStarNorm, new Vector2(-2.25f, 0.35f), 0.10f + 0.14f * fly);
        _despMinaStarNorm = Vector2.Lerp(_despMinaStarNorm, new Vector2(+2.25f, -0.35f), 0.10f + 0.14f * fly);
        _despPlayerStarZ = 0.88f;
        _despMinaStarZ = MathHelper.Lerp(1.05f, 1.50f, u);

        PushStarTrail(_despMinaTrail, ref _despMinaTrailCount, _despMinaStarNorm, _despMinaStarZ, zDriftPerTick: 0.025f);
        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.025f);

        if (_despStageTick >= DesperateAct3StarSplitTicks)
        {
            // ПУНКТ 7: ЧЕРЕЗ 1 СЕКУНДУ МИНА ПРИЛЕТАЕТ СПРАВА СВЕРХУ ПО МОЩНОЙ 3D БАЛЛИСТИЧЕСКОЙ ПАРАБОЛЕ!
            _despStage = Phase3DesperateStage.Act3_FinalBallisticLunge;
            _despStageTick = 0;
            _despMinaStarNorm = new Vector2(1.18f, -0.92f); // Старт справа сверху — сразу КРУПНАЯ пылающая звезда!
            _despMinaStarZ = 3.10f;                          // Крупный масштаб с 1-го кадра -> разрастается в колоссальную звезду!
            _despMinaTrailCount = 0;
            _despPlayerTrailCount = 0;
            _despAct3GlyphRedFlash = 1.0f;
            _despGlyphCharOffset++;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.20f, Pitch = -0.20f }, _despArenaCenter);
                SoundEngine.PlaySound(SoundID.Tink with { Volume = 1.15f, Pitch = 0.82f }, _despArenaCenter);
                ScreenPostProcessSystem.RequestFocusWarp(_despArenaCenter, 0.72f, powerScale: 0.20f, maxRadius: 0.72f);
            }
            NPC.netUpdate = true;
        }
    }

    private void TickDesperateAct3FinalBallisticLunge(Player target)
    {
        const float dt = 1f / 60f;
        _despFlightTime += dt;
        TickDesperateAct3ClashBursts();
        _despAct3MinaAttackGlow01 = 1.0f;
        _despAct3VoidZSpeedNorm = 1.55f;
        _despAct3FlightDirNorm = Vector2.Lerp(_despAct3FlightDirNorm, new Vector2(0.35f, -0.28f), 0.12f);
        _despAct3VoidZTravel += 9.5f * dt;
        float u = Math.Clamp(_despStageTick / (float)DesperateAct3BallisticTicks, 0f, 1f);

        // МОЩНАЯ 3D БАЛЛИСТИЧЕСКАЯ ПАРАБОЛА СПРАВА СВЕРХУ (+1.36, -1.12) ВНИЗ-ВЛЕВО К КАМЕРЕ!
        // Сначала взмывает по высокой выпуклой дуге справа сверху, затем с ускорением пикирует вниз-влево на игрока!
        float x = MathHelper.Lerp(1.18f, -0.52f, MathF.Pow(u, 1.15f));
        float parabolaArc = MathF.Sin(u * MathHelper.Pi) * 0.36f; // Мощная параболическая дуга справа сверху!
        float y = MathHelper.Lerp(-0.92f, +0.52f, MathF.Pow(u, 1.52f)) - parabolaArc;
        float z = MathHelper.Lerp(3.10f, 0.42f, MathF.Pow(u, 1.25f));

        _despMinaStarNorm = new Vector2(x, y);
        _despMinaStarZ = z;
        PushStarTrail(_despMinaTrail, ref _despMinaTrailCount, _despMinaStarNorm, _despMinaStarZ, zDriftPerTick: -0.045f);

        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.TriggerEdgeDepth(_despArenaCenter, strength: 0.30f + 0.85f * u, radius: 1.18f, decay: 0.18f);
            if (_despStageTick % 3 == 0)
                TriggerDesperateAct3ScreenShake(3.5f + 10f * u * u, new Vector2(-1f, 1f));
        }

        if (_despStageTick >= DesperateAct3BallisticTicks)
            TriggerDesperateAct3InstantKill(target, "CONSUMED!", fromBallistic: true);
    }

    private void HandleDesperateAct3FinalBallisticDash(Player player)
    {
        // ИГРОК СПАРИРОВАЛ ФИНАЛЬНУЮ ПАРАБОЛУ -> СИНЯЯ ЗВЕЗДА ВЫЛЕТАЕТ ИЗ ЛЕВОГО НИЖНЕГО УГЛА НА 3D-ПЕРЕХВАТ!
        _despStage = Phase3DesperateStage.Act3_Final3DCollision;
        _despStageTick = 0;

        _despFinalMinaCollStartNorm = _despMinaStarNorm;
        _despFinalMinaCollStartZ = _despMinaStarZ;

        // Точка встречного столкновения чуть правее и выше центра — на пересечении баллистической параболы справа сверху и рывка снизу слева!
        _despFinalCollisionNorm = new Vector2(
            Math.Clamp(_despMinaStarNorm.X * 0.45f + 0.10f, -0.18f, 0.32f),
            Math.Clamp(_despMinaStarNorm.Y * 0.45f - 0.08f, -0.26f, 0.16f)
        );
        Vector2 impactDir = (_despFinalCollisionNorm - new Vector2(-1.26f, +1.08f)).SafeNormalize(new Vector2(0.75f, -0.66f));
        _despFinalImpactAngleRad = impactDir.ToRotation();

        _despPlayerStarNorm = new Vector2(-1.26f, +1.08f);
        _despPlayerStarZ = 0.42f;
        _despPlayerTrailCount = 0;

        player.GetModPlayer<MinaPhase3ScreenLockPlayer>().GrantVirtualDashParryProtection(60);

        if (!Main.dedServ)
        {
            MinaAudio.PlayOneShot(MinaCue.SuddenStrikeLaunch, _despArenaCenter);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 1.15f, Pitch = 0.42f }, _despArenaCenter);
            ScreenPostProcessSystem.TriggerFisheye(_despArenaCenter, strength: -0.45f, radius: 1.05f, decay: 0.16f);
            TriggerDesperateAct3ScreenShake(18f, impactDir);
        }

        NPC.netUpdate = true;
    }

    private void TickDesperateAct3Final3DCollision(Player target)
    {
        const float dt = 1f / 60f;
        _despFlightTime += dt;
        TickDesperateAct3ClashBursts();
        _despAct3VoidZTravel += 11.0f * dt;

        // 14 тиков (0.23 с): синяя звезда по встречной параболе снизу слева врезается в падающую справа сверху звезду Мины!
        float u = Math.Clamp(_despStageTick / 14f, 0f, 1f);
        float ease = MathF.Pow(u, 0.85f);

        Vector2 pLinear = Vector2.Lerp(new Vector2(-1.26f, +1.08f), _despFinalCollisionNorm, ease);
        // Лёгкий выпуклый баллистический прогиб встречного рывка игрока
        _despPlayerStarNorm = pLinear + new Vector2(-0.10f, -0.14f) * MathF.Sin(u * MathHelper.Pi);
        _despPlayerStarZ = MathHelper.Lerp(0.42f, 1.02f, ease);

        Vector2 mLinear = Vector2.Lerp(_despFinalMinaCollStartNorm, _despFinalCollisionNorm, ease);
        _despMinaStarNorm = mLinear + new Vector2(0.08f, -0.12f) * MathF.Sin(u * MathHelper.Pi);
        _despMinaStarZ = MathHelper.Lerp(_despFinalMinaCollStartZ, 1.02f, ease);

        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.018f);
        PushStarTrail(_despMinaTrail, ref _despMinaTrailCount, _despMinaStarNorm, _despMinaStarZ, zDriftPerTick: -0.018f);

        if (_despStageTick >= 14)
        {
            // МОМЕНТ ФИНАЛЬНОГО СТОЛКНОВЕНИЯ -> КРИСТАЛЬНО-БЕЛЫЙ ЭКРАН + ПОЛНЫЙ ЧЁРНЫЙ БУКЕТ PALMHIT ИЗ-ЗА СПИНЫ МИНЫ!
            _despStage = Phase3DesperateStage.Act3_WhiteBlackClimax;
            _despStageTick = 0;
            _despClimaxSeed = Main.rand.NextFloat(100f);

            if (!Main.dedServ)
            {
                MinaAudio.PlayOneShot(MinaCue.ThroughPierceHit, _despArenaCenter);
                SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.25f, Pitch = -0.22f }, _despArenaCenter);
                SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.20f, Pitch = -0.40f }, _despArenaCenter);
                ScreenPostProcessSystem.TriggerImpactFrame(_despArenaCenter, ticks: 4, withDesaturate: false);
                TriggerDesperateAct3ScreenShake(54f, _despFinalImpactAngleRad.ToRotationVector2());
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    _despArenaCenter, _despFinalImpactAngleRad.ToRotationVector2(), 42f, 18f, 30, 2800f, "DespFinal3DImpact"
                ));
            }
            NPC.netUpdate = true;
        }
    }

    private void TickDesperateAct3WhiteBlackClimax(Player target)
    {
        TickDesperateAct3ScreenShake();

        if (!Main.dedServ && _despStageTick is 10 or 22)
        {
            TriggerDesperateAct3ScreenShake(26f, _despFinalImpactAngleRad.ToRotationVector2());
        }

        if (_despStageTick >= DesperateAct3WhiteBlackClimaxTicks)
        {
            // ЗАЛИВАЕМ ЭКРАН ЧИСТОЙ БЕЛИЗНОЙ НА ~1 СЕКУНДУ — МИНА УЖЕ ИСЧЕЗАЕТ С ЭКРАНА!
            _despStage = Phase3DesperateStage.Act3_VictoryWhiteout;
            _despStageTick = 0;
            _despOverHudWhiteAlpha = 1.0f;
            _despOverHudTextAlpha = 0f;
            _despOverHudText = string.Empty;
            _despOverHudDarkTheme = false;
            NPC.hide = true;
            NPC.alpha = 255;
            NPC.ShowNameOnHover = false;
            NPC.netUpdate = true;
        }
    }

    private void TickDesperateAct3VictoryWhiteout(Player target)
    {
        _despOverHudWhiteAlpha = 1.0f;
        _despOverHudTextAlpha = 0f;
        NPC.hide = true;
        NPC.alpha = 255;
        NPC.ShowNameOnHover = false;

        if (_despStageTick >= DesperateAct3VictoryWhiteoutTicks)
        {
            // СПУСТЯ 1 СЕК БЕЛИЗНЫ -> МИНА УЖЕ ПОЛНОСТЬЮ ИСЧЕЗЛА, МИР ПЛАВНО ВОЗВРАЩАЕТСЯ ЗА 2 СЕК И БОСС ПОВЕРЖЕН!
            _despStage = Phase3DesperateStage.Act3_VictoryReturnFade;
            _despStageTick = 0;
            NPC.hide = true;
            NPC.alpha = 255;
            NPC.ShowNameOnHover = false;
            NPC.Center = _despArenaCenter + new Vector2(0f, -120f);
            NPC.velocity = Vector2.Zero;

            if (target.active && !target.dead)
            {
                target.Center = _despArenaCenter;
                target.velocity = Vector2.Zero;
                target.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(_despArenaCenter);
                target.GetModPlayer<MinaPhase3ScreenLockPlayer>().GrantVirtualDashParryProtection(120);
            }

            BroadcastLine("...The axiom... breaks.", Visuals.Palette.AmuletGold);
            NPC.netUpdate = true;
        }
    }

    private void TickDesperateAct3VictoryReturnFade(Player target)
    {
        float u = Math.Clamp(_despStageTick / (float)DesperateAct3VictoryReturnTicks, 0f, 1f);
        _despOverHudWhiteAlpha = MathF.Pow(1f - u, 1.65f);
        _despOverHudTextAlpha = 0f;

        // Мина НЕ остаётся висеть в позе — её уже нет на экране!
        NPC.hide = true;
        NPC.alpha = 255;
        NPC.ShowNameOnHover = false;
        NPC.velocity = Vector2.Zero;
        NPC.rotation = 0f;

        if (_despStageTick >= DesperateAct3VictoryReturnTicks)
        {
            _despOverHudWhiteAlpha = 0f;
            _phase2Triggered = true;
            _phase3Triggered = true;
            _desperateTriggered = true;
            _readyToDie = true;
            NPC.dontTakeDamage = false;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                // Гарантированная чистая смерть босса (работает И в обычном бою, И через /minaphase p3d3!)
                NPC.life = 0;
                NPC.HitEffect(0, 10.0);
                NPC.checkDead();
                if (NPC.active)
                {
                    NPC.NPCLoot();
                    NPC.active = false;
                }
                NPC.netUpdate = true;
            }
        }
    }

    private void TriggerDesperateAct3InstantKill(Player player, string reasonLabel, bool fromBallistic)
    {
        _despStage = Phase3DesperateStage.Act3_FailInstantKill;
        _despStageTick = 0;
        _despFailWasBallistic = fromBallistic;

        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.RequestSustainedDuotone(
                bgColor: Color.Black,
                fgColor: new Color(248, 16, 48),
                intensity: 1.0f,
                shadowFloor: 0.14f,
                highlightCeil: 0.56f,
                edgeAccent: 0.44f,
                snapIn: true
            );
            ScreenPostProcessSystem.TriggerImpactFrame(_despArenaCenter, ticks: 4, withDesaturate: false);
            ScreenPostProcessSystem.MinaImpact(true);
            PulseCamera(_despArenaCenter, Vector2.UnitY, 26f, 22f, 20);
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.20f, Pitch = -0.25f }, _despArenaCenter);
            MinaAudio.PlayOneShot(MinaCue.SuddenStrikeLaunch, _despArenaCenter);
            CombatText.NewText(player.Hitbox, new Color(255, 28, 64), reasonLabel, dramatic: true);
        }

        if (player.active && !player.dead && !player.creativeGodMode)
        {
            player.immune = false;
            player.immuneTime = 0;
            int lethalDamage = Math.Max(99999, player.statLifeMax2 * 25);
            player.Hurt(Terraria.DataStructures.PlayerDeathReason.ByNPC(NPC.whoAmI), lethalDamage, 1, dodgeable: false);
            if (!player.dead)
                player.KillMe(Terraria.DataStructures.PlayerDeathReason.ByNPC(NPC.whoAmI), lethalDamage, 1);
        }

        NPC.netUpdate = true;
    }

    private void TickDesperateAct3FailInstantKill(Player target)
    {
        if (!Main.dedServ && _despStageTick <= 26)
        {
            ScreenPostProcessSystem.RequestSustainedDuotone(
                bgColor: Color.Black,
                fgColor: new Color(248, 16, 48),
                intensity: 1.0f,
                shadowFloor: 0.14f,
                highlightCeil: 0.56f,
                edgeAccent: 0.44f,
                snapIn: true
            );
        }

        // В GodMode (для удобного тестирования!) мягко перезапускаем пропущенный удар
        if (_despStageTick >= 32 && target.active && !target.dead)
        {
            if (_despFailWasBallistic)
            {
                _despStage = Phase3DesperateStage.Act3_FinalBallisticLunge;
                _despStageTick = 0;
                _despMinaStarNorm = new Vector2(1.18f, -0.92f);
                _despMinaStarZ = 3.10f;
                _despMinaTrailCount = 0;
            }
            else
            {
                _despStage = Phase3DesperateStage.Act3_StarDuel;
                _despStageTick = 0;
                StartDesperateDuelOrbitWait();
            }
        }
    }

    // =========================================================================
    // VFX BUFFER HELPERS
    // =========================================================================
    private void AddDesperatePlayerSlash(Vector2 start, Vector2 end, Vector2 impact, bool connectedHit, int maxAge)
    {
        if (_despPlayerSlashCount >= MaxDesperatePlayerSlashes)
        {
            int oldest = 0;
            for (int i = 1; i < _despPlayerSlashCount; i++)
                if (_despPlayerSlashes[i].Age > _despPlayerSlashes[oldest].Age) oldest = i;
            _despPlayerSlashes[oldest] = _despPlayerSlashes[--_despPlayerSlashCount];
        }

        _despPlayerSlashes[_despPlayerSlashCount++] = new DesperatePlayerSlash
        {
            StartWorld = start,
            EndWorld = end,
            ImpactWorld = impact,
            ConnectedHit = connectedHit,
            Age = 0,
            MaxAge = maxAge
        };
    }

    private void AddDesperateLaunchPortal(Vector2 originWorld, float dashAngle, int maxAge)
    {
        if (_despLaunchPortalCount >= MaxDesperateLaunchPortals)
        {
            int oldest = 0;
            for (int i = 1; i < _despLaunchPortalCount; i++)
                if (_despLaunchPortals[i].Age > _despLaunchPortals[oldest].Age) oldest = i;
            _despLaunchPortals[oldest] = _despLaunchPortals[--_despLaunchPortalCount];
        }

        _despLaunchPortals[_despLaunchPortalCount++] = new DesperateLaunchPortal
        {
            OriginWorld = originWorld,
            DashAngle = dashAngle,
            Age = 0,
            MaxAge = maxAge,
            Seed = Main.rand.NextFloat(100f)
        };
    }

    private void AddDesperatePierceEruption(Vector2 exitWorldPos, Vector2 dashHitOrigin, float exitAngle)
    {
        if (_despPierceEruptionCount >= MaxDesperatePierceEruptions)
        {
            int oldest = 0;
            for (int i = 1; i < _despPierceEruptionCount; i++)
                if (_despPierceEruptions[i].Age > _despPierceEruptions[oldest].Age) oldest = i;
            _despPierceEruptions[oldest] = _despPierceEruptions[--_despPierceEruptionCount];
        }

        _despPierceEruptions[_despPierceEruptionCount++] = new DesperatePierceEruption
        {
            ExitWorldPos = exitWorldPos,
            DashHitOriginWorld = dashHitOrigin,
            ExitAngle = exitAngle,
            Age = 0,
            MaxAge = DesperatePierceMaxLife,
            Seed = Main.rand.NextFloat(100f)
        };
    }

    // =========================================================================
    // RENDER HOOKS FOR MinaScenePass (BACKGROUND, WORLD VFX, FOREGROUND, POST-FX & OVER-HUD)
    // =========================================================================
    private int FillDesperateCosmicLaserSnapshots()
    {
        int lCount = _despCosmicLaserCount;
        for (int i = 0; i < lCount; i++)
        {
            ref readonly DesperateCosmicLaser l = ref _despCosmicLasers[i];
            _despLaserSnapBuf[i] = new EffectDrawing.DesperateCosmicLaserSnapshot(
                AnchorNorm: l.AnchorNorm,
                Dir2D: l.Dir2D,
                DepthZ: l.DepthZ,
                ThicknessScale: l.ThicknessScale,
                Kind: l.Kind,
                Seed: l.Seed
            );
        }
        return lCount;
    }

    private EffectDrawing.DesperateAct2CosmicSnapshot BuildDesperateCosmicSnapshot()
    {
        // Гаргантюа идёт в PostFx-слое ТОЛЬКО в тики активных BLACK+RED / INVERT / WHITE+BLACK вспышек (чтобы оставаться в цвете!),
        // а всё остальное время (и весь финал вращения + портала!) живёт в одном слое без единого рывка!
        bool gargantuaProtectedColor = _despStage == Phase3DesperateStage.Act2_CosmicChase && _despExplicitColorFlashActive;
        return new EffectDrawing.DesperateAct2CosmicSnapshot(
            FlightTime: _despFlightTime,
            GargantuaApproach01: _despGargantuaApproach01,
            Dread01: _despDread01,
            TubeSuction01: _despTubeSuction01,
            GargantuaInPostFx: gargantuaProtectedColor,
            MinaVisible: _despStage == Phase3DesperateStage.Act2_CosmicChase,
            MinaNormPos: _despMinaStarNorm,
            MinaDepthZ: _despMinaStarZ,
            MinaVanishFlash01: _despMinaVanishFlash01,
            PlayerNormPos: _despPlayerStarNorm,
            PlayerDepthZ: _despPlayerStarZ,
            PlayerDodgeFlash01: _despStarDodgeFlash01,
            PlayerRollAngle: _despStarRollAngle,
            WhitePortalActive: _despStage == Phase3DesperateStage.Act2_WhiteGlitchPortal,
            WhitePortalZ: _despPortalDepthZ,
            WhitePortalProgress01: _despPortalProgress01,
            ScreenSpinRad: _despScreenSpinAngle,
            ScreenSpinZoom: _despScreenSpinZoom
        );
    }

    private EffectDrawing.DesperateWormholeSnapshot BuildDesperateWormholeSnapshot()
    {
        bool hasEnd = _despStage == Phase3DesperateStage.Act3_BlackGlitchPortal;
        return new EffectDrawing.DesperateWormholeSnapshot(
            TunnelTime: _despFlightTime,
            TunnelTravelDist: _despTunnelTravelDist,
            PlayerNormPos: _despPlayerStarNorm,
            PlayerDepthZ: _despPlayerStarZ,
            HasFiniteEnd: hasEnd,
            WormholeEndWorldZ: _despWormholeEndWorldZ,
            BlackPortalZ: _despPortalDepthZ,
            BlackPortalProgress01: _despPortalProgress01,
            TubeSuction01: _despTubeSuction01
        );
    }

    private EffectDrawing.DesperateAct3DuelSnapshot BuildDesperateAct3DuelSnapshot()
    {
        bool isBallistic = _despStage == Phase3DesperateStage.Act3_FinalBallisticLunge;
        bool isCollision = _despStage == Phase3DesperateStage.Act3_Final3DCollision;
        bool crossActive = (_despStage == Phase3DesperateStage.Act3_StarDuel
                && _despDuelSubState is DesperateDuelSubState.CrossTelegraph or DesperateDuelSubState.RamStrike)
            || isBallistic;

        float crossProg = isBallistic
            ? Math.Clamp(_despStageTick / (float)DesperateAct3BallisticTicks, 0f, 1f)
            : (_despDuelSubState == DesperateDuelSubState.CrossTelegraph
                ? Math.Clamp(_despDuelStepTick / (float)Math.Max(1, _despDuelCurrentTelegraphTicks), 0f, 1f)
                : 1f);

        return new EffectDrawing.DesperateAct3DuelSnapshot(
            VoidTime: _despFlightTime,
            VoidZTravel: _despAct3VoidZTravel,
            VoidZSpeedNorm: _despAct3VoidZSpeedNorm,
            FlightDirNorm: _despAct3FlightDirNorm,
            ScreenShakePx: _despAct3ScreenShakeOffset,
            GlyphCharOffset: _despGlyphCharOffset,
            GlyphRedFlash: _despAct3GlyphRedFlash,
            GlyphCyanFlash: _despAct3GlyphCyanFlash,
            MinaVisible: true,
            MinaNormPos: _despMinaStarNorm,
            MinaDepthZ: _despMinaStarZ,
            MinaAttackGlow01: isBallistic ? 1.0f : _despAct3MinaAttackGlow01,
            PlayerVisible: !isBallistic,
            PlayerNormPos: _despPlayerStarNorm,
            PlayerDepthZ: _despPlayerStarZ,
            PlayerAttackGlow01: isCollision ? 1.0f : _despAct3PlayerAttackGlow01,
            CrossTelegraphActive: crossActive,
            CrossProgress01: crossProg,
            IsBallisticFinale: isBallistic || isCollision,
            ClashFlash01: _despDuelClashFlash01,
            ClashCenterNorm: _despDuelClashCenterNorm,
            ClashesDone: _despDuelClashesDone,
            ClashesTarget: DesperateAct3DuelClashesTarget,
            ShowDuelCounter: _despStage == Phase3DesperateStage.Act3_StarDuel,
            ShowFinalDashPrompt: isBallistic && _despStageTick >= 1,
            ScreenFadeOut01: 1f
        );
    }

    internal void DrawPhase3DesperateBackgroundLayer(SpriteBatch sb, int viewportWidth, int viewportHeight)
    {
        if (!IsPhase3DesperateReady)
            return;

        // Во время 2-секундного возврата в мир Terraria не перекрываем небо!
        if (_despStage == Phase3DesperateStage.Act3_VictoryReturnFade)
            return;

        if (_despStage is Phase3DesperateStage.Act2_CosmicChase or Phase3DesperateStage.Act2_MinaVanish or Phase3DesperateStage.Act2_WhiteGlitchPortal
            or Phase3DesperateStage.Act3_VoidIntroGetReady or Phase3DesperateStage.Act3_VoidChase or Phase3DesperateStage.Act3_StarDuel
            or Phase3DesperateStage.Act3_StarSplit or Phase3DesperateStage.Act3_FinalBallisticLunge or Phase3DesperateStage.Act3_Final3DCollision
            or Phase3DesperateStage.Act3_FailInstantKill)
        {
            // Сама сцена рисуется в ForegroundLayer поверх тайлов и деревьев мира (0 деревьев в кадре!)
            sb.Draw(Terraria.GameContent.TextureAssets.MagicPixel.Value, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.Black);
            return;
        }

        if (_despStage is Phase3DesperateStage.Act3_EyesWormhole or Phase3DesperateStage.Act3_BlackGlitchPortal
            or Phase3DesperateStage.Act3_WhiteBlackClimax or Phase3DesperateStage.Act3_VictoryWhiteout)
        {
            sb.Draw(Terraria.GameContent.TextureAssets.MagicPixel.Value, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.White);
            return;
        }

        GetDesperateScreenHalfExtents(out float halfW, out float halfH);
        Player? lp = !Main.dedServ && Main.LocalPlayer is { active: true } p ? p : null;

        var bg = new EffectDrawing.DesperateAct1BgSnapshot(
            ArenaCenterWorld: _despArenaCenter,
            HalfWidthWorld: halfW,
            HalfHeightWorld: halfH,
            PlayerWorld: lp?.Center ?? _despArenaCenter,
            MinaWorld: NPC.Center,
            GlyphRevealRatio: _despGlyphRevealRatio,
            GlyphCharOffset: _despGlyphCharOffset,
            AzureGlyphFlash: _despAzureGlyphFlash
        );

        EffectDrawing.DrawPhase3DesperateAct1Background(sb, 1f, in bg, viewportWidth, viewportHeight);

        if (_despStage == Phase3DesperateStage.Act2_EyeFlashes && _despEyeFlashAlpha > 0.01f)
        {
            Vector2 pPos = lp?.Center ?? _despArenaCenter;
            Vector2 pNorm = new(
                Math.Clamp((pPos.X - _despArenaCenter.X) / Math.Max(1f, halfW), -1f, 1f),
                Math.Clamp((pPos.Y - _despArenaCenter.Y) / Math.Max(1f, halfH), -1f, 1f)
            );
            Vector2 mouseNorm = new(
                Math.Clamp((Main.mouseX - Main.screenWidth * 0.5f) / Math.Max(1f, Main.screenWidth * 0.5f), -1f, 1f),
                Math.Clamp((Main.mouseY - Main.screenHeight * 0.5f) / Math.Max(1f, Main.screenHeight * 0.5f), -1f, 1f)
            );
            Vector2 eyeParallax = pNorm * 0.55f + mouseNorm * 0.45f;
            EffectDrawing.DrawDesperateWhiteEyeFlashOverlay(sb, _despEyeFlashAlpha, Math.Max(1, _despEyeFlashSeed), eyeParallax, viewportWidth, viewportHeight);
        }
    }

    internal void DrawPhase3DesperateWorldVfxLayer(SpriteBatch sb, Matrix targetTransform)
    {
        if (!IsPhase3DesperateReady || IsPhase3DesperateStarFlightActive || _despStage == Phase3DesperateStage.Act3_VictoryReturnFade)
            return;

        int pCount = _despLaunchPortalCount;
        for (int i = 0; i < pCount; i++)
        {
            ref readonly DesperateLaunchPortal p = ref _despLaunchPortals[i];
            _despPortalSnapBuf[i] = new EffectDrawing.DesperateLaunchPortalSnapshot(
                OriginWorld: p.OriginWorld,
                DashAngle: p.DashAngle,
                Progress01: Math.Clamp(p.Age / (float)Math.Max(1, p.MaxAge), 0f, 1f),
                Seed: p.Seed
            );
        }

        int eCount = _despPierceEruptionCount;
        for (int i = 0; i < eCount; i++)
        {
            ref readonly DesperatePierceEruption e = ref _despPierceEruptions[i];
            _despPierceSnapBuf[i] = new EffectDrawing.DesperatePierceEruptionSnapshot(
                ExitWorldPos: e.ExitWorldPos,
                DashHitOriginWorld: e.DashHitOriginWorld,
                ExitAngle: e.ExitAngle,
                AgeTicks: e.Age,
                ImpactChargeTicks: DesperatePierceImpactCharge,
                MaxLifeTicks: e.MaxAge,
                Seed: e.Seed
            );
        }

        EffectDrawing.DrawPhase3DesperateWorldVfx(
            sb,
            targetTransform,
            _despPortalSnapBuf.AsSpan(0, pCount),
            _despPierceSnapBuf.AsSpan(0, eCount)
        );
    }

    internal void DrawPhase3DesperateForegroundLayer(SpriteBatch sb, int canvasWidth, int canvasHeight)
    {
        if (!IsPhase3DesperateReady || _despStage == Phase3DesperateStage.Act3_VictoryReturnFade)
            return;

        // 1. Акт 2 (Космос с Гаргантюа и лазерами) рисуется ПОВЕРХ тайлов и деревьев Terraria (НО ДО ScreenPostProcessSystem!),
        //    поэтому ни одно дерево не торчит на фоне чёрной дыры, а Fisheye/Blur/TiltVortex/PixelSort работают на 100%!
        if (_despStage is Phase3DesperateStage.Act2_CosmicChase or Phase3DesperateStage.Act2_MinaVanish or Phase3DesperateStage.Act2_WhiteGlitchPortal)
        {
            int lCount = FillDesperateCosmicLaserSnapshots();
            var cosmic = BuildDesperateCosmicSnapshot();
            EffectDrawing.DrawDesperateCosmicBackgroundPass(
                sb, 1f, in cosmic,
                _despLaserSnapBuf.AsSpan(0, lCount),
                canvasWidth, canvasHeight
            );
            return;
        }

        // 2. Червоточина глаз и 3D-паутины
        if (_despStage is Phase3DesperateStage.Act3_EyesWormhole or Phase3DesperateStage.Act3_BlackGlitchPortal)
        {
            var wormhole = BuildDesperateWormholeSnapshot();
            EffectDrawing.DrawDesperateEyesWormholePass(sb, 1f, in wormhole, canvasWidth, canvasHeight);
            return;
        }

        // 3. Акт 3 ФОН (получает Z-speed MotionBlur, крен и резкую BW — звёзды и клэш рисуются в PostFx БЕЗ БЛЮРА!):
        if (_despStage is Phase3DesperateStage.Act3_VoidIntroGetReady or Phase3DesperateStage.Act3_VoidChase
            or Phase3DesperateStage.Act3_StarDuel or Phase3DesperateStage.Act3_StarSplit
            or Phase3DesperateStage.Act3_FinalBallisticLunge or Phase3DesperateStage.Act3_Final3DCollision
            or Phase3DesperateStage.Act3_FailInstantKill)
        {
            var duel = BuildDesperateAct3DuelSnapshot();
            EffectDrawing.DrawDesperateAct3VoidBackgroundPass(sb, 1f, in duel, canvasWidth, canvasHeight);
            return;
        }

        // 4. Акт 3 Кульминация: заливаем белый фон, а бритвенно-чёткий чёрный букет PalmHit рисуется в PostFx!
        if (_despStage == Phase3DesperateStage.Act3_WhiteBlackClimax)
        {
            sb.Draw(Terraria.GameContent.TextureAssets.MagicPixel.Value, new Rectangle(0, 0, canvasWidth, canvasHeight), Color.White);
            return;
        }

        if (_despStage == Phase3DesperateStage.Act3_VictoryWhiteout)
        {
            sb.Draw(Terraria.GameContent.TextureAssets.MagicPixel.Value, new Rectangle(0, 0, canvasWidth, canvasHeight), Color.White);
            return;
        }

        if (IsPhase3DesperateStarFlightActive || _despStage == Phase3DesperateStage.Act2_EyeFlashes)
            return;

        GetDesperateScreenHalfExtents(out float halfW, out float halfH);
        Player? lp = !Main.dedServ && Main.LocalPlayer is { active: true } p ? p : null;
        Vector2 pWorld = lp?.Center ?? _despArenaCenter;
        int heldSector = lp != null ? GetSectorFromHeldWASD(lp) : -1;
        int liveMinaSector = GetSectorFromPlayerToPoint(pWorld, NPC.Center);

        bool showCompass = _despStage == Phase3DesperateStage.Act1_HuntMina;
        float ready01 = 1f - Math.Clamp(_despPlayerDashCooldown / (float)DesperatePlayerDashCooldownTicks, 0f, 1f);

        var compass = new EffectDrawing.DesperateAct1CompassSnapshot(
            Visible: showCompass,
            PlayerWorld: pWorld,
            TargetSector: liveMinaSector,
            PlayerHeldSector: heldSector,
            DashReady01: ready01,
            Alpha: _despPlayerDashing ? 0.42f : 1.0f,
            HitsCompleted: _despAct1Hits,
            HitsTarget: DesperateAct1HitsTarget,
            HitPop01: _despHitPop01,
            ArenaCenterWorld: _despArenaCenter,
            HalfWidthWorld: halfW - 36f,
            HalfHeightWorld: halfH - 42f
        );

        int sCount = _despPlayerSlashCount;
        for (int i = 0; i < sCount; i++)
        {
            ref readonly DesperatePlayerSlash sl = ref _despPlayerSlashes[i];
            _despSlashSnapBuf[i] = new EffectDrawing.DesperatePlayerSlashSnapshot(
                StartWorld: sl.StartWorld,
                EndWorld: sl.EndWorld,
                ImpactWorld: sl.ImpactWorld,
                ConnectedHit: sl.ConnectedHit,
                Age01: Math.Clamp(sl.Age / (float)Math.Max(1, sl.MaxAge), 0f, 1f)
            );
        }

        EffectDrawing.DrawPhase3DesperateAct1Foreground(
            sb,
            1f,
            in compass,
            _despSlashSnapBuf.AsSpan(0, sCount),
            SectorComboLabels,
            canvasWidth,
            canvasHeight
        );

        if (_despStage == Phase3DesperateStage.Act1_CompleteClimax && _despMinaAscentActive)
        {
            EffectDrawing.DrawDesperateAct1MinaParabolicAscent(
                sb,
                minaNormPos: _despMinaStarNorm,
                minaDepthZ: _despMinaStarZ,
                burstFlash01: _despMinaVanishFlash01,
                burstOriginNorm: _despMinaAscentStartNorm,
                minaTrail: _despMinaTrail.AsSpan(0, _despMinaTrailCount),
                time: Main.GlobalTimeWrappedHourly,
                canvasWidth: canvasWidth,
                canvasHeight: canvasHeight
            );
        }
    }

    internal void DrawPhase3DesperatePostFxOverlayLayer(SpriteBatch sb)
    {
        if (!IsPhase3DesperateReady)
            return;

        Viewport vp = Main.instance.GraphicsDevice.Viewport;
        int w = vp.Width;
        int h = vp.Height;
        if (w <= 0 || h <= 0)
            return;

        if (_despStage is Phase3DesperateStage.Act2_CosmicChase or Phase3DesperateStage.Act2_MinaVanish or Phase3DesperateStage.Act2_WhiteGlitchPortal)
        {
            int lCount = FillDesperateCosmicLaserSnapshots();
            var cosmic = BuildDesperateCosmicSnapshot();
            EffectDrawing.DrawDesperateCosmicPostFxPass(
                sb, 1f, in cosmic,
                _despMinaTrail.AsSpan(0, _despMinaTrailCount),
                _despPlayerTrail.AsSpan(0, _despPlayerTrailCount),
                _despLaserSnapBuf.AsSpan(0, lCount),
                w, h
            );
            return;
        }

        if (_despStage is Phase3DesperateStage.Act3_EyesWormhole or Phase3DesperateStage.Act3_BlackGlitchPortal)
        {
            var wormhole = BuildDesperateWormholeSnapshot();
            EffectDrawing.DrawDesperateWormholePostFxPass(
                sb, 1f, in wormhole,
                _despPlayerTrail.AsSpan(0, _despPlayerTrailCount),
                w, h
            );
            return;
        }

        // ПУНКТ 5: БРИТВЕННО-ЧЁТКИЕ ЗВЁЗДЫ, КЛЭШИ, 3D-МОЛНИИ И PARALLAX NEEDLES АКТА 3 (НОЛЬ БЛЮРА!)
        if (_despStage is Phase3DesperateStage.Act3_VoidIntroGetReady or Phase3DesperateStage.Act3_VoidChase
            or Phase3DesperateStage.Act3_StarDuel or Phase3DesperateStage.Act3_StarSplit
            or Phase3DesperateStage.Act3_FinalBallisticLunge or Phase3DesperateStage.Act3_Final3DCollision
            or Phase3DesperateStage.Act3_FailInstantKill)
        {
            int bCount = _despAct3ClashBurstCount;
            for (int i = 0; i < bCount; i++)
            {
                ref readonly DesperateAct3ClashBurst cb = ref _despAct3ClashBursts[i];
                _despClashBurstSnapBuf[i] = new EffectDrawing.DesperateAct3ClashBurstSnapshot(
                    CenterNorm: cb.CenterNorm,
                    DepthZ: cb.DepthZ,
                    ClashAxis2D: cb.ClashAxis2D,
                    Age01: Math.Clamp(cb.Age / (float)Math.Max(1, cb.MaxAge), 0f, 1f),
                    Seed: cb.Seed
                );
            }

            int nCount = _despAct3NeedleCount;
            for (int i = 0; i < nCount; i++)
            {
                ref readonly DesperateAct3Needle n = ref _despAct3Needles[i];
                _despNeedleSnapBuf[i] = new EffectDrawing.DesperateAct3NeedleSnapshot(
                    PosNorm: n.PosNorm,
                    VelNorm: n.VelNorm,
                    DepthZ: n.DepthZ,
                    Life01: Math.Clamp(n.Age / (float)Math.Max(1, n.MaxAge), 0f, 1f),
                    LengthScale: n.LengthScale,
                    ColorKind: n.ColorKind
                );
            }

            var duel = BuildDesperateAct3DuelSnapshot();
            EffectDrawing.DrawDesperateAct3VoidPostFxPass(
                sb, 1f, in duel,
                _despMinaTrail.AsSpan(0, _despMinaTrailCount),
                _despPlayerTrail.AsSpan(0, _despPlayerTrailCount),
                _despClashBurstSnapBuf.AsSpan(0, bCount),
                _despNeedleSnapBuf.AsSpan(0, nCount),
                w, h
            );
            return;
        }

        // ПУНКТ 8: БРИТВЕННО-ЧЁТКИЙ ФИНАЛЬНЫЙ ЧЁРНО-НА-БЕЛОМ БУКЕТ PALMHIT ИЗ-ЗА СПИНЫ МИНЫ!
        if (_despStage == Phase3DesperateStage.Act3_WhiteBlackClimax)
        {
            var climax = new EffectDrawing.DesperateAct3WhiteBlackClimaxSnapshot(
                Progress01: Math.Clamp(_despStageTick / (float)DesperateAct3WhiteBlackClimaxTicks, 0f, 1f),
                ImpactAngleRad: _despFinalImpactAngleRad,
                ImpactNormPos: _despFinalCollisionNorm,
                ScreenShakePx: _despAct3ScreenShakeOffset,
                Seed: _despClimaxSeed
            );
            EffectDrawing.DrawDesperateAct3WhiteBlackClimax(sb, in climax, w, h);
        }
    }

    internal void DrawPhase3DesperateOverHudLayer(SpriteBatch sb)
    {
        if (!IsPhase3DesperateReady)
            return;

        if (_despOverHudWhiteAlpha <= 0.005f && _despOverHudTextAlpha <= 0.005f)
            return;

        EffectDrawing.DrawPhase3DesperateOverHudBanner(
            sb,
            whiteAlpha: _despOverHudWhiteAlpha,
            titleText: _despOverHudText,
            textAlpha: _despOverHudTextAlpha,
            darkTheme: _despOverHudDarkTheme
        );
    }
}
