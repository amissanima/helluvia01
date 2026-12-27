#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Particles.Accessories;

/// <summary>
/// Мировой проход отрисовки 90-градусных шлейфов и вспышек смены оси.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class OrthogonalPinionsVisualSystem : ModSystem
{
    public override void Load()
    {
        On_Main.DrawPlayers_AfterProjectiles += DrawOrthogonalTrailsAfterPlayers;
    }

    public override void Unload()
    {
        On_Main.DrawPlayers_AfterProjectiles -= DrawOrthogonalTrailsAfterPlayers;
    }

    private static void DrawOrthogonalTrailsAfterPlayers(On_Main.orig_DrawPlayers_AfterProjectiles orig, Main self)
    {
        orig(self);

        bool anyVisible = false;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead)
                continue;
            var state = p.GetModPlayer<OrthogonalPinionsPlayer>();
            if (state.HasActiveVisuals || state.IsHoveringMidair)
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

            var state = p.GetModPlayer<OrthogonalPinionsPlayer>();
            if (!state.HasActiveVisuals && !state.IsHoveringMidair)
                continue;

            var vis = state.VisibleVisual ?? state.ActiveProfile?.Visual ?? OrthogonalVisualProfile.Default;

            if (state.TrailNodes.Count >= 2)
                EffectDrawing.DrawOrthogonalFlightTrail(sb, state.TrailNodes, vis);

            var snaps = state.TurnSnaps;
            for (int k = 0; k < snaps.Count; k++)
                EffectDrawing.DrawOrthogonalTurnSnap(sb, snaps[k], vis);

            if (state.IsHoveringMidair && state.VisibleVisual is not null)
                EffectDrawing.DrawOrthogonalHoverLock(sb, p.Center, vis);
        }

        sb.End();
    }
}

/// <summary>
/// Лёгкий слой свечения на самих крыльях (только DrawDataCache, без смены SpriteBatch).
/// </summary>
public sealed class OrthogonalPinionsDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Wings);

    public override bool GetDefaultVisibility(PlayerDrawSet info) =>
        !Main.dedServ
        && !info.headOnlyRender
        && info.shadow == 0f
        && !info.drawPlayer.dead
        && !info.drawPlayer.invis
        && info.drawPlayer.GetModPlayer<AccessoryPlayer>().GetVisual<OrthogonalPinionsProfile>() != null;

    protected override void Draw(ref PlayerDrawSet info)
    {
        Player p = info.drawPlayer;
        var profile = p.GetModPlayer<AccessoryPlayer>().GetVisual<OrthogonalPinionsProfile>();
        if (profile is null)
            return;

        var state = p.GetModPlayer<OrthogonalPinionsPlayer>();
        var vis = profile.Visual;
        float t = Main.GlobalTimeWrappedHourly;
        float pulse = 0.80f + 0.20f * MathF.Sin(t * 5.2f);

        Color glowCol = OrthogonalAxisSolver.IsVertical(state.CurrentDirection)
            ? vis.VerticalColor
            : vis.PrimaryColor;

        Vector2 backPos = p.MountedCenter + info.Position - p.position - Main.screenPosition
            + new Vector2(-p.direction * 8f, -2f * p.gravDir);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ray = EffectDrawing.ElongatedNeedleRay;

        // Мягкий ореол за спиной
        info.DrawDataCache.Add(new DrawData(
            bloom,
            backPos,
            null,
            EffectDrawing.Emission(glowCol, vis.BloomIntensity * pulse),
            0f,
            bloom.Size() * 0.5f,
            52f / bloom.Width,
            SpriteEffects.None,
            0));

        // При активном движении рисуем острую стрелку-вектор вдоль текущей оси
        if (state.CurrentDirection != OrthogonalDirection.None)
        {
            float rot = OrthogonalAxisSolver.ToRotation(state.CurrentDirection);
            Vector2 nose = p.MountedCenter + info.Position - p.position - Main.screenPosition
                + rot.ToRotationVector2() * 14f;

            info.DrawDataCache.Add(new DrawData(
                ray,
                nose,
                null,
                EffectDrawing.Emission(glowCol, 0.72f),
                rot,
                new Vector2(0f, ray.Height * 0.5f),
                new Vector2(36f / ray.Width, 10f / ray.Height),
                SpriteEffects.None,
                0));

            info.DrawDataCache.Add(new DrawData(
                ray,
                nose,
                null,
                EffectDrawing.Emission(vis.CoreColor, 0.90f),
                rot,
                new Vector2(0f, ray.Height * 0.5f),
                new Vector2(26f / ray.Width, 4f / ray.Height),
                SpriteEffects.None,
                0));
        }
    }
}
