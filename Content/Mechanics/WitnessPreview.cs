using System.Globalization;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Projectiles;

namespace helluvia01.Content.Mechanics;

public sealed class WitnessPreview : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "witness";
    public override string Usage => "/witness <0..100 | scene | mask | fracture | fire | reload | eyes>";
    public override string Description => "Preview The Last Witness in single player.";
    public override void Action(CommandCaller caller,string input,string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || args.Length != 1) throw new UsageException(Usage);
        Player p = caller.Player;
        WitnessPlayer state = p.GetModPlayer<WitnessPlayer>();
        Vector2 aim = (Main.MouseWorld-p.Center).SafeNormalize(Vector2.UnitX);
        if (int.TryParse(args[0],NumberStyles.None,CultureInfo.InvariantCulture,out int percent) && percent is >= 0 and <= 100)
        {
            WitnessNightmare.PreviewScene = percent > 0;
            WitnessNightmare.PreviewMask = false;
            state.Scar = Main.MouseWorld;
            state.ScarAge = 0;
            state.Distortion = percent / 100f;
            return;
        }
        switch (args[0])
        {
            case "scene":
            case "mask":
            case "fracture":
                WitnessNightmare.PreviewScene = true;
                WitnessNightmare.PreviewMask = args[0] == "mask";
                state.Distortion = args[0] == "scene" ? 1 : .6f;
                state.Scar = Main.MouseWorld;
                state.ScarAge = 0;
                break;
            case "fire":
            case "reload":
                if (p.HeldItem.ModItem is not TheLastWitness) throw new UsageException("Hold The Last Witness.");
                Projectile.NewProjectile(p.GetSource_Misc(Command),p.Center,aim,
                    ModContent.ProjectileType<WitnessHoldout>(),0,0,p.whoAmI,args[0] == "reload" ? 84 : 0);
                break;
            case "eyes":
                NPC victim = WitnessGaze.SelectTarget(p);
                if (victim == null) throw new UsageException("Aim at an enemy.");
                Projectile.NewProjectile(p.GetSource_Misc(Command),victim.Center,Vector2.Zero,
                    ModContent.ProjectileType<WitnessGaze>(),0,0,p.whoAmI,victim.whoAmI,victim.type);
                break;
            default: throw new UsageException(Usage);
        }
    }
}
