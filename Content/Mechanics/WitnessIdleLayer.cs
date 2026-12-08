using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Projectiles;

namespace helluvia01.Content.Mechanics;

public sealed class WitnessIdleLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.ArmOverItem);
    public override bool GetDefaultVisibility(PlayerDrawSet info) => info.shadow == 0 && !info.drawPlayer.dead
        && info.drawPlayer.HeldItem.ModItem is TheLastWitness
        && info.drawPlayer.ownedProjectileCounts[ModContent.ProjectileType<WitnessHoldout>()] == 0;
    protected override void Draw(ref PlayerDrawSet info)
    {
        var p = info.drawPlayer;
        float intensity = p.GetModPlayer<WitnessPlayer>().Visual;
        var texture = WitnessArt.Get("weapon/revolver");
        Vector2 aim = new Vector2(p.direction,.24f * p.gravDir).SafeNormalize(Vector2.UnitX);
        Vector2 hand = p.Center + new Vector2(5*p.direction,6*p.gravDir) + info.Position-p.position-Main.screenPosition;
        WitnessRevolverArt.Draw(texture,texture.Size()*new Vector2(.15f,.79f),hand,aim.ToRotation(),
            p.direction < 0 ^ p.gravDir < 0,info.colorArmorBody,intensity,0,0,info.DrawDataCache);
    }
}
