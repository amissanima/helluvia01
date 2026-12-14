namespace helluvia01.Content.Mechanics.Armor;

public sealed record FawnBonnetProfile : ModArmorProfile
{
    public static readonly FawnBonnetProfile Default = new();
    private FawnBonnetProfile() { Slot = ArmorSlot.Head; Vanity = true; }
}
