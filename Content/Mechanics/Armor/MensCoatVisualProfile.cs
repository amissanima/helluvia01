#nullable enable
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Mechanics.Equipment;

namespace helluvia01.Content.Mechanics.Armor;

public enum ClothPattern { Stars, Aurora, Glass }
public sealed record MensCoatVisualProfile(string Asset, ClothPattern Pattern,
    WeepingVeilVisualProfile Cloth, EquipmentMaterialProfile Material)
{
    public float EmbroideryStrength { get; init; } = .52f;
    public int StarCount { get; init; } = 16;
}
public interface IHasMensCoat { MensCoatVisualProfile CoatVisual { get; } }
