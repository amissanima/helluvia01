#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

public sealed class MestarienScenePass : ModSystem, ICinematicScenePass
{
    public int Priority => 50;

    public bool IsActive => IsDrawingColored;

    public static bool IsDrawingColored
    {
        get
        {
            if (Main.dedServ || Main.gameMenu)
                return false;

            int ringType = ModContent.ProjectileType<AlchemicalHazardRingProjectile>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.type == ringType)
                    return true;
            }

            return false;
        }
    }

    public override void Load()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.RegisterScenePass(this);
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.UnregisterScenePass(this);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        int ringType = ModContent.ProjectileType<AlchemicalHazardRingProjectile>();

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            targetTransform
        );

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.type == ringType && p.ModProjectile is AlchemicalHazardRingProjectile ring)
                ring.DrawRingVisual(sb, targetTransform);
        }

        sb.End();
    }
}