#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Projectiles;
using helluvia01.Content.Particles;
using System.IO;
using Terraria.GameContent;

namespace helluvia01.Content.Mechanics;

public sealed record DeadeyeProfile(
    // --- Наведение и метки ---
    int MaxTotalMarks = 100,
    int MarksPerPass = 1,
    bool SweepFirstPass = true,
    int FirstPassMarks = 1,
    int InitialIntervalTicks = 2,
    int MidIntervalTicks = 2,
    int FastIntervalTicks = 1,
    int MidIntervalThreshold = 15,
    int FastIntervalThreshold = 45,
    int MidMarksPerStep = 1,
    int FastMarksPerStep = 2,
    int ReticleLockOnTicks = 12,
    float ReticleOffsetMin = 61f,
    float ReticleOffsetMax = 111f,

    int SpeedRampTicks = 32,
    float GunAimLerpSpeed = 0.32f,
    float GunMarkKickAngle = 0.09f,
    float MaxMoveSpeedMultiplier = 1.5f,
    float AimCameraLookAhead = 0.35f,
    float FiringCameraLookAhead = 0.22f,
    float MaxCameraPanDistance = 230f,
    float CameraPanLerpSpeed = 0.64f,
    float CameraReturnLerpSpeed = 0.22f,
    float VignetteMaxAlpha = 0.45f,

    // --- Ультимативные эффекты фокуса и разрыва (Impact Frame) ---
    bool EnableTacticalRing = true,
    float TacticalRingRadius = 64f,
    bool EnableFateThreads = true,
    float MaxChargePulseAlpha = 0.48f,
    int ImpactFrameTicks = 3,
    float ImpactFlashAlpha = 0.65f,
    bool EnableMaxChargeBanner = true,
    string MaxChargeBannerText = "KILL THEM ALL",
    float MaxChargeBannerScale = 0.56f,
    float MaxChargeBannerJitter = 3.0f,
    Color? MaxChargeBannerColor = null,

    // --- Вспышки попаданий и анимация «Казни» ---
    bool EnableLethalCross = true,
    int LethalCrossAnimTicks = 52,
    float LethalCrossScale = 2.2f,
    bool EnableHitCrossFlares = true,
    bool EnableExecutionShatter = true,

    // --- Шквальный расстрел (ПКМ отпущен) ---
    int WindupTicks = 3,
    int FastCadenceThreshold = 45,
    float BulletSpeed = 25f,
    float FanAngleMin = 0.22f,
    float FanAngleMax = 0.42f,
    float CurveStrengthMin = 0.55f,
    float CurveStrengthMax = 0.95f,
    float FiringShakeStrength = 3.2f,
    float FinalShotShakeStrength = 12.0f,
    float LethalDamageBuffer = 1.15f,

    // --- Skill Check (Идеальный спуск в кольце) ---
    bool EnableSkillCheck = true,
    int SkillCheckSpawnDelayTicks = 10,
    float SkillCheckZoneArcDegrees = 28f,
    float SkillCheckNeedleBaseSpeed = 0.085f,
    float SkillCheckNeedleMaxSpeed = 0.195f,
    float OverchargeDamageMultiplier = 1.25f,
    float OverchargeSpeedMultiplier = 1.62f,
    int OverchargeArmorPen = 25,
    string OverchargeBannerText = "DEATH SENTENCE",

    // --- Hit-Stop и пост-анимация (прокрутка и дымок) ---
    int FinalShotHitStopTicks = 19,
    int GunSpinTicks = 40,
    int BarrelSmokeTicks = 110,
    

    // --- Золотисто-янтарные тени-миражи и трассеры ---
    bool EnableShadows = true,
    int ShadowSpawnEveryShots = 1,
    int MaxActiveShadows = 12,
    int ShadowLifetimeTicks = 16,
    float ShadowBaseAlpha = 0.45f,
    float ShadowOffsetMin = 28f,
    float ShadowOffsetMax = 64f,
    float ShadowVerticalSpread = 29f,
    float ShadowOppositeSpread = 0.55f,
    bool ShadowSpawnMuzzleFlash = true,
    bool ShadowAimSameTargetWhenAlone = true,
    bool EnableShadowLasers = true,
    bool EnableSyncFinalVolley = true,
    Color? ShadowStartColor = null,
    Color? ShadowEndColor = null,

    // --- Шкала заряда Deadeye и режим Taunt ---
    float MaxDeadeyeCharge = 100f,
    float ChargePerLmbHit = 1.1f,
    float ChargeCritMultiplier = 1.1f,
    float ChargePerKill = 3.5f,
    float TauntChargePerTickMin = 0.1f,   // ~20.4% в секунду на дальней дистанции от врага
    float TauntChargePerTickMax = 0.32f,   // ~37.2% в секунду вплотную к врагу/боссу
    float TauntEnemyDetectRange = 600f,   // Радиус поиска врагов (защита от накрутки вне боя)
    float TauntMoveSpeedMultiplier = 1.9f, // 150% скорости передвижения при прокрутке
    float TauntDefenseMultiplier = 0.85f,  // Срез брони до 55% во время выпендрёжа
    float TauntEndurancePenalty = 0.25f,   // -15% сопротивления урону
    int TauntRecoveryTicks = 19,           // Короткий выход из стойки после отпускания кнопки

    // --- Аварийный «Ва-банк» (ПКМ без 100% заряда) ---
    bool EnableEmergencyGamble = true,
    int GambleInstantMarks = 150,
    float GambleSkillCheckZoneDegrees = 24f,
    float GambleNeedleSpeed = 0.145f,     // ~43 тика (0.72 сек) на один полный оборот
    int GambleSuccessCooldownTicks = 0201,// 50 сек КД на повторный «Ва-банк» при успехе
    int GambleFailPenaltyTicks = 500     // 60 сек штрафа при провале (блок ульты + нет миражей на ЛКМ)
);

public sealed class DeadeyePlayer : ModPlayer
{

    public bool IsBusy => IsAiming || IsFiring || IsGambling;

    public bool IsGambling { get; private set; }
    public float GambleNeedleAngle { get; private set; }
    public float GambleZoneAngle { get; private set; }
    public bool GambleNeedleInZone { get; private set; }
    public float GambleRotationProgress => MathHelper.Clamp(gambleAngleTraveled / MathHelper.TwoPi, 0f, 1f);
    public int DeadeyeLockoutTicks { get; private set; }
    public bool IsDeadeyeLockedOut => DeadeyeLockoutTicks > 0;
    public int GambleCooldownTicks { get; private set; }
    public bool IsGambleOnCooldown => GambleCooldownTicks > 0;
    private float gambleAngleTraveled;
    private bool wasGambleNeedleInZone;
    public bool IsAiming { get; private set; }
    public bool IsFiring { get; private set; }
    public int TotalMarks { get; private set; }
    public int CurrentTargetIndex => currentTarget;
    public float FocusProgress { get; private set; }
    public float ReleaseShockwaveProgress { get; private set; }
    public float MaxChargeFlashProgress { get; private set; }
    public float MaxChargeBannerAlpha { get; private set; }
    public float ImpactFrameProgress { get; private set; }
    public float TacticalRingAngle { get; private set; }
    public long TotalDamageDealt { get; private set; }
    public float DamageCounterAlpha { get; private set; }
    public float DamageCounterPop { get; private set; }
    private int damageCounterHoldTicks;
    private float? savedMusicVolume;
    private float currentDuckFactor = 1f;
    private int tensionPulseTimer;
    private int tensionBeatIndex;
    private int lmbShotDebounce;
    public float DeadeyeCharge { get; private set; }
    public bool IsDeadeyeReady => DeadeyeCharge >= (activeProfile?.MaxDeadeyeCharge ?? 100f);
    public bool IsTaunting { get; private set; }
    public float DeadeyeReadyBannerAlpha { get; private set; }
    public float ReadyArcProgress { get; private set; }
    public uint ReadyArcSeed { get; private set; }

    public float ReadyShockwaveProgress { get; private set; }
    public float ChargeBarFlash { get; private set; }
    public float ChargeGaugeAlpha { get; private set; }
    public bool ShouldShowChargeGauge => ChargeGaugeAlpha > 0.01f;
    public float KillChargePulse { get; private set; }
    private int chargeBarHoldTicks;
    private int tauntTicks;
    private int tauntRecoveryTicks;
    private float tauntSpinRot;
    private int tauntDir = 1;
    private int dryFireCooldown;
    private int lmbVolleyCounter;
    private int missMirageCooldown;
    private Vector2 lastMissMiragePos;

    public bool IsInHitStop => finalHitStopCounter > 0;

    public float HitStopProgress => finalHitStopMaxTicks > 0 ? finalHitStopCounter / (float)finalHitStopMaxTicks : 0f;

    internal static bool IsDrawingShadow { get; private set; }
    internal static Color CurrentShadowColor { get; private set; }

    internal readonly struct ShadowBeam
    {
        public readonly Vector2 Start;
        public readonly Vector2 End;
        public readonly Color Color;
        public readonly int Life;
        public readonly int MaxLife;

        public ShadowBeam(Vector2 start, Vector2 end, Color color, int maxLife, int life = 0)
        {
            Start = start;
            End = end;
            Color = color;
            MaxLife = Math.Max(1, maxLife);
            Life = life;
        }

        public ShadowBeam Step() => new(Start, End, Color, MaxLife, Life + 1);
    }

    internal readonly struct HitCrossFlare
    {
        public readonly Vector2 Position;
        public readonly float Rotation;
        public readonly float Scale;
        public readonly int Life;
        public readonly int MaxLife;

        public HitCrossFlare(Vector2 pos, float rot, float scale, int maxLife, int life = 0)
        {
            Position = pos;
            Rotation = rot;
            Scale = scale;
            MaxLife = Math.Max(1, maxLife);
            Life = life;
        }

        public HitCrossFlare Step() => new(Position, Rotation, Scale, MaxLife, Life + 1);
    }

    internal readonly struct ExecutionShatter
    {
        public readonly Vector2 Center;
        public readonly float BaseRadius;
        public readonly float SlashAngle;
        public readonly int Life;
        public readonly int MaxLife;

        public ExecutionShatter(Vector2 center, float baseRadius, float slashAngle, int maxLife, int life = 0)
        {
            Center = center;
            BaseRadius = baseRadius;
            SlashAngle = slashAngle;
            MaxLife = Math.Max(1, maxLife);
            Life = life;
        }

        public ExecutionShatter Step() => new(Center, BaseRadius, SlashAngle, MaxLife, Life + 1);
    }
    internal readonly struct MirageSpawnRing
    {
        public readonly Vector2 Center;
        public readonly float StartRadius;
        public readonly float EndRadius;
        public readonly int Life;
        public readonly int MaxLife;

        public MirageSpawnRing(Vector2 center, float startRadius, float endRadius, int maxLife, int life = 0)
        {
            Center = center;
            StartRadius = startRadius;
            EndRadius = endRadius;
            MaxLife = Math.Max(1, maxLife);
            Life = life;
        }

        public MirageSpawnRing Step() => new(Center, StartRadius, EndRadius, MaxLife, Life + 1);
    }

    private readonly struct DeadeyeShadow
    {
        public readonly Vector2 Position;
        public readonly int Direction;
        public readonly float ItemRotation;
        public readonly Rectangle BodyFrame;
        public readonly Rectangle LegFrame;
        public readonly Color StartColor;
        public readonly Color EndColor;
        public readonly float BaseAlpha;
        public readonly int Life;
        public readonly int MaxLife;
        

        public DeadeyeShadow(Vector2 pos, int dir, float itemRot, Rectangle body, Rectangle leg,
            Color startCol, Color endCol, float alpha, int maxLife, int life = 0)
        {
            Position = pos;
            Direction = dir;
            ItemRotation = itemRot;
            BodyFrame = body;
            LegFrame = leg;
            StartColor = startCol;
            EndColor = endCol;
            BaseAlpha = alpha;
            MaxLife = Math.Max(1, maxLife);
            Life = life;
        }

        public DeadeyeShadow Step() => new(Position, Direction, ItemRotation, BodyFrame, LegFrame,
            StartColor, EndColor, BaseAlpha, MaxLife, Life + 1);
    }

    private readonly struct CosmeticShell
    {
        public readonly Vector2 Position;
        public readonly Vector2 Velocity;
        public readonly float Rotation;
        public readonly float AngularVel;
        public readonly float Scale;
        public readonly int Life;
        public readonly int MaxLife;
        

        public CosmeticShell(Vector2 pos, Vector2 vel, float rot, float angVel, float scale, int maxLife, int life = 0)
        {
            Position = pos;
            Velocity = vel;
            Rotation = rot;
            AngularVel = angVel;
            Scale = scale;
            MaxLife = maxLife;
            Life = life;
        }

        public CosmeticShell Step() => new(Position + Velocity,
            new Vector2(Velocity.X * 0.985f, Velocity.Y + 0.24f),
            Rotation + AngularVel, AngularVel * 0.99f, Scale, MaxLife, Life + 1);
    }

