using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;

namespace helluvia01.Content.Items;

public sealed class CrimsonAvenger : CustomMeleeWeapon
{
    private const string Art = "helluvia01/Content/Assets/CrimsonAvenger/";

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = Art + "CrimsonAvenger",
        ItemSize = new(140, 104), // Подставь размер PNG самого топора
        Rarity = ItemRarityID.Red,
        Value = Terraria.Item.sellPrice(gold: 20),
        Damage = 180,
        Crit = 8,
        Knockback = 7.5f,
        UseTicks = 32,
        AutoReuse = true,

        // Подгони Grip (пиксель рукояти на PNG) и Length (длина от рукояти до лезвия) под свой спрайт
        // Навершие в левом верхнем углу (24, 22), лезвие в правом нижнем -> положительный TipAngle
       Grip = new(40, 70),
        TipAngle = 0.58f,
        Length = 114f,
        Scale = 1.1f,

        Arcs = new BladeArc[]
        {
            // Широкий тёмно-бордовый фоновый шлейф с небольшим отставанием
            new(
                Texture: "helluvia01/Content/Assets/Sakura/SlashBack",
                Top: new(48, 7), Bottom: new(57, 107), Depth: 122,
                Lag: 0.055f, Radius: 1.38f, Opacity: 0.55f,
                Tint: new Color(95, 10, 22), Emission: false
            ),
            // Средний насыщенный багровый слой
            new(
                Texture: "helluvia01/Content/Assets/Sakura/SlashMid",
                Top: new(26, 4), Bottom: new(36, 107), Depth: 120,
                Lag: 0.028f, Radius: 1.20f, Opacity: 0.78f,
                Tint: new Color(210, 22, 42), Emission: true
            ),
            // Передняя острая ало-белая режущая кромка прямо по контуру лезвия
            new(
                Texture: "helluvia01/Content/Assets/Sakura/SlashMain",
                Top: new(93, 3), Bottom: new(8, 108), Depth: 137,
                Lag: 0f, Radius: 1.04f, Opacity: 0.95f,
                Tint: new Color(255, 185, 195, 220), Emission: true
            )
        },

        SwingDust = new(
            PrimaryDustType: DustID.CrimsonTorch,
            SecondaryDustType: DustID.SomethingRed,
            CountPerTick: 3,
            Scale: 1.3f,
            TangentialSpeed: 4.2f
        ),

        LaunchEffect = new(
            FlashOpacity: 0.15f,
            TipSparkOpacity: 0.95f,
            PunchStrength: 3.4f,
            PunchFrames: 10,
            FlashScale: 4.25f,
            TipSparkScale: 3.4f,                     // Возвращает прошлую искру на кончике самого топора
            FlashTexture: null,      // Своя текстура креста (или null, чтобы взять ChargeTexture)
            FlashDuration: 18,
            FlashDarkColor: new Color(35, 3, 8),
            FlashColor: new Color(195, 14, 34),
            FlashCoreColor: new Color(255, 145, 160),
            DustType: DustID.CrimsonTorch,
            DustCount: 16,
            DustSpeed: 6.5f,
            DustScale: 1.45f
        ),

        Particles = new(
            Texture: Art + "Star",
            SmallPetal: Art + "Star",
            LargePetal: Art + "Star",
            Tint: new Color(235, 30, 50),
            Scale: 1.15f,
            SwingCount: 46,        // Плотность искр вдоль дуги при взмахе
            AuraCount: 28,
            AuraRadius: 30f,
            LaunchCount: 18,       // Выброс частиц в момент запуска BladeCrescent
            DefeatCount: 45,
            CriticalBurst: 14,
            HitSparks: 4,
            CriticalSparks: 7
        ),
  
        Aura = BladeParticles.Aura,
        Hit = p => BladeParticles.Hit(p, false),
        Critical = p => BladeParticles.Hit(p, true),
        Defeat = BladeParticles.Cyclone,
        CriticalInterval = 6,
        BroadcastHits = true,

        // На каждом ударе задан ActionTime — в этот момент вылетает прожектайл из Crescent
        Combo = new MeleeStroke[]
        {
            new(Ready: -1.2f, Drawn: -1.85f, Follow: 1.35f, Rest: 1.05f, WindupEnd: .28f, CutEnd: .66f, ActionTime: .46f),
            new(Ready: 1.05f, Drawn: 1.55f, Follow: -1.45f, Rest: -1.15f, WindupEnd: .28f, CutEnd: .64f, ActionTime: .45f),
            new(Ready: -1.15f, Drawn: -2.05f, Follow: 1.55f, Rest: .90f, WindupEnd: .32f, CutEnd: .70f, ActionTime: .48f)
        },

        // Включает поддержку ПКМ в CustomMeleeWeapon
        Alternate = new(ContactDamage: false),

