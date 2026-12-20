#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Configs;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaScenePass
{
    private RenderTarget2D? _refugeWorld;
    private BlendState? _refugeMaskBlend;

    internal bool RubyAccentActive => RubyAccentStretch > 0f;
    internal float RubyAccentStretch => AccentStretch(FindRefuge());

    private static float AccentStretch(MinaAmuletWardOrbProjectile? ward) =>
        ward is { RubyAccentStretch: > 0f and var stretch } &&
        !ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes &&
        Vector2.DistanceSquared(Main.LocalPlayer.Center, ward.Core) <= 2800f * 2800f ? stretch : 0f;

    private static MinaAmuletWardOrbProjectile? FindRefuge()
    {
        if (Main.dedServ || Main.gameMenu) return null;
        MinaAmuletWardOrbProjectile? nearest = null;
        float distance = float.PositiveInfinity;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.ModProjectile is not MinaAmuletWardOrbProjectile { RefugeVisible: true } ward) continue;
            float candidate = Vector2.DistanceSquared(Main.LocalPlayer.Center, ward.Core);
            if (candidate >= distance) continue;
            distance = candidate;
            nearest = ward;
        }
        return nearest;
    }

    // Save only the visible part of the unwarped, pre-cinematic refuge before ping-pong overwrites it.
    internal Rectangle PreserveRefugeWorld(SpriteBatch sb, RenderTarget2D source)
    {
        if (FindRefuge() is not { } ward) return Rectangle.Empty;
        Vector2 pad = (new Vector2(source.Width, source.Height) - new Vector2(Main.screenWidth, Main.screenHeight)) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 center = Vector2.Transform(ward.Core - Main.screenPosition, view) + pad;
        const float radius = MinaAmuletWardOrbProjectile.RefugeRadius;
        Vector2 extent = Main.GameViewMatrix.Zoom * radius;
        int left = (int)MathF.Floor(center.X - extent.X), top = (int)MathF.Floor(center.Y - extent.Y);
        int right = (int)MathF.Ceiling(center.X + extent.X), bottom = (int)MathF.Ceiling(center.Y + extent.Y);
        Rectangle crop = Rectangle.Intersect(new Rectangle(left, top, right - left, bottom - top), source.Bounds);
        if (crop.Width <= 0 || crop.Height <= 0) return Rectangle.Empty;

        GraphicsDevice device = source.GraphicsDevice;
        if (_refugeWorld == null || _refugeWorld.IsDisposed || _refugeWorld.Width < crop.Width || _refugeWorld.Height < crop.Height)
        {
            _refugeWorld?.Dispose();
            // Round up allocation, not the sampling rectangle, so camera zoom doesn't resize every frame.
            _refugeWorld = new RenderTarget2D(device, (crop.Width + 127) & ~127, (crop.Height + 127) & ~127);
        }
        device.SetRenderTarget(_refugeWorld);
        device.Clear(Color.Transparent);
        Texture2D disc = IrisDisc();
        sb.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
        sb.Draw(disc, center - crop.TopLeft(), null, Color.White, 0f, disc.Size() * 0.5f,
            extent * 2f / disc.Size(), SpriteEffects.None, 0f);
        sb.End();

        // Retain the disc's feathered alpha and multiply the raw RGB by that alpha.
        _refugeMaskBlend ??= new BlendState
        {
            ColorSourceBlend = Blend.DestinationAlpha, ColorDestinationBlend = Blend.Zero,
            AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One
        };
        sb.Begin(SpriteSortMode.Deferred, _refugeMaskBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        sb.Draw(source, Vector2.Zero, crop, Color.White);
        sb.End();
        return crop;
    }

    internal void DrawBattleGuides(SpriteBatch sb, Rectangle crop, Matrix worldToOutput, Matrix captureToOutput,
        Vector2 viewportOrigin, Vector2 viewportSize)
    {
        MinaAmuletWardOrbProjectile? ward = FindRefuge();
        bool hasDash = TryGetActiveBoss(out var boss) && boss.CurrentDashTell != MinaTheWitchBoss.DashTell.None;
        if (ward is null && !hasDash) return;
        if (ward is not null && crop.Width > 0 && _refugeWorld is not null)
        {
            BeginGuides(sb, captureToOutput);
            float calm = MathHelper.Lerp(0.76f, 0.97f, ward.RefugeUrgency) * ward.RefugePresence;
            sb.Draw(_refugeWorld, crop.TopLeft(), new Rectangle(0, 0, crop.Width, crop.Height), Color.White * calm);
            sb.End();
        }

        Vector2 tip = Vector2.Zero, direction = Vector2.Zero;
        bool offscreen = ward is not null && TryRefugeDirection(Vector2.Transform(ward.Core - Main.screenPosition, worldToOutput),
            viewportOrigin, viewportSize, out tip, out direction);
        BeginGuides(sb, worldToOutput);
        if (hasDash) boss!.DrawDashTell(sb);
        if (ward is not null)
        {
            Vector2 center = ward.Core - Main.screenPosition;
            const float radius = MinaAmuletWardOrbProjectile.RefugeRadius;
            // Keep the charging light above the preserved world, but below the exact rim.
            ward.DrawRecallCharge(sb);
            if (!offscreen)
                EffectDrawing.DrawMinaRefugeGlyphs(sb, center, radius, ward.RefugeAge, ward.RefugePresence);
            EffectDrawing.DrawMinaRefugeRim(sb, center, radius, ward.RefugeUrgency, ward.RefugePresence);
        }
        sb.End();

        if (ward is not null && offscreen)
        {
            BeginGuides(sb, Matrix.Identity);
            EffectDrawing.DrawMinaRefugeChevron(sb, tip, direction, 12f, ward.RefugePresence * (0.78f + 0.22f * ward.RefugeUrgency));
            sb.End();
        }
    }

    internal static bool TryRefugeDirection(Vector2 core, Vector2 viewportOrigin, Vector2 viewportSize,
        out Vector2 tip, out Vector2 direction)
    {
        tip = direction = Vector2.Zero;
        Vector2 center = viewportOrigin + viewportSize * 0.5f;
        Vector2 delta = core - center;
        Vector2 half = viewportSize * 0.5f;
        if (MathF.Abs(delta.X) <= half.X && MathF.Abs(delta.Y) <= half.Y) return false;
        Vector2 inset = Vector2.Max(Vector2.One, half - new Vector2(28f));
        float scale = Math.Max(MathF.Abs(delta.X) / inset.X, MathF.Abs(delta.Y) / inset.Y);
        tip = center + delta / scale;
        direction = delta.SafeNormalize(Vector2.UnitX);
        return true;
    }

    private static void BeginGuides(SpriteBatch sb, Matrix transform) =>
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);

    // Retro/Trippy direct lighting skips the capture path; the geometry is still shown.
    public override void PostDrawTiles()
    {
        if (Main.drawToScreen && !Main.dedServ && !Main.gameMenu)
            DrawBattleGuides(Main.spriteBatch, Rectangle.Empty, Main.GameViewMatrix.TransformationMatrix,
                Matrix.Identity, Vector2.Zero, new Vector2(Main.screenWidth, Main.screenHeight));
    }
}
