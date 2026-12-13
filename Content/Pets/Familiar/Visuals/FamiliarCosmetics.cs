using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ModLoader;

namespace helluvia01.Content.Pets.Familiar;

internal enum FamiliarAccessory : byte { None, Bow, Flower, Star }
internal static class FamiliarCosmetics
{
    public static readonly Color DefaultLantern=new(255,200,108);
    public static Color LegacyLantern(int tint)=>tint switch
    {
        1=>new Color(255,154,186),
        2=>new Color(164,210,255),
        _=>DefaultLantern
    };
    public static Color LanternSprite(Color color)=>color==DefaultLantern?Color.White:color;
    // These are transparent overlays, not replacement body sheets. The source rectangle,
    // pivot, rotation, scale and flip exactly match the current animation frame.
    public static Texture2D Overlay(FamiliarSkin skin,string clip,FamiliarAccessory accessory)
    {
        if(accessory==FamiliarAccessory.None)return null;
        string path="helluvia01/"+skin.Profile.Folder+"/Cosmetics/"+accessory+"/"+clip;
        return ModContent.HasAsset(path)?ModContent.Request<Texture2D>(path).Value:null;
    }
}
