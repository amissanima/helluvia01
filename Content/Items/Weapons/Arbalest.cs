#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Mechanics;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Weapons;

/// <summary>
/// Arbalest — Pre-Skeletron арбалет (DamageClass.Ranged), первый представитель под-класса арбалетов.
/// Требует болты (Iron, Flaming, Frostburn, Unholy, Jester's Bolt).
/// ЛКМ: Долгое натяжение 1.6с -> сверхбыстрый разовый выстрел с высоким уроном, мелким разлётом игл 360°,
///      едва заметной прозрачной волной, лёгкой отдачей и еле заметным шейком.
/// ПКМ: Тройной залп — подготовка 4.0с (можно заряжать вне боя!); при следующем нажатии ПКМ происходит
///      мгновенная активация: каждые 0.5с идёт телеграф от персонажа и выстрел болтом (3 болта за 1.5с).
/// </summary>
public sealed class Arbalest : CustomCrossbowWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Weapons/Arbalest";

    private static BowWeaponProfile? _profile;
    public override BowWeaponProfile Profile => _profile ??= BuildProfile();

    private static BowWeaponProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        DamageType = DamageClass.Ranged,
        ItemSize = new Point(192, 122),
        Scale = 0.38f,
        ScreenEffectScale = 1.0f,
        AmbientVfx = BowAmbientVfxKind.None,
        BowIdleStance = BowIdleStancePresets.CrossbowLowReady,

        // Pre-Skeletron Ranged баланс: высокий разовый урон с расчётом на 1.6с натяжения!
        Damage = 62,
        Crit = 14,
        Knockback = 6.5f,
        UseTicks = 24,
        AutoReuse = true,
        Rarity = ItemRarityID.Green,
        Value = Item.sellPrice(gold: 2, silver: 50),

        ShootSpeed = 28f,
        CustomAmmoType = static () => CrossbowBoltAmmo.AmmoId,
        AmmoSaveChance = 0,
        MuzzleForwardOffset = 28f,
        HoldoutOffset = new Vector2(-8f, 2f),

        PrimaryColor = new Color(188, 206, 228),
        DarkColor = new Color(18, 20, 26),
        AccentColor = new Color(255, 224, 146),
        CoreColor = Color.White,

        Crossbow = new CrossbowProfile(
            LmbDrawTicks: 96,               // 1.6 сек натяжения
            LmbDamageMultiplier: 1.0f,
            BoltBaseSpeed: 28f,             // extraUpdates=2 -> 84 px/тик!
            RmbPrechargeTicks: 240,         // 4.0 сек подготовки вне боя
            RmbVolleyShots: 3,              // 3 болта
            RmbIntervalTicks: 30,           // Каждые 0.5 сек (1.5 сек итого)
            RmbShotDamageMultiplier: 0.92f,
            SmallNeedleScatterCount: 14,
            SubtleShockwaveRadiusPx: 64f,
            SubtleShockwaveOpacity: 0.24f,
            PlayerRecoilKick: 1.65f,
            SubtleCameraShake: 1.75f
        ),

        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(196, 212, 232),
            DarkColor: new Color(16, 18, 24),
            HighlightColor: Color.White,
            AuraColor: new Color(120, 136, 160),
            OutlineColor: new Color(8, 10, 14),
            WaveSpeed: 3.0f,
            BobAmplitude: 0.35f,
            EmberCount: 8,
            ShowDivider: true,
            DividerWidth: 430f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            ShowTitleLightning: false,
            Entries: new[]
            {
                TooltipEntry.Ability("Crossbow Sub-Class — Requires Bolts", new Color(204, 220, 242)),
                TooltipEntry.Bullet("Uses [c/D6E8FF:Crossbow Bolts] (Iron, Flaming, Frostburn, Unholy, or Jester's Bolts)."),

                TooltipEntry.Ability("LMB — Heavy Windlass Draw (1.6s)", new Color(230, 240, 255)),
                TooltipEntry.Bullet("Hold for [c/FFF2A8:1.6s] to loose a single high-impact, ultra-fast bolt with crisp recoil."),

                TooltipEntry.Ability(p =>
                {
                    int itemType = ModContent.ItemType<Arbalest>();
                    bool ready = p.TryGetModPlayer(out CrossbowPlayer cb) && cb.IsBurstPrecharged(itemType);
                    string state = ready
                        ? "[c/98FFB4:(Pre-Charged — Instant Activation!)]"
                        : "[c/FFE098:(Hold 4.0s to Pre-Charge)]";
                    return $"RMB — Triple Volley {state}";
                }, new Color(255, 224, 148)),
                TooltipEntry.Bullet("Hold for [c/FFF2A8:4.0s] to wind up the triple volley — [c/D6E8FF:can be pre-charged out of combat]."),
                TooltipEntry.Bullet("Once armed, the next RMB click activates immediately: telegraphs and fires [c/FFF2A8:3 bolts over 1.5s] (1 every 0.5s)."),

                TooltipEntry.Quote(
                    "«Cranked to the last tooth — patience turns iron into thunder.»"
                )
            }
        )
    };

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.IronBar, 12)
            .AddIngredient(ItemID.DemoniteBar, 10)
            .AddRecipeGroup(RecipeGroupID.Wood, 14)
            .AddIngredient(ItemID.Chain, 4)
            .AddTile(TileID.Anvils)
            .Register();

        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.IronBar, 12)
            .AddIngredient(ItemID.CrimtaneBar, 10)
            .AddRecipeGroup(RecipeGroupID.Wood, 14)
            .AddIngredient(ItemID.Chain, 4)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
