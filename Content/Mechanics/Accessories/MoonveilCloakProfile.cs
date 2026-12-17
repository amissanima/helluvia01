using Microsoft.Xna.Framework;
using helluvia01.Content.Mechanics.Equipment;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed record MoonveilCloakProfile : WardrobeAccessoryProfile
{
    public static readonly MoonveilCloakProfile Default = new();
    public WeepingVeilVisualProfile Cloth { get; init; } = new(
        Segments: 21, SegmentLength: 1.9f, ClothWidth: 30f,
        AnchorX: 7f, AnchorY: -9f, Drag: .90f, Gravity: .19f,
        Wind: .075f, ConstraintIterations: 8, Opacity: 1f, ResetDistance: 110f);
    public float EmbroideryEmission { get; init; } = .24f;
    public override string EquipTextureSuffix => "_Back";
    private MoonveilCloakProfile() { Material = new(new Color(149, 133, 216), new Color(246, 208, 150), new Color(255, 242, 207), .50f, .80f, .22f, .24f, 1f); }
}
