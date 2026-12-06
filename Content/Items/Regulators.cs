#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles;
using System.Collections.Generic;
using helluvia01.Content.UI;
using Terraria.DataStructures;
using System.Linq;

namespace helluvia01.Content.Items
{
    public sealed class Regulators : CustomFireGun, ICustomFireWeapon, ICustomTooltipItem
    {
        public override string Texture => "helluvia01/Content/Items/Regulators";

        public const float WeaponScale = 0.19f;
        public static readonly Vector2 GripPixel = new(21, 88);
        public static readonly Vector2 MuzzleFromGrip = new(232, -55);
        public static readonly Vector2 EjectionFromGrip = new(34, -50);
        public const int Damage = 68;
        public const float Knockback = 6.5f;

        public static WeaponFireProfile Profile { get; private set; } = null!;
        public new string LocalizationCategory => "Items.Weapons.Ranged";

        public override WeaponFireProfile FireProfile => Profile;
        
        

        public override DeadeyeProfile? Deadeye { get; } = new(
        // Наведение
        MaxTotalMarks: 200,
        MarksPerPass: 5,
        SweepFirstPass: true,
        FirstPassMarks: 1,
        InitialIntervalTicks: 3,      // Плавный, но бодрый старт (раз в 3 тика)
        MidIntervalTicks: 2,          // Средняя передача (раз в 2 тика)
        FastIntervalTicks: 1,         // Пиковая скорость в конце (каждый тик)
        MidIntervalThreshold: 15,     // Переход на 2-ю скорость после 15 меток
        FastIntervalThreshold: 45,    // Пиковый разгон после 45 меток
        MidMarksPerStep: 1,           // На средней скорости — по 1 метке за шаг
        FastMarksPerStep: 2,          // На пике — по 2 метки за шаг для сочного финала
        ReticleLockOnTicks: 13,
        ReticleOffsetMin: 85f,
        ReticleOffsetMax: 135f,
        ImpactFlashAlpha: 0f,
        GunAimLerpSpeed: 1.32f,          // Скорость разворота пистолетов к новой цели при наводке
        GunMarkKickAngle: 0.19f,

       // Движение и камера при прицеливании и стрельбе
        SpeedRampTicks: 32,
        MaxMoveSpeedMultiplier: 1.5f,
        AimCameraLookAhead: 0.38f,
        FiringCameraLookAhead: 0.25f,
        MaxCameraPanDistance: 250f,
        CameraPanLerpSpeed: 0.35f,      // Было 0.14f — теперь резкий, быстрый рывок к новой цели
        CameraReturnLerpSpeed: 0.22f,   // Было 0.10f — быстрый возврат к игроку
        VignetteMaxAlpha: 0.75f,

        // Расстрел после отпускания ПКМ
        WindupTicks: 3,
        FastCadenceThreshold: 45,
        BulletSpeed: 25f,
        FanAngleMin: 0.22f,
        FanAngleMax: 0.42f,
        CurveStrengthMin: 0.55f,
        CurveStrengthMax: 0.95f,
        FiringShakeStrength: 3.2f,
        FinalShotShakeStrength: 8.0f,

        // Золотисто-янтарный густой шлейф теней
        EnableShadows: true,
        ShadowSpawnEveryShots: 1,
        MaxActiveShadows: 10,
        ShadowLifetimeTicks: 16,
        ShadowBaseAlpha: 0.72f,
        ShadowOffsetMin: 14f,
        ShadowOffsetMax: 42f,
        ShadowVerticalSpread: 18f,
        ShadowOppositeSpread: 0.45f,
        ShadowSpawnMuzzleFlash: true,
        ShadowStartColor: new Color(255, 200, 65),
        ShadowEndColor: new Color(230, 95, 20),

        EnableMaxChargeBanner: true,
        MaxChargeBannerText: "KILL THEM ALL",
        MaxChargeBannerScale: 0.56f,
        MaxChargeBannerJitter: 2.8f

        
    );
        public bool IsMirageShot { get; private set; }

        public override void SetStaticDefaults()
        {
            Profile = new WeaponFireProfile
            {
                Identity = "helluvia01.Regulators",
                AutoReuse = false,
                AmmoType = AmmoID.Bullet,
                AmmoSaveChance = 20,
                OverrideProjectileType = ModContent.ProjectileType<RegulatorBullet>(),
                ProjectileType = ProjectileID.BulletHighVelocity,
                PelletCount = 2,
                PelletSpreadY = 6f,
                SpreadDegrees = 1.2f,
                PelletSpeed = 48f,
                
                

                // Геометрия
                GripOffset = GripPixel,
                MuzzleOffset = MuzzleFromGrip,
                EjectionOffset = EjectionFromGrip,
                Scale = WeaponScale,
                AlwaysDrawInHand = true,
                DualWieldInHand = true,
                IdleHoldAngle = 0.44f,
                HandTexture = Main.dedServ ? null : ModContent.Request<Texture2D>("helluvia01/Content/Items/Regulators_Single"),
                GlowTexture = Main.dedServ ? null : ModContent.Request<Texture2D>("helluvia01/Content/Items/Regulators_glow"),
                HandGripOffset = new(31, 112), // <-- Подставь точные X и Y рукояти в Regulators_Single.png

                // Тяжёлая отдача
                RecoilReturnTicks = 24,
                RecoilKickPixels = 9.5f,
                RecoilLiftPixels = 4.5f,
                RecoilKickAngle = 0.34f,

                // Камера и звук
                ScreenShakeStrength = 0.65f,
                ScreenShakeSpeed = 0.35f,
                ScreenShakeFrames = 22,
                FireSound = Main.dedServ ? null : SoundID.Item41,
                ReadySound = Main.dedServ ? null : SoundID.Unlock,

                // Частицы
                ShellTexture = Main.dedServ ? null : ModContent.Request<Texture2D>("helluvia01/Content/Particles/LowCalBulletShell"),
                ShellScale = 0.46f,

                SmokeTexture = Main.dedServ ? null : ModContent.Request<Texture2D>("helluvia01/Content/Particles/ShotgunSmoke"),
                SmokeForwardOffset = 22f,
                SmokeScale = 0.95f,

                FlashTexture = Main.dedServ ? null : ModContent.Request<Texture2D>("helluvia01/Content/Particles/gunflash"),
                FlashLightColor = new Vector3(1.0f, 0.72f, 0.22f),
                FlashCount = 2,
                FlashSpreadY = 10f,
                FlashScale = 1.15f,

                // Индивидуальные размеры эффектов вспышки для Regulators
                FlashStretchX = 2.8f,
                FlashStretchY = 1.05f,
                FlashCoreScale = 0.85f,
                FlashIntensity = 1.4f,
                FlashLifeTicks = 7,

                EnableMuzzleFlare = true,
                FlareCrossLength = 56f,
                FlareForwardLength = 74f,
                FlareThickness = 5.5f,

                EnableMuzzleShockwave = true,
                ShockwaveStartRadius = 15f,
                ShockwaveExpandRadius = 42f,
                ShockwaveAspectX = 0.36f,
                ShockwaveTravelDistance = 32f,
                ShockwaveThickness = 3.8f,
                ShockwaveLifeTicks = 8,

                // Пробивные искры из спины врага
                EnableImpactSparks = true,
                ImpactSparkColor = new Color(255, 190, 60),
                ImpactSparkCount = 10,
                ImpactSparkSpread = 0.36f,
                ImpactSparkSpeedMin = 10f,
                ImpactSparkSpeedMax = 22f,
                ImpactSparkBaseLength = 9f,
                ImpactSparkVelocityLengthScale = 2.7f,
                ImpactSparkThickness = 3.4f,
                ImpactExitFlashLength = 48f,

                // Золотисто-багровый тултип
                Tooltip = new(
                    PrimaryColor: new Color(235, 165, 55),
                    DarkColor: new Color(110, 35, 18),
                    HighlightColor: new Color(255, 235, 140),
                    AuraColor: new Color(225, 110, 35),
                    OutlineColor: new Color(24, 8, 4),
                    WaveSpeed: 4.5f,
                    BobAmplitude: 0.7f,
                    EmberCount: 6,
                    ShowDivider: true,
                    DividerWidth: 480f,
                    AbilityMarker: "❖"
                )
                
            };
        }

