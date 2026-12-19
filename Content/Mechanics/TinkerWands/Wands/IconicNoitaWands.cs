using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Systems;
using helluvia01.Content.Mechanics.TinkerWands.Items.Grimoires;

namespace helluvia01.Content.Mechanics.TinkerWands.Items.Wands
{
    public abstract class TowerExchangeWand : NoitaWandBase
    {
        public override void AddRecipes()
        {
            int[] chassisTypes = { ModContent.ItemType<WandOfSwiftnessChassis>(), ModContent.ItemType<WandOfMultitudesChassis>(),
                ModContent.ItemType<WandOfDestructionChassis>(), ModContent.ItemType<SauvanYdinWandChassis>() };
            foreach (int chassis in chassisTypes)
            {
                if (chassis == ChassisType)
                    continue;
                CreateRecipe().AddIngredient(chassis).AddIngredient(ItemID.LunarBar, 8)
                    .AddTile(TileID.LunarCraftingStation).DisableDecraft().Register();
            }
        }
    }

    /// <summary>
    /// 1. Wand of Swiftness (Tower Wand):
    /// Король мобильности и пулеметных сборок. Встроенный Always Cast: Circle of Vigour
    /// превращает Nolla + Small Teleport Bolt в идеальный Travel + Heal артефакт.
    /// </summary>
    public class WandOfSwiftness : TowerExchangeWand
    {
        public override int ChassisType => ModContent.ItemType<WandOfSwiftnessChassis>();
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.Purple;
        public override int WandValue => Item.sellPrice(platinum: 1);
        public override Color WandAccentColor => new(105, 255, 195);
        public override string LoreLine => "Claimed from the summit of the Tower. Reality bends faster than the eye can blink.";

        public override WandStats BaseStats => new(
            Name: "Wand of Swiftness",
            Shuffle: false,
            SpellsPerCast: 1,
            BaseCastDelayTicks: 3,   // 0.05s
            BaseRechargeTicks: 9,    // 0.15s
            ManaMax: 480f,
            ManaChargePerSecond: 380f,
            Capacity: 8,
            BaseSpreadDegrees: 0f,
            AlwaysCast: SpellId.CircleOfVigour
        );
    }

    /// <summary>
    /// 2. Wand of Multitudes (Tower Wand):
    /// 12 слотов и Spells/Cast: 4 — создан для безумных мультикаст-комбо,
    /// Divide By 4, Chaos Larpa и пробивных триггер-штормов.
    /// </summary>
    public class WandOfMultitudes : TowerExchangeWand
    {
        public override int ChassisType => ModContent.ItemType<WandOfMultitudesChassis>();
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.Purple;
        public override int WandValue => Item.sellPrice(platinum: 1);
        public override Color WandAccentColor => new(185, 130, 255);
        public override string LoreLine => "Why cast a single omen when the heavens can unleash four at once?";

        public override WandStats BaseStats => new(
            Name: "Wand of Multitudes",
            Shuffle: false,
            SpellsPerCast: 4,
            BaseCastDelayTicks: 9,   // 0.15s
            BaseRechargeTicks: 21,   // 0.35s
            ManaMax: 850f,
            ManaChargePerSecond: 270f,
            Capacity: 12,
            BaseSpreadDegrees: 4f
        );
    }

    /// <summary>
    /// 3. Wand of Destruction (Tower Wand):
    /// Максимальный запас маны (1200) и встроенный Heavy Shot.
    /// Главная база для Omega Sawblade, взрывных триггеров и Black Hole на 300 тайлов.
    /// </summary>
    public class WandOfDestruction : TowerExchangeWand
    {
        public override int ChassisType => ModContent.ItemType<WandOfDestructionChassis>();
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.Red;
        public override int WandValue => Item.sellPrice(platinum: 1);
        public override Color WandAccentColor => new(245, 55, 75);
        public override string LoreLine => "An instrument of absolute ruin. Its weight crushes foes—and careless wielders alike.";

