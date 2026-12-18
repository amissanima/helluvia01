#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using helluvia01.Content.Mechanics.TinkerWands.Data;

namespace helluvia01.Content.Mechanics.TinkerWands.Items.Grimoires
{
    /// <summary>
    /// Tier 1 (Pre-Hardmode): 10 базовых заклинаний.
    /// Дроп: Pre-HM боссы (EoC, EoW/BoC, Queen Bee, Skeletron) + крафт.
    /// </summary>
    public class MinesSpellGrimoire : NoitaGrimoireBase
    {
        public override string TierLabel => "Alchemical Grimoire — Tier I (The Mines)";
        public override string LoreLine => "Worn parchment recovered from the upper caverns. Holds foundational wandcraft.";
        public override Color AccentColor => new(135, 220, 255);
        public override int GrimoireRarity => ItemRarityID.Blue;
        public override int GrimoireValue => Item.sellPrice(gold: 1);
        public override int SpellsPerOpen => 3;

        public override SpellId[] ProjectilePool =>
        [
            SpellId.SparkBolt,
            SpellId.TriplicateBolt,
            SpellId.BouncingBurst,
            SpellId.Chainsaw
        ];

        public override SpellId[] ModifierPool =>
        [
            SpellId.SpeedUp,
            SpellId.LightShot,
            SpellId.DamagePlus,
            SpellId.Water,
            SpellId.SpiralArc
        ];

        public override SpellId[] MetaPool =>
        [
            SpellId.DoubleSpell
        ];

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.Book, 1)
                .AddIngredient(ItemID.FallenStar, 5)
                .AddIngredient(ItemID.Lens, 3)
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }

    /// <summary>
    /// Tier 2 (Hardmode): 13 продвинутых заклинаний (триггеры, Add Mana, Accelerating, Ping-Pong, Luminous Drill).
    /// Дроп: Wall of Flesh, Мех-боссы, Плантера, Голем, Данж/Храм в Хардмоде.
    /// </summary>
    public class VaultSpellGrimoire : NoitaGrimoireBase
    {
        public override string TierLabel => "Alchemical Grimoire — Tier II (The Vault)";
        public override string LoreLine => "Sealed in brass and crystal. Unlocks trigger chains, mana loops, and cutting beams.";
        public override Color AccentColor => new(255, 200, 95);
        public override int GrimoireRarity => ItemRarityID.Pink;
        public override int GrimoireValue => Item.sellPrice(gold: 5);
        public override int SpellsPerOpen => 3;

        public override SpellId[] ProjectilePool =>
        [
            SpellId.SparkBoltTrigger,
            SpellId.LuminousDrill,
            SpellId.SmallTeleportBolt
        ];

        public override SpellId[] ModifierPool =>
        [
            SpellId.AddMana,
            SpellId.HeavyShot,
            SpellId.AcceleratingShot,
            SpellId.ReduceRechargeTime,
            SpellId.PingPongPath,
            SpellId.Boomerang,
            SpellId.CriticalPlus,
            SpellId.ExplosiveShot
        ];

        public override SpellId[] MetaPool =>
        [
            SpellId.TripleSpell,
            SpellId.QuadrupleSpell
        ];
    }

    /// <summary>
    /// Tier 3 (Post-Moon Lord / Mestarien Mestari): 15 культовых спеллов Noita
    /// (Omega Sawblade, Black Hole, Circle of Vigour, Nolla, греческие буквы, Add Trigger, CritOnWet).
    /// Дроп: Mestarien Mestari (100%), Moon Lord, плюс Providence/Polterghast при наличии Calamity.
    /// </summary>
    public class MestariForbiddenGrimoire : NoitaGrimoireBase
    {
        public override string TierLabel => "Forbidden Grimoire — Tier III (Tower of Mastery)";
        public override string LoreLine => "Inscribed by the Master of Masters. Grants Greek letters, triggers, and forbidden arcs.";
        public override Color AccentColor => new(215, 75, 255);
        public override int GrimoireRarity => ItemRarityID.Purple;
        public override int GrimoireValue => Item.sellPrice(gold: 25);
        public override int SpellsPerOpen => 4;

        public override SpellId[] ProjectilePool =>
        [
            SpellId.CircleOfVigour,
            SpellId.OmegaSawblade,
            SpellId.BlackHole,
            SpellId.LuminousDrillTimer
        ];

        public override SpellId[] ModifierPool =>
        [
            SpellId.Nolla,
            SpellId.Homing,
            SpellId.PiercingShot,
            SpellId.OrbitLarpa,
            SpellId.PhasingArc,
            SpellId.MatterEater,
            SpellId.CritOnWet
        ];

        public override SpellId[] MetaPool =>
        [
            SpellId.Alpha,
            SpellId.Gamma,
            SpellId.Tau,
            SpellId.AddTrigger
        ];
    }

    /// <summary>
    /// Tier 4 (God Tier / 33 Orbs): 6 сломанных эндгейм-модификаторов (Divide By 4/10, Chaos Larpa, Bloodlust, Blood to Power, Damage Field).
    /// Без Calamity: дроп с Mestarien Mestari / Moon Lord (редко).
    /// С Calamity / Infernum / Ragnarok: 100% дроп с Devourer of Gods, Yharon и Supreme Calamitas (+ повторный Местари).
    /// </summary>
    public class CodexOfThe33rdOrb : NoitaGrimoireBase
    {
        public override string TierLabel => "Codex of the 33rd Orb — God Tier";
        public override string LoreLine => "The forbidden calculus of true knowledge. Multiplies spells beyond mortal limits.";
        public override Color AccentColor => new(245, 35, 68);
        public override int GrimoireRarity => ItemRarityID.Red;
        public override int GrimoireValue => Item.sellPrice(platinum: 1);
        public override int SpellsPerOpen => 3;

        public override SpellId[] ProjectilePool => [];

        public override SpellId[] ModifierPool =>
        [
            SpellId.ChaosLarpa,
            SpellId.Bloodlust,
            SpellId.BloodToPower,
            SpellId.DamageField
        ];

        public override SpellId[] MetaPool =>
        [
            SpellId.DivideBy4,
            SpellId.DivideBy10
        ];
    }
}