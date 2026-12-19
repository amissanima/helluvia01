using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.DataStructures;
using helluvia01.Content.Mechanics.TinkerWands.Systems;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Data;

namespace helluvia01.Content.Mechanics.TinkerWands.Items.Wands
{
    /// <summary>
    /// Early-Game (Pre-Hardmode): дешевая шаффл-палочка на 4 слота в духе шахт Noita.
    /// Слабая регенерация маны и разброс, но уже позволяет тестировать базовые модификаторы.
    /// </summary>
    public class CrackedMinesWand : NoitaWandBase
    {
        public override int ChassisType => ModContent.ItemType<CrackedMinesWandChassis>();
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.Blue;
        public override int WandValue => Item.sellPrice(silver: 80);
        public override Color WandAccentColor => new(215, 165, 115);
        public override string LoreLine => "A splintered relic from the upper mines. Unstable, yet eager to spark.";

        public override WandStats BaseStats => new(
            Name: "Cracked Mines Wand",
            Shuffle: true,
            SpellsPerCast: 1,
            BaseCastDelayTicks: 15,  // 0.25s
            BaseRechargeTicks: 33,   // 0.55s
            ManaMax: 140f,
            ManaChargePerSecond: 55f,
            Capacity: 4,
            BaseSpreadDegrees: 8f
        );

        public override void OnCreated(ItemCreationContext context)
        {
            if (context is not RecipeItemCreationContext)
                return;
            EnsureInitialized();
            SpellSlots[0] = new Item(TinkerWandContentSystem.GetSpellItemType(SpellId.SparkBolt));
            CommitEdit();
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddRecipeGroup(RecipeGroupID.Wood, 15)
                .AddIngredient(ItemID.FallenStar, 5)
                .AddIngredient(ItemID.Amethyst, 3)
                .AddTile(TileID.WorkBenches)
                .DisableDecraft()
                .Register();
        }
    }

    /// <summary>
    /// Mid-Game (Hardmode): надежный Non-Shuffle корпус на 6 слотов в духе Vault / Hiisi Base.
    /// Идеален для первых осознанных сборок на Chainsaw Wrap, Triplicate или базовых триггерах.
    /// </summary>
    public class GildedVaultWand : NoitaWandBase
    {
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.Pink;
        public override int WandValue => Item.sellPrice(gold: 8);
        public override Color WandAccentColor => new(245, 200, 105);
        public override string LoreLine => "Forged in subterranean alchemy vaults. Disciplined, steady, and unforgiving.";

        public override WandStats BaseStats => new(
            Name: "Gilded Vault Wand",
            Shuffle: false,
            SpellsPerCast: 1,
            BaseCastDelayTicks: 9,   // 0.15s
            BaseRechargeTicks: 23,   // 0.38s
            ManaMax: 320f,
            ManaChargePerSecond: 125f,
            Capacity: 6,
            BaseSpreadDegrees: 4f
        );

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient<CrackedMinesWandChassis>()
                .AddIngredient(ItemID.HallowedBar, 12)
                .AddIngredient(ItemID.CrystalShard, 15)
                .AddIngredient(ItemID.SoulofSight, 8)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }
    /// <summary>
    /// Early-Game (Post-EoW/BoC): хаотичный дробовик на 2 заклинания за каст.
    /// </summary>
    public class FungalCavernsWand : NoitaWandBase
    {
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.Green;
        public override int WandValue => Item.sellPrice(gold: 1, silver: 50);
        public override Color WandAccentColor => new(195, 115, 225);
        public override string LoreLine => "Overgrown with subterranean spores. Fires erratic double bursts.";

        public override WandStats BaseStats => new(
            Name: "Fungal Caverns Wand",
            Shuffle: true,
            SpellsPerCast: 2,
            BaseCastDelayTicks: 13,  // 0.22s
            BaseRechargeTicks: 30,   // 0.50s
            ManaMax: 180f,
            ManaChargePerSecond: 70f,
            Capacity: 5,
            BaseSpreadDegrees: 10f
        );

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.DemoniteBar, 10)
                .AddIngredient(ItemID.ShadowScale, 8)
                .AddIngredient(ItemID.GlowingMushroom, 15)
                .AddTile(TileID.Anvils)
                .Register();

