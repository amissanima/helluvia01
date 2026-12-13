namespace helluvia01.Content.Mechanics;

public sealed record WitnessFireProfile : WeaponFireProfile
{
    public int BaseDamage { get; init; } = 128;
    public float Knockback { get; init; } = 5f;
    public int Capacity { get; init; } = 6;
    public int ReloadTicks { get; init; } = 84;
    public int RoundUpdates { get; init; } = 2;
    public int RoundLifetime { get; init; } = 180;
    public float HitDistortion { get; init; } = .115f;
    public int ScarHoldTicks { get; init; } = 240;
    public float DistortionDecay { get; init; } = .0018f;
    public float VisualResponse { get; init; } = .06f;
    public float GunScale { get; init; } = .21f;
    public int ChargeTicks { get; init; } = 60;
    public int TelegraphTicks { get; init; } = 12;
    public int DomainTicks { get; init; } = 300;
    public int ImpactTicks { get; init; } = 32;
    public int EdgeFadeInTicks { get; init; } = 12;
    public int EdgeFadeOutTicks { get; init; } = 54;
    public float MaxEdgeOpacity { get; init; } = .60f;
    public int ShotsToOpenRift { get; init; } = 6;
    public float RiftVisualReach { get; init; } = 830f;
    public float RiftOpeningRatio { get; init; } = .23f;

    // Карандашная анимация разлома: один рисунок держится N тиков, затем сменяется целиком.
    public bool EnablePencilHatching { get; init; } = true;
    public int PencilFrameTicks { get; init; } = 6;             // 60 / 6 = 10 кадров/с
    public int PencilFrameCount { get; init; } = 8;             // Число рисунков в цикле
    public int PencilClusterSpacingPx { get; init; } = 32;      // Шаг групп штрихов
    public int PencilStrokesPerCluster { get; init; } = 3;      // Плотность графита
    public float PencilStrokeLengthMinPx { get; init; } = 28f;
    public float PencilStrokeLengthMaxPx { get; init; } = 48f;
    public float PencilStartJitterPx { get; init; } = 5f;       // Разброс начала отдельных штрихов
    public float PencilRetraceOffsetPx { get; init; } = 5f;   // Максимальный сдвиг повторной обводки, px
    public float PencilRetraceOpacityScale { get; init; } = .95f; // Яркость повторных обводок
    public float PencilStrokeThicknessMinPx { get; init; } = 1.1f;
    public float PencilStrokeThicknessMaxPx { get; init; } = 2.6f;
    public float PencilStrokeOpacityMin { get; init; } = .48f;
    public float PencilStrokeOpacityMax { get; init; } = .88f;
    public float PencilStrokeSkipChance { get; init; } = .34f;  // Пропуски между штрихами (0–1)
    public float PencilTaperFraction { get; init; } = .23f;    // Длина тонкого кончика от половины штриха
    public float PencilTipThicknessScale { get; init; } = .42f;
    public float PencilTipOpacityScale { get; init; } = .62f;
    // Раздельные росчерки вдоль кромки, без сплошной пересвеченной полосы.
    public float PencilMainOpacityScale { get; init; } = .65f; // Яркость основного росчерка
    public int PencilMainOverlapPx { get; init; } = 5;         // Нахлёст соседних росчерков
    public float PencilRetraceMinOffsetScale { get; init; } = .62f; // Минимальная доля отступа повторной линии

    // Контур, точность следования границе и тонкий шов при закрытии.
    public int PencilContourStepPx { get; init; } = 3;
    public float PencilContourWidthPx { get; init; } = 1.15f;
    public float PencilContourOpacity { get; init; } = .62f;
    public float PencilContourGrainScale { get; init; } = 1f;  // Статическая шероховатость маски
    public float PencilUnderlayThicknessPx { get; init; } = 3.2f;
    public float PencilUnderlayOpacity { get; init; } = .50f;
    public float PencilHatchFadeWidthPx { get; init; } = 4f;
    public float PencilMaskSeamWidthPx { get; init; } = 1.3f;
    public float PencilSeamThresholdPx { get; init; } = 2f;
    public float PencilSeamWidthPx { get; init; } = 1.1f;
    public float PencilCloseWidthEnd { get; init; } = .72f;     // К этому моменту края сходятся
    public float PencilCloseForkEnd { get; init; } = .48f;      // Ответвления втягиваются первыми
    public float PencilCloseLengthStart { get; init; } = .48f;  // Когда шов начинает сокращаться
    public float PencilCloseMinLengthScale { get; init; } = .012f;
    public float PencilHatchCloseEnd { get; init; } = .72f;     // Штриховка исчезает до тонкого шва

    public int GlitchPeriodTicks { get; init; } = 91;
    public int GlitchHoldTicks { get; init; } = 4;
    public float Radius { get; init; } = 390f;
    public int RiftDefenseBonus { get; init; } = 32;
    public float RiftEnduranceBonus { get; init; } = .14f;
    public int RiftRegenBonus { get; init; } = 10;
    public int RiftDamagePerTick { get; init; } = 45;
    public int RiftPulseInterval { get; init; } = 30;
    public int PaintedWorldMinDurationTicks { get; init; } = 120;
    public int PaintedWorldCooldownTicks { get; init; } = 240;
    public float PaintedDamageBonus { get; init; } = .65f;
    public float PaintedAttackSpeedBonus { get; init; } = .32f;
    public float PaintedMoveSpeedBonus { get; init; } = .35f;
    public float PaintedRiftBoost { get; init; } = 1.2f;
    public float PaintedBaseIncomingDamageMult { get; init; } = 1.25f;
    public float PaintedExtraIncomingDamagePerSec { get; init; } = .1f;
    public int PaintedMaxHallucinationTicks { get; init; } = 390;
    public int PaintedExitRewardThresholdDamage { get; init; } = 800;
    public int PaintedExitShieldTicks { get; init; } = 90;
    public float PaintedExitShieldReduction { get; init; } = .30f;
    public int RiftEntryWindupTicks { get; init; } = 6;
    public int RiftEntryBurstTicks { get; init; } = 21;
    public float RiftEntryWaveDiameter { get; init; } = 640f;
    public int RiftExitFlashTicks { get; init; } = 12;
    public int TransitionTicks { get; init; } = 8;
}