using System;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;

namespace helluvia01.Content.Mechanics
{
    public interface ICustomFireWeapon
    {
        WeaponFireProfile FireProfile { get; }

        
    }

    public class WeaponFireProfile
    {
        public string Identity { get; init; }
        public TooltipProfile? Tooltip { get; init; }

        // Режим огня и боеприпасы
        public bool AutoReuse { get; init; } = false;
        public int AmmoType { get; init; } = AmmoID.None;
        public int AmmoSaveChance { get; init; } = 0; // Например, 50 для 50% экономии
        public int OverrideProjectileType { get; init; } = 0; // Если > 0, заменяет ЛЮБОЙ снаряд от патронов на указанный
        // Баллистика
        public int ProjectileType { get; init; }
        public int PelletCount { get; init; } = 1;
        public float PelletSpreadY { get; init; } = 0f; // Смещение каждой дробинки/пули поперек ствола (для двустволок и парных ПП)
        public float SpreadDegrees { get; init; } = 0f;
        public float PelletSpeed { get; init; } = 12f;
        public int? CooldownTicks { get; init; } = null;

        // Геометрия и хват
        public Vector2? GripOffset { get; init; } = null;
        public Vector2 MuzzleOffset { get; init; }
        public Vector2? EjectionOffset { get; init; }
        public float Scale { get; init; } = 1f;

        // Анимация отдачи в руках
        public int RecoilReturnTicks { get; init; } = 10;
        public float RecoilKickPixels { get; init; } = 4.2f;
        public float RecoilLiftPixels { get; init; } = 1.6f;
        public float RecoilKickAngle { get; init; } = 0.19f;

        // Звуки и камера
        public SoundStyle? FireSound { get; init; }
        public SoundStyle? ReadySound { get; init; }
        public float ScreenShakeStrength { get; init; } = 1.7f;
        public float ScreenShakeSpeed { get; init; } = 1f;
        public int ScreenShakeFrames { get; init; } = 15;

        // Визуал
        public Asset<Texture2D> FlashTexture { get; init; }
        public int FlashCount { get; init; } = 1;       // Сколько вспышек за выстрел (2 для парных ПП)
        public float FlashSpreadY { get; init; } = 0f;  // Разброс вспышек поперек ствола в пикселях
        public float FlashScale { get; init; } = 1f;    // Масштаб вспышки

        // Основной форс пламени (SpawnFlash)
        public float FlashStretchX { get; init; } = 2.55f;      // Начальное вытягивание пламени вперёд
        public float FlashStretchY { get; init; } = 0.95f;      // Начальная ширина пламени
        public float FlashCoreScale { get; init; } = 0.80f;     // Размер внутреннего белого ядра
        public float FlashIntensity { get; init; } = 1.35f;     // Яркость Additive-пересвета
        public int FlashLifeTicks { get; init; } = 7;           // Длительность жизни вспышки (в тиках)

        // Звёздный / анаморфный блик (Lens Flare)
        public bool EnableMuzzleFlare { get; init; } = true;    // Вкл/выкл лучей блика
        public float FlareCrossLength { get; init; } = 52f;     // Длина поперечной световой иглы (px)
        public float FlareForwardLength { get; init; } = 68f;   // Длина продольного луча вперёд (px)
        public float FlareThickness { get; init; } = 5.5f;      // Толщина лучей блика (px)

        // Кольцо ударной волны (Shockwave Ring)
        public bool EnableMuzzleShockwave { get; init; } = true;// Вкл/выкл кольца
        public float ShockwaveStartRadius { get; init; } = 14f; // Стартовый радиус кольца (px)
        public float ShockwaveExpandRadius { get; init; } = 38f;// Насколько кольцо расширяется (px)
        public float ShockwaveAspectX { get; init; } = 0.38f;   // Сжатие овала в перспективе (0.2 — узкий, 1.0 — круг)
        public float ShockwaveTravelDistance { get; init; } = 30f;// Сдвиг кольца вперёд от дула (px)
        public float ShockwaveThickness { get; init; } = 3.6f;  // Толщина линии кольца (px)
        public int ShockwaveLifeTicks { get; init; } = 8;       // Время жизни кольца и блика (в тиках)

        // Искры при пробитии врага (Exit Sparks)
        public bool EnableImpactSparks { get; init; } = true;               // Вкл/выкл пробивных искр
        public Color? ImpactSparkColor { get; init; } = null;               // Базовый цвет искр (null = золотисто-оранжевый)
        public int ImpactSparkCount { get; init; } = 9;                     // Количество игл при попадании
        public float ImpactExitOffset { get; init; } = 14f;                 // Сдвиг точки выхода искр вперёд (на спину врага)
        public float ImpactSparkSpread { get; init; } = 0.38f;              // Угол конуса разлёта (в радианах)
        public float ImpactSparkSpeedMin { get; init; } = 9.5f;             // Мин. скорость вылета искры
        public float ImpactSparkSpeedMax { get; init; } = 21f;              // Макс. скорость вылета искры
        public int ImpactSparkLifeMin { get; init; } = 9;                   // Мин. время жизни искры (в тиках)
        public int ImpactSparkLifeMax { get; init; } = 15;                  // Макс. время жизни искры (в тиках)
        public float ImpactSparkDrag { get; init; } = 0.91f;                // Сохранение скорости за тик (0.85 — быстро гаснут, 0.94 — летят далеко)
        public float ImpactSparkGravity { get; init; } = 0.10f;             // Гравитация искр

        // Геометрия и яркость самих игл
        public float ImpactSparkBaseLength { get; init; } = 8f;             // Базовая длина иглы (px)
        public float ImpactSparkVelocityLengthScale { get; init; } = 2.55f; // Растяжение иглы от её скорости
        public float ImpactSparkThickness { get; init; } = 3.2f;            // Толщина цветного стержня искры (px)
        public float ImpactSparkCoreScale { get; init; } = 0.82f;           // Размер белой раскалённой сердцевины
        public float ImpactSparkGlowScale { get; init; } = 2.1f;            // Ширина внешнего светового ореола

        // Выходной росчерк в точке пробития
        public float ImpactExitFlashLength { get; init; } = 45f;            // Длина пробивного луча из спины (px)
        public float ImpactExitFlashThickness { get; init; } = 4.2f;        // Толщина пробивного луча (px)
        public float ImpactExitFlashCrossLength { get; init; } = 11f;       // Ширина поперечного блика пробития (px)
        public Asset<Texture2D> ShellTexture { get; init; }
        public float ShellScale { get; init; } = 0.85f;
        public Asset<Texture2D> SmokeTexture { get; init; }
        public float SmokeForwardOffset { get; init; } = 0f;
        public int SmokeCount { get; init; } = 4;
        public float SmokeScale { get; init; } = 0.22f;
        public int SmokeLifeMin { get; init; } = 17; // Минимальное время жизни дыма в тиках (меньше = быстрее развеивается)
        public int SmokeLifeMax { get; init; } = 28;
        // Удержание оружия в руках в покое (Idle / Walk)
        public bool AlwaysDrawInHand { get; init; } = false;      // Отрисовывать оружие в руках даже без выстрела
        public Asset<Texture2D>? HandTexture { get; init; } = null;      // Отдельный спрайт ствола для рук (если иконка предмета двойная)
        public Vector2? HandGripOffset { get; init; } = null;            // Рукоять для HandTexture (если null — берётся GripOffset)
        public bool DualWieldInHand { get; init; } = false;       // Отрисовывать второй ствол в дальней руке
        public float IdleHoldAngle { get; init; } = 0.44f;        // Угол наклона ствола в покое (в радианах)
        public Vector2 IdleHandOffset { get; init; } = Vector2.Zero; // Тонкая подстройка позиции рукояти в кисти
        public Asset<Texture2D>? GlowTexture { get; init; } = null;  // Glowmask-текстура (светится в покое и бою)


        public Vector3 FlashLightColor { get; init; } = new(0.92f, 0.46f, 0.12f);
        public Color SparkColor { get; init; } = new(255, 165, 54, 0);

        

        // Хук для кастомных эффектов при выстреле (например, спавн WhiteCrossProjectile или второй пули со смещением)
        public Action<Player, IEntitySource, Vector2, Vector2, int, int, float> OnCustomShoot { get; init; }

        public Vector2 GetWorldPoint(Player player, Vector2 aim, Vector2 offsetPixels)
        {
            int facing = aim.X == 0f ? player.direction : Math.Sign(aim.X);
            Vector2 normal = new(-aim.Y, aim.X);
            Vector2 offset = aim * offsetPixels.X + normal * (offsetPixels.Y * facing * player.gravDir);
            return player.RotatedRelativePoint(player.MountedCenter) + offset * Scale;
        }
        
    }
}