    private readonly struct CosmeticFlash
    {
        public readonly Vector2 Position;
        public readonly float Rotation;
        public readonly float Scale;
        public readonly int Life;
        public readonly int MaxLife;

        public CosmeticFlash(Vector2 pos, float rot, float scale, int maxLife, int life = 0)
        {
            Position = pos;
            Rotation = rot;
            Scale = scale;
            MaxLife = maxLife;
            Life = life;
        }

        public CosmeticFlash Step() => new(Position, Rotation, Scale, MaxLife, Life + 1);
    }

    private readonly int[] visualMarks = new int[Main.maxNPCs];
    private readonly int[] plannedMarks = new int[Main.maxNPCs];
    private readonly float[] markPopTimers = new float[Main.maxNPCs];
    private readonly Vector2[] reticleStartOffsets = new Vector2[Main.maxNPCs];
    private readonly float[] reticleLockTimers = new float[Main.maxNPCs];
    private readonly bool[] visitedInPass = new bool[Main.maxNPCs];
    private readonly bool[] lethalNotified = new bool[Main.maxNPCs];
    private readonly float[] lethalCrossTimers = new float[Main.maxNPCs];
    private readonly bool[] volleyMarkedNpcs = new bool[Main.maxNPCs];

    public float GetLethalCrossProgress(int npcIndex) =>
        npcIndex >= 0 && npcIndex < Main.maxNPCs ? lethalCrossTimers[npcIndex] : 0f;

    private readonly Queue<int> fireQueue = new();

    private readonly List<DeadeyeShadow> activeShadows = new();
    private readonly List<CosmeticShell> activeShells = new();
    private readonly List<CosmeticFlash> activeFlashes = new();
    internal readonly List<ShadowBeam> ActiveBeams = new();
    internal readonly List<HitCrossFlare> ActiveFlares = new();
    internal readonly List<ExecutionShatter> ActiveShatters = new();
    internal readonly List<MirageSpawnRing> ActiveSpawnRings = new();


    private Player? shadowDummy;
    private int aimTicks;
    private int intervalCounter;
    private int currentTarget = -1;
    private Vector2 currentCameraOffset;
    private float currentAimWorldAngle;
    private float aimKickOffset;
    private float aimItemRotation;
    private int aimPlayerDir = 1;
    private int cameraTarget = -1;
    private int activeFiringTarget = -1;
    private int currentPassCount;
    private bool firstSweepDone;
    private bool maxChargeNotified;
    private int fireTimer;
    private int windupTicks;
    private int impactFrameCounter;
    private int shotsFiredInBarrage;
    private bool altBarrel;
    private DeadeyeProfile? activeProfile;

    public bool IsOvercharged { get; private set; }
    public bool SkillCheckReady { get; private set; }
    public float SkillCheckNeedleAngle { get; private set; }
    public float SkillCheckZoneAngle { get; private set; }
    public float SkillCheckZoneAppearProgress { get; private set; }
    public bool SkillCheckNeedleInZone { get; private set; }
    public float OverchargeBannerAlpha { get; private set; }
    public float OverchargeBannerPop { get; private set; }

    private bool wasNeedleInZone;
    private int finalHitStopCounter;
    private int finalHitStopMaxTicks;
    private Vector2 frozenScreenPos;
    private Vector2 frozenPlayerPos;
    private Rectangle frozenBodyFrame;
    private Rectangle frozenLegFrame;
    private Vector2 pendingFinalShake;
    private bool trackingVolleyKills;
    private int volleyKillGraceTicks;
    private Vector2 lastMarkedHitPos;

    private int gunSpinTicks;
    public bool IsGunSpinning => gunSpinTicks > 0;
    public float GunSpinRotation => GetCurrentSpinRotation();
    private int gunSpinMaxTicks;
    private float gunSpinStartRot;
    private int gunSpinDir = 1;
    private int barrelSmokeTicks;



    public int GetVisualMarks(int npcIndex) =>
        npcIndex >= 0 && npcIndex < Main.maxNPCs ? visualMarks[npcIndex] : 0;

    public float GetMarkPop(int npcIndex) =>
        npcIndex >= 0 && npcIndex < Main.maxNPCs ? markPopTimers[npcIndex] : 0f;

