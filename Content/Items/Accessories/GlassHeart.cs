#nullable enable
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;
namespace helluvia01.Content.Items.Accessories;

public sealed class GlassHeart : BaseAccessory
{
    public override AccessoryProfile Profile => GlassHeartProfile.Default;
    public override TooltipProfile Tooltip { get; } = new(
        PrimaryColor: new Color(202, 230, 238), DarkColor: new Color(30, 39, 57),
        HighlightColor: new Color(255, 247, 234), AuraColor: new Color(161, 197, 219),
        WaveSpeed: 1.65f, BobAmplitude: 0.25f, EmberCount: 3,
        DividerWidth: 350f, ShowRuneWatermark: false, ShowCornerFlares: true);
    public override void SetDefaults()
    {
        base.SetDefaults(); Item.width = 32; Item.height = 32;
        Item.rare = ItemRarityID.Red; Item.value = Item.sellPrice(gold: 10);
    }
    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        var cfg = GlassHeartProfile.Default.Damage;
        tooltips.RemoveAll(t => t.Mod == "Terraria" && t.Name.StartsWith("Tooltip", System.StringComparison.Ordinal));
        tooltips.Add(new TooltipLine(Mod, "GlassHeartAbility", "[c/CBEAF2:Borrowed Time]"));
        tooltips.Add(new TooltipLine(Mod, "GlassHeartSplit", $"Stores {cfg.DeferredPercent}% of non-lethal enemy hit damage until combat ends."));
        tooltips.Add(new TooltipLine(Mod, "GlassHeartCapacity", $"Heart capacity: {cfg.CapacityPercentOfMaxLife}% of your maximum life. Stored damage never drains during combat."));
        tooltips.Add(new TooltipLine(Mod, "GlassHeartDebt", "Overflow shatters the heart, releases all stored damage immediately and launches crystal shards."));
        tooltips.Add(new TooltipLine(Mod, "GlassHeartRescue", $"With at least {cfg.RescueMinimumFreePercent}% capacity free, a lethal enemy hit shatters it to save you at 1 HP without invulnerability."));
        tooltips.Add(new TooltipLine(Mod, "GlassHeartReform", "Resets after a boss encounter ends or after leaving combat. Unequipping cannot clear stored damage."));
        tooltips.Add(new TooltipLine(Mod, "GlassHeartRestriction", "Requires over 100 max HP; inactive with certain challenge/perk effects."));
        tooltips.Add(new TooltipLine(Mod, "GlassHeartMP", "Prototype: gameplay is single-player only.") { OverrideColor = new Color(225, 175, 130) });
        tooltips.Add(new TooltipLine(Mod, "GlassHeartLore", "«What the heart holds, the flesh need not bear.»") { OverrideColor = new Color(168, 186, 201) });
    }
    public override void PostDrawInInventory(SpriteBatch sb, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        var bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(bloom, position, null, EffectDrawing.Emission(new Color(175, 218, 234), 0.12f),
            0f, bloom.Size() * 0.5f, 35f * scale / bloom.Width, SpriteEffects.None, 0);
    }
    // Acquisition deliberately unset until progression and balance are agreed.
}
