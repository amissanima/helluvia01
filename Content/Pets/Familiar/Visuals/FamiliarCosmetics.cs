using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ModLoader;

namespace helluvia01.Content.Pets.Familiar;

internal enum FamiliarAccessory : byte { None, Bow, Flower, Star }
internal enum FamiliarLanternTint : byte { Amber, Rose, Moon }

internal static class FamiliarCosmetics
{
    public static Color Lantern(FamiliarLanternTint tint)=>tint switch
    {
        FamiliarLanternTint.Rose=>new Color(255,154,186),
        FamiliarLanternTint.Moon=>new Color(164,210,255),
        _=>new Color(255,218,148)
    };
    public static Color LanternSprite(FamiliarLanternTint tint)=>tint==FamiliarLanternTint.Amber?Color.White:Lantern(tint);
    // These are transparent overlays, not replacement body sheets. The source rectangle,
    // pivot, rotation, scale and flip exactly match the current animation frame.
    public static Texture2D Overlay(FamiliarSkin skin,string clip,FamiliarAccessory accessory)
    {
        if(accessory==FamiliarAccessory.None || skin.Id!=FamiliarSkins.DefaultId)return null;
        string path="helluvia01/"+skin.Profile.Folder+"/Cosmetics/"+accessory+"/"+clip;
        return ModContent.HasAsset(path)?ModContent.Request<Texture2D>(path).Value:null;
    }
}