        public override void SetDefaults()
        {
            Item.width = 292;
            Item.height = 161;
            Item.scale = WeaponScale;
            Item.damage = Damage;
            Item.DamageType = DamageClass.Ranged;
            Item.knockBack = Knockback;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.useTime = Item.useAnimation = 24;
            Item.autoReuse = false;
            Item.noMelee = true;
            Item.shoot = ProjectileID.BulletHighVelocity;
            Item.shootSpeed = 24f;
            Item.useAmmo = AmmoID.Bullet;
            Item.crit = 16;
            Item.rare = ItemRarityID.LightRed;
            Item.value = Item.buyPrice(gold: 5);
        }
       



        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            string tauntKey = DeadeyeKeybindSystem.TauntSpinKey?.GetAssignedKeys().FirstOrDefault() ?? "F";
            Color bodyColor = new(232, 224, 208);
            Color headerColor = new(255, 210, 85);
            Color riskColor = new(255, 135, 65);
            Color flavorColor = new(185, 145, 95);

            var customLines = new List<TooltipLine>
            {
                new(Mod, "RegulatorsPrimary",
                    "Ведёт огонь дуплетом рикошетирующих пуль; каждый [c/FFD750:3-й залп] и [c/FFD750:промахи] призывают теневого двойника для добивания")
                {
                    OverrideColor = bodyColor
                },
                new(Mod, "RegulatorsTaunt",
                    $"Удерживайте [c/FFD750:{tauntKey}], чтобы раскрутить револьверы, ускоряясь и накапливая заряд вблизи врагов ценой снижения защиты")
                {
                    OverrideColor = bodyColor
                },
                new(Mod, "DeadeyeHeader",
                    "◈ Ультимативная способность — [c/FFD750:DEADEYE]")
                {
                    OverrideColor = headerColor
                },
                new(Mod, "DeadeyeAim",
                    "При [c/FFD750:100% заряда] удерживайте [c/FFD750:ПКМ] для фокусировки и наложения меток ([c/FF3747:DEAD] — летальный порог)")
                {
                    OverrideColor = bodyColor
                },
                new(Mod, "DeadeyeBarrage",
                    "Отпустите [c/FFD750:ПКМ], чтобы обрушить шквал самонаводящихся пуль с миражами; отпуск в световой зоне активирует [c/78F0FF:DEATH SENTENCE]")
                {
                    OverrideColor = bodyColor
                },
                new(Mod, "DeadeyeGamble",
                    "◈ [c/FF8C3B:ВА-БАНК]: нажатие [c/FFD750:ПКМ] без заряда запускает быструю проверку реакции — успех мгновенно накладывает [c/FFD750:150 меток], провал заклинивает стволы и отключает миражей на [c/FF3747:60 сек]")
                {
                    OverrideColor = riskColor
                },
                new(Mod, "RegulatorsFlavor",
                    "«NO SURVIVORS»")
                {
                    OverrideColor = flavorColor
                }
            };

            int insertIndex = tooltips.FindLastIndex(line =>
                line.Mod == "Terraria" && (line.Name.StartsWith("Tooltip") || line.Name == "Knockback" || line.Name == "CritChance"));

            if (insertIndex != -1)
                tooltips.InsertRange(insertIndex + 1, customLines);
            else
                tooltips.AddRange(customLines);
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.DirtBlock, 10)
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }
}