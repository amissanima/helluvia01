#nullable enable
using Terraria.Localization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Accessories;

public sealed class NocturnalSilk : BaseAccessory
{
    public override AccessoryProfile Profile => NocturnalSilkProfile.Default;
    private const string TextKey = "Mods.helluvia01.SilkAbility.";
    public override TooltipProfile Tooltip { get; } = new(
        PrimaryColor: new Color(201, 219, 224), DarkColor: new Color(32, 38, 51),
        HighlightColor: new Color(255, 249, 229), AuraColor: new Color(151, 185, 197),
        OutlineColor: new Color(39, 43, 58), WaveSpeed: 1.6f, BobAmplitude: 0.35f,
        EmberCount: 3, DividerWidth: 350f, ShowRuneWatermark: false,
        ShowCornerFlares: true, AbilityCardHighlight: true,
        Entries: new[] {
            TooltipEntry.Ability(_ => Language.GetTextValue(TextKey + "Title")),
            TooltipEntry.Text(_ => Language.GetTextValue(TextKey + "Description")),
            TooltipEntry.Text(_ => Language.GetTextValue(TextKey + "Interval", NocturnalSilkProfile.Default.Graze.CooldownTicks / 60f))
        });

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 32; Item.height = 32;
        Item.rare = ItemRarityID.Pink;
        Item.value = Item.sellPrice(gold: 5);
    }

    public override void PostDrawInInventory(SpriteBatch sb, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        var bloom = EffectDrawing.SoftBloomCircle;
        float pulse = 0.72f + 0.28f * System.MathF.Sin(Main.GlobalTimeWrappedHourly * 1.9f);
        sb.Draw(bloom, position, null, EffectDrawing.Emission(new Color(169, 207, 220), 0.13f * pulse),
            0f, bloom.Size() * 0.5f, 35f * scale / bloom.Width, SpriteEffects.None, 0f);
    }
    // No recipe: progression has not yet been agreed. Obtain with a debug item browser for testing.
}
