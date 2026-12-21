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

    private RenderTarget2D? _voidAbyssRtA;
    private RenderTarget2D? _voidAbyssRtB;
    private RenderTarget2D? _voidAbyssActive;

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

    private void PrepareVoidAbyssTarget(SpriteBatch sb, RenderTarget2D source)
    {
        _voidAbyssActive = null;
        if (!EffectDrawing.HasVoidConeShader) return;
        if (!TryGetActiveBoss(out var boss) || boss.BlackWard is not { BlackSpectacleVisible: true } blackWard)
            return;

        GraphicsDevice gd = source.GraphicsDevice;
        int w = source.Width;
        int h = source.Height;
        if (w <= 0 || h <= 0) return;

        if (_voidAbyssRtA == null || _voidAbyssRtA.IsDisposed || _voidAbyssRtA.Width != w || _voidAbyssRtA.Height != h)
        {
            _voidAbyssRtA?.Dispose();
            _voidAbyssRtA = new RenderTarget2D(gd, w, h);
        }
        if (_voidAbyssRtB == null || _voidAbyssRtB.IsDisposed || _voidAbyssRtB.Width != w || _voidAbyssRtB.Height != h)
        {
            _voidAbyssRtB?.Dispose();
            _voidAbyssRtB = new RenderTarget2D(gd, w, h);
        }

        float padX = (w - Main.screenWidth) * 0.5f;
        float padY = (h - Main.screenHeight) * 0.5f;
        Matrix targetTransform = Main.GameViewMatrix.TransformationMatrix * Matrix.CreateTranslation(padX, padY, 0f);

        gd.SetRenderTarget(_voidAbyssRtA);
        gd.Viewport = new Viewport(0, 0, w, h);
        gd.ScissorRectangle = new Rectangle(0, 0, w, h);
        gd.Clear(Color.Black);

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, targetTransform);
        blackWard.DrawBlackAbyssElementsOnly(sb);
        sb.End();

        if (blackWard.VoidSortIntensity > 0.005f &&
            EffectDrawing.ApplyPixelSortPass(
                _voidAbyssRtA, _voidAbyssRtB,
                worldCenter: blackWard.Projectile.Center,
                intensity: blackWard.VoidSortIntensity,
                angle: blackWard.VoidSortAngle,
                threshold: 0.07f,
                streakLength: blackWard.VoidSortStreak))
        {
            _voidAbyssActive = _voidAbyssRtB;
        }
        else
        {
            _voidAbyssActive = _voidAbyssRtA;
        }
    }

    internal Rectangle PreserveRefugeWorld(SpriteBatch sb, RenderTarget2D source)
    {
        CaptureGlass(sb, source);
        PrepareVoidAbyssTarget(sb, source);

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
            _refugeWorld = new RenderTarget2D(device, (crop.Width + 127) & ~127, (crop.Height + 127) & ~127);
        }
        device.SetRenderTarget(_refugeWorld);
        device.Clear(Color.Transparent);
        Texture2D disc = IrisDisc();
        sb.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
        sb.Draw(disc, center - crop.TopLeft(), null, Color.White, 0f, disc.Size() * 0.5f,
            extent * 2f / disc.Size(), SpriteEffects.None, 0f);
        sb.End();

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
        bool hasBoss = TryGetActiveBoss(out var boss);
        bool hasDash = hasBoss && boss!.CurrentDashTell != MinaTheWitchBoss.DashTell.None;
        bool hasPhase2Compass = hasBoss && boss!.IsPhase2RushActive && Main.LocalPlayer is { active: true, dead: false };
        bool hasStaggerSpeech = hasBoss && boss!.IsPhase2Staggered;
        var ivory = boss?.WhiteWard;
        bool hasIvory = ivory?.WhiteGuidesVisible == true;
        if (ivory?.WhiteFieldActive == true)
            IvoryOverlay(sb, Matrix.CreateScale(viewportSize.X/Main.screenWidth,viewportSize.Y/Main.screenHeight,1f) *
                Matrix.CreateTranslation(viewportOrigin.X,viewportOrigin.Y,0f));
        if (ward is null && !hasDash && !hasIvory && !hasPhase2Compass && !hasStaggerSpeech) return;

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
        if (ward is { Scattered: true } && AccentStretch(ward) <= 0f)
            ward.DrawRefugeRimRays(sb, worldToOutput);
        BeginGuides(sb, worldToOutput);
        if (hasIvory) ivory!.DrawWhiteGuides(sb);
        if (hasPhase2Compass)
        {
            Player lp = Main.LocalPlayer;
            int activeSector = boss!.GetActivePhase2DisplaySector(lp.Center, out bool sectorLocked);
            int heldSector = MinaTheWitchBoss.GetSectorFromHeldWASD(lp);
            bool palmWarn = boss.PalmWarningTicks > 0 || (boss.CurrentDashTell == MinaTheWitchBoss.DashTell.Palm && boss.IsPalmLaunchFlash);
            float warnP = boss.PalmWarningTicks > 0 ? boss.PalmWarningProgress : (palmWarn ? 1f : 0f);
            EffectDrawing.DrawMinaPhase2SectorCompass(
                sb,
                lp.Center,
                activeSector,
                heldSector,
                sectorLocked,
                palmWarn,
                warnP,
                boss.Phase2DriveProgress,
                boss.Phase2CompassAlpha,
                MinaTheWitchBoss.SectorComboLabels
            );
        }
        if (hasDash) boss!.DrawDashTell(sb);
        if (hasStaggerSpeech)
            EffectDrawing.DrawMinaStaggerSpeech(sb, boss!.NPC.Center, boss.Phase2StaggerProgress);
        if (ward is not null)
        {
            Vector2 center = ward.Core - Main.screenPosition;
            const float radius = MinaAmuletWardOrbProjectile.RefugeRadius;
            ward.DrawRecallCharge(sb);
            if (!offscreen)
                EffectDrawing.DrawMinaRefugeGlyphs(sb, center, radius, ward.RefugeAge, ward.RefugePresence);
            EffectDrawing.DrawMinaRefugeRim(sb, center, radius, ward.RefugeUrgency, ward.RefugePresence);
        }
        sb.End();

        if (hasDash && boss!.VoidSkyActive)
        {
            float starProgress = boss.PalmWarningTicks > 0
                ? boss.PalmWarningProgress
                : (boss.CurrentDashTell == MinaTheWitchBoss.DashTell.Palm && boss.IsPalmLaunchFlash ? 1f : -1f);
            if (starProgress >= 0f)
            {
                BeginGuides(sb, Matrix.Identity);
                EffectDrawing.DrawMinaBlackSphereCrossFlareStars(
                    sb,
                    boss.NPC.Center,
                    Main.LocalPlayer.Center,
                    viewportOrigin,
                    viewportSize,
                    worldToOutput,
                    starProgress,
                    opacity: boss.PalmWarningTicks > 0 ? 1f : 0.80f
                );
                sb.End();
            }
        }
        else if (hasDash && boss!.PalmWarningTicks > 0 &&
            TryRefugeDirection(Vector2.Transform(boss.NPC.Center - Main.screenPosition, worldToOutput),
                viewportOrigin, viewportSize, out Vector2 dashTip, out Vector2 dashDir))
        {
            BeginGuides(sb, Matrix.Identity);
            EffectDrawing.DrawMinaPalmWarning(sb, dashTip - dashDir * 24f, boss.PalmWarningProgress, 0.55f);
            sb.End();
        }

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

    public override void PostDrawTiles()
    {
        if (Main.drawToScreen && !Main.dedServ && !Main.gameMenu)
            DrawBattleGuides(Main.spriteBatch, Rectangle.Empty, Main.GameViewMatrix.TransformationMatrix,
                Matrix.Identity, Vector2.Zero, new Vector2(Main.screenWidth, Main.screenHeight));
    }
}
