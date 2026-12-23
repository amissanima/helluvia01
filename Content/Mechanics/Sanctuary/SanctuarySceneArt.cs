#nullable disable
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed class SanctuarySceneArt : ModSystem
{
    internal static IReadOnlyList<Vector2> LightAnchors=>SanctuaryDecorPlacements.Lights;
    internal static IReadOnlyList<Vector2> CrossAnchors=>SanctuaryDecorPlacements.CrossLights;
    private static Asset<Texture2D> threshold;
    public override void Load()
    {
        if(!Main.dedServ)
            threshold=ModContent.Request<Texture2D>(SanctuaryMaterialArt.AssetRoot+"Threshold",AssetRequestMode.ImmediateLoad);
    }
    public override void Unload()
    {
        threshold=null;
        SanctuaryDecorPlacements.Lights.Clear();
        SanctuaryDecorPlacements.CrossLights.Clear();
        SanctuaryDecorPlacements.Landings.Clear();
    }
    internal static bool DrawPlatform(int i,int j,SpriteBatch batch)
        => !SanctuaryDecorPlacements.Landings.ContainsKey(new Point(i,j));

    internal static void DrawLips(SpriteBatch batch)
    {
        var east=SanctuaryLayout.Shafts[2];
        Vector2 start=new Vector2(east.Left*16,0)-Main.screenPosition;
        batch.Draw(threshold.Value,start+new Vector2(0,SanctuaryLayout.Floor*16),Color.White);
        batch.Draw(threshold.Value,start+new Vector2(0,east.Top*16),new Rectangle(0,0,64,16),Color.White);
    }
}
