#nullable enable
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Runtime;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Tower.Debug;

public sealed class TowerDebugCommand : ModCommand
{
    public override string Command => "tower";
    public override CommandType Type => CommandType.World;
    public override string Usage => "/tower [tp | floor <1-10> | clear | time <seconds> | sanctum]";
    public override string Description => "Debug commands for locating and testing the Crimson Spire.";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (TowerRunSystem.TowerMonumentBounds.IsEmpty)
        {
            caller.Reply("No Crimson Spire found in this world. Generate a new world first.", Color.OrangeRed);
            return;
        }

        string sub = args.Length > 0 ? args[0].ToLowerInvariant() : "tp";

        switch (sub)
        {
            case "tp":
            case "find":
            {
                TowerRunSystem.DebugTeleportToEntrance(caller.Player);
                Point ent = TowerRunSystem.OutsideEntranceTile;
                caller.Reply($"Teleported to Crimson Spire entrance at ({ent.X}, {ent.Y}).", new Color(255, 205, 70));
                break;
            }

            case "floor":
            {
                if (args.Length < 2 || !int.TryParse(args[1], out int floor) || floor < 1 || floor > TowerFloorRegistry.FloorCount)
                {
                    caller.Reply($"Specify a valid floor: 1..{TowerFloorRegistry.FloorCount}", Color.OrangeRed);
                    return;
                }

                TowerRunSystem.DebugJumpToFloor(caller.Player, floor);
                caller.Reply($"Entered Floor {floor}.", new Color(115, 235, 255));
                break;
            }

            case "clear":
            {
                if (!TowerRunSystem.IsRunActive)
                {
                    caller.Reply("No active Tower run to clear.", Color.OrangeRed);
                    return;
                }

                TowerRunSystem.DebugForceClearFloor();
                caller.Reply($"Floor {TowerRunSystem.CurrentFloorIndex} force-cleared. Seal broken.", new Color(115, 235, 255));
                break;
            }

            case "time":
            {
                if (!TowerRunSystem.IsRunActive)
                {
                    caller.Reply("No active Tower run.", Color.OrangeRed);
                    return;
                }

                int seconds = (args.Length >= 2 && int.TryParse(args[1], out int parsed)) ? parsed : 5;
                TowerRunSystem.DebugSetRemainingSeconds(seconds);
                caller.Reply($"Floor timer set to {seconds}s.", new Color(245, 45, 75));
                break;
            }

            case "sanctum":
            {
                TowerRunSystem.DebugGrantRandomSanctum();
                caller.Reply($"Granted random Sanctum pair. Active modifiers: {TowerRunSystem.ActiveSanctumModifiers.Count}", new Color(255, 205, 70));
                break;
            }

            default:
                caller.Reply($"Unknown subcommand. Usage: {Usage}", Color.OrangeRed);
                break;
        }
    }
}