using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Particles.Equipment;

namespace helluvia01.Content.Mechanics.Equipment;

public sealed class EquipmentMaterialPlayer : ModPlayer
{
    public override void TransformDrawData(ref PlayerDrawSet drawInfo) => EquipmentMaterialSystem.AppendOverlays(ref drawInfo);
}
