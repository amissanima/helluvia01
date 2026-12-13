#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Accessories;

public sealed class WeepingVeil : BaseAccessory
{
    private const string Key = "Mods.helluvia01.WeepingVeil.";
    public override AccessoryProfile Profile => WeepingVeilProfile.Default;
    public override TooltipProfile Tooltip { get; } = new(
        PrimaryColor: new Color(215, 224, 232), DarkColor: new Color(41, 46, 65),
        HighlightColor: new Color(255, 248, 231), AuraColor: new Color(180, 203, 224),
        OutlineColor: new Color(48, 47, 67), WaveSpeed: 1.4f, BobAmplitude: 0.24f,
        EmberCount: 3, DividerWidth: 350f, ShowRuneWatermark: false, ShowCornerFlares: true,
        AbilityCardHighlight: true,
        Entries: new[] {
            TooltipEntry.Ability(_ => Language.GetTextValue(Key + "Title")),
            TooltipEntry.Text(_ => Language.GetTextValue(Key + "Healing", WeepingVeilProfile.Default.Healing.PotionHealingBonusPercent)),
            TooltipEntry.Text(_ => Language.GetTextValue(Key + "Tears", WeepingVeilProfile.Default.Healing.HealthPerTear, WeepingVeilProfile.Default.Healing.MaximumTears)),
            TooltipEntry.Text(_ => Language.GetTextValue(Key + "Cooldown", WeepingVeilProfile.Default.Healing.ProcCooldownTicks / 60f))
        });

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 32; Item.height = 32;
        Item.rare = ItemRarityID.Lime;
        Item.value = Item.sellPrice(gold: 5);
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient(ItemID.Silk, 15)
        .AddIngredient(ItemID.Ectoplasm, 5)
        .AddIngredient(ItemID.CrystalShard, 10)
        .AddTile(TileID.Loom)
        .AddCondition(Condition.DownedPlantera)
        .Register();

    public override void PostDrawInInventory(SpriteBatch sb, Vector2 position, Rectangle frame, Color drawColor,
        Color itemColor, Vector2 origin, float scale)
    {
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        float pulse = 0.78f + 0.22f * System.MathF.Sin(Main.GlobalTimeWrappedHourly * 1.7f);
        sb.Draw(bloom, position, null, EffectDrawing.Emission(new Color(185, 210, 230), 0.11f * pulse),
            0f, bloom.Size() * 0.5f, 35f * scale / bloom.Width, SpriteEffects.None, 0f);
    }
}