    public Vector2 GetReticleOffset(int npcIndex)
    {
        if (npcIndex < 0 || npcIndex >= Main.maxNPCs)
            return Vector2.Zero;

        float t = MathHelper.Clamp(reticleLockTimers[npcIndex], 0f, 1f);
        float easeInOut = t < 0.5f ? 4f * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 3f) / 2f;
        return reticleStartOffsets[npcIndex] * (1f - easeInOut);
    }

    public void RegisterBulletHit(int npcIndex, Vector2 hitPos, float bulletRot)
    {
        DeadeyeProfile? cfg = activeProfile ?? (Player.HeldItem?.ModItem as CustomFireGun)?.Deadeye;

        if (cfg?.EnableHitCrossFlares ?? true)
        {
            ActiveFlares.Add(new HitCrossFlare(hitPos, bulletRot + Main.rand.NextFloat(-0.35f, 0.35f),
                Main.rand.NextFloat(0.85f, 1.35f), 7));
        }

        if (npcIndex < 0 || npcIndex >= Main.maxNPCs)
            return;

        if (volleyMarkedNpcs[npcIndex])
            lastMarkedHitPos = hitPos;

        if (visualMarks[npcIndex] <= 0)
            return;

        bool wasLethal = lethalNotified[npcIndex];
        visualMarks[npcIndex]--;

        if (visualMarks[npcIndex] == 0 && (wasLethal || !Main.npc[npcIndex].active || Main.npc[npcIndex].life <= 0))
        {
            if (cfg?.EnableExecutionShatter ?? true)
            {
                NPC npc = Main.npc[npcIndex];
                float r = MathHelper.Clamp(Math.Max(npc.width, npc.height) * 0.55f, 20f, 56f);
                ActiveShatters.Add(new ExecutionShatter(npc.Center, r, bulletRot, 14));
                SoundEngine.PlaySound(SoundID.Item27 with { Volume = 0.55f, Pitch = 0.45f, MaxInstances = 6 }, npc.Center);
            }
        }
    }

    private void CheckAllMarkedTargetsDead(DeadeyeProfile? cfg)
    {
        if (!trackingVolleyKills || IsAiming)
            return;

        bool anyMarked = false;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (!volleyMarkedNpcs[i])
                continue;

            anyMarked = true;
            NPC npc = Main.npc[i];
            if (npc.active && npc.life > 0)
                return;
        }

        trackingVolleyKills = false;
        Array.Clear(volleyMarkedNpcs);

        if (anyMarked)
            TriggerSweepCompleteHitStop(cfg, lastMarkedHitPos);
    }

    private void TriggerSweepCompleteHitStop(DeadeyeProfile? cfg, Vector2 soundPos)
    {
        int baseTicks = cfg?.FinalShotHitStopTicks ?? 12;
        int ticks = IsBossActiveOnScreen() ? Math.Clamp(baseTicks / 2, 5, 7) : Math.Max(1, baseTicks);
        if (IsOvercharged)
            ticks += 3;

        finalHitStopMaxTicks = ticks;
        finalHitStopCounter = ticks;
        frozenScreenPos = Main.screenPosition;
        frozenPlayerPos = Player.position;
        frozenBodyFrame = Player.bodyFrame;
        frozenLegFrame = Player.legFrame;

        if (cfg != null && cfg.FinalShotShakeStrength > 0f)
            pendingFinalShake = Main.rand.NextVector2Circular(cfg.FinalShotShakeStrength, cfg.FinalShotShakeStrength);

        if (Player.immuneTime < ticks + 6)
        {
            Player.immune = true;
            Player.immuneTime = ticks + 6;
        }

        SoundEngine.PlaySound(SoundID.Item14 with { Volume = 1.0f, Pitch = -0.35f }, soundPos);
    }

    private static bool IsBossActiveOnScreen()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]))
                return true;
        }
        return false;
    }

    public override void ResetEffects()
    {
        if (Player.HeldItem?.ModItem is not CustomFireGun { Deadeye: not null })
        {
            CancelAll();
            trackingVolleyKills = false;
            Array.Clear(volleyMarkedNpcs);
        }
    }

    public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
    {
        if (!IsDrawingShadow)
        {
            if (IsAiming)
            {
                drawInfo.drawPlayer.direction = aimPlayerDir;
                drawInfo.drawPlayer.itemRotation = aimItemRotation;
            }
            else if (IsTaunting || gunSpinTicks > 0)
            {
                int dir = IsTaunting ? tauntDir : gunSpinDir;
                float spinRot = IsTaunting ? tauntSpinRot : GetCurrentSpinRotation();

                drawInfo.drawPlayer.direction = dir;
                drawInfo.drawPlayer.itemRotation = spinRot;

                float frontHandAngle = -0.30f * dir;
                float backHandAngle = -0.15f * dir;
                drawInfo.drawPlayer.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters,
                    frontHandAngle - MathHelper.PiOver2 * dir);
                drawInfo.drawPlayer.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters,
                    backHandAngle - MathHelper.PiOver2 * dir);
            }
            return;
        }

        Color c = CurrentShadowColor;
        drawInfo.colorArmorHead = c;
        drawInfo.colorArmorBody = c;
        drawInfo.colorArmorLegs = c;
        drawInfo.colorHead = c;
        drawInfo.colorBodySkin = c;
        drawInfo.colorLegs = c;
        drawInfo.colorShirt = c;
        drawInfo.colorUnderShirt = c;
        drawInfo.colorShoes = c;
        drawInfo.colorHair = c;
        drawInfo.colorEyes = c;
        drawInfo.colorEyeWhites = c;
        drawInfo.colorMount = c;
        drawInfo.itemColor = c;
    }

    public void RecordDeadeyeDamage(int damageDone)
    {
        if (damageDone <= 0)
            return;

        TotalDamageDealt += damageDone;
        DamageCounterPop = 1f;
        DamageCounterAlpha = 1f;
        damageCounterHoldTicks = 105; // Держим итоговое число на экране ~1.75 сек после последнего попадания
    }

    public override void PostUpdateRunSpeeds()
    {

        if (IsTaunting && activeProfile != null)
            {
                float mult = activeProfile.TauntMoveSpeedMultiplier;
                Player.moveSpeed *= mult;
                Player.maxRunSpeed *= mult;
                Player.accRunSpeed *= mult;
                return;
            }

        if (!IsAiming || activeProfile == null)
            return;

        float t = MathHelper.Clamp(aimTicks / (float)Math.Max(1, activeProfile.SpeedRampTicks), 0f, 1f);
        float smooth = t * t * (3f - 2f * t);
        float speedMult = MathHelper.Lerp(0f, activeProfile.MaxMoveSpeedMultiplier, smooth);

        if (aimTicks <= 1)
            Player.velocity.X *= 0.15f;

        Player.moveSpeed *= speedMult;
        Player.maxRunSpeed *= speedMult;
        Player.accRunSpeed *= speedMult;
    }

    public override void ModifyScreenPosition()
    {
        if (Player.whoAmI != Main.myPlayer || activeProfile == null)
            return;

        if (finalHitStopCounter > 0)
        {
            Main.screenPosition = frozenScreenPos;
            return;
        }

        if (currentCameraOffset.LengthSquared() > 0.01f)
            Main.screenPosition += currentCameraOffset;

        if (pendingFinalShake.LengthSquared() > 0.01f)
        {
            Main.screenPosition += pendingFinalShake;
            pendingFinalShake = Vector2.Zero;
        }
        else if (IsFiring && windupTicks <= 0 && activeProfile.FiringShakeStrength > 0f)
        {
            Main.screenPosition += Main.rand.NextVector2Circular(activeProfile.FiringShakeStrength, activeProfile.FiringShakeStrength);
        }
    }

    private void UpdateDeadeyeAudio(DeadeyeProfile? cfg)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;

        // 1. Плавный Audio Ducking музыки во время прицеливания и расстрела
        bool shouldDuck = IsAiming || IsFiring || IsGambling;
        float targetDuck = IsAiming ? 0.22f : (IsFiring ? 0.45f : 1f);
        currentDuckFactor = MathHelper.Lerp(currentDuckFactor, targetDuck, shouldDuck ? 0.18f : 0.08f);

        if (shouldDuck || currentDuckFactor < 0.99f)
        {
            savedMusicVolume ??= Main.musicVolume;
            Main.musicVolume = savedMusicVolume.Value * currentDuckFactor;
        }
        else if (savedMusicVolume.HasValue)
        {
            Main.musicVolume = savedMusicVolume.Value;
            savedMusicVolume = null;
        }

        // 2. Ускоряющийся пульс и взвод барабана во время прицеливания (в WindupTicks — полная тишина!)
        if (!IsAiming)
        {
            tensionPulseTimer = 0;
            tensionBeatIndex = 0;
            return;
        }

        int fastThresh = cfg?.FastIntervalThreshold ?? 45;
        int midThresh = cfg?.MidIntervalThreshold ?? 15;

        int totalMarks = IsAiming ? TotalMarks : fireQueue.Count;
        int beatInterval = totalMarks >= fastThresh ? 7
            : totalMarks >= midThresh ? 11
            : 16;
        if (++tensionPulseTimer >= beatInterval)
        {
            tensionPulseTimer = 0;
            tensionBeatIndex++;

            float intensity = Math.Clamp(totalMarks / (float)Math.Max(1, fastThresh), 0f, 1f);
            bool isSecondHeartBeat = tensionBeatIndex % 2 == 0;

            // Глухой удар сердца (двойной такт тук-тук)
            SoundEngine.PlaySound(SoundID.Item1 with
            {
                Volume = MathHelper.Lerp(0.35f, 0.75f, intensity) * (isSecondHeartBeat ? 0.75f : 1f),
                Pitch = isSecondHeartBeat ? -0.78f : -0.88f,
                MaxInstances = 6
            }, Player.Center);

            // Металлический щелчок барабана револьвера на основном такте
            if (!isSecondHeartBeat)
            {
                SoundEngine.PlaySound(SoundID.MenuTick with
                {
                    Volume = MathHelper.Lerp(0.35f, 0.85f, intensity),
                    Pitch = MathHelper.Lerp(0.15f, 0.65f, intensity),
                    MaxInstances = 6
                }, Player.Center);
            }
        }
    }

    public override void PreUpdate()
    {
        DeadeyeProfile? cfg = (Player.HeldItem?.ModItem as CustomFireGun)?.Deadeye;

    // Вызываем обновление звука каждый тик, даже когда прицеливание уже закончилось,
    // чтобы музыка плавно вернулась к исходной громкости
        UpdateDeadeyeAudio(cfg);
        if (Player.whoAmI == Main.myPlayer && finalHitStopCounter > 0)
        {
            Player.position = frozenPlayerPos;
            Player.velocity = Vector2.Zero;
            Player.gravity = 0f;
            Player.fallStart = (int)(Player.position.Y / 16f);
            Player.bodyFrame = frozenBodyFrame;
            Player.legFrame = frozenLegFrame;
        }
    }

    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        if (finalHitStopCounter > 0)
        {
            finalHitStopCounter--;
            Player.bodyFrame = frozenBodyFrame;
            Player.legFrame = frozenLegFrame;
            return;
        }

        if (trackingVolleyKills && !IsAiming)
        {
            CheckAllMarkedTargetsDead(activeProfile);
            if (finalHitStopCounter > 0)
                return;

            if (!IsFiring)
            {
                volleyKillGraceTicks--;
                if (volleyKillGraceTicks <= 0)
                {
                    trackingVolleyKills = false;
                    Array.Clear(volleyMarkedNpcs);
                }
            }
        }
        

        if (DamageCounterPop > 0f)
            DamageCounterPop = MathHelper.Lerp(DamageCounterPop, 0f, 0.24f);

        if (TotalDamageDealt > 0 && (IsFiring || damageCounterHoldTicks > 0))
        {
            if (!IsFiring)
                damageCounterHoldTicks--;

            DamageCounterAlpha = Math.Min(1f, DamageCounterAlpha + 0.25f);
        }
        else if (DamageCounterAlpha > 0f)
        {
            DamageCounterAlpha = Math.Max(0f, DamageCounterAlpha - 0.06f);
            if (DamageCounterAlpha <= 0f)
                TotalDamageDealt = 0;
        }

        UpdateCosmetics();

        if (IsAiming || IsFiring)
            PurgeDeadAimMarks();

        if (Player.dead || !Player.active || Player.HeldItem?.ModItem is not CustomFireGun { Deadeye: DeadeyeProfile cfg } gun)
        {
            CancelAll();
            trackingVolleyKills = false;
            Array.Clear(volleyMarkedNpcs);
            return;
        }

        activeProfile = cfg;

        Vector2 desiredCamOffset = Vector2.Zero;
        float camLerp = cfg.CameraReturnLerpSpeed;

        if (IsAiming)
        {
            if (currentTarget >= 0 && currentTarget < Main.maxNPCs && Main.npc[currentTarget].active)
                cameraTarget = currentTarget;
            else if (cameraTarget >= 0 && (cameraTarget >= Main.maxNPCs || !Main.npc[cameraTarget].active))
                cameraTarget = -1;

            if (cameraTarget >= 0)
            {
                Vector2 toTarget = Main.npc[cameraTarget].Center - Player.Center;
                desiredCamOffset = toTarget * cfg.AimCameraLookAhead;
                camLerp = cfg.CameraPanLerpSpeed;
            }
        }
        else if (IsFiring && activeFiringTarget >= 0 && activeFiringTarget < Main.maxNPCs && Main.npc[activeFiringTarget].active && cfg.FiringCameraLookAhead > 0f)
        {
            Vector2 toTarget = Main.npc[activeFiringTarget].Center - Player.Center;
            desiredCamOffset = toTarget * cfg.FiringCameraLookAhead;
            camLerp = cfg.CameraPanLerpSpeed;
        }
        else
        {
            cameraTarget = -1;
        }

        float maxDist = Math.Max(0f, cfg.MaxCameraPanDistance);
        if (desiredCamOffset.LengthSquared() > maxDist * maxDist)
            desiredCamOffset = Vector2.Normalize(desiredCamOffset) * maxDist;

        currentCameraOffset = Vector2.Lerp(currentCameraOffset, desiredCamOffset, MathHelper.Clamp(camLerp, 0.01f, 1f));

        float targetFocus = IsAiming ? 1f : 0f;
        FocusProgress = MathHelper.Lerp(FocusProgress, targetFocus, IsAiming ? 0.14f : 0.22f);

        if (MaxChargeFlashProgress > 0f)
            MaxChargeFlashProgress = Math.Max(0f, MaxChargeFlashProgress - 0.07f);

        int maxMarksCap = Math.Max(1, cfg.MaxTotalMarks);
        int perShotDamage = Player.GetWeaponDamage(gun.Item);
        bool isExecutionReady = TotalMarks >= maxMarksCap || AreAllScreenTargetsDead(perShotDamage);

        if (IsAiming && isExecutionReady)
        {
            MaxChargeBannerAlpha = Math.Min(1f, MaxChargeBannerAlpha + 0.25f);

            if (!maxChargeNotified)
            {
                maxChargeNotified = true;
                MaxChargeFlashProgress = 1f;
                SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.9f, Pitch = 0.45f }, Player.Center);
            }
        }
        else if (IsFiring && MaxChargeBannerAlpha > 0f)
        {
            MaxChargeBannerAlpha = Math.Max(0f, MaxChargeBannerAlpha - 0.04f);
        }
        else
        {
            MaxChargeBannerAlpha = Math.Max(0f, MaxChargeBannerAlpha - 0.15f);
            if (IsAiming && TotalMarks < maxMarksCap)
                maxChargeNotified = false;
        }

        if (OverchargeBannerAlpha > 0f)
        {
            OverchargeBannerAlpha = Math.Max(0f, OverchargeBannerAlpha - (IsFiring ? 0.012f : 0.022f));
            OverchargeBannerPop = Math.Max(0f, OverchargeBannerPop - 0.08f);
        }

        if (impactFrameCounter > 0)
        {
            impactFrameCounter--;
            ImpactFrameProgress = impactFrameCounter / (float)Math.Max(1, cfg.ImpactFrameTicks);
        }
        else
        {
            ImpactFrameProgress = 0f;
        }

        if (ReleaseShockwaveProgress > 0f && ReleaseShockwaveProgress < 1f)
            ReleaseShockwaveProgress = Math.Min(1f, ReleaseShockwaveProgress + 0.075f);

        if (IsFiring)
        {
            UpdateBarrage(gun, cfg);
            return;
        }

        if (gunSpinTicks > 0)
        {
            if (PlayerInput.Triggers.Current.MouseLeft || PlayerInput.Triggers.Current.MouseRight)
            {
                gunSpinTicks = 0;
            }
            else
            {
                if (gunSpinTicks == gunSpinMaxTicks - 4 || gunSpinTicks == gunSpinMaxTicks / 2)
                    SoundEngine.PlaySound(SoundID.Unlock with { Volume = 0.45f, Pitch = 0.55f, MaxInstances = 4 }, Player.Center);
                gunSpinTicks--;
            }
        }

        if (barrelSmokeTicks > 0)
        {
            barrelSmokeTicks--;
            if (barrelSmokeTicks % 3 == 0)
            {
                float rot = Player.itemRotation + (Player.direction < 0 ? MathHelper.Pi : 0f);
                Vector2 muzzle = Player.MountedCenter + rot.ToRotationVector2() * 24f + new Vector2(0f, -3f);
                Vector2 smokeVel = new(Player.velocity.X * 0.15f + Main.rand.NextFloat(-0.35f, 0.35f), Main.rand.NextFloat(-1.4f, -0.6f));
                Dust smoke = Dust.NewDustPerfect(muzzle, DustID.Smoke, smokeVel, 140, new Color(220, 210, 195), Main.rand.NextFloat(0.65f, 1.05f));
                smoke.noGravity = true;
            }
        }

        if (dryFireCooldown > 0)
            dryFireCooldown--;

        if (GambleCooldownTicks > 0)
            GambleCooldownTicks--;

        if (DeadeyeLockoutTicks > 0)
        {
            DeadeyeLockoutTicks--;
            if (DeadeyeLockoutTicks % 4 == 0)
            {
                float rot = Player.itemRotation + (Player.direction < 0 ? MathHelper.Pi : 0f);
                Vector2 muzzle = Player.MountedCenter + rot.ToRotationVector2() * 24f + new Vector2(0f, -3f);
                Vector2 smokeVel = new(Player.velocity.X * 0.15f + Main.rand.NextFloat(-0.4f, 0.4f), Main.rand.NextFloat(-1.6f, -0.7f));
                Dust ash = Dust.NewDustPerfect(muzzle, DustID.Smoke, smokeVel, 90, new Color(45, 35, 38), Main.rand.NextFloat(0.8f, 1.2f));
                ash.noGravity = true;
            }
        }

        if (missMirageCooldown > 0)
            missMirageCooldown--;

        if (ChargeBarFlash > 0f)
            ChargeBarFlash = Math.Max(0f, ChargeBarFlash - 0.045f);

        if (chargeBarHoldTicks > 0)
            chargeBarHoldTicks--;

        if (lmbShotDebounce > 0)
            lmbShotDebounce--;


        if (KillChargePulse > 0f)
            KillChargePulse = Math.Max(0f, KillChargePulse - 0.04f);

            bool wantChargeGauge = !IsBusy && (IsDeadeyeLockedOut || IsGambleOnCooldown || IsTaunting || IsDeadeyeReady || chargeBarHoldTicks > 0 || ChargeBarFlash > 0.02f);
        if (wantChargeGauge)
            ChargeGaugeAlpha = Math.Min(1f, ChargeGaugeAlpha + 0.22f);
        else if (ChargeGaugeAlpha > 0f)
            ChargeGaugeAlpha = Math.Max(0f, ChargeGaugeAlpha - 0.14f);

        if (DeadeyeReadyBannerAlpha > 0f)
            DeadeyeReadyBannerAlpha = Math.Max(0f, DeadeyeReadyBannerAlpha - 0.025f);

        if (ReadyShockwaveProgress > 0f && ReadyShockwaveProgress < 1f)
            ReadyShockwaveProgress = Math.Min(1f, ReadyShockwaveProgress + 0.065f);

        if (ReadyArcProgress > 0f && ReadyArcProgress < 1f)
            ReadyArcProgress = Math.Min(1f, ReadyArcProgress + 0.025f);

        if (tauntRecoveryTicks > 0)
            tauntRecoveryTicks--;

        bool tauntHeld = (DeadeyeKeybindSystem.TauntSpinKey?.Current ?? false)
            && !Player.mouseInterface
            && !IsAiming
            && !IsFiring;

        if (tauntHeld && !IsDeadeyeLockedOut && !IsGambling)
        {
            if (!IsTaunting)
            {
                IsTaunting = true;
                tauntTicks = 0;
                tauntDir = Player.direction;
                tauntSpinRot = Player.itemRotation;
                gunSpinTicks = 0;
            }

            UpdateTauntSpin(gun, cfg);
            return;
        }
        else if (IsTaunting)
        {
            IsTaunting = false;
            tauntRecoveryTicks = Math.Max(0, cfg.TauntRecoveryTicks);
        }

        bool rmbHeld = PlayerInput.Triggers.Current.MouseRight && !Player.mouseInterface;

        if (IsGambling)
        {
            if (rmbHeld)
                UpdateGamble(cfg);
            else
                ResolveGamble(cfg);
            return;
        }

        if (rmbHeld && !IsAiming)
        {
            if (IsDeadeyeLockedOut)
            {
                if (dryFireCooldown <= 0)
                {
                    dryFireCooldown = 18;
                    ChargeBarFlash = 1f;
                    SoundEngine.PlaySound(SoundID.Item37 with { Volume = 0.55f, Pitch = -0.65f }, Player.Center);
                }
            }
            else if (DeadeyeCharge >= cfg.MaxDeadeyeCharge)
            {
                DeadeyeCharge = 0f;
                BeginAiming();
            }
            else if (cfg.EnableEmergencyGamble && !IsGambleOnCooldown)
            {
                BeginGamble(cfg);
            }
            else if (dryFireCooldown <= 0)
            {
                dryFireCooldown = 18;
                ChargeBarFlash = 1f;
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.7f, Pitch = -0.55f }, Player.Center);
            }
        }

        if (IsAiming)
        {
            if (rmbHeld)
                UpdateAiming(gun, cfg);
            else
                ReleaseAndFire(cfg);
        }
    }

    private void UpdateCosmetics()
    {
        float lockStep = 1f / Math.Max(1, activeProfile?.ReticleLockOnTicks ?? 8);
        float lethalCrossStep = 1f / Math.Max(1, activeProfile?.LethalCrossAnimTicks ?? 10);

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (markPopTimers[i] > 0f)
                markPopTimers[i] = Math.Max(0f, markPopTimers[i] - 0.15f);

            if (reticleLockTimers[i] < 1f)
                reticleLockTimers[i] = Math.Min(1f, reticleLockTimers[i] + lockStep);

            if (visualMarks[i] > 0 && lethalNotified[i])
                lethalCrossTimers[i] = Math.Min(1f, lethalCrossTimers[i] + lethalCrossStep);
            else
                lethalCrossTimers[i] = 0f;
        }
        

        StepList(activeShadows, s => s.Step(), s => s.Life >= s.MaxLife);
        StepList(activeShells, s => s.Step(), s => s.Life >= s.MaxLife);
        StepList(activeFlashes, f => f.Step(), f => f.Life >= f.MaxLife);
        StepList(ActiveBeams, b => b.Step(), b => b.Life >= b.MaxLife);
        StepList(ActiveFlares, f => f.Step(), f => f.Life >= f.MaxLife);
        StepList(ActiveShatters, s => s.Step(), s => s.Life >= s.MaxLife);
        StepList(ActiveSpawnRings, r => r.Step(), r => r.Life >= r.MaxLife);
    }

    private static void StepList<T>(List<T> list, Func<T, T> step, Func<T, bool> isExpired)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            T next = step(list[i]);
            if (isExpired(next))
                list.RemoveAt(i);
            else
                list[i] = next;
        }
    }

    private void BeginAiming()
    {
        currentAimWorldAngle = (Main.MouseWorld - Player.MountedCenter).ToRotation();
    
        aimKickOffset = 0f;
        IsAiming = true;
        IsFiring = false;
        aimTicks = 0;
        intervalCounter = 0;
        TotalMarks = 0;
        currentTarget = -1;
        cameraTarget = -1;
        activeFiringTarget = -1;
        ReadyArcProgress = 0f;
        trackingVolleyKills = false;

        IsOvercharged = false;
        SkillCheckReady = false;
        SkillCheckZoneAppearProgress = 0f;
        SkillCheckNeedleInZone = false;
        wasNeedleInZone = false;
        SkillCheckNeedleAngle = Main.rand.NextFloat(MathHelper.TwoPi);
        OverchargeBannerAlpha = 0f;
        OverchargeBannerPop = 0f;
        gunSpinTicks = 0;
        ChargeBarFlash = 0f;
        ChargeGaugeAlpha = 0f;
        DeadeyeReadyBannerAlpha = 0f;


        KillChargePulse = 0f;
        chargeBarHoldTicks = 0;
        TotalDamageDealt = 0;
        DamageCounterAlpha = 0f;
        DamageCounterPop = 0f;
        damageCounterHoldTicks = 0;
        currentPassCount = 0;
        firstSweepDone = false;
        maxChargeNotified = false;
        ReleaseShockwaveProgress = 0f;
        MaxChargeFlashProgress = 0f;
        MaxChargeBannerAlpha = 0f;
        ReadyShockwaveProgress = 0f;
        fireQueue.Clear();


        Array.Clear(visualMarks);
        Array.Clear(plannedMarks);
        Array.Clear(markPopTimers);
        Array.Clear(reticleStartOffsets);
        Array.Clear(reticleLockTimers);
        Array.Clear(visitedInPass);
        Array.Clear(lethalNotified);
        Array.Clear(lethalCrossTimers);
        Array.Clear(volleyMarkedNpcs);

        SoundEngine.PlaySound(SoundID.Item149 with { Volume = 0.7f, Pitch = -0.35f }, Player.Center);
    }

    private void BeginGamble(DeadeyeProfile cfg)
    {
        IsGambling = true;
        gambleAngleTraveled = 0f;
        wasGambleNeedleInZone = false;
        GambleNeedleInZone = false;

        GambleNeedleAngle = Main.rand.NextFloat(MathHelper.TwoPi);
        // Зона спавнится впереди по ходу вращения (от 135° до 285°), давая честное окно реакции
        GambleZoneAngle = MathHelper.WrapAngle(GambleNeedleAngle + Main.rand.NextFloat(2.35f, 4.95f));

        ChargeBarFlash = 0f;
        ChargeGaugeAlpha = 0f;
        DeadeyeReadyBannerAlpha = 0f;

        SoundEngine.PlaySound(SoundID.Unlock with { Volume = 0.8f, Pitch = -0.35f }, Player.Center);
    }

    private void UpdateGamble(DeadeyeProfile cfg)
    {
        float step = Math.Max(0.04f, cfg.GambleNeedleSpeed);
        GambleNeedleAngle = MathHelper.WrapAngle(GambleNeedleAngle + step);
        gambleAngleTraveled += step;

        float halfArc = MathHelper.ToRadians(cfg.GambleSkillCheckZoneDegrees * 0.5f);
        GambleNeedleInZone = Math.Abs(MathHelper.WrapAngle(GambleNeedleAngle - GambleZoneAngle)) <= halfArc;

        if (GambleNeedleInZone && !wasGambleNeedleInZone)
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.65f, Pitch = 0.9f }, Player.Center);

        wasGambleNeedleInZone = GambleNeedleInZone;

        // Ровно один оборот: не успел нажать — осечка
        if (gambleAngleTraveled >= MathHelper.TwoPi)
            TriggerGambleFailure(cfg);
    }

    private void ResolveGamble(DeadeyeProfile cfg)
    {
        if (GambleNeedleInZone)
            TriggerGambleSuccess(cfg);
        else
            TriggerGambleFailure(cfg);
    }

    private void TriggerGambleSuccess(DeadeyeProfile cfg)
    {
        IsGambling = false;
        GambleNeedleInZone = false;
        GambleCooldownTicks = Math.Max(0, cfg.GambleSuccessCooldownTicks);

        BeginAiming();
        // Обычный Deadeye без перегрузки DEATH SENTENCE
        DistributeInstantMarks(cfg, Math.Max(1, cfg.GambleInstantMarks));

        if (TotalMarks > 0)
        {
            ReleaseAndFire(cfg);
            // После расстрела кратко подсветим шкалу, чтобы игрок увидел таймер КД ва-банка
            chargeBarHoldTicks = 135;
        }
        else
        {
            GambleCooldownTicks = 0;
            CancelAll();
        }
    }

    private void TriggerGambleFailure(DeadeyeProfile cfg)
    {
        IsGambling = false;
        GambleNeedleInZone = false;
        DeadeyeCharge = 0f;
        DeadeyeLockoutTicks = Math.Max(60, cfg.GambleFailPenaltyTicks);
        chargeBarHoldTicks = 150;
        ChargeBarFlash = 1f;

        SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.75f, Pitch = -0.55f }, Player.Center);
        SoundEngine.PlaySound(SoundID.MenuClose with { Volume = 0.85f, Pitch = -0.45f }, Player.Center);

        for (int i = 0; i < 16; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(4.5f, 4.5f) + new Vector2(0f, -1.5f);
            Dust smoke = Dust.NewDustPerfect(Player.MountedCenter, DustID.Smoke, vel, 80, new Color(40, 30, 35), 1.45f);
            smoke.noGravity = true;
        }
    }

    private void DistributeInstantMarks(DeadeyeProfile cfg, int marksBudget)
    {
        List<int> candidates = GetSortedScreenTargets();
        candidates.RemoveAll(idx => !IsNpcAlive(idx));
        if (candidates.Count == 0)
            return;

        int perShotDamage = Player.HeldItem != null ? Player.GetWeaponDamage(Player.HeldItem) : 1;

        foreach (int idx in candidates)
        {
            float dist = Main.rand.NextFloat(cfg.ReticleOffsetMin, Math.Max(cfg.ReticleOffsetMin, cfg.ReticleOffsetMax));
            reticleStartOffsets[idx] = Main.rand.NextVector2Unit() * dist;
            reticleLockTimers[idx] = 1f;
        }

        // 1-й проход: равномерно распределяем метки до летального порога, чтобы зачистить всю комнату
        bool addedAny;
        do
        {
            addedAny = false;
            foreach (int idx in candidates)
            {
                if (TotalMarks >= marksBudget)
                    break;

                if (HasLethalMarks(Main.npc[idx], perShotDamage))
                    continue;

                plannedMarks[idx]++;
                visualMarks[idx]++;
                volleyMarkedNpcs[idx] = true;
                markPopTimers[idx] = 1f;
                TotalMarks++;
                addedAny = true;
            }
        } while (addedAny && TotalMarks < marksBudget);

        // 2-й проход: если остались лишние метки (например, против босса) — заливаем остаток по кругу
        int safety = 0;
        while (TotalMarks < marksBudget && safety++ < marksBudget * 2)
        {
            int idx = candidates[safety % candidates.Count];
            if (!IsNpcAlive(idx))
                continue;

            plannedMarks[idx]++;
            visualMarks[idx]++;
            volleyMarkedNpcs[idx] = true;
            markPopTimers[idx] = 1f;
            TotalMarks++;
        }
    }

    private void UpdateTauntSpin(CustomFireGun gun, DeadeyeProfile cfg)
    {
        tauntTicks++;

        // Поворачиваем персонажа по направлению движения (если бежит)
        if (Math.Abs(Player.velocity.X) > 0.35f)
            tauntDir = Player.velocity.X >= 0f ? 1 : -1;

        Player.ChangeDir(tauntDir);
        tauntSpinRot = MathHelper.WrapAngle(tauntSpinRot + 0.36f * tauntDir);
        Player.itemRotation = tauntSpinRot;
        Player.itemTime = 2;
        Player.itemAnimation = 2;

        // Звонкие щелчки барабана каждые 14 тиков
        if (tauntTicks % 14 == 1)
        {
            float chargeRatio = DeadeyeCharge / Math.Max(1f, cfg.MaxDeadeyeCharge);
            SoundEngine.PlaySound(SoundID.Unlock with
            {
                Volume = 0.52f,
                Pitch = MathHelper.Lerp(0.15f, 0.75f, chargeRatio),
                MaxInstances = 4
            }, Player.Center);
        }

        // Поиск ближайшего активного врага (защита от накрутки в пустой комнате)
        float maxRange = cfg.TauntEnemyDetectRange;
        float nearestDistSq = maxRange * maxRange;
        bool enemyInRange = false;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (IsValidTarget(npc))
            {
                float dSq = Vector2.DistanceSquared(Player.Center, npc.Center);
                if (dSq <= nearestDistSq)
                {
                    nearestDistSq = dSq;
                    enemyInRange = true;
                }
            }
        }

       if (enemyInRange && DeadeyeCharge < cfg.MaxDeadeyeCharge)
        {
            // Чем ближе враг/босс, тем быстрее копится шкала
            float proximity = 1f - MathF.Sqrt(nearestDistSq) / Math.Max(1f, maxRange);
            float chargeGain = MathHelper.Lerp(cfg.TauntChargePerTickMin, cfg.TauntChargePerTickMax, proximity);
            AddDeadeyeCharge(chargeGain, cfg);

            // Стягивающиеся к револьверу золотые искры при накоплении заряда
            if (tauntTicks % 2 == 0)
            {
                float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 spawnPos = Player.MountedCenter + ang.ToRotationVector2() * Main.rand.NextFloat(34f, 52f);
                Vector2 pullVel = (Player.MountedCenter - spawnPos) * 0.12f + Player.velocity * 0.5f;
                Dust spark = Dust.NewDustPerfect(spawnPos, DustID.GoldFlame, pullVel, 0,
                    new Color(255, 220, 110), Main.rand.NextFloat(0.95f, 1.35f));
                spark.noGravity = true;
            }
        }

        // Призрачные миражи строго позади персонажа
        if (tauntTicks % 4 == 0 && activeShadows.Count < Math.Max(1, cfg.MaxActiveShadows))
        {
            Vector2 moveBack = Player.velocity.LengthSquared() > 0.5f
                ? -Vector2.Normalize(Player.velocity) * Main.rand.NextFloat(12f, 22f)
                : new Vector2(-tauntDir * Main.rand.NextFloat(10f, 18f), Main.rand.NextFloat(-4f, 4f));

            activeShadows.Add(new DeadeyeShadow(
                Player.position + moveBack,
                tauntDir,
                tauntSpinRot,
                Player.bodyFrame,
                Player.legFrame,
                new Color(255, 215, 110),
                new Color(215, 105, 30),
                alpha: 0.24f,
                maxLife: 12));
        }
    }

    private void UpdateAiming(CustomFireGun gun, DeadeyeProfile cfg)
    {
        aimTicks++;
        PurgeDeadAimMarks();

        float chargeRatio = TotalMarks / (float)Math.Max(1, cfg.MaxTotalMarks);
        TacticalRingAngle += MathHelper.Lerp(0.035f, 0.16f, chargeRatio);

        if (cfg.EnableSkillCheck)
        {
            float needleSpeed = MathHelper.Lerp(cfg.SkillCheckNeedleBaseSpeed, cfg.SkillCheckNeedleMaxSpeed, chargeRatio);
            SkillCheckNeedleAngle = MathHelper.WrapAngle(SkillCheckNeedleAngle + needleSpeed);

            if (!SkillCheckReady && aimTicks >= Math.Max(2, cfg.SkillCheckSpawnDelayTicks))
            {
                SkillCheckReady = true;
                SkillCheckZoneAngle = MathHelper.WrapAngle(SkillCheckNeedleAngle + Main.rand.NextFloat(2.0f, 4.1f));
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.65f, Pitch = 0.45f }, Player.Center);
            }

            if (SkillCheckReady)
            {
                SkillCheckZoneAppearProgress = Math.Min(1f, SkillCheckZoneAppearProgress + 0.16f);
                float halfArc = MathHelper.ToRadians(cfg.SkillCheckZoneArcDegrees * 0.5f);
                SkillCheckNeedleInZone = Math.Abs(MathHelper.WrapAngle(SkillCheckNeedleAngle - SkillCheckZoneAngle)) <= halfArc;

                if (SkillCheckNeedleInZone && !wasNeedleInZone)
                    SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.5f, Pitch = 0.85f, MaxInstances = 4 }, Player.Center);

                wasNeedleInZone = SkillCheckNeedleInZone;
            }
        }

        int trackIdx = IsNpcAlive(currentTarget)
            ? currentTarget
            : (IsNpcAlive(cameraTarget) ? cameraTarget : -1);

        if (trackIdx == -1)
        {
            List<int> screenTargets = GetSortedScreenTargets();
            if (screenTargets.Count > 0)
                trackIdx = screenTargets[0];
        }

        Vector2 aimWorldPoint = IsNpcAlive(trackIdx)
            ? Main.npc[trackIdx].Center + GetReticleOffset(trackIdx)
            : Main.MouseWorld;

        float desiredWorldAngle = (aimWorldPoint - Player.MountedCenter).ToRotation();
        float angleDiff = MathHelper.WrapAngle(desiredWorldAngle - currentAimWorldAngle);
        currentAimWorldAngle = MathHelper.WrapAngle(currentAimWorldAngle + angleDiff * MathHelper.Clamp(cfg.GunAimLerpSpeed, 0.05f, 1f));

        aimKickOffset = MathHelper.Lerp(aimKickOffset, 0f, 0.28f);

        aimPlayerDir = MathF.Cos(currentAimWorldAngle) >= 0f ? 1 : -1;
        float finalWorldAngle = currentAimWorldAngle - aimPlayerDir * aimKickOffset;
        aimItemRotation = MathHelper.WrapAngle(finalWorldAngle + (aimPlayerDir < 0 ? MathHelper.Pi : 0f));

        Player.ChangeDir(aimPlayerDir);
        Player.itemRotation = aimItemRotation;
        Player.itemTime = 2;
        Player.itemAnimation = 2;

        if (TotalMarks >= cfg.MaxTotalMarks)
            return;

        int currentInterval = TotalMarks < cfg.MidIntervalThreshold
            ? cfg.InitialIntervalTicks
            : TotalMarks < cfg.FastIntervalThreshold
                ? cfg.MidIntervalTicks
                : cfg.FastIntervalTicks;

        intervalCounter++;
        if (intervalCounter < currentInterval)
            return;

        intervalCounter = 0;

        int perShotDamage = Player.GetWeaponDamage(gun.Item);
        List<int> candidates = GetSortedScreenTargets();
        candidates.RemoveAll(idx => !IsNpcAlive(idx));

        // Если живых врагов на экране не осталось — полностью прекращаем накопление меток
        if (candidates.Count == 0)
        {
            currentTarget = -1;
            currentPassCount = 0;
            return;
        }

        int passLimit = (cfg.SweepFirstPass && !firstSweepDone)
            ? Math.Max(1, cfg.FirstPassMarks)
            : cfg.MarksPerPass;

        if (!IsNpcAlive(currentTarget) || !IsTargetStillEligible(currentTarget, perShotDamage, passLimit))
        {
            currentTarget = PickNextTarget(candidates, perShotDamage);
            currentPassCount = 0;
            passLimit = (cfg.SweepFirstPass && !firstSweepDone)
                ? Math.Max(1, cfg.FirstPassMarks)
                : cfg.MarksPerPass;
        }

        if (!IsNpcAlive(currentTarget))
        {
            currentTarget = -1;
            return;
        }

        int marksToAdd = TotalMarks < cfg.MidIntervalThreshold
            ? 1
            : TotalMarks < cfg.FastIntervalThreshold
                ? Math.Max(1, cfg.MidMarksPerStep)
                : Math.Max(1, cfg.FastMarksPerStep);

        marksToAdd = Math.Min(marksToAdd, cfg.MaxTotalMarks - TotalMarks);
        marksToAdd = Math.Min(marksToAdd, passLimit - currentPassCount);

        if (visualMarks[currentTarget] == 0)
        {
            float dist = Main.rand.NextFloat(cfg.ReticleOffsetMin, Math.Max(cfg.ReticleOffsetMin, cfg.ReticleOffsetMax));
            reticleStartOffsets[currentTarget] = Main.rand.NextVector2Unit() * dist;
            reticleLockTimers[currentTarget] = 0f;
        }

        plannedMarks[currentTarget] += marksToAdd;
        visualMarks[currentTarget] += marksToAdd;
        volleyMarkedNpcs[currentTarget] = true;
        markPopTimers[currentTarget] = 1f;
        currentPassCount += marksToAdd;
        TotalMarks += marksToAdd;
        aimKickOffset = cfg.GunMarkKickAngle;

        float pitch = MathHelper.Lerp(-0.1f, 0.85f, TotalMarks / (float)cfg.MaxTotalMarks);
        SoundEngine.PlaySound(SoundID.Unlock with { Volume = 0.55f, Pitch = pitch, MaxInstances = 8 }, Player.Center);

        if (!lethalNotified[currentTarget] && HasLethalMarks(Main.npc[currentTarget], perShotDamage))
        {
            lethalNotified[currentTarget] = true;
            SoundEngine.PlaySound(SoundID.MaxMana with { Volume = 0.65f, Pitch = 0.55f, MaxInstances = 6 }, Main.npc[currentTarget].Center);
        }

        if (!IsTargetStillEligible(currentTarget, perShotDamage, passLimit))
        {
            visitedInPass[currentTarget] = true;
            currentTarget = -1;
            currentPassCount = 0;
        }
    }

    private void ReleaseAndFire(DeadeyeProfile cfg)
    {
        IsAiming = false;
        currentTarget = -1;
        fireQueue.Clear();

        if (TotalMarks <= 0)
        {
            CancelAll();
            Array.Clear(volleyMarkedNpcs);
            return;
        }

        List<int> markedTargets = new();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (plannedMarks[i] > 0 && Main.npc[i].active)
            {
                markedTargets.Add(i);
                volleyMarkedNpcs[i] = true;
            }
        }

        markedTargets.Sort((a, b) =>
            Vector2.DistanceSquared(Player.Center, Main.npc[a].Center)
                .CompareTo(Vector2.DistanceSquared(Player.Center, Main.npc[b].Center)));

        bool anyAdded;
        do
        {
            anyAdded = false;
            foreach (int npcIdx in markedTargets)
            {
                int burst = Math.Min(cfg.MarksPerPass, plannedMarks[npcIdx]);
                for (int b = 0; b < burst; b++)
                {
                    fireQueue.Enqueue(npcIdx);
                    plannedMarks[npcIdx]--;
                    anyAdded = true;
                }
            }
        } while (anyAdded);

        if (fireQueue.Count == 0)
        {
            CancelAll();
            Array.Clear(volleyMarkedNpcs);
            return;
        }

        trackingVolleyKills = true;
        volleyKillGraceTicks = 180;
        lastMarkedHitPos = markedTargets.Count > 0 ? Main.npc[markedTargets[^1]].Center : Player.Center;

        IsOvercharged = cfg.EnableSkillCheck && SkillCheckReady && SkillCheckNeedleInZone;
        SkillCheckReady = false;
        SkillCheckNeedleInZone = false;

        if (IsOvercharged)
        {
            OverchargeBannerAlpha = 1f;
            OverchargeBannerPop = 1f;
            MaxChargeFlashProgress = 1f;
            SoundEngine.PlaySound(SoundID.Item35 with { Volume = 0.95f, Pitch = -0.35f }, Player.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.8f, Pitch = 0.35f }, Player.Center);
        }

        TotalDamageDealt = 0;
        DamageCounterAlpha = 0f;
        DamageCounterPop = 0f;
        damageCounterHoldTicks = 0;
        IsFiring = true;
        windupTicks = Math.Max(0, cfg.WindupTicks);
        impactFrameCounter = Math.Max(0, cfg.ImpactFrameTicks);
        ImpactFrameProgress = impactFrameCounter > 0 ? 1f : 0f;
        ReleaseShockwaveProgress = 0.01f;
        fireTimer = 0;
        shotsFiredInBarrage = 0;
        altBarrel = false;

        SoundEngine.PlaySound(SoundID.Item37 with { Volume = 0.85f, Pitch = 0.25f }, Player.Center);
        for (int i = 0; i < 20; i++)
        {
            float ang = MathHelper.TwoPi * i / 20f;
            Dust ring = Dust.NewDustPerfect(Player.Center, DustID.GoldFlame,
                ang.ToRotationVector2() * 6.5f, 0, new Color(255, 220, 120), 1.5f);
            ring.noGravity = true;
        }
    }

    private void UpdateBarrage(CustomFireGun gun, DeadeyeProfile cfg)
    {
        if (windupTicks > 0)
        {
            windupTicks--;
            Player.itemTime = 4;
            Player.itemAnimation = 4;
            return;
        }
        while (fireQueue.Count > 0 && GetValidNpc(fireQueue.Peek()) == null)
            fireQueue.Dequeue();

        if (fireQueue.Count == 0)
        {
            CancelAll();
            return;
        }

        int cadence = fireQueue.Count > cfg.FastCadenceThreshold ? 1 : 2;
        fireTimer++;
        if (fireTimer < cadence)
        {
            Player.itemTime = 4;
            Player.itemAnimation = 4;
            return;
        }
        fireTimer = 0;

        int targetIdx = fireQueue.Dequeue();
        bool isVolleyEnd = fireQueue.Count == 0;
        NPC? target = GetValidNpc(targetIdx);

        if (target == null)
        {
            CancelAll();
            return;
        }

        activeFiringTarget = target.whoAmI;
        shotsFiredInBarrage++;

        Vector2 toTarget = target.Center - Player.MountedCenter;
        float aimAngle = toTarget.ToRotation();
        Player.ChangeDir(toTarget.X >= 0f ? 1 : -1);
        Player.itemRotation = aimAngle + (Player.direction < 0 ? MathHelper.Pi : 0f);
        Player.itemTime = 6;
        Player.itemAnimation = 6;

        if (cfg.EnableShadows && shotsFiredInBarrage % Math.Max(1, cfg.ShadowSpawnEveryShots) == 0)
            SpawnShadowClone(gun, cfg, target.whoAmI, aimAngle);

        altBarrel = !altBarrel;
        float barrelSign = altBarrel ? 1f : -1f;
        Vector2 forward = aimAngle.ToRotationVector2();
        Vector2 perp = new(-forward.Y, forward.X);
        WeaponFireProfile fp = gun.FireProfile;

        Vector2 muzzlePos = fp.GetWorldPoint(Player, forward, fp.MuzzleOffset) + perp * (4f * barrelSign);
        Vector2 breechPos = Player.MountedCenter + forward * 12f + perp * (4f * barrelSign);

        float fanAngle = aimAngle + barrelSign * Main.rand.NextFloat(cfg.FanAngleMin, cfg.FanAngleMax);
        float curveStrength = -barrelSign * Main.rand.NextFloat(cfg.CurveStrengthMin, cfg.CurveStrengthMax);

        int damage = Player.GetWeaponDamage(gun.Item);
        float speed = cfg.BulletSpeed;
        if (IsOvercharged)
        {
            damage = (int)(damage * cfg.OverchargeDamageMultiplier);
            speed *= cfg.OverchargeSpeedMultiplier;
        }

        float knockback = Player.GetWeaponKnockback(gun.Item);
        Vector2 velocity = fanAngle.ToRotationVector2() * speed;

        IEntitySource source = Player.GetSource_ItemUse(gun.Item);
        Projectile proj = Projectile.NewProjectileDirect(source, muzzlePos, velocity,
            ModContent.ProjectileType<DeadeyeBullet>(), damage, knockback, Player.whoAmI,
            target.whoAmI, curveStrength);

        if (IsOvercharged && proj.ModProjectile is DeadeyeBullet deadeyeProj)
        {
            deadeyeProj.IsOvercharged = true;
            proj.ArmorPenetration += cfg.OverchargeArmorPen;
        }

        if (fp.FlashTexture is { IsLoaded: true } flashTex)
        {
            Vector3 flashTint = IsOvercharged
                ? new Vector3(0.42f, 0.92f, 1.0f)
                : fp.FlashLightColor;

            float flashScale = fp.FlashScale * (isVolleyEnd ? 1.35f : 0.92f);

            ModContent.GetInstance<ShotVisualSystem>().EmitMuzzleFlash(
                muzzlePos,
                aimAngle + Main.rand.NextFloat(-0.08f, 0.08f),
                flashTex.Value,
                flashTint,
                flashScale,
                includeShockAndFlare: true
            );
            if (IsOvercharged)
            ShotVisualSystem.TriggerMangaShotPulse();
        }

        if (fp.ShellTexture != null)
        {
            Vector2 ejectVel = new(-Player.direction * Main.rand.NextFloat(1.8f, 3.8f), Main.rand.NextFloat(-4.5f, -2.5f));
            activeShells.Add(new CosmeticShell(breechPos, ejectVel,
                Main.rand.NextFloat(MathHelper.TwoPi), Main.rand.NextFloat(-0.35f, 0.35f), fp.ShellScale, 42));
        }

        for (int i = 0; i < 4; i++)
        {
            Dust flash = Dust.NewDustPerfect(muzzlePos, DustID.GoldFlame,
                forward * Main.rand.NextFloat(3.5f, 9f) + Main.rand.NextVector2Circular(1.8f, 1.8f),
                0, new Color(255, 210, 100), isVolleyEnd ? 1.6f : 1.2f);
            flash.noGravity = true;
        }

        if (isVolleyEnd)
        {
            if (cfg.EnableSyncFinalVolley)
                TriggerSyncShadowVolley(gun, cfg, target.Center);

            ReleaseShockwaveProgress = 0.01f;
            SoundEngine.PlaySound(SoundID.Item41 with { Volume = 1.0f, Pitch = -0.25f }, muzzlePos);
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.7f, Pitch = 0.35f }, muzzlePos);

            gunSpinMaxTicks = Math.Max(1, cfg.GunSpinTicks);
            gunSpinTicks = gunSpinMaxTicks;
            gunSpinStartRot = Player.itemRotation;
            gunSpinDir = Player.direction;
            barrelSmokeTicks = Math.Max(0, cfg.BarrelSmokeTicks);

            CancelAll();
        }
        else
        {
            SoundEngine.PlaySound(SoundID.Item41 with
            {
                Volume = 0.65f,
                Pitch = Main.rand.NextFloat(0.05f, 0.32f),
                MaxInstances = 14
            }, muzzlePos);
        }
    }

    private void TriggerSyncShadowVolley(CustomFireGun gun, DeadeyeProfile cfg, Vector2 finalTargetPos)
    {
        Color beamCol = IsOvercharged
        ? new Color(135, 240, 255)
        : (cfg.ShadowStartColor ?? new Color(255, 215, 85));
        for (int i = 0; i < activeShadows.Count; i++)
        {
            
            
            DeadeyeShadow s = activeShadows[i];
            Vector2 sCenter = s.Position + Player.Size * 0.5f;
            float angle = (finalTargetPos - sCenter).ToRotation();
            int dir = MathF.Cos(angle) >= 0f ? 1 : -1;
            float itemRot = angle + (dir < 0 ? MathHelper.Pi : 0f);

            activeShadows[i] = new DeadeyeShadow(s.Position, dir, itemRot, s.BodyFrame, s.LegFrame,
                Color.White, s.EndColor, 0.95f, 12, 0);

            Vector2 muzzle = sCenter + angle.ToRotationVector2() * 26f;
            ActiveBeams.Add(new ShadowBeam(muzzle, finalTargetPos + Main.rand.NextVector2Circular(12f, 12f), beamCol, 7));
            if (cfg.ShadowSpawnMuzzleFlash && gun.FireProfile.FlashTexture is { IsLoaded: true } syncFlashTex)
                    {
                        Vector3 syncTint = IsOvercharged
                            ? new Vector3(0.45f, 0.95f, 1.0f)
                            : gun.FireProfile.FlashLightColor;

                        ModContent.GetInstance<ShotVisualSystem>().EmitMuzzleFlash(
                            muzzle,
                            angle,
                            syncFlashTex.Value,
                            syncTint,
                            gun.FireProfile.FlashScale * 0.95f,
                            includeShockAndFlare: true
                        );
                    }
            for (int d = 0; d < 4; d++)
            {
                Dust ash = Dust.NewDustDirect(s.Position, Player.width, Player.height,
                    DustID.GoldFlame, Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-3f, -0.5f),
                    0, beamCol, 1.25f);
                ash.noGravity = true;
            }
        }
    }

    private void SpawnShadowClone(CustomFireGun gun, DeadeyeProfile cfg, int primaryTargetIdx, float primaryAimAngle)
    {
        if (activeShadows.Count >= Math.Max(1, cfg.MaxActiveShadows))
            activeShadows.RemoveAt(0);

        NPC? primaryNpc = GetValidNpc(primaryTargetIdx);
        NPC? secondaryTarget = FindAlternativeTarget(primaryTargetIdx);

        float sideSign = (shotsFiredInBarrage % 2 == 0) ? 1f : -1f;
        float dist = Main.rand.NextFloat(cfg.ShadowOffsetMin, Math.Max(cfg.ShadowOffsetMin, cfg.ShadowOffsetMax));
        float angleJitter = Main.rand.NextFloat(-0.55f, 0.55f);
        float spawnAngle = primaryAimAngle + MathHelper.PiOver2 * sideSign + angleJitter;

        Vector2 offset = new(
            MathF.Cos(spawnAngle) * dist,
            Math.Clamp(MathF.Sin(spawnAngle) * dist * 0.75f, -cfg.ShadowVerticalSpread, cfg.ShadowVerticalSpread));

        Vector2 shadowPos = Player.position + offset;
        Vector2 shadowMountedCenter = Player.MountedCenter + offset;

        float shadowWorldAim;
        Vector2 beamEndPoint;

        if (secondaryTarget != null)
        {
            beamEndPoint = secondaryTarget.Center + Main.rand.NextVector2Circular(10f, 10f);
            shadowWorldAim = (beamEndPoint - shadowMountedCenter).ToRotation();
        }
        else if (cfg.ShadowAimSameTargetWhenAlone && primaryNpc != null)
        {
            beamEndPoint = primaryNpc.Center + Main.rand.NextVector2Circular(12f, 12f);
            shadowWorldAim = (beamEndPoint - shadowMountedCenter).ToRotation();
        }
        else
        {
            shadowWorldAim = primaryAimAngle + MathHelper.Pi + Main.rand.NextFloat(-cfg.ShadowOppositeSpread, cfg.ShadowOppositeSpread);
            beamEndPoint = shadowMountedCenter + shadowWorldAim.ToRotationVector2() * 380f;
        }

        int shadowDir = MathF.Cos(shadowWorldAim) >= 0f ? 1 : -1;
        float shadowItemRotation = shadowWorldAim + (shadowDir < 0 ? MathHelper.Pi : 0f);

        Color startCol = cfg.ShadowStartColor ?? new Color(255, 200, 65);
        Color endCol = cfg.ShadowEndColor ?? new Color(230, 95, 20);

        activeShadows.Add(new DeadeyeShadow(
            shadowPos, shadowDir, shadowItemRotation, Player.bodyFrame, Player.legFrame,
            startCol, endCol, cfg.ShadowBaseAlpha, cfg.ShadowLifetimeTicks));

        Vector2 shadowForward = shadowWorldAim.ToRotationVector2();
        Vector2 shadowMuzzle = shadowMountedCenter + shadowForward * 26f;

        if (cfg.EnableShadowLasers)
        {
            Color beamCol = IsOvercharged ? new Color(135, 240, 255) : startCol;
            ActiveBeams.Add(new ShadowBeam(shadowMuzzle, beamEndPoint, beamCol, IsOvercharged ? 7 : 5));
            if (IsOvercharged)
                ActiveBeams.Add(new ShadowBeam(shadowMuzzle, beamEndPoint + Main.rand.NextVector2Circular(18f, 18f), startCol, 6));
        }

        if (cfg.ShadowSpawnMuzzleFlash && gun.FireProfile.FlashTexture is { IsLoaded: true } shadowFlashTex)
     {
         Vector3 shadowTint = IsOvercharged
             ? new Vector3(0.45f, 0.95f, 1.0f)
             : gun.FireProfile.FlashLightColor;

         ModContent.GetInstance<ShotVisualSystem>().EmitMuzzleFlash(
             shadowMuzzle,
             shadowWorldAim,
             shadowFlashTex.Value,
             shadowTint,
             gun.FireProfile.FlashScale * 0.78f,
             includeShockAndFlare: false
         );
     }

        for (int i = 0; i < 2; i++)
        {
            Dust spark = Dust.NewDustPerfect(shadowMuzzle, DustID.GoldFlame,
                shadowForward * Main.rand.NextFloat(3f, 7f) + Main.rand.NextVector2Circular(1.5f, 1.5f),
                0, startCol, 1.05f);
            spark.noGravity = true;
        }
    }
    /// <summary>
    /// Вызывается при каждом выстреле с ЛКМ: на 3-й залп призывает эхо-двойника за плечом игрока.
    /// </summary>
    public void OnRegulatorPrimaryFired(CustomFireGun gun, Vector2 aimDir)
    {
        if (IsBusy || IsDeadeyeLockedOut || lmbShotDebounce > 0)
            return;

        if (IsAiming || IsFiring || lmbShotDebounce > 0)
            return;

        lmbShotDebounce = 4; // Объединяем обе пули дуплета в один выстрел
        lmbVolleyCounter++;
        if (lmbVolleyCounter < 3)
            return;

        lmbVolleyCounter = 0;

        NPC? target = FindNearestValidNpc(Player.Center, 1050f);
        if (target == null)
            return;

        float aimAngle = aimDir.ToRotation();
        float side = Main.rand.NextBool() ? 1f : -1f;
        Vector2 sideOffset = (aimAngle + MathHelper.PiOver2 * side).ToRotationVector2() * Main.rand.NextFloat(26f, 42f)
            + new Vector2(0f, Main.rand.NextFloat(-12f, 6f));

        Vector2 spawnWorldCenter = Player.MountedCenter + sideOffset;
        int echoDamage = Math.Max(1, (int)(Player.GetWeaponDamage(gun.Item) * 0.65f));
        float knockback = Player.GetWeaponKnockback(gun.Item) * 0.6f;

        SpawnCombatMirageShot(gun, spawnWorldCenter, target, echoDamage, knockback, baseAlpha: 0.62f);
    }

    /// Вызывается при промахе RegulatorBullet: материализует миража в точке промаха и стреляет в ближайшего врага.
    public void TrySpawnMissCorrectionMirage(Vector2 missWorldCenter, int sourceDamage, float sourceKnockback)
    {
        if (IsBusy || IsDeadeyeLockedOut)
            return;

        if (IsAiming || IsFiring)
            return;

        // Защита от двойного срабатывания обеих пуль из одного дуплета в одной точке
        if (missMirageCooldown > 0 && Vector2.DistanceSquared(missWorldCenter, lastMissMiragePos) < 90f * 90f)
            return;

        NPC? target = FindNearestValidNpc(missWorldCenter, 780f);
        if (target == null)
            return;

        if (Player.HeldItem?.ModItem is not CustomFireGun gun)
            return;

        missMirageCooldown = 12;
        lastMissMiragePos = missWorldCenter;

        int mirageDamage = Math.Max(1, (int)(sourceDamage * 0.6f));
        SpawnCombatMirageShot(
            gun,
            missWorldCenter,
            target,
            mirageDamage,
            sourceKnockback * 0.5f,
            baseAlpha: 0.68f,
            includeShockAndFlare: true // Вспышка + ударное кольцо только для миража при промахе
        );
    }

    private void SpawnCombatMirageShot(CustomFireGun gun, Vector2 spawnMountedCenter, NPC target,
        int damage, float knockback, float baseAlpha, bool includeShockAndFlare = false)
    {
        DeadeyeProfile? cfg = gun.Deadeye;
        if (activeShadows.Count >= Math.Max(1, cfg?.MaxActiveShadows ?? 12))
            activeShadows.RemoveAt(0);

        Vector2 aimPoint = target.Center + Main.rand.NextVector2Circular(6f, 6f);
        float worldAim = (aimPoint - spawnMountedCenter).ToRotation();
        int dir = MathF.Cos(worldAim) >= 0f ? 1 : -1;
        float itemRot = worldAim + (dir < 0 ? MathHelper.Pi : 0f);

        Color startCol = cfg?.ShadowStartColor ?? new Color(255, 205, 70);
        Color endCol = cfg?.ShadowEndColor ?? new Color(230, 95, 20);

        Vector2 shadowTopLeft = spawnMountedCenter - (Player.MountedCenter - Player.position);
        activeShadows.Add(new DeadeyeShadow(
            shadowTopLeft, dir, itemRot, Player.bodyFrame, Player.legFrame,
            startCol, endCol, baseAlpha, maxLife: 16));

        Vector2 forward = worldAim.ToRotationVector2();
        Vector2 perp = new(-forward.Y, forward.X);
        // Точка дульного среза револьвера миража
        Vector2 muzzle = spawnMountedCenter + forward * 28f - perp * (4f * dir);

        if (includeShockAndFlare)
                {
                    ActiveSpawnRings.Add(new MirageSpawnRing(
                        spawnMountedCenter,
                        startRadius: 6f,
                        endRadius: 46f,
                        maxLife: 10
                    ));
                }

        if (gun.FireProfile.FlashTexture is { IsLoaded: true } flashTex)
        {
            float flashScale = gun.FireProfile.FlashScale * (includeShockAndFlare ? 0.95f : 0.72f);

            ModContent.GetInstance<ShotVisualSystem>().EmitMuzzleFlash(
                muzzle,
                worldAim,
                flashTex.Value,
                gun.FireProfile.FlashLightColor,
                flashScale,
                includeShockAndFlare: includeShockAndFlare
            );
        }
        

        // Визуальный золотой луч-трассер + реальная пробивная пуля
        ActiveBeams.Add(new ShadowBeam(muzzle, aimPoint, startCol, 6));

        IEntitySource source = Player.GetSource_ItemUse(gun.Item);
        Projectile proj = Projectile.NewProjectileDirect(source, muzzle, forward * 46f,
            ModContent.ProjectileType<RegulatorBullet>(), damage, knockback, Player.whoAmI);

        if (proj.ModProjectile is RegulatorBullet rb)
            rb.IsMirageShot = true;

        for (int i = 0; i < 6; i++)
        {
            Dust spark = Dust.NewDustPerfect(spawnMountedCenter + Main.rand.NextVector2Circular(12f, 18f),
                DustID.GoldFlame, forward * Main.rand.NextFloat(1.5f, 4.5f) + Main.rand.NextVector2Circular(1.5f, 1.5f),
                0, startCol, 1.15f);
            spark.noGravity = true;
        }

        SoundEngine.PlaySound(SoundID.Item41 with
        {
            Volume = includeShockAndFlare ? 0.56f : 0.45f,
            Pitch = Main.rand.NextFloat(0.28f, 0.48f),
            MaxInstances = 8
        }, muzzle);
    }

    private static bool CanMirageTarget(NPC? npc)
    {
        if (npc == null || !npc.active || npc.life <= 0 || npc.friendly || npc.dontTakeDamage)
            return false;

        return npc.CanBeChasedBy() || npc.type == NPCID.TargetDummy;
    }

    private static NPC? FindNearestValidNpc(Vector2 origin, float maxRange)
    {
        NPC? best = null;
        float bestDistSq = maxRange * maxRange;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!CanMirageTarget(npc))
                continue;

            float dSq = Vector2.DistanceSquared(origin, npc.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = npc;
            }
        }

        return best;
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (proj.type == ModContent.ProjectileType<DeadeyeBullet>())
            return;

        ProcessLmbHitOrKill(target, hit, damageDone);
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        ProcessLmbHitOrKill(target, hit, damageDone);
    }


    public override bool CanUseItem(Item item)
    {
        if (IsTaunting || tauntRecoveryTicks > 0)
            return false;

        return base.CanUseItem(item);
    }

    private void ProcessLmbHitOrKill(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (damageDone <= 0 || IsAiming || IsFiring)
            return;

        if (Player.HeldItem?.ModItem is not CustomFireGun { Deadeye: DeadeyeProfile cfg })
            return;

        bool isKill = target.life <= 0 || !target.active;
        if (!isKill && target.realLife >= 0 && target.realLife < Main.maxNPCs)
        {
            NPC head = Main.npc[target.realLife];
            isKill = head.life <= 0 || !head.active;
        }

        float gain = cfg.ChargePerLmbHit * (hit.Crit ? cfg.ChargeCritMultiplier : 1f);
        if (isKill)
            gain += cfg.ChargePerKill;

        AddDeadeyeCharge(gain, cfg, fromKill: isKill, showGauge: true);
    }

    public override void PostUpdateEquips()
    {
        if ((IsTaunting || tauntRecoveryTicks > 0) && activeProfile != null)
        {
            Player.statDefense *= activeProfile.TauntDefenseMultiplier;
            Player.endurance -= activeProfile.TauntEndurancePenalty;
        }
    }

    public void AddDeadeyeCharge(float amount, DeadeyeProfile? cfg = null, bool fromKill = false, bool showGauge = false)
    {
        if (amount <= 0f || IsDeadeyeLockedOut)
            return;

        float maxCharge = cfg?.MaxDeadeyeCharge ?? activeProfile?.MaxDeadeyeCharge ?? 100f;
        bool wasReady = DeadeyeCharge >= maxCharge;

        DeadeyeCharge = Math.Clamp(DeadeyeCharge + amount, 0f, maxCharge);

        if (showGauge)
        {
            // Держим шкалу на экране ~0.9 сек при попадании и ~1.75 сек при убийстве
            chargeBarHoldTicks = Math.Max(chargeBarHoldTicks, fromKill ? 105 : 55);
            ChargeBarFlash = fromKill ? 1f : Math.Max(ChargeBarFlash, 0.65f);
            if (fromKill)
                KillChargePulse = 1f;
        }
        else
        {
            ChargeBarFlash = Math.Min(1f, ChargeBarFlash + 0.25f);
        }

        if (!wasReady && DeadeyeCharge >= maxCharge)
        {
            ReadyArcProgress = 0.01f;
            ReadyArcSeed = (uint)Main.rand.Next();
            DeadeyeReadyBannerAlpha = 1f;
            ChargeBarFlash = 1f;
            ReadyShockwaveProgress = 0.01f;
            ReadyArcProgress = 0.01f;
            ReadyArcSeed = (uint)Main.rand.Next();
            chargeBarHoldTicks = Math.Max(chargeBarHoldTicks, 120);
            DeadeyeReadyBannerAlpha = 1f;
            ChargeBarFlash = 1f;
            ReadyShockwaveProgress = 0.01f;
            chargeBarHoldTicks = Math.Max(chargeBarHoldTicks, 120);

            if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MaxMana with { Volume = 0.85f, Pitch = 0.45f }, Player.Center);
                SoundEngine.PlaySound(SoundID.Unlock with { Volume = 0.7f, Pitch = 0.65f }, Player.Center);
            }
        }
    }

    private NPC? FindAlternativeTarget(int excludeNpcIndex)
    {
        List<int> queueCandidates = new();
        foreach (int idx in fireQueue)
        {
            if (idx != excludeNpcIndex && !queueCandidates.Contains(idx) && GetValidNpc(idx) != null)
                queueCandidates.Add(idx);
        }

        if (queueCandidates.Count > 0)
            return GetValidNpc(queueCandidates[shotsFiredInBarrage % queueCandidates.Count]);

        foreach (int idx in GetSortedScreenTargets())
        {
            if (idx != excludeNpcIndex)
                return Main.npc[idx];
        }

        return null;
    }

    public void DrawShadows(SpriteBatch sb, bool restorePlayerBatch = false)
    {
        if (activeShadows.Count == 0 || Main.dedServ)
         return;

        shadowDummy ??= new Player();
        shadowDummy.CopyVisuals(Player);
        shadowDummy.ResetEffects();
        shadowDummy.UpdateDyes();
        shadowDummy.dead = false;
        shadowDummy.active = true;
        shadowDummy.gravDir = Player.gravDir;
        shadowDummy.heldProj = -1;
        shadowDummy.itemAnimation = 6;
        shadowDummy.itemAnimationMax = 6;
        shadowDummy.itemTime = 6;

        Item? held = Player.HeldItem;
        Vector2 holdout = Vector2.Zero;
        if (held != null && !held.IsAir)
        {
            shadowDummy.inventory[0] = held;
            shadowDummy.selectedItem = 0;
            ItemLoader.HoldoutOffset(Player.gravDir, held.type, ref holdout);
        }

        sb.End();
        try
        {
            IsDrawingShadow = true;
            foreach (var s in activeShadows)
            {
                float progress = s.Life / (float)s.MaxLife;
                float fade = MathF.Pow(1f - progress, 1.35f) * s.BaseAlpha;
                if (fade <= 0.01f)
                    continue;

                CurrentShadowColor = Color.Lerp(s.StartColor, s.EndColor, progress) * fade;
                shadowDummy.position = s.Position;
                shadowDummy.velocity = Vector2.Zero;
                shadowDummy.direction = s.Direction;
                shadowDummy.itemRotation = s.ItemRotation;
                shadowDummy.bodyFrame = s.BodyFrame;
                shadowDummy.legFrame = s.LegFrame;

                float armRot = s.ItemRotation - MathHelper.PiOver2 * s.Direction;
                shadowDummy.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);

                Vector2 rotatedHoldout = new Vector2(holdout.X * s.Direction, holdout.Y * Player.gravDir)
                    .RotatedBy(s.ItemRotation);
                shadowDummy.itemLocation = shadowDummy.MountedCenter + rotatedHoldout;

                Main.PlayerRenderer.DrawPlayer(Main.Camera, shadowDummy, s.Position, 0f,
                    shadowDummy.fullRotationOrigin, shadow: 0.25f + progress * 0.5f);
            }
            // Отрисовка парных револьверов Regulators в руках у миражей
            if (held?.ModItem is CustomFireGun gun)
            {
                WeaponFireProfile fp = gun.FireProfile;
                Texture2D gunTex = fp.HandTexture is { IsLoaded: true }
                    ? fp.HandTexture.Value
                    : TextureAssets.Item[held.type].Value;

                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                    DepthStencilState.None, Main.Rasterizer, null,
                    Main.GameViewMatrix.TransformationMatrix);

                Vector2 grip = fp.HandGripOffset ?? fp.GripOffset ?? new Vector2(gunTex.Width * 0.5f, gunTex.Height * 0.5f);

                foreach (var s in activeShadows)
                {
                    float progress = s.Life / (float)s.MaxLife;
                    float fade = MathF.Pow(1f - progress, 1.35f) * s.BaseAlpha;
                    if (fade <= 0.01f)
                        continue;

                    Color gunCol = Color.Lerp(s.StartColor, s.EndColor, progress) * fade;
                    shadowDummy.position = s.Position;
                    shadowDummy.direction = s.Direction;
                    shadowDummy.bodyFrame = s.BodyFrame;

                    float armRot = s.ItemRotation - MathHelper.PiOver2 * s.Direction;
                    Vector2 frontHandPos = shadowDummy.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);

                    SpriteEffects fx = s.Direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
                    Vector2 origin = s.Direction < 0
                        ? new Vector2(gunTex.Width - grip.X, grip.Y)
                        : grip;

                    // Второй ствол в дальней руке для силуэта парных револьверов
                    Vector2 backOffset = new(-s.Direction * 4f, -2f);
                    sb.Draw(gunTex, frontHandPos + backOffset - Main.screenPosition, null,
                        gunCol * 0.65f, s.ItemRotation, origin, fp.Scale, fx, 0f);

                    // Основной ствол в передней руке
                    sb.Draw(gunTex, frontHandPos - Main.screenPosition, null,
                        gunCol, s.ItemRotation, origin, fp.Scale, fx, 0f);
                }

                sb.End();
            }
        }
        finally
        {
            IsDrawingShadow = false;
            if (restorePlayerBatch)
            {
                sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp,
                    DepthStencilState.None, Main.Rasterizer, null,
                    Main.GameViewMatrix.TransformationMatrix);
            }
            else
            {
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullCounterClockwise, null,
                    Main.GameViewMatrix.TransformationMatrix);
            }
        }
    }

    public void DrawWorldCosmetics(SpriteBatch sb, WeaponFireProfile? fp)
    {
        if (fp == null)
            return;

        if (fp.ShellTexture is { IsLoaded: true } shellTex)
        {
            Texture2D tex = shellTex.Value;
            Vector2 origin = tex.Size() * 0.5f;
            foreach (var s in activeShells)
            {
                float alpha = MathHelper.Clamp(1f - s.Life / (float)s.MaxLife, 0f, 1f);
                Color light = Lighting.GetColor((int)(s.Position.X / 16f), (int)(s.Position.Y / 16f));
                sb.Draw(tex, s.Position - Main.screenPosition, null, light * alpha,
                    s.Rotation, origin, s.Scale, SpriteEffects.None, 0f);
            }
        }

        if (fp.FlashTexture is { IsLoaded: true } flashTex)
        {
            Texture2D tex = flashTex.Value;
            Vector2 origin = new(0f, tex.Height * 0.5f);
            foreach (var f in activeFlashes)
            {
                float alpha = 1f - f.Life / (float)f.MaxLife;
                sb.Draw(tex, f.Position - Main.screenPosition, null,
                    new Color(255, 225, 160) * alpha, f.Rotation, origin, f.Scale, SpriteEffects.None, 0f);
            }
        }
    }

    private List<int> GetSortedScreenTargets()
    {
        Rectangle screenRect = new((int)Main.screenPosition.X - 40, (int)Main.screenPosition.Y - 40,
            Main.screenWidth + 80, Main.screenHeight + 80);

        List<int> list = new();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.life > 0 && npc.CanBeChasedBy() && !npc.dontTakeDamage && screenRect.Intersects(npc.Hitbox))
                list.Add(i);
        }

        list.Sort((a, b) =>
            Vector2.DistanceSquared(Player.Center, Main.npc[a].Center)
                .CompareTo(Vector2.DistanceSquared(Player.Center, Main.npc[b].Center)));

        return list;
    }

    private bool IsTargetStillEligible(int npcIndex, int perShotDamage, int marksPerPass)
    {
        if (npcIndex < 0 || npcIndex >= Main.maxNPCs)
            return false;

        NPC npc = Main.npc[npcIndex];
        if (!npc.active || !npc.CanBeChasedBy() || npc.dontTakeDamage || currentPassCount >= marksPerPass)
            return false;

        return !HasLethalMarks(npc, perShotDamage);
    }

    private bool HasLethalMarks(NPC npc, int perShotDamage)
    {
        DeadeyeProfile? cfg = activeProfile ?? (Player.HeldItem?.ModItem as CustomFireGun)?.Deadeye;
        float buffer = Math.Max(1f, cfg?.LethalDamageBuffer ?? 1.15f);

        // 1. Родное пробивание пушки + все бонусы от экипировки и баффов игрока
        int totalArmorPen = Player.HeldItem is { IsAir: false } item
            ? Player.GetWeaponArmorPenetration(item)
            : 0;

        // 2. Бонус пробивания от успешного Skill Check
        if (IsOvercharged && cfg != null)
            totalArmorPen += cfg.OverchargeArmorPen;

        // 3. Снижаем броню цели и считаем урон с учётом сложности мира
        int effectiveDefense = Math.Max(0, npc.defense - totalArmorPen);
        float defenseFactor = Main.masterMode ? 1f : (Main.expertMode ? 0.75f : 0.5f);
        long effectiveDamage = Math.Max(1, (long)(perShotDamage - effectiveDefense * defenseFactor));

        // 4. Многосегментные / червеобразные враги
        if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs && Main.npc[npc.realLife].active)
        {
            int headIdx = npc.realLife;
            long totalWormMarks = 0;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (Main.npc[i].active && (i == headIdx || Main.npc[i].realLife == headIdx))
                    totalWormMarks += plannedMarks[i];
            }

            long requiredWormDamage = (long)Math.Ceiling(Main.npc[headIdx].life * buffer);
            return totalWormMarks * effectiveDamage >= requiredWormDamage;
        }

        // 5. Одиночные враги и боссы
        long requiredDamage = (long)Math.Ceiling(npc.life * buffer);
        return plannedMarks[npc.whoAmI] * effectiveDamage >= requiredDamage;
    }

  

    private bool AreAllScreenTargetsDead(int perShotDamage)
    {
        List<int> candidates = GetSortedScreenTargets();
        if (candidates.Count == 0)
            return false;

        foreach (int idx in candidates)
        {
            if (!HasLethalMarks(Main.npc[idx], perShotDamage))
                return false;
        }

        return true;
    }

    private int PickNextTarget(List<int> sortedCandidates, int perShotDamage)
    {
        foreach (int idx in sortedCandidates)
        {
            if (!visitedInPass[idx] && !HasLethalMarks(Main.npc[idx], perShotDamage))
                return idx;
        }

        firstSweepDone = true;
        Array.Clear(visitedInPass);
        foreach (int idx in sortedCandidates)
        {
            if (!HasLethalMarks(Main.npc[idx], perShotDamage))
                return idx;
        }

        // Если всем живым врагам на экране уже хватает меток для смерти — больше не копим
        return -1;
    }

    private static bool IsValidTarget(NPC? npc)
    {
        return npc != null
            && npc.active
            && npc.life > 0
            && !npc.friendly
            && !npc.dontTakeDamage
            && npc.CanBeChasedBy();
    }
    private static bool IsNpcAlive(int idx)
    {
        return idx >= 0
            && idx < Main.maxNPCs
            && Main.npc[idx].active
            && Main.npc[idx].life > 0
            && !Main.npc[idx].friendly
            && !Main.npc[idx].dontTakeDamage
            && Main.npc[idx].CanBeChasedBy();
    }
    private void PurgeDeadAimMarks()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if ((plannedMarks[i] > 0 || visualMarks[i] > 0 || volleyMarkedNpcs[i]) && !IsNpcAlive(i))
            {
                TotalMarks = Math.Max(0, TotalMarks - plannedMarks[i]);
                plannedMarks[i] = 0;
                visualMarks[i] = 0;
                volleyMarkedNpcs[i] = false;
                lethalNotified[i] = false;
                visitedInPass[i] = false;
            }
        }

        if (!IsNpcAlive(currentTarget))
        {
            currentTarget = -1;
            currentPassCount = 0;
        }

        if (!IsNpcAlive(cameraTarget))
            cameraTarget = -1;
    }

    private static NPC? GetValidNpc(int index)
    {
        if (!Main.npc.IndexInRange(index))
            return null;

        NPC npc = Main.npc[index];
        return IsValidTarget(npc) ? npc : null;
    }

    private NPC? FindNearestScreenNpc()
    {
        List<int> list = GetSortedScreenTargets();
        return list.Count > 0 ? Main.npc[list[0]] : null;
    }

    public override void PostItemCheck()
    {
        if (IsAiming)
        {
            Player.ChangeDir(aimPlayerDir);
            Player.itemRotation = aimItemRotation;
            Player.itemTime = 2;
            Player.itemAnimation = 2;
        }
        else if (gunSpinTicks > 0)
        {
            Player.ChangeDir(gunSpinDir);
            float spinRot = GetCurrentSpinRotation();
            Player.itemRotation = spinRot;
            Player.itemTime = 2;
            Player.itemAnimation = 2;

            float frontHandAngle = -0.30f * gunSpinDir;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters,
                frontHandAngle - MathHelper.PiOver2 * gunSpinDir);
        }
    }

    private float GetCurrentSpinRotation()
    {
        float p = 1f - gunSpinTicks / (float)Math.Max(1, gunSpinMaxTicks);
        float easeOut = 1f - MathF.Pow(1f - p, 3f);
        return MathHelper.WrapAngle(gunSpinStartRot + gunSpinDir * MathHelper.TwoPi * 2f * easeOut);
    }

    private void CancelAll()
    {
        IsAiming = false;
        IsFiring = false;
        aimTicks = 0;
        intervalCounter = 0;
        TotalMarks = 0;
        currentTarget = -1;
        activeFiringTarget = -1;
        cameraTarget = -1;
        currentPassCount = 0;
        firstSweepDone = false;
        maxChargeNotified = false;
        windupTicks = 0;
        shotsFiredInBarrage = 0;
        IsGambling = false;
        GambleNeedleInZone = false;
        fireQueue.Clear();
        Array.Clear(visualMarks);
        Array.Clear(plannedMarks);
        Array.Clear(markPopTimers);
        Array.Clear(reticleStartOffsets);
        Array.Clear(reticleLockTimers);
        Array.Clear(visitedInPass);
        Array.Clear(lethalNotified);
        Array.Clear(lethalCrossTimers);
        if (savedMusicVolume.HasValue)
        {
            Main.musicVolume = savedMusicVolume.Value;
            savedMusicVolume = null;
            currentDuckFactor = 1f;
        }
    }


    public override void OnEnterWorld()
        {
            if (savedMusicVolume.HasValue)
            {
                Main.musicVolume = savedMusicVolume.Value;
                savedMusicVolume = null;
                currentDuckFactor = 1f;
            }
        }

    public override void PlayerDisconnect()
    {
        if (savedMusicVolume.HasValue)
        {
            Main.musicVolume = savedMusicVolume.Value;
            savedMusicVolume = null;
            currentDuckFactor = 1f;
        }
    }
}

  public sealed class DeadeyeShadowDrawLayer : PlayerDrawLayer
    {
        public override Position GetDefaultPosition() => PlayerDrawLayers.BeforeFirstVanillaLayer;

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
            !DeadeyePlayer.IsDrawingShadow && drawInfo.shadow == 0f;

        protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            if (drawInfo.drawPlayer.TryGetModPlayer(out DeadeyePlayer dp))
                dp.DrawShadows(Main.spriteBatch, restorePlayerBatch: true);
        }
    }

    public sealed class DeadeyeKeybindSystem : ModSystem
    {
        public static ModKeybind? TauntSpinKey { get; private set; }

        public override void Load()
        {
            TauntSpinKey = KeybindLoader.RegisterKeybind(Mod, "Deadeye Gun Spin (Taunt)", "F");
        }

        public override void Unload()
        {
            TauntSpinKey = null;
        }
    }


