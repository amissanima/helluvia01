#nullable enable
using System;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;
using helluvia01.Content.Configs;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public interface IMinaDeferredColoredVisual
{
    int ColoredDrawOrder { get; }
    void DrawColoredPass(SpriteBatch sb, Matrix targetTransform);
}

public sealed partial class MinaScenePass : ModSystem, ICinematicScenePass
{
    private readonly struct DeferredEntry
    {
        public readonly int Order;
        public readonly int ProjIndex;

        public DeferredEntry(int order, int projIndex)
        {
            Order = order;
            ProjIndex = projIndex;
        }
    }

    private static float _eclipseFade;
    private static float _cameraZoom = 1f;
    private static float _cameraLockBlend;
    private static Vector2 _lockedCenter;
    private static uint _lastColoredFrame;
    private bool _palmBackdropLit;
    private bool _liveSkyLastFrame;

    public int Priority => 55;
    public bool IsActive => MinaCommittedPalmPlayer.LocalEvadeCueActive || BlackSky || VoidSky || IvorySky || IsDrawingColored || _eclipseFade > 0.01f ||
        (TryGetActiveBoss(out var boss) && (boss.PalmStarFlare > 0f || boss.CurrentDashTell != MinaTheWitchBoss.DashTell.None));

    public static bool IsDeferredToColoredPass =>
        IsDrawingColored && (Main.GameUpdateCount - _lastColoredFrame <= 2);

