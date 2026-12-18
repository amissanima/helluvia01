#nullable enable
using System;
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

public sealed class AshenVector : BaseAccessory
{
    public override AccessoryProfile Profile => AshenVectorProfile.Default;

    public override TooltipProfile Tooltip { get; } = new(
        PrimaryColor: new Color(214, 96, 68),
        DarkColor: new Color(24, 14, 18),
        HighlightColor: new Color(242, 206, 178),
        AuraColor: new Color(148, 28, 42),
        WaveSpeed: 1.5f,
        BobAmplitude: 0.20f,
        EmberCount: 2,
        DividerWidth: 340f,
        ShowRuneWatermark: false,
        ShowCornerFlares: false);

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 32;
        Item.height = 32;
        Item.defense = AshenVectorProfile.Default.Dash.DefenseBonus;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 5);
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        var cfg = AshenVectorProfile.Default.Dash;
        tooltips.RemoveAll(t => t.Mod == "Terraria" && t.Name.StartsWith("Tooltip", StringComparison.Ordinal));

        string keyHint = VectorOfPerditionKeybinds.GetBoundKeyText();

        tooltips.Add(new TooltipLine(Mod, "AshenVectorAbility", "[c/D66044:Ashen Impulse]"));
        tooltips.Add(new TooltipLine(Mod, "AshenVectorInput",
            $"Double-tap [c/F2CEB2:W / A / S / D] or press [c/F2CEB2:{keyHint}] to dash along any axis."));
        tooltips.Add(new TooltipLine(Mod, "AshenVectorVertical",
            "Vertical dashes defy gravity and terminal fall speed for rapid repositioning."));
        tooltips.Add(new TooltipLine(Mod, "AshenVectorWarning",
            "Does not grant invulnerability or ram through enemies.")
        {
            OverrideColor = new Color(214, 152, 138)
        });
        tooltips.Add(new TooltipLine(Mod, "AshenVectorCooldown",
            $"Cooldown: {cfg.CooldownTicks / 60f:0.00}s.")
        {
            OverrideColor = new Color(186, 156, 148)
        });
        tooltips.Add(new TooltipLine(Mod, "AshenVectorLore",
            "«A charred needle that still remembers which way is down—and refuses to obey it.»")
        {
            OverrideColor = new Color(164, 128, 132)
        });
    }

    public override void PostDrawInInventory(SpriteBatch sb, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        var vis = AshenVectorProfile.Default.Visual;
        var bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(bloom, position, null, EffectDrawing.Emission(vis.CoreColor, vis.BloomIntensity),
            0f, bloom.Size() * 0.5f, 30f * scale / bloom.Width, SpriteEffects.None, 0);
    }
}