public sealed class DeadeyeHitStopSystem : ModSystem
{
    public override void PostUpdateNPCs()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || !Main.LocalPlayer.TryGetModPlayer(out DeadeyePlayer dp) || !dp.IsInHitStop)
            return;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.realLife < 0)
            {
                npc.position -= npc.velocity;
                npc.frameCounter = 0;
            }
        }
    }

   

    public override void PostUpdateProjectiles()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || !Main.LocalPlayer.TryGetModPlayer(out DeadeyePlayer dp) || !dp.IsInHitStop)
            return;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active)
            {
                p.position -= p.velocity;
                p.timeLeft++;
            }
        }
    }

    public override void PostUpdateDusts()
    {
        if (Main.dedServ || !Main.LocalPlayer.TryGetModPlayer(out DeadeyePlayer dp) || !dp.IsInHitStop)
            return;

        for (int i = 0; i < Main.maxDust; i++)
        {
            Dust d = Main.dust[i];
            if (d.active)
                d.position -= d.velocity;
        }
    }

    public override void PostUpdateGores()
    {
        if (Main.dedServ || !Main.LocalPlayer.TryGetModPlayer(out DeadeyePlayer dp) || !dp.IsInHitStop)
            return;

        for (int i = 0; i < Main.maxGore; i++)
        {
            Gore g = Main.gore[i];
            if (g.active)
            {
                g.position -= g.velocity;
                g.rotation -= g.velocity.X * 0.05f;
            }
        }
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix Transform)
    {
        if (Main.dedServ || !Main.LocalPlayer.TryGetModPlayer(out DeadeyePlayer dp) || !dp.IsInHitStop)
            return;

        float punch = MathF.Sin(dp.HitStopProgress * MathHelper.PiOver2);
        Transform.Zoom *= 1f + 0.08f * punch;
    }
}
internal enum HelluviaMessageType : byte
{
    DeadeyeDamageDealt = 1
}