            CreateRecipe()
                .AddIngredient(ItemID.CrimtaneBar, 10)
                .AddIngredient(ItemID.TissueSample, 8)
                .AddIngredient(ItemID.GlowingMushroom, 15)
                .AddTile(TileID.Anvils)
                .Register();
        }
    }

    /// <summary>
    /// Early-Game (Post-Queen Bee / Jungle): компактный 4-слотовый скорострел под Chainsaw Wrap.
    /// </summary>
    public class CoalPitsRapidWand : NoitaWandBase
    {
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.Orange;
        public override int WandValue => Item.sellPrice(gold: 2);
        public override Color WandAccentColor => new(255, 185, 85);
        public override string LoreLine => "Small chamber, blistering cycle rate. Built for rapid-fire spell wrapping.";

        public override WandStats BaseStats => new(
            Name: "Coal Pits Rapid Wand",
            Shuffle: false,
            SpellsPerCast: 1,
            BaseCastDelayTicks: 5,   // 0.08s
            BaseRechargeTicks: 15,   // 0.25s
            ManaMax: 150f,
            ManaChargePerSecond: 95f,
            Capacity: 4,
            BaseSpreadDegrees: 5f
        );

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.JungleSpores, 10)
                .AddIngredient(ItemID.Stinger, 8)
                .AddIngredient(ItemID.BeeWax, 10)
                .AddTile(TileID.Anvils)
                .Register();
        }
    }

    /// <summary>
    /// Late Pre-HM (Post-Skeletron / Hell): снайперский Non-Shuffle с Always Cast: Speed Up.
    /// </summary>
    public class SnowyDepthsSniperWand : NoitaWandBase
    {
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.Orange;
        public override int WandValue => Item.sellPrice(gold: 3);
        public override Color WandAccentColor => new(120, 220, 255);
        public override string LoreLine => "Carved from permafrost bone. Slow to cycle, yet dead-accurate.";

        public override WandStats BaseStats => new(
            Name: "Snowy Depths Sniper",
            Shuffle: false,
            SpellsPerCast: 1,
            BaseCastDelayTicks: 18,  // 0.30s
            BaseRechargeTicks: 36,   // 0.60s
            ManaMax: 260f,
            ManaChargePerSecond: 65f,
            Capacity: 5,
            BaseSpreadDegrees: 0f,
            AlwaysCast: SpellId.SpeedUp
        );

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.Bone, 25)
                .AddIngredient(ItemID.HellstoneBar, 8)
                .AddIngredient(ItemID.Sapphire, 5)
                .AddTile(TileID.Anvils)
                .Register();
        }
    }

    /// <summary>
    /// Early Hardmode (Pre-Mech): пулеметный Hiisi-жезл с бешеным регеном и Shuffle: ON.
    /// </summary>
    public class HiisiMachineWand : NoitaWandBase
    {
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.LightRed;
        public override int WandValue => Item.sellPrice(gold: 6);
        public override Color WandAccentColor => new(255, 130, 95);
        public override string LoreLine => "Industrial Hiisi alloy. Sprays chaotic volleys at reckless speed.";

        public override WandStats BaseStats => new(
            Name: "Hiisi Machine Wand",
            Shuffle: true,
            SpellsPerCast: 2,
            BaseCastDelayTicks: 4,   // 0.06s
            BaseRechargeTicks: 12,   // 0.20s
            ManaMax: 290f,
            ManaChargePerSecond: 195f,
            Capacity: 7,
            BaseSpreadDegrees: 7f
        );

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.AdamantiteBar, 12)
                .AddIngredient(ItemID.SoulofNight, 6)
                .AddIngredient(ItemID.SoulofLight, 6)
                .AddIngredient(ItemID.Wire, 20)
                .AddTile(TileID.MythrilAnvil)
                .Register();

            CreateRecipe()
                .AddIngredient(ItemID.TitaniumBar, 12)
                .AddIngredient(ItemID.SoulofNight, 6)
                .AddIngredient(ItemID.SoulofLight, 6)
                .AddIngredient(ItemID.Wire, 20)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }

    /// <summary>
    /// Mid Hardmode (Post-Plantera): 8-слотовая база с Always Cast: Light Shot под триггеры и Bouncing Burst.
    /// </summary>
    public class JungleAlchemistWand : NoitaWandBase
    {
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.Lime;
        public override int WandValue => Item.sellPrice(gold: 12);
        public override Color WandAccentColor => new(115, 245, 130);
        public override string LoreLine => "Grown in venomous depths. Accelerates complex trigger chains effortlessly.";

        public override WandStats BaseStats => new(
            Name: "Jungle Alchemist Wand",
            Shuffle: false,
            SpellsPerCast: 1,
            BaseCastDelayTicks: 11,  // 0.18s
            BaseRechargeTicks: 24,   // 0.40s
            ManaMax: 460f,
            ManaChargePerSecond: 155f,
            Capacity: 8,
            BaseSpreadDegrees: 2f,
            AlwaysCast: SpellId.LightShot
        );

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.ChlorophyteBar, 12)
                .AddIngredient(ItemID.JungleSpores, 12)
                .AddIngredient(ItemID.VialofVenom, 5)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }

    /// <summary>
    /// Late Hardmode (Post-Golem / Pre-Mestari): мощный 9-слотовый корпус на 2 спелла за каст.
    /// </summary>
    public class TempleOfArtWand : NoitaWandBase
    {
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override int WandRarity => ItemRarityID.Yellow;
        public override int WandValue => Item.sellPrice(gold: 18);
        public override Color WandAccentColor => new(255, 210, 110);
        public override string LoreLine => "Sanctified in the Temple of the Art. The final threshold before mastery.";

        public override WandStats BaseStats => new(
            Name: "Temple of the Art Wand",
            Shuffle: false,
            SpellsPerCast: 2,
            BaseCastDelayTicks: 9,   // 0.15s
            BaseRechargeTicks: 19,   // 0.32s
            ManaMax: 620f,
            ManaChargePerSecond: 210f,
            Capacity: 9,
            BaseSpreadDegrees: 3f
        );

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.BeetleHusk, 8)
                .AddIngredient(ItemID.Ectoplasm, 10)
                .AddIngredient(ItemID.SolarTablet, 5)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }
}