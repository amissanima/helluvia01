#nullable enable
namespace helluvia01.Content.Mechanics.Equipment;

/// <summary>Opt-in material contract, shared by armor and wearable accessories.
/// The mask lives beside its equipment atlas: ItemName_Body_Mask.png, etc.</summary>
public interface IHasEquipmentMaterial
{
    EquipmentMaterialProfile? Material { get; }
    string EquipTextureSuffix { get; }
}
