#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics;
using Terraria.ModLoader;
using Terraria.UI;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.DepthProjection;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.StarVessel;

/// <summary>
/// Управляет полноэкранной/вращаемой чёрной ареной, скрытием курсора, деликатными VFX-эффектами
/// и мостом в ScreenPostProcessSystem для PixelSort и PureInvert.
/// </summary>
public sealed class StarVesselArenaSystem : ModSystem, ICinematicScenePass
{
    private struct ParryBurstFx
    {
        public bool Active;
        public Vector2 WorldPos;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxParryBursts = 20;
    private static readonly ParryBurstFx[] ParryBursts = new ParryBurstFx[MaxParryBursts];

    private static IStarVesselEncounter? _activeEncounter;
    private static float _cameraLockBlend;
    private static float _backdropFade;
    private static Vector2 _lockedCenter;
    private static float _boundaryFlash;
    private static float _parryGaugeFlash;
    private static int _postProcessBridgeTicks;
    private static ulong _lastScenePassFrame;

    public int Priority => 62;
    public bool IsActive => IsArenaLocked && _postProcessBridgeTicks > 0;

    public static IStarVesselEncounter? ActiveEncounter =>
        _activeEncounter is { IsEncounterActive: true } enc ? enc : null;

    public static bool IsArenaLocked => ActiveEncounter is { IsArenaLocked: true };
    public static bool IsStarFormActiveGlobal => ActiveEncounter is { IsStarFormRequested: true };

    public static Rectangle CurrentArenaWorldRect =>
        ActiveEncounter is { } enc
            ? enc.Profile.BuildArenaRect(enc.ArenaCenterWorld)
            : Rectangle.Empty;

    public static void RegisterEncounter(IStarVesselEncounter encounter)
    {
        bool fresh = !ReferenceEquals(_activeEncounter, encounter);
        _activeEncounter = encounter;
        _lockedCenter = encounter.ArenaCenterWorld;
        if (fresh)
        {
            _cameraLockBlend = 1f;
            _backdropFade = 1f;
        }
    }

    public static void UnregisterEncounter(IStarVesselEncounter encounter)
    {
        if (ReferenceEquals(_activeEncounter, encounter))
            _activeEncounter = null;
    }

    internal static void PulseBoundaryFlash() => _boundaryFlash = 1f;
    internal static void PulseParryGaugeFlash() => _parryGaugeFlash = 1f;

