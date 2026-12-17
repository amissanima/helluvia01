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

public sealed class VectorOfPerdition : BaseAccessory
{
    public override AccessoryProfile Profile => VectorOfPerditionProfile.Default;

    public override TooltipProfile Tooltip { get; } = new(
        PrimaryColor: new Color(255, 118, 48),
        DarkColor: new Color(28, 12, 18),
        HighlightColor: new Color(255, 224, 168),
        AuraColor: new Color(204, 38, 52),
        WaveSpeed: 2.1f,
        BobAmplitude: 0.35f,
        EmberCount: 5,
        DividerWidth: 370f,
        ShowRuneWatermark: true,
        ShowCornerFlares: true);

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 32;
        Item.height = 32;
        Item.defense = VectorOfPerditionProfile.Default.Dash.DefenseBonus;
        Item.rare = ItemRarityID.Purple;
        Item.value = Item.sellPrice(gold: 28);
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        var cfg = VectorOfPerditionProfile.Default.Dash;
        tooltips.RemoveAll(t => t.Mod == "Terraria" && t.Name.StartsWith("Tooltip", StringComparison.Ordinal));

        string keyHint = VectorOfPerditionKeybinds.GetBoundKeyText();

        tooltips.Add(new TooltipLine(Mod, "VectorAbility", "[c/FF7630:Omnidirectional Hell-Dash]"));
        tooltips.Add(new TooltipLine(Mod, "VectorInput",
            $"Double-tap [c/FFD89B:W / A / S / D] or press [c/FFD89B:{keyHint}] to dash at full velocity along any axis."));
        tooltips.Add(new TooltipLine(Mod, "VectorVertical",
            "Vertical dashes defy gravity and terminal fall speed, allowing you to slam through enemies from above or below."));
        tooltips.Add(new TooltipLine(Mod, "VectorRam",
            $"Ramming through enemies deals {cfg.BaseRamDamage} best-class damage and grants {cfg.RamImmuneTicks} frames of invulnerability."));
        tooltips.Add(new TooltipLine(Mod, "VectorBurst",
            $"Vertical rams trigger [c/E63946:Hell-Burst]: inflicts Shattered Shell (-{cfg.ShatteredShellDefensePenalty} defense for {cfg.ShatteredShellTicks / 60}s) and restores {(int)(cfg.WingFlightRestoreFraction * 100)}% wing flight time."));
        tooltips.Add(new TooltipLine(Mod, "VectorImmunity",
            "Grants immunity to knockback, fire blocks, On Fire!, and Hellfire."));
        tooltips.Add(new TooltipLine(Mod, "VectorCooldown",
            $"Cooldown: {cfg.CooldownTicks / 60f:0.00}s ({cfg.VerticalRamCooldownTicks / 60f:0.00}s after a vertical ram).")
        {
            OverrideColor = new Color(212, 162, 148)
        });
        tooltips.Add(new TooltipLine(Mod, "VectorLore",
            "«The abyss has no floor, and heaven no ceiling—only the line you carve between them.»")
        {
            OverrideColor = new Color(188, 128, 134)
        });
    }

    public override void PostDrawInInventory(SpriteBatch sb, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        var vis = VectorOfPerditionProfile.Default.Visual;
        float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.5f);
        var bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(bloom, position, null, EffectDrawing.Emission(vis.CoreColor, vis.BloomIntensity * pulse),
            0f, bloom.Size() * 0.5f, 38f * scale / bloom.Width, SpriteEffects.None, 0);
    }
}