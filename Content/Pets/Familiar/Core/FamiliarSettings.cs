namespace helluvia01.Content.Pets.Familiar;

// Tuning values in ticks/pixels, separate from the skin and storage implementation.
internal static class FamiliarSettings
{
    public const int ClickWindow = 120, ClickThreshold = 10, MemeDuration = 342, PetDuration = 65;
    public const int MemeCooldown = 60;
    public const int BondCooldown = 1800, IdleSit = 240, IdleSleep = 900;
    public const int ChestRadiusTiles = 60, MaxChestGroup = 32, TransferInterval = 30;
    public const int BagSize = 15, ExpandedBagSize = 25, BagBonusDuration = 15*60*60;
    public const int BondMax = 10000, BondTrust = 1000;
    public const int FilterSize = 5, TaskTimeout = 360;
    public const float InteractionRange = 128, WorkReach = 28, WorkRange = ChestRadiusTiles * 16;
    public const int SensorRadius = 24, SensorBudget = 96;
}
internal enum FamiliarSpeech : byte { None, Pet, Meme, Sorted, Full, FoundOre, FoundChest, Hurt, Victory, Sleep, NeedAttention, Deposited, Cancelled, Fishing, Fed, Rain, Recovered, TestComplete, Danger, Warmer, Colder, NearFind, GotLoot, RareLoot, Delivered, FavoriteFed, Bonded, WorkTorch, WorkPlant, WorkDelivered, Snow, Night, Water, Lava, Stretch, Butterfly, Rest, ManulGreeting, Grumble, ManulBored, ManulHome, ManulSorting, ManulWake, WeaselGift }
internal enum FamiliarTask : byte { Follow, Sort, Deposit, Light, Investigate, Wait, Collect, Deliver, Work, Rest }
