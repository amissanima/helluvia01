using helluvia01.Content.Mechanics.Tower.Runtime;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.HolyMountain;

public sealed class HolyMountainDebugCommand : ModCommand
{
    public override string Command => "holywork";
    public override CommandType Type => CommandType.Chat;
    public override string Usage => "/holywork [enter | exit | status | visuals | decor | air | ritual]";
    public override string Description => "Test the Holy Mountain geometry in singleplayer.";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            caller.Reply("Holy Mountain prototype is singleplayer only.", Color.OrangeRed);
            return;
        }

        bool active = SubworldSystem.IsActive<HolyMountainSubworld>();
        switch (args.Length == 0 ? "enter" : args[0].ToLowerInvariant())
        {
            case "enter":
                if (active || TowerRunSystem.IsInTowerSubworld)
                {
                    caller.Reply("Leave the current subworld first.", Color.OrangeRed);
                    return;
                }
                SubworldSystem.Enter<HolyMountainSubworld>();
                break;
            case "exit":
                if (active)
                    SubworldSystem.Exit();
                else
                    caller.Reply("Not in Holy Mountain.");
                break;
            case "visuals":
                if (!active)
                {
                    caller.Reply("Enter Holy Mountain first.", Color.OrangeRed);
                    break;
                }
                HolyMountainSanctuaryArt.Enabled = !HolyMountainSanctuaryArt.Enabled;
                caller.Reply($"Sanctuary effects: {(HolyMountainSanctuaryArt.Enabled ? "on" : "off")}.", Color.Gold);
                break;
            case "decor":
                if (!active)
                {
                    caller.Reply("Enter Holy Mountain first.", Color.OrangeRed);
                    break;
                }
                HolyMountainSceneArt.Enabled = !HolyMountainSceneArt.Enabled;
                caller.Reply($"Scene props: {(HolyMountainSceneArt.Enabled ? "on" : "off")}.", Color.Gold);
                break;
            case "air":
                if (!active)
                {
                    caller.Reply("Enter Holy Mountain first.", Color.OrangeRed);
                    break;
                }
                HolyMountainAmbientSystem.AirEffectsEnabled = !HolyMountainAmbientSystem.AirEffectsEnabled;
                caller.Reply($"Dust and haze: {(HolyMountainAmbientSystem.AirEffectsEnabled ? "on" : "off")}.", Color.Gold);
                break;
            case "ritual":
                if (!active)
                {
                    caller.Reply("Enter Holy Mountain first.", Color.OrangeRed);
                    break;
                }
                HolyMountainRitualArt.Enabled = !HolyMountainRitualArt.Enabled;
                caller.Reply($"Azoth ritual effects: {(HolyMountainRitualArt.Enabled ? "on" : "off")}.", Color.Gold);
                break;
            case "status":
                caller.Reply(active ? "Holy Mountain: geometry prototype." : "Holy Mountain inactive.");
                break;
            default:
                caller.Reply(Usage);
                break;
        }
    }
}
