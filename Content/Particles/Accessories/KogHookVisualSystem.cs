#nullable enable
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Particles.Accessories;

[Autoload(Side = ModSide.Client)]
public sealed class KogHookVisualSystem : ModSystem
{
    public override void Load()
    {
        On_Main.DrawPlayers_AfterProjectiles += DrawHooksAfterPlayers;
    }

    public override void Unload()
    {
        On_Main.DrawPlayers_AfterProjectiles -= DrawHooksAfterPlayers;
    }

    private static void DrawHooksAfterPlayers(On_Main.orig_DrawPlayers_AfterProjectiles orig, Main self)
    {
        orig(self);

        bool anyVisible = false;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p.active && !p.dead && p.GetModPlayer<KogHookPlayer>().HasActiveVisuals)
            {
                anyVisible = true;
                break;
            }
        }

        if (!anyVisible)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix);

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead)
                continue;

            var hook = p.GetModPlayer<KogHookPlayer>();
            if (!hook.HasActiveVisuals)
                continue;

            var vis = hook.ActiveVisual;
            var phys = hook.ActiveProfile?.Physics ?? KogHookProfile.Default.Physics;

            if (hook.IsHookActive)
            {
                float speedRatio = p.velocity.Length() / System.Math.Max(1f, phys.HookDragSpeed);
                EffectDrawing.DrawKogHookTether(
                    sb,
                    p.MountedCenter,
                    hook.HookPos,
                    hook.State,
                    speedRatio,
                    hook.DurationRemainingRatio,
                    vis);
            }

            var impacts = hook.Impacts;
            for (int k = 0; k < impacts.Count; k++)
            {
                var fx = impacts[k];
                float t = fx.Age / (float)System.Math.Max(1, fx.MaxAge);
                EffectDrawing.DrawKogHookImpact(sb, fx.WorldPos, fx.Angle, t, fx.Unhookable, vis);
            }
        }

        sb.End();
    }
}