    private static bool TryGetActiveBoss([NotNullWhen(true)] out MinaTheWitchBoss? boss)
    {
        boss = null;
        if (Main.dedServ || Main.gameMenu)
            return false;

        int bossType = ModContent.NPCType<MinaTheWitchBoss>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == bossType && npc.ModNPC is MinaTheWitchBoss active)
            {
                boss = active;
                return true;
            }
        }
        return false;
    }

    public static bool IsBossFightActive => TryGetActiveBoss(out _);

    public static bool IsDrawingColored
    {
        get
        {
            if (Main.dedServ || Main.gameMenu)
                return false;

            if (TryGetActiveBoss(out MinaTheWitchBoss? boss) && boss.IsSceneColoredPassActive)
                return true;

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.ModProjectile is IMinaDeferredColoredVisual)
                    return true;
            }
            return false;
        }
    }

    public override void Load()
    {
        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.RegisterScenePass(this);
            On_OverlayManager.Draw += DrawLegacyRubyBackground;
        }
    }

    public override void Unload()
    {
        if (!Main.dedServ)
        {
            On_OverlayManager.Draw -= DrawLegacyRubyBackground;
            ScreenPostProcessSystem.UnregisterScenePass(this);
        }

        var rubyRay = _rubyRay;
        var irisDisc = _irisDisc;
        var rubyInk = _rubyInk;
        var refugeWorld = _refugeWorld;
        var refugeMaskBlend = _refugeMaskBlend;
        var voidRtA = _voidAbyssRtA;
        var voidRtB = _voidAbyssRtB;
        _rubyRay = null;
        _irisDisc = null;
        _rubyInk = null;
        _refugeWorld = null;
        _refugeMaskBlend = null;
        _voidAbyssRtA = null;
        _voidAbyssRtB = null;
        _voidAbyssActive = null;
        _eclipseFade = 0f;
        _cameraZoom = 1f;
        _cameraLockBlend = 0f;

        if (rubyRay != null || irisDisc != null || rubyInk != null || refugeWorld != null || refugeMaskBlend != null || voidRtA != null || voidRtB != null)
        {
            Main.QueueMainThreadAction(() =>
            {
                rubyRay?.Dispose();
                irisDisc?.Dispose();
                rubyInk?.Dispose();
                refugeWorld?.Dispose();
                refugeMaskBlend?.Dispose();
                voidRtA?.Dispose();
                voidRtB?.Dispose();
            });
        }
    }

    public override void OnWorldUnload()
    {
        _eclipseFade = 0f;
        _cameraZoom = 1f;
        _cameraLockBlend = 0f;
        _palmBackdropLit = false;
        _liveSkyLastFrame = false;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        bool wantsEclipse = TryGetActiveBoss(out MinaTheWitchBoss? boss) && (boss.IsVioletEclipseSkyActive || boss.RubySkyRevealed);
        float target = wantsEclipse ? 1f : 0f;
        _eclipseFade = MathHelper.Lerp(_eclipseFade, target, target > _eclipseFade ? 0.08f : 0.045f);
        if (_eclipseFade < 0.004f)
            _eclipseFade = 0f;
    }

    public override void ModifyScreenPosition()
    {
        if (Main.dedServ)
            return;

        bool hasBoss = TryGetActiveBoss(out var boss);
        bool palmBackdropLit = hasBoss && boss!.PalmStarFlare > 0f;
        if (_palmBackdropLit != palmBackdropLit)
        {
            _palmBackdropLit = palmBackdropLit;
            if (Lighting.UsingNewLighting) Main.renderNow = true;
        }

        // Cached skies need refreshing as the engine scrolls the background target with the camera.
        // Forcing all targets to refresh resets renderCount; legacy lighting needs its
        // normal cycle to publish updated light, so its Ruby sky is drawn live instead.
        bool liveSky = hasBoss && (boss!.StarsOpen ? Lighting.UsingNewLighting : boss.VoidSkyActive ||
            (boss.IvorySkyActive && Lighting.UsingNewLighting));
        // Retire the previous cached sky on the first frame after leaving it.
        if (liveSky || _liveSkyLastFrame)
            Main.renderNow = true;
        _liveSkyLastFrame = liveSky;

        bool hasLock = hasBoss && boss!.TryGetCameraFocusLock(out _lockedCenter);
        _cameraLockBlend = hasLock
            ? Math.Min(1f, _cameraLockBlend + 0.12f)
            : Math.Max(0f, _cameraLockBlend - 0.08f);

        if (_cameraLockBlend <= 0.001f)
            return;

        Vector2 desiredTopLeft = _lockedCenter - new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Main.screenPosition = _cameraLockBlend >= 0.99f
            ? desiredTopLeft
            : Vector2.Lerp(Main.screenPosition, desiredTopLeft, _cameraLockBlend);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix transform)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        float desiredZoom = 1f;
        float rate = 0.14f;
        if (TryGetActiveBoss(out MinaTheWitchBoss? boss) && boss.TryGetDesiredZoom(out float z, out float r))
        {
            desiredZoom = z;
            rate = r;
        }

        _cameraZoom = MathHelper.Lerp(_cameraZoom, desiredZoom, rate);
        if (MathF.Abs(_cameraZoom - 1f) < 0.002f)
            _cameraZoom = 1f;

        if (MathF.Abs(_cameraZoom - 1f) > 0.001f)
            transform.Zoom *= _cameraZoom;
    }

    private static Texture2D? _rubyRay;

    internal static Texture2D RubyRay()
    {
        if (_rubyRay != null && !_rubyRay.IsDisposed) return _rubyRay;
        const int width = 1536, height = 128;
        var data = new Color[width * height];
        for (int x = 0; x < width; x++)
        {
            float u = x / (width - 1f);
            float envelope = MathHelper.SmoothStep(0f, 1f, Math.Min(1f, u * 38f)) * (1f - u) * (1f - u);
            for (int y = 0; y < height; y++)
            {
                float v = (2f * y / (height - 1f) - 1f) / (0.28f + 0.72f * u);
                float soft = Math.Max(0f, 1f - v * v);
                data[x + y * width] = Color.White * (envelope * soft * soft * soft);
            }
        }
        _rubyRay = new Texture2D(Main.instance.GraphicsDevice, width, height);
        _rubyRay.SetData(data);
        return _rubyRay;
    }

    private Texture2D? _rubyInk;
    private Texture2D RubyInk() => _rubyInk is { IsDisposed: false } ? _rubyInk
        : _rubyInk = EffectDrawing.CreateMinaRubyInk(Main.instance.GraphicsDevice);

    private Texture2D? _irisDisc;
    private Texture2D IrisDisc()
    {
        if (_irisDisc != null && !_irisDisc.IsDisposed) return _irisDisc;
        const int side = 1024;
        var pixels = new Color[side * side];
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                float radius = new Vector2(x - 511.5f, y - 511.5f).Length() / 512f;
                float edge = Math.Clamp((1f - radius) * 30f, 0f, 1f);
                pixels[x + y * side] = Color.Black * MathHelper.SmoothStep(0f, 1f, edge);
            }
        _irisDisc = new Texture2D(Main.instance.GraphicsDevice, side, side);
        _irisDisc.SetData(pixels);
        return _irisDisc;
    }

    private static bool BlackSky => TryGetActiveBoss(out var boss) && boss.StarsOpen;
    private static bool VoidSky => TryGetActiveBoss(out var boss) && boss.VoidSkyActive;
    private static bool IvorySky => TryGetActiveBoss(out var boss) && boss.IvorySkyActive;

    internal bool TryGetRecallBlur(out Vector2 origin, out float strength)
    {
        origin = Vector2.Zero;
        strength = 0f;
        if (FindRefuge() is not { RecallBlur: > 0f } ward) return false;
        origin = ward.Core;
        strength = ward.RecallBlur;
        return true;
    }

    // Keep eclipse tint in the sky pass only. Modifying engine sunlight
    // also darkens the world's background lighting after the ruby attack.
    public void DrawBackgroundLayer(SpriteBatch sb)
    {
        if (!TryGetActiveBoss(out var mina))
        {
            DrawEclipse();
            return;
        }
        if (mina.StarsOpen)
        {
            if (!Lighting.UsingNewLighting) return;
            DrawRubySky(sb, mina.RubyWard);
        }
        else if (mina.VoidSkyActive)
            DrawEclipse();
        else if (mina.IvorySkyActive)
        {
            if (!Lighting.UsingNewLighting) return;
            DrawIvorySky(sb, mina.WhiteWard);
        }
        else
            DrawEclipse();

        EffectDrawing.DrawMinaConstellationBackdrop(sb, mina.RubyWard?.BackgroundStars ?? 0f, mina.PalmStarFlare * 0.20f);

        void DrawEclipse()
        {
            if (_eclipseFade > 0.01f && _eclipseFade > ScreenPostProcessSystem.DesaturateIntensity)
                EffectDrawing.DrawMinaVioletEclipseBackdrop(sb, _eclipseFade);
        }
    }

    private void DrawLegacyRubyBackground(On_OverlayManager.orig_Draw orig, OverlayManager self, SpriteBatch sb,
        RenderLayers layer, bool beginSpriteBatch)
    {
        // The live world batch, after Terraria draws its background and before tiles or walls.
        if (!beginSpriteBatch && layer == RenderLayers.Background && ReferenceEquals(self, Overlays.Scene) &&
            !Lighting.UsingNewLighting && TryGetActiveBoss(out var mina) &&
            (mina.StarsOpen || (mina.IvorySkyActive && !mina.VoidSkyActive)))
        {
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            if (mina.StarsOpen) DrawRubySky(sb, mina.RubyWard);
            else DrawIvorySky(sb, mina.WhiteWard);
            EffectDrawing.DrawMinaConstellationBackdrop(sb, mina.RubyWard?.BackgroundStars ?? 0f, mina.PalmStarFlare * 0.20f);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }
        orig(self, sb, layer, beginSpriteBatch);
    }

    private void DrawIvorySky(SpriteBatch sb, MinaAmuletWardOrbProjectile? ward)
    {
        if (ward is null) return;
        float presence = ward.WhiteSkyPresence;
        if (presence <= 0.005f) return;
        Viewport viewport = Main.instance.GraphicsDevice.Viewport;
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (new Vector2(viewport.Width, viewport.Height) - size) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 center = Vector2.Transform(ward.Core - Main.screenPosition, view) + pad;
        if (EffectDrawing.DrawMinaIvorySanctumSky(sb, viewport, size, center, presence, ward.WhiteGatherProgress))
            return;

        // The checked-in custom DeepSky bytecode works immediately, even before the new shader is built.
        Vector2 edge = Vector2.Transform(Main.LocalPlayer.Center - Main.screenPosition, view) + pad;
        float radius = (new Vector2(viewport.Width, viewport.Height) + new Vector2(Math.Abs(center.X), Math.Abs(center.Y))).Length() + 150f;
        if (!EffectDrawing.DrawMinaDeepSky(sb, center, radius, viewport, size, edge, 0.05f,
                ivory: true, opacity: presence))
            EffectDrawing.DrawMinaIvoryHorizonBackdrop(sb, presence);
    }

    private void DrawRubySky(SpriteBatch sb, MinaAmuletWardOrbProjectile? ward)
    {
        var viewport = Main.instance.GraphicsDevice.Viewport;
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        Vector2 padding = (new Vector2(viewport.Width, viewport.Height) - size) * 0.5f;

        if (ward is null)
        {
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(-Main.screenWidth, -Main.screenHeight,
                3 * Main.screenWidth, 3 * Main.screenHeight), Color.Black);
            return;
        }

        if (ward.Iris > 0f)
        {
            EffectDrawing.DrawMinaVioletEclipseBackdrop(sb, 1f);
            EffectDrawing.DrawMinaVioletStarfield(sb, Matrix.Identity, 1f, beginEndBatch: false);
            if (ward.Iris >= 1f) return;
        }

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 screenP = Vector2.Transform(ward.Core - Main.screenPosition, view);
        float far = new Vector2(Math.Max(Math.Abs(screenP.X), Math.Abs(size.X - screenP.X)),
            Math.Max(Math.Abs(screenP.Y), Math.Abs(size.Y - screenP.Y))).Length();
        Vector2 p = screenP + padding;
        float radius = ward.SpaceRadius(far);

        Vector2 playerPixel = Vector2.Transform(Main.LocalPlayer.Center - Main.screenPosition, view) + padding;
        float stretch = ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes ? 0f : ward.DeepSkyStretch;
        if (EffectDrawing.DrawMinaDeepSky(sb, p, radius, viewport, size, playerPixel, stretch))
            return;

        if (ward.Iris > 0f)
        {
            var ink = RubyInk();
            sb.Draw(ink, p, null, Color.White, 0.19f * ward.Iris * ward.Iris, ink.Size() * 0.5f,
                ward.IrisRadius(far) * 2f / (ink.Width * EffectDrawing.MinaRubyInkNominalRadius), SpriteEffects.None, 0f);
        }
        else
        {
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(-Main.screenWidth, -Main.screenHeight,
                3 * Main.screenWidth, 3 * Main.screenHeight), Color.Black);
        }
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (!BlackSky && !VoidSky && !IvorySky && _eclipseFade > 0.03f && _eclipseFade > ScreenPostProcessSystem.DesaturateIntensity)
            EffectDrawing.DrawMinaVioletStarfield(sb, screenOffset, _eclipseFade);

        MinaAmuletWardOrbProjectile? refuge = FindRefuge();
        MinaAmuletWardOrbProjectile? blackSpectacle = null;
        MinaAmuletWardOrbProjectile? whiteSpectacle = null;
        if (TryGetActiveBoss(out var activeMina))
        {
            if (activeMina.BlackWard is { BlackSpectacleVisible: true } bw) blackSpectacle = bw;
            if (activeMina.WhiteWard is { WhiteSpectacleVisible: true } ww) whiteSpectacle = ww;
        }

        bool drawingColored = IsDrawingColored;
        if (!drawingColored && refuge is null && blackSpectacle is null && whiteSpectacle is null &&
            !MinaCommittedPalmPlayer.LocalEvadeCueActive)
            return;

        _lastColoredFrame = Main.GameUpdateCount;

        Span<DeferredEntry> entries = stackalloc DeferredEntry[128];
        int count = 0;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (drawingColored && p.active && p.ModProjectile is IMinaDeferredColoredVisual visual && count < entries.Length)
            {
                DeferredEntry e = new(visual.ColoredDrawOrder, i);
                int j = count - 1;
                while (j >= 0 && entries[j].Order > e.Order)
                {
                    entries[j + 1] = entries[j];
                    j--;
                }
                entries[j + 1] = e;
                count++;
            }
        }

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            targetTransform
        );

        int split = 0;
        while (split < count && entries[split].Order < 10)
        {
            if (Main.projectile[entries[split].ProjIndex].ModProjectile is IMinaDeferredColoredVisual bg)
                bg.DrawColoredPass(sb, targetTransform);
            split++;
        }

        for (int i = split; i < count; i++)
        {
            if (Main.projectile[entries[i].ProjIndex].ModProjectile is IMinaDeferredColoredVisual fg)
                fg.DrawColoredPass(sb, targetTransform);
        }

        refuge?.DrawRefugeSpectacle(sb, targetTransform, AccentStretch(refuge) > 0f);
        blackSpectacle?.DrawBlackSpectacle(sb, targetTransform, canvasWidth, canvasHeight, _voidAbyssActive);
        whiteSpectacle?.DrawWhiteSpectacle(sb, targetTransform);
        MinaCommittedPalmPlayer.DrawLocalEvadeCue(sb);

        if (TryGetActiveBoss(out MinaTheWitchBoss? boss) && boss.TryGetSubliminalAxiomText(out string flashText))
        {
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, Matrix.Identity);

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.Draw(pixel, new Rectangle(0, 0, canvasWidth, canvasHeight), Color.Black * 0.92f);

            DynamicSpriteFont font = FontAssets.DeathText.Value;
            Vector2 textSize = font.MeasureString(flashText);
            float scale = Math.Clamp(Main.screenWidth / 980f, 1.25f, 2.2f);
            Vector2 center = new(canvasWidth * 0.5f, canvasHeight * 0.5f);
            sb.DrawString(font, flashText, center, new Color(255, 224, 128), 0f, textSize * 0.5f, scale, SpriteEffects.None, 0f);

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, targetTransform);
        }

        sb.End();
    }
}

public sealed class MinaFlightBuffPlayer : ModPlayer
{
    public override void PreUpdateMovement()
    {
        if (MinaScenePass.IsBossFightActive)
        {
            if (Player.wingTimeMax > 0)
                Player.wingTime = Player.wingTimeMax;
            if (Player.rocketTimeMax > 0)
                Player.rocketTime = Player.rocketTimeMax;
        }
    }
}