    internal static void SpawnParryBurst(Vector2 worldPos)
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxParryBursts; i++)
        {
            if (ParryBursts[i].Active)
                continue;

            ParryBursts[i] = new ParryBurstFx
            {
                Active = true,
                WorldPos = worldPos,
                Age = 0,
                MaxAge = 18,
                Seed = Main.rand.NextFloat(0f, MathHelper.TwoPi)
            };
            return;
        }
    }

    public static void TriggerChoreographyPixelSort(
        Vector2 focusWorld,
        float strength,
        float angle,
        float threshold,
        float streakLength,
        float decay,
        int bridgeDurationTicks)
    {
        if (Main.dedServ)
            return;

        ScreenPostProcessSystem.TriggerPixelSort(
            focusWorld,
            strength: strength,
            angle: angle,
            threshold: threshold,
            streakLength: streakLength,
            decay: decay
        );
        _postProcessBridgeTicks = Math.Max(_postProcessBridgeTicks, bridgeDurationTicks);
    }

    /// <summary>
    /// Запускает чистую полноэкранную инверсию цветов (PureInvert) с захватом всех лазеров и игл в сцену.
    /// </summary>
    public static void TriggerChoreographyInvert(int durationTicks)
    {
        if (Main.dedServ || durationTicks <= 0)
            return;

        ScreenPostProcessSystem.TriggerPureInvert(durationTicks);
        _postProcessBridgeTicks = Math.Max(_postProcessBridgeTicks, durationTicks + 2);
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

        OnWorldUnload();
        EffectDrawing.ClearStarVesselGraphics();
    }

    public override void OnWorldUnload()
    {
        _activeEncounter = null;
        _cameraLockBlend = 0f;
        _backdropFade = 0f;
        _boundaryFlash = 0f;
        _parryGaugeFlash = 0f;
        _postProcessBridgeTicks = 0;
        _lastScenePassFrame = 0;
        for (int i = 0; i < MaxParryBursts; i++)
            ParryBursts[i].Active = false;
    }

    public override void PostUpdateEverything()
    {
        if (_activeEncounter is not null && !_activeEncounter.IsEncounterActive)
        {
            _activeEncounter = null;
            DepthObstacleSystem.ClearAll();
            _postProcessBridgeTicks = 0;
        }

        if (_postProcessBridgeTicks > 0)
            _postProcessBridgeTicks--;

        for (int i = 0; i < MaxParryBursts; i++)
        {
            if (!ParryBursts[i].Active)
                continue;

            ParryBursts[i].Age++;
            if (ParryBursts[i].Age >= ParryBursts[i].MaxAge)
                ParryBursts[i].Active = false;
        }

        float targetBg = IsArenaLocked ? 1f : 0f;
        _backdropFade = MathHelper.Lerp(_backdropFade, targetBg, targetBg > _backdropFade ? 0.25f : 0.12f);
        if (_backdropFade < 0.004f)
            _backdropFade = 0f;
        else if (_backdropFade > 0.996f)
            _backdropFade = 1f;

        if (_boundaryFlash > 0f)
            _boundaryFlash = Math.Max(0f, _boundaryFlash - 0.06f);

        if (_parryGaugeFlash > 0f)
            _parryGaugeFlash = Math.Max(0f, _parryGaugeFlash - 0.055f);
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (_backdropFade > 0.01f)
            backgroundColor = Color.Lerp(backgroundColor, Color.Black, _backdropFade);
    }

    public override void ModifyScreenPosition()
    {
        if (Main.dedServ)
            return;

        IStarVesselEncounter? enc = ActiveEncounter;
        bool shouldLock = enc is { IsArenaLocked: true };

        if (shouldLock)
        {
            _lockedCenter = enc!.ArenaCenterWorld;
            _cameraLockBlend = Math.Min(1f, _cameraLockBlend + 0.22f);
        }
        else
        {
            _cameraLockBlend = Math.Max(0f, _cameraLockBlend - 0.08f);
        }

        if (_cameraLockBlend <= 0.001f)
            return;

        Vector2 desiredTopLeft = _lockedCenter - new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Main.screenPosition = _cameraLockBlend >= 0.99f
            ? desiredTopLeft
            : Vector2.Lerp(Main.screenPosition, desiredTopLeft, _cameraLockBlend);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix transform)
    {
        if (Main.dedServ || Main.gameMenu || !IsArenaLocked || ActiveEncounter is not { } enc)
            return;

        if (enc.Profile.FullScreenArena)
        {
            transform.Zoom = Vector2.Lerp(transform.Zoom, Vector2.One, _cameraLockBlend);
            return;
        }

        float fitX = Main.screenWidth / Math.Max(1f, enc.Profile.HalfArenaWidthPx * 2f + 96f);
        float fitY = Main.screenHeight / Math.Max(1f, enc.Profile.HalfArenaHeightPx * 2f + 132f);
        float minRequiredZoom = Math.Min(1f, Math.Min(fitX, fitY));

        if (transform.Zoom.X > minRequiredZoom && minRequiredZoom < 0.995f)
        {
            float ratio = minRequiredZoom / Math.Max(0.25f, transform.Zoom.X);
            transform.Zoom *= MathHelper.Lerp(1f, ratio, _cameraLockBlend);
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        IStarVesselEncounter? enc = ActiveEncounter;
        if (_backdropFade <= 0.005f && enc is not { IsArenaLocked: true })
            return;

        SpriteBatch sb = Main.spriteBatch;
        GraphicsDevice gd = Main.graphics.GraphicsDevice;
        Viewport vp = gd.Viewport;

        if (_backdropFade > 0.005f)
        {
            sb.Begin(
                SpriteSortMode.Immediate,
                _backdropFade >= 0.995f ? BlendState.Opaque : BlendState.AlphaBlend,
                SamplerState.PointClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Matrix.Identity
            );
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, vp.Width, vp.Height), Color.Black * _backdropFade);
            sb.End();
        }

        if (enc is not { IsArenaLocked: true })
            return;

        Matrix viewMat = Main.GameViewMatrix.TransformationMatrix;
        EffectDrawing.PushStarVesselTransform(viewMat);
        try
        {
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                viewMat
            );

            Rectangle arena = enc.Profile.BuildArenaRect(enc.ArenaCenterWorld);
            EffectDrawing.DrawStarArenaAmbientEmbers(sb, arena, enc.IsBossVulnerable, enc.IsPhase2ColorSwap);

            enc.DrawArenaUnderlay(sb);

            if (enc.TryGetCustomArenaObb(out Vector2 obbCenter, out Vector2 obbHalf, out float obbRot))
            {
                EffectDrawing.DrawStarArenaFrameObb(
                    sb,
                    obbCenter,
                    obbHalf,
                    obbRot,
                    arena,
                    enc.IsStarFormRequested,
                    enc.IsBossVulnerable,
                    enc.ParryProgress,
                    enc.ParryTarget,
                    enc.VulnerableRemainingRatio,
                    _boundaryFlash,
                    _parryGaugeFlash,
                    enc.IsPhase2ColorSwap
                );
            }
            else
            {
                EffectDrawing.DrawStarArenaFrame(
                    sb,
                    arena,
                    enc.IsStarFormRequested,
                    enc.IsBossVulnerable,
                    enc.ParryProgress,
                    enc.ParryTarget,
                    enc.VulnerableRemainingRatio,
                    _boundaryFlash,
                    _parryGaugeFlash,
                    enc.IsPhase2ColorSwap
                );
            }

            DepthObstacleSystem.DrawDepthLayer(sb, enc.ArenaCenterWorld, foregroundPass: false);
            enc.DrawBossLayer(sb);

            sb.End();
        }
        finally
        {
            EffectDrawing.PopStarVesselTransform();
        }
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (Main.dedServ || ActiveEncounter is not { IsArenaLocked: true } enc)
            return;

        _lastScenePassFrame = Main.GameUpdateCount;

        EffectDrawing.PushStarVesselTransform(targetTransform);
        try
        {
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                targetTransform
            );

            enc.DrawArenaHazards(sb);
            DepthObstacleSystem.DrawDepthLayer(sb, enc.ArenaCenterWorld, foregroundPass: true);

            sb.End();
        }
        finally
        {
            EffectDrawing.PopStarVesselTransform();
        }
    }

    private static void DrawParryBursts(SpriteBatch sb)
    {
        for (int i = 0; i < MaxParryBursts; i++)
        {
            if (!ParryBursts[i].Active)
                continue;

            float progress = ParryBursts[i].Age / (float)Math.Max(1, ParryBursts[i].MaxAge);
            EffectDrawing.DrawParryImpactBurst(sb, ParryBursts[i].WorldPos, progress, ParryBursts[i].Seed);
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        if (Main.LocalPlayer is { active: true } localPlayer && StarVesselPlayer.ShouldHideCursorFor(localPlayer))
        {
            for (int i = 0; i < layers.Count; i++)
            {
                string name = layers[i].Name;
                if (name.Equals("Vanilla: Cursor", StringComparison.Ordinal)
                    || name.Equals("Vanilla: Mouse Over", StringComparison.Ordinal)
                    || name.Equals("Vanilla: Mouse Item / NPC Head", StringComparison.Ordinal))
                {
                    layers[i].Active = false;
                }
            }
        }

        layers.Insert(0, new LegacyGameInterfaceLayer(
            "helluvia01: StarVesselForegroundAndPlayer",
            delegate
            {
                if (ActiveEncounter is not { IsArenaLocked: true } enc)
                    return true;

                bool hazardsAlreadyInScenePass = _postProcessBridgeTicks > 0 && (Main.GameUpdateCount - _lastScenePassFrame <= 1);

                SpriteBatch sb = Main.spriteBatch;
                Matrix viewMat = Main.GameViewMatrix.TransformationMatrix;

                sb.End();
                EffectDrawing.PushStarVesselTransform(viewMat);
                try
                {
                    sb.Begin(
                        SpriteSortMode.Deferred,
                        BlendState.AlphaBlend,
                        SamplerState.LinearClamp,
                        DepthStencilState.None,
                        Main.Rasterizer,
                        null,
                        viewMat
                    );

                    if (!hazardsAlreadyInScenePass)
                    {
                        enc.DrawArenaHazards(sb);
                        DepthObstacleSystem.DrawDepthLayer(sb, enc.ArenaCenterWorld, foregroundPass: true);
                    }

                    DrawParryBursts(sb);

                    Player lp = Main.LocalPlayer;
                    if (lp is { active: true, dead: false })
                    {
                        StarVesselPlayer svp = lp.GetModPlayer<StarVesselPlayer>();
                        if (svp.IsStarFormActive || svp.MorphVisualAlpha > 0.01f)
                            svp.DrawStarVessel(sb);
                    }

                    sb.End();
                }
                finally
                {
                    EffectDrawing.PopStarVesselTransform();
                }

                sb.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.LinearClamp,
                    DepthStencilState.None,
                    RasterizerState.CullNone,
                    null,
                    Matrix.Identity
                );
                return true;
            },
            InterfaceScaleType.None
        ));
    }
}