        public override WandStats BaseStats => new(
            Name: "Wand of Destruction",
            Shuffle: false,
            SpellsPerCast: 1,
            BaseCastDelayTicks: 15,  // 0.25s
            BaseRechargeTicks: 33,   // 0.55s
            ManaMax: 1200f,
            ManaChargePerSecond: 230f,
            Capacity: 8,
            BaseSpreadDegrees: 2f,
            AlwaysCast: SpellId.HeavyShot
        );
    }

    /// <summary>
    /// 4. Sauvan Ydin (Master's Wand Core):
    /// Фирменный артефакт Mestarien Mestari. Безумный реген 520/s + Always Cast: Add Mana,
    /// но заблокированный Shuffle: ON — идеальная плата за бесконечный поток мета-магии.
    /// </summary>
    public class SauvanYdinWand : TowerExchangeWand
    {
        public override int ChassisType => ModContent.ItemType<SauvanYdinWandChassis>();
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.Red;
        public override int WandValue => Item.sellPrice(platinum: 1, gold: 50);
        public override Color WandAccentColor => new(255, 190, 90);
        public override string LoreLine => "The pulsing core of the Master of Masters. Infinite arcane current—zero restraint.";

        public override WandStats BaseStats => new(
            Name: "Sauvan Ydin",
            Shuffle: true,
            SpellsPerCast: 2,
            BaseCastDelayTicks: 6,   // 0.10s
            BaseRechargeTicks: 13,   // 0.22s
            ManaMax: 650f,
            ManaChargePerSecond: 520f,
            Capacity: 10,
            BaseSpreadDegrees: 3f,
            AlwaysCast: SpellId.AddMana
        );
    }
    /// <summary>
    /// 5. True Sampo (God Wand — 26 слотов):
    /// Абсолютная вершина алхимии Noita (отсылка к Sampo и 33 Сферам).
    /// 26 слотов в 2 ряда в UI, 2500 маны и мгновенный цикл под каскады Divide By 10 / 4 + Add Trigger.
    /// </summary>
    public class TrueSampoWand : NoitaWandBase
    {
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.Purple;
        public override int WandValue => Item.sellPrice(platinum: 5);
        public override Color WandAccentColor => new(255, 225, 120);
        public override string LoreLine => "Forged from the 33rd Orb of True Knowledge. The Work is complete.";

        public override WandStats BaseStats => new(
            Name: "True Sampo — 33 Orbs",
            Shuffle: false,
            SpellsPerCast: 1,
            BaseCastDelayTicks: 3,   // 0.05s
            BaseRechargeTicks: 6,    // 0.10s
            ManaMax: 2500f,
            ManaChargePerSecond: 950f,
            Capacity: 26,
            BaseSpreadDegrees: 0f
        );

        public override void AddRecipes()
        {
            TinkerWandCrossMod.EnsureInitialized();

            Recipe recipe = CreateRecipe()
                .AddIngredient<WandOfSwiftnessChassis>()
                .AddIngredient<WandOfMultitudesChassis>()
                .AddIngredient<WandOfDestructionChassis>()
                .AddIngredient<SauvanYdinWandChassis>()
                .AddIngredient(ModContent.ItemType<CodexOfThe33rdOrb>());

            // Если обнаружен Calamity — привязываем к эндгейм-слиткам Cosmilite / Auric; иначе — к Люминиту
            if (TinkerWandCrossMod.HasCalamity && TinkerWandCrossMod.CosmiliteBarType > 0)
            {
                recipe.AddIngredient(TinkerWandCrossMod.CosmiliteBarType, 12);
                if (TinkerWandCrossMod.AuricBarType > 0)
                    recipe.AddIngredient(TinkerWandCrossMod.AuricBarType, 5);
            }
            else
            {
                recipe.AddIngredient(ItemID.LunarBar, 20);
            }

            recipe.AddTile(TileID.LunarCraftingStation)
                .Register();
        }
    }
}