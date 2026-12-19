using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Data;

namespace helluvia01.Content.Mechanics.TinkerWands.Items
{
    [Autoload(false)]
    public class NoitaSpellItem : ModItem
    {
        public SpellId SpellId { get; private set; }
        public SpellDefinition Definition => SpellRegistry.Get(SpellId);

        protected override bool CloneNewInstances => true;
        public override string Name => $"NoitaSpell_{SpellId}";

        public override LocalizedText DisplayName => Language.GetOrRegister(
            this.GetLocalizationKey("DisplayName"),
            () => Definition?.DisplayName ?? SpellId.ToString()
        );

        public override LocalizedText Tooltip => LocalizedText.Empty;

        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Spells/{SpellId}";

        public NoitaSpellItem(SpellId spellId)
        {
            SpellId = spellId;
        }

        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 26;
            Item.maxStack = 99;
            Item.rare = Definition?.Category switch
            {
                SpellCategory.Meta => ItemRarityID.Red,
                SpellCategory.Multicast => ItemRarityID.Yellow,
                SpellCategory.Modifier => ItemRarityID.Cyan,
                _ => ItemRarityID.LightPurple
            };
            Item.value = SpellId == SpellId.SparkBolt ? Item.sellPrice(copper: 1) : Item.sellPrice(gold: 2);
        }

        public override void AddRecipes()
        {
            if (SpellId == SpellId.SparkBolt)
                CreateRecipe().AddIngredient(ItemID.FallenStar).AddIngredient(ItemID.Gel)
                    .AddTile(TileID.WorkBenches).Register();
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            var def = Definition;
            if (def == null)
                return;

            string hex = def.AccentColor.Hex3();
            tooltips.Add(new TooltipLine(Mod, "SpellCat", $"[c/{hex}:Spell Type: {def.Category}]  [c/AAAAAA:({def.ShortCode})]"));

            string manaStr = def.ManaCost < 0
                ? $"[c/55AAFF:Mana Drain: {def.ManaCost:0} (Restores Mana)]"
                : $"Mana Drain: {def.ManaCost:0}";
            tooltips.Add(new TooltipLine(Mod, "SpellMana", manaStr));

            if (def.BaseDamage > 0)
                tooltips.Add(new TooltipLine(Mod, "SpellDmg", $"Base Damage: {def.BaseDamage}"));

            if (def.CastDelayDeltaTicks != 0 || def.RechargeDeltaTicks != 0)
            {
                tooltips.Add(new TooltipLine(Mod, "SpellTiming",
                    $"Cast Delay: {def.CastDelayDeltaTicks / 60f:+0.00;-0.00;0.00}s | Recharge: {def.RechargeDeltaTicks / 60f:+0.00;-0.00;0.00}s"));
            }

            if (def.ResetsCastDelay)
                tooltips.Add(new TooltipLine(Mod, "SpellReset", "[c/FFD264:Resets Cast Delay of the current cast block]"));

            if (def.HasTrigger)
                tooltips.Add(new TooltipLine(Mod, "SpellTrig", "[c/FF88EE:Casts the next spell block on collision]"));

            tooltips.Add(new TooltipLine(Mod, "SpellHint", "[c/888888:Insert into a Tinker Wand via Right-Click UI]"));
        }
    }
}