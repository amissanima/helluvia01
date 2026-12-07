using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Items;

public sealed class SakuraKatana : CustomMeleeWeapon
{
    private const string Art = "helluvia01/Content/Assets/Sakura/";
    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = Art + "Blade",
        BladeGlowStyle = EffectDrawing.GlowPresets.SakuraBlade,
        ItemSize = new(54, 28),
        Rarity = ItemRarityID.Red,
        Value = Terraria.Item.sellPrice(gold: 12),
        Damage = 150,
        Crit = 6,
        Knockback = 5,
        UseTicks = 24,
        AutoReuse = true,
        Grip = new(21, 51), TipAngle = -.378f, Length = 135.6f, Scale = .65f,
        TipTrail = new TrailSettings
        {
            TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
            MaxLength = 85f,
            RadiusAt = static (t, _) => 2.2f * (1f - t * t),
            ColorAt = static (t, _) => Color.Lerp(new Color(255, 218, 207, 185), new Color(229, 92, 162, 0), t)
        },
        Combo = new MeleeStroke[] { new(.18f, 1.5f, -1.47f, -1.06f),
            new(-1.06f, -1.62f, 1.46f, 1.08f), new(1.08f, 1.9f, -1.9f, .18f, ParticleCount: 6) },
        Alternate = new(.2f, -.85f, 0f, .22f, .24f, .45f, ContactDamage: false, ActionTime: .45f),
         SwingTrail = new EffectDrawing.SwingTrailProfile(
            OuterColor: new Color(64, 18, 38),      // Глубокая вишнёвая тень для контраста днём
            MidColor: new Color(246, 152, 198),     // Нежный пастельно-розовый цвет лепестка сакуры
            CoreColor: new Color(255, 238, 247),    // Воздушный бело-розовый блик на кромке
            InnerRadiusRatio: 0.25f,
            OuterRadiusRatio: 1.04f,
            ArcLengthRadians: 6.65f,
            Opacity: 0.92f
        ),
        Crescent = new(
            Speed: 18, DamageMultiplier: 1.5f, Lifetime: 84, ArcScale: 1f,
            TileCollision: true, BloomOnHit: true, BloomOnTile: true, BloomDamage: .8f,
            Texture: Art + "SlashMain", Ribbon: Art + "Ranged", LaunchSound: SoundID.Item9,
            Light: new(.57f, .17f, .37f),
            Bloom: new(Radius: 55, Lifetime: 39, Texture: Art + "Bloom", Spark: Art + "Spark",
                Sound: SoundID.Item29 with { Volume = .65f, Pitch = .23f }, Light: new(.9f, .36f, .58f))),
        Particles = new(SwingCount: 40, AuraCount: 36, AuraRadius: 26f,
            LaunchCount: 14, DefeatCount: 48, CriticalBurst: 12,
            HitSparks: 3, CriticalSparks: 5),
        ChargeTexture = Art + "Spark",
        SheenColor = new Color(255, 145, 190),
        BladeLight = new(.48f, .13f, .30f),
        Hip = new(Scale: .255f, Angle: .62f, Offset: new(2f, 3.5f)),
        Aura = BladeParticles.Aura,
        Hit = p => BladeParticles.Hit(p, false),
        Critical = p => BladeParticles.Hit(p, true),
        Defeat = BladeParticles.Cyclone,
        CriticalInterval = 6,
        BroadcastHits = true,
        SwingSound = SoundID.Item1
    };

    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Katana)
        .AddIngredient(ItemID.CrystalShard, 15).AddIngredient(ItemID.FragmentSolar, 12)
        .AddTile(TileID.LunarCraftingStation).Register();
}
