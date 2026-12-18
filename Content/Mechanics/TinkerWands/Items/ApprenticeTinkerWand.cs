using Terraria.ID;
using helluvia01.Content.Mechanics.TinkerWands.Data;

namespace helluvia01.Content.Mechanics.TinkerWands.Items
{
    public class ApprenticeTinkerWand : NoitaWandBase
    {
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";
        public override bool AllowShuffleToggle => true;

        public override WandStats BaseStats => new(
            Name: "Mestari's Prototype Wand",
            Shuffle: false,
            SpellsPerCast: 1,
            BaseCastDelayTicks: 8,
            BaseRechargeTicks: 20,
            ManaMax: 500f,
            ManaChargePerSecond: 240f,
            Capacity: 10,
            BaseSpreadDegrees: 2f
        );
    }
}
