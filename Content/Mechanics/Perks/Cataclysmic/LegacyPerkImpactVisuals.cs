#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed class LegacyPerkImpactVisuals : ModSystem
{
    private const int Capacity = 8;
    private static readonly List<Impact> Impacts = new(Capacity);
    private readonly record struct Impact(Vector2 Center, float Radius, float Angle, uint Started,
        EffectDrawing.LegacyPerkImpactPreset Preset);

    internal static void EmitGlassShatter(Vector2 center, int hitDirection) =>
        Emit(center, 72f, hitDirection < 0 ? MathHelper.Pi : 0f, EffectDrawing.GlassShatterImpact);

    internal static void EmitUnbindingNova(Vector2 center, float hitRadius) =>
        Emit(center, hitRadius, 0f, EffectDrawing.UnbindingNovaImpact);

    private static void Emit(Vector2 center, float radius, float angle, EffectDrawing.LegacyPerkImpactPreset preset)
    {
        if (Main.dedServ)
            return;

        if (Impacts.Count == Capacity)
            Impacts.RemoveAt(0);
        Impacts.Add(new Impact(center, radius, angle, Main.GameUpdateCount, preset));
    }

    public override void PostUpdateEverything()
    {
        uint now = Main.GameUpdateCount;
        for (int i = Impacts.Count - 1; i >= 0; i--)
        {
            Impact impact = Impacts[i];
            if (now - impact.Started >= impact.Preset.Duration)
                Impacts.RemoveAt(i);
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || Impacts.Count == 0)
            return;

        SpriteBatch sb = Main.spriteBatch;
        Matrix transform = Main.GameViewMatrix.TransformationMatrix;
        Rectangle view = EffectDrawing.GetFullViewportRect(transform);
        bool startedBatch = false;
        bool shaderAvailable = true;
        for (int i = Impacts.Count - 1; i >= 0; i--)
        {
            Impact impact = Impacts[i];
            Vector2 at = impact.Center - Main.screenPosition;
            float padding = impact.Radius * 1.3f;
            if (at.X < view.Left - padding || at.X > view.Right + padding ||
                at.Y < view.Top - padding || at.Y > view.Bottom + padding)
                continue;

            if (!startedBatch)
            {
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                    DepthStencilState.None, Main.Rasterizer, null, transform);
                startedBatch = true;
            }

            float age = (Main.GameUpdateCount - impact.Started) / (float)impact.Preset.Duration;
            if (age >= 1f)
                continue;

            EffectDrawing.DrawLegacyPerkImpact(sb, at, impact.Radius, impact.Angle, age, impact.Preset, shaderAvailable);
            shaderAvailable = false;
        }
        if (startedBatch)
            sb.End();
    }

    public override void OnWorldUnload() => Impacts.Clear();
    public override void Unload() => Impacts.Clear();
}