        // Настройка прожектайла как у Terra Blade (подставь путь к своей текстуре в Texture)
       Crescent = new(
        Speed: 1f,                    // Стартовая скорость (медленный вылет)
        ForwardAcceleration: 0.78f,   // Плавный разгон вперёд
        Lifetime: 53,                 // Пролетает ~1350 px (~75–80% широкого экрана)
        DamageMultiplier: 0.9f,
        Penetrate: -1,      // -1 = пролетает сквозь всех мобов (или укажи конкретное число, например 5)
        HitCooldown: -1,    // -1 = бьёт каждого моба 1 раз за полёт (или например 15 тиков для повторного урона)
        
        Hitbox: new(
        NoseOffset: 24f,
        TailOffset: -75f,
        HalfWidth: 195f,
        Thickness: 56f,
        ScaleWithArc: false // Размеры заданы напрямую в пикселях (учитывается только анимация появления/сжатия)
        ),
        
        TileCollision: true,
        BloomOnHit: true,
        BloomOnTile: true,
        BloomDamage: 0.6f,
        Bloom: new(
            Radius: 65,
            Lifetime: 30,
            Texture: Art + "CrimsonBloom", // <-- Твоя текстура взрыва/вспышки
            Spark: Art + "Star",           // <-- Звезда в центре вспышки (можно убрать, если не нужна)
            Sound: SoundID.Item14,
            Light: new(0.95f, 0.15f, 0.22f),
            Tint: Color.White,
            GlowTint: new Color(255, 185, 195),
            Scale: 1.25f
        ),

        FlightDust: new(
            DustType: DustID.CrimsonTorch, // Яркие алые светящиеся частицы
            CountPerTick: 15,           // Достаточно плотно для двух линий V, но не забивает пул пыли
            Scale: 1.15f,               // Чуть компактнее, чтобы читались отдельные потоки
            VelocityInherit: -0.23f,    // Лёгкий срыв назад относительно полёта клинка
            ReverseFlow: true,          // Вектор обтекания направлен назад и в стороны от дуги
            SpreadSpeed: 5.8f,          // Сильный разлёт по бокам — формирует широкий угол V
            NoGravity: true             // Симметричные верхний и нижний «усы» без провисания вниз
        ),

        Texture: Art + "CrimsonSlash",
        Opacity: 0.8f,

        GlowTexture: Art + "CrimsonSlashGlow", // <-- Имя твоей новой светлой текстуры
        Tint: Color.White,
        GlowTint: new Color(255, 65, 90),      // Цвет свечения ярких областей (можно сделать теплее/светлее, например (255, 110, 125))
        GlowIntensity: 2.9f,
        GlowScale: 1.0f,

        Ribbon: null,
        LaunchSound: SoundID.Item71,
        Light: new(0.85f, 0.14f, 0.20f),
        ArcScale: 7.5f,
        StartScale: 0.22f,            // Появляется маленьким
        ExpandTicks: 25,              // Быстро раскрывается за 10 тиков
        FadeInTicks: 12,               // Плавно набирает непрозрачность при спавне
        FadeOutTicks: 12,              // Быстро сжимается и гаснет в конце пути
        TrailStartColor: new Color(210, 25, 45, 210), // Начало шлейфа — насыщенный красный
        TrailEndColor: new Color(15, 4, 8, 180),      // Хвост шлейфа — тёмно-чёрный
        EndParticle: Art + "Star",    // Спавнит звезду при исчезновении
        EndParticleCount: 10,
        EndParticleLifetime: 22f,

        EdgeTrailTexture: "helluvia01/Content/Particles/ShotgunTrailGradient",
        EdgeTrailColor: new Color(255, 35, 60),
        EdgeTrailOffset: new(-23f, 20.5f),
        EdgeTrailWidth: 15f,
        EdgeTrailLength: 25,

        EdgeSparkTexture: Art + "Star",
        EdgeSparkColor: new Color(190, 12, 32),      // Насыщенный тёмно-красный ореол лучей
        EdgeSparkCoreColor: new Color(255, 165, 175), // Яркая сердцевина звёзд
        EdgeSparkFadeInTicks: 23f,             // Начинает разгораться со второй половины полёта
        EdgeSparkScale: 0.23f,

        Shockwave: new(
        Color: new Color(255, 65, 85),     // Тонкий алый фронт сжатия перед лезвием
        ForwardOffset: 6f,                // Насколько далеко перед остриём летит волна
        Scale: new Vector2(1.82f, 1.10f),  // Узкая по длине (0.52) и чуть шире по размаху (1.10)
        Opacity: 0.12f,
        Emission: true
        )
    ),

        TipTrail = new TrailSettings
        {
            TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
            MaxLength = 150f,
            RadiusAt = static (t, _) => (2f + 14f * MathF.Sin(t * MathHelper.Pi)) * (1f - t),
            ColorAt = static (t, _) => Color.Lerp(new Color(255, 90, 100, 220), new Color(140, 15, 30, 0), t)
        },

        SwingSound = SoundID.Item1,
        BladeLight = new(0.75f, 0.12f, 0.18f),
        SheenColor = new Color(255, 110, 120),
        ChargeTexture = Art + "Star"
    };

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.channel = true;
    }

    public override bool CanUseItem(Player player) =>
        base.CanUseItem(player) &&
        player.ownedProjectileCounts[ModContent.ProjectileType<CrimsonAvengerSpin>()] == 0;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        // На ПКМ запускаем круговое вращение топора
        if (player.altFunctionUse == 2)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                float startAngle = velocity.SafeNormalize(Vector2.UnitX * player.direction).ToRotation();
                Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero,
                    ModContent.ProjectileType<CrimsonAvengerSpin>(),
                    (int)(damage * 0.75f), knockback * 0.6f, player.whoAmI,
                    ai0: startAngle, ai1: Type);
            }
            return false;
        }

        return base.Shoot(player, source, position, velocity, type, damage, knockback);
    }

    // Двуручный хват в покое, когда топор просто выбран в руках
}