using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.Mechanics.Sanctuary;

// Development command for the single-player sanctuary. Remove this file for release.
public sealed class OfferingProbe : ModCommand
{
    public override string Command => "offertest";
    public override CommandType Type => CommandType.Chat;
    public override string Usage => "/offertest <0..5>";
    public override string Description => "Тест скверны на выбранной вещи. 0 снимает метку.";
    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || !SanctuaryAccess.Active)
        {
            caller.Reply("Войди в святилище в одиночной игре.", Color.Orange);
            return;
        }
        if (args.Length != 1 || !int.TryParse(args[0], out int tier) || tier < 0 || tier > 5)
        {
            caller.Reply(Usage, Color.Orange);
            return;
        }
        Player player = caller.Player;
        Item item = player.HeldItem;
        if (player.selectedItem < 0 || player.selectedItem >= 10 || !Main.mouseItem.IsAir || item.IsAir)
        {
            caller.Reply("Выбери вещь в одном из десяти слотов быстрой панели. Курсор должен быть пуст.", Color.Orange);
            return;
        }
        if (item.favorited)
        {
            caller.Reply($"{item.Name} в избранном. Сними отметку и повтори команду.", Color.Orange);
            return;
        }
        if (item.ModItem is ISanctuaryOfferingItem fixedOffering)
        {
            caller.Reply($"У предмета «{item.Name}» задан постоянный тир {fixedOffering.OfferingTier}.", Color.Orange);
            return;
        }
        if (item.maxStack != 1 || item.stack != 1 || item.ModItem is Terraria.ModLoader.Default.UnloadedItem)
        {
            caller.Reply("Выбери одиночную вещь, которую нельзя сложить в стопку.", Color.Orange);
            return;
        }
        if (!SanctuaryItemAlignment.TrySetLevel(item, -tier))
        {
            caller.Reply("Не удалось изменить уровень скверны.", Color.Orange);
            return;
        }
        caller.Reply(tier == 0 ? $"«{item.Name}» — метка снята."
            : $"«{item.Name}» — скверна {tier}/5, +{SanctuaryOfferings.Value(tier)} к шкале при подношении.",
            Color.LightSkyBlue);
    }
}