internal static class DeadeyeNetHandler
{
    /// Вызывается в OnHitNPC: в сингле обновляет счётчик напрямую,
    /// на сервере — отправляет пакет клиенту-владельцу снаряда.
    public static void SyncDamageToOwner(int playerIndex, int damageDone)
    {
        if (damageDone <= 0 || !Main.player.IndexInRange(playerIndex))
            return;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Player owner = Main.player[playerIndex];
            if (owner.active && owner.TryGetModPlayer(out DeadeyePlayer dp))
                dp.RecordDeadeyeDamage(damageDone);
            return;
        }

        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket packet = ModContent.GetInstance<helluvia01>().GetPacket();
            packet.Write((byte)HelluviaMessageType.DeadeyeDamageDealt);
            packet.Write(damageDone);
            packet.Send(toClient: playerIndex);
        }
    }

    /// <summary>
    /// Вызывается внутри Mod.HandlePacket(BinaryReader reader, int whoAmI)
    /// </summary>
    public static bool HandlePacket(BinaryReader reader)
    {
        HelluviaMessageType msgType = (HelluviaMessageType)reader.ReadByte();
        if (msgType != HelluviaMessageType.DeadeyeDamageDealt)
            return false;

        int damageDone = reader.ReadInt32();
        if (Main.netMode == NetmodeID.MultiplayerClient &&
            Main.LocalPlayer is { active: true } player &&
            player.TryGetModPlayer(out DeadeyePlayer dp))
        {
            dp.RecordDeadeyeDamage(damageDone);
        }

        return true;
    }
}