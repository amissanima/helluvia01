#nullable enable
using System;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Terraria.Graphics;
using ReLogic.Graphics;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

/// <summary>
/// Контракт для снарядов и визуальных сущностей, которые должны отрисовываться
/// в цветном проходе MestarienScenePass поверх полноэкранного ЧБ / пересвета.
/// </summary>
public interface IDeferredColoredVisual
{
    /// <summary>
    /// Порядок отрисовки внутри цветного слоя:
    /// 0 = фоновые кольца и разметка арены, 10 = узлы и лучи, 20 = смертельные снаряды.
    /// </summary>
    int ColoredDrawOrder { get; }

    void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop);
}

public sealed class MestarienScenePass : ModSystem, ICinematicScenePass
{
    private readonly struct DeferredDrawEntry
{
    public readonly int Order;
    public readonly int ProjIndex;

    public DeferredDrawEntry(int order, int projIndex)
    {
        Order = order;
        ProjIndex = projIndex;
    }
}

    private static float _skyFade;
    private static float _whiteBackdropFade;
    private static float _cameraLockBlend;
    private static Vector2 _lockedCameraCenter;
    private static float _activeCameraZoom = 1f;
    private static uint _lastColoredPassFrame;

    public int Priority => 50;

    public bool IsActive => IsDrawingColored || _skyFade > 0.01f || _whiteBackdropFade > 0.01f;

    public static bool IsDeferredToColoredPass =>
        IsDrawingColored && (Main.GameUpdateCount - _lastColoredPassFrame <= 2);

    private static bool TryGetActiveBoss([NotNullWhen(true)] out MestarienMestari? boss)
    {
        boss = null;
        if (Main.dedServ || Main.gameMenu)
            return false;

        int bossType = ModContent.NPCType<MestarienMestari>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == bossType && npc.ModNPC is MestarienMestari activeBoss)
            {
                boss = activeBoss;
                return true;
            }
        }

        return false;
    }

    public static bool IsWhiteBackdropActive =>
        TryGetActiveBoss(out MestarienMestari? boss)
        && (boss.IsWhiteBackdropActive || boss.IsDesperateWhiteout);

    public static bool IsCrimsonSkyActive =>
        TryGetActiveBoss(out MestarienMestari? boss)
        && boss.IsCrimsonStarSkyActive;
    public static bool IsPlayerGreenStarFormActive =>
        TryGetActiveBoss(out MestarienMestari? boss)
        && boss.IsDesperateGreenStarPlayer;

    public static bool IsSaltIntroFrozen =>
        TryGetActiveBoss(out MestarienMestari? boss)
        && boss.IsSaltIntroFrozen;

    public static bool IsBossFightActive => TryGetActiveBoss(out _);

    public static bool IsDrawingColored
    {
        get
        {
            if (Main.dedServ || Main.gameMenu)
                return false;

            if (TryGetActiveBoss(out MestarienMestari? boss) && (boss.IsDesperateColoredPassActive || boss.IsDesperateGreenStarPlayer))
                return true;

            int ringType = ModContent.ProjectileType<AlchemicalHazardRingProjectile>();
            int wallType = ModContent.ProjectileType<ConclaveCorridorWallProjectile>();
            int horizWallType = ModContent.ProjectileType<ConclaveHorizontalLaserWallProjectile>();

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active)
                    continue;

                if (p.type == ringType
                    || p.type == wallType
                    || p.type == horizWallType
                    || p.ModProjectile is IDeferredColoredVisual)
                {
                    return true;
                }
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

        _skyFade = 0f;
        _whiteBackdropFade = 0f;
        _cameraLockBlend = 0f;
        _activeCameraZoom = 1f;
    }

    public override void OnWorldUnload()
    {
        _skyFade = 0f;
        _whiteBackdropFade = 0f;
        _cameraLockBlend = 0f;
        _activeCameraZoom = 1f;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        float target = IsCrimsonSkyActive ? 1f : 0f;
        _skyFade = MathHelper.Lerp(_skyFade, target, target > _skyFade ? 0.06f : 0.04f);
        if (_skyFade < 0.004f)
            _skyFade = 0f;

        float whiteTarget = IsWhiteBackdropActive ? 1f : 0f;
        _whiteBackdropFade = MathHelper.Lerp(_whiteBackdropFade, whiteTarget, whiteTarget > _whiteBackdropFade ? 0.12f : 0.06f);
        if (_whiteBackdropFade < 0.004f)
            _whiteBackdropFade = 0f;
    }

    public override void ModifyScreenPosition()
    {
        if (Main.dedServ)
            return;

        bool hasLock = false;
        bool snapLock = false;
        int horizType = ModContent.ProjectileType<ConclaveHorizontalLaserWallProjectile>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.type == horizType && p.ModProjectile is ConclaveHorizontalLaserWallProjectile hw && hw.IsCameraAnchor)
            {
                _lockedCameraCenter = hw.ArenaCenter;
                hasLock = true;
                snapLock = hw.ShouldSnapCamera;
                break;
            }
        }

        if (!hasLock && TryGetActiveBoss(out MestarienMestari? boss) && boss.TryGetDesperateCameraLock(out Vector2 desperateCenter))
        {
            _lockedCameraCenter = desperateCenter;
            hasLock = true;
        }

        if (hasLock)
            _cameraLockBlend = snapLock ? 1f : Math.Min(1f, _cameraLockBlend + 0.14f);
        else
            _cameraLockBlend = Math.Max(0f, _cameraLockBlend - 0.08f);

        if (_cameraLockBlend <= 0.001f)
            return;

        Vector2 lockedTopLeft = _lockedCameraCenter - new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Main.screenPosition = _cameraLockBlend >= 0.99f
            ? lockedTopLeft
            : Vector2.Lerp(Main.screenPosition, lockedTopLeft, _cameraLockBlend);
    }
    public override void ModifyTransformMatrix(ref SpriteViewMatrix Transform)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        float targetZoom = 1f;
        bool snapZoom = false;
        float lerpRate = 0.16f;

        if (TryGetActiveBoss(out MestarienMestari? boss))
        {
            if (boss.TryGetPhase3CorridorZoom(out float p3Zoom, out float p3Rate, out bool p3Snap))
            {
                targetZoom = p3Zoom;
                lerpRate = p3Rate;
                snapZoom = p3Snap;
            }
            else if (boss.TryGetDesperateCameraZoom(out float desiredZoom, out bool snap))
            {
                targetZoom = desiredZoom;
                snapZoom = snap;
                lerpRate = targetZoom > _activeCameraZoom ? 0.18f : 0.14f;
            }
        }

        _activeCameraZoom = snapZoom
            ? targetZoom
            : MathHelper.Lerp(_activeCameraZoom, targetZoom, lerpRate);
        if (MathF.Abs(_activeCameraZoom - 1f) < 0.002f)
            _activeCameraZoom = 1f;

        if (MathF.Abs(_activeCameraZoom - 1f) > 0.001f)
            Transform.Zoom *= _activeCameraZoom;
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (_skyFade > 0.01f)
            backgroundColor = Color.Lerp(backgroundColor, Color.Black, _skyFade);
    }

   public void DrawBackgroundLayer(SpriteBatch sb)
    {
        if (TryGetActiveBoss(out MestarienMestari? boss) && boss.IsDesperatePureBlackBackdrop)
        {
            Texture2D pixel = Terraria.GameContent.TextureAssets.MagicPixel.Value;
            Rectangle fullCanvas = EffectDrawing.GetFullViewportRect(minPaddingPx: Math.Max(64, Main.offScreenRange));
            sb.Draw(pixel, fullCanvas, Color.Black);

            // Редкие вспышки PNG-фона The Work под ядрёным NuclearBw + PixelSort
            if (boss.TryGetTheWorkBackdropFlash(out float workAlpha, out float scrollPx))
            {
                const string workPath = "helluvia01/Content/Assets/Effects/TheWorkBackdrop";
                if (ModContent.HasAsset(workPath))
                {
                    Texture2D workTex = ModContent.Request<Texture2D>(workPath).Value;
                    float scale = Math.Max(
                        (fullCanvas.Width + 240f) / workTex.Width,
                        (fullCanvas.Height + 160f) / workTex.Height
                    );
                    float panX = -((scrollPx * 0.08f) % 180f);
                    Vector2 drawPos = new(
                        fullCanvas.X + fullCanvas.Width * 0.5f + panX,
                        fullCanvas.Y + fullCanvas.Height * 0.5f
                    );
                    sb.Draw(
                        workTex,
                        drawPos,
                        null,
                        Color.White * workAlpha,
                        0f,
                        workTex.Size() * 0.5f,
                        scale,
                        SpriteEffects.None,
                        0f
                    );
                }
                else
                {
                    sb.Draw(pixel, fullCanvas, new Color(215, 215, 220) * (workAlpha * 0.72f));
                }
            }
            return;
        }

        if (_skyFade > 0.01f && _skyFade > ScreenPostProcessSystem.DesaturateIntensity)
            EffectDrawing.DrawBlackEclipseBackdrop(sb, _skyFade);

        if (_whiteBackdropFade > 0.01f)
            EffectDrawing.DrawConclaveWhiteBackdrop(sb, _whiteBackdropFade);
    }

    public override void PostDrawTiles()
    {
        if (TryGetActiveBoss(out MestarienMestari? boss) && boss.IsDesperateWhiteout)
        {
            SpriteBatch sb = Main.spriteBatch;
            Texture2D pixel = Terraria.GameContent.TextureAssets.MagicPixel.Value;
            Rectangle fullViewport = EffectDrawing.GetFullViewportRect(Matrix.Identity, minPaddingPx: 0);

            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.PointClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Matrix.Identity
            );
            sb.Draw(pixel, fullViewport, Color.White);
            sb.End();
        }
    }

    private static void DrawPlayerHitboxStar(SpriteBatch sb, bool onWhiteBackdrop = false)
    {
        Player lp = Main.LocalPlayer;
        if (lp is null || !lp.active || lp.dead)
            return;

        Vector2 pos = lp.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.93f + 0.07f * MathF.Sin(time * 14f);

        Color deepGreen = new(14, 175, 62);
        Color neonGreen = new(52, 255, 102);
        Color limeCore = new(216, 255, 200);
        Color pureWhite = Color.White;

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        Texture2D starRay = EffectDrawing.PointedStarRay;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;

        if (onWhiteBackdrop)
        {
            sb.Draw(bloom, pos, null, EffectDrawing.Surface(Color.Black, 0.90f),
                0f, bloom.Size() * 0.5f, (58f * pulse) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(starRay, pos, null, EffectDrawing.Surface(Color.Black, 0.96f),
                0f, starRay.Size() * 0.5f, new Vector2((84f * pulse) / starRay.Width, (21f * pulse) / starRay.Height), SpriteEffects.None, 0f);
            sb.Draw(starRay, pos, null, EffectDrawing.Surface(Color.Black, 0.96f),
                MathHelper.PiOver2, starRay.Size() * 0.5f, new Vector2((84f * pulse) / starRay.Width, (21f * pulse) / starRay.Height), SpriteEffects.None, 0f);
        }

        // 1. Выразительная изумрудно-неоновая аура
        sb.Draw(bloom, pos, null, EffectDrawing.Emission(deepGreen, 0.64f),
            0f, bloom.Size() * 0.5f, (104f * pulse) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, pos, null, EffectDrawing.Emission(neonGreen, 0.80f),
            0f, bloom.Size() * 0.5f, (54f * pulse) / bloom.Width, SpriteEffects.None, 0f);

        // 2. Длинные белые заострённые лучи CrossFlare под зелёной звездой
        float outerLen = 76f * pulse;
        float outerThick = 15.5f * pulse;
        sb.Draw(starRay, pos, null, EffectDrawing.Emission(pureWhite, 0.98f),
            0f, starRay.Size() * 0.5f, new Vector2(outerLen / starRay.Width, outerThick / starRay.Height), SpriteEffects.None, 0f);
        sb.Draw(starRay, pos, null, EffectDrawing.Emission(pureWhite, 0.98f),
            MathHelper.PiOver2, starRay.Size() * 0.5f, new Vector2(outerLen / starRay.Width, outerThick / starRay.Height), SpriteEffects.None, 0f);

        // Диагональные острые шипы
        float diagLen = 44f * pulse;
        float diagThick = 9.0f * pulse;
        sb.Draw(starRay, pos, null, EffectDrawing.Emission(limeCore, 0.86f),
            MathHelper.PiOver4, starRay.Size() * 0.5f, new Vector2(diagLen / starRay.Width, diagThick / starRay.Height), SpriteEffects.None, 0f);
        sb.Draw(starRay, pos, null, EffectDrawing.Emission(limeCore, 0.86f),
            -MathHelper.PiOver4, starRay.Size() * 0.5f, new Vector2(diagLen / starRay.Width, diagThick / starRay.Height), SpriteEffects.None, 0f);

        // 3. Два контр-вращающихся кольца вокруг хитбокса (~30px и ~42px)
        sb.Draw(ring, pos, null, EffectDrawing.Emission(neonGreen, 0.78f),
            time * 2.6f, ring.Size() * 0.5f, (30f * pulse) / ring.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, pos, null, EffectDrawing.Emission(limeCore, 0.45f),
            -time * 1.9f, ring.Size() * 0.5f, (44f * pulse) / ring.Width, SpriteEffects.None, 0f);

        // 4. Крупное неоново-зелёное тело звезды
        EffectDrawing.DrawBlackCrimsonStar(
            sb: sb,
            screenCenter: pos,
            rotation: time * 1.15f,
            mainLengthPx: 44f * pulse,
            crossLengthPx: 44f * pulse,
            thicknessPx: 7.0f,
            intensity: 1.0f,
            outerGlowColor: neonGreen,
            rimColor: limeCore
        );

        // 5. Яркий белый ромб-якорь точно в центре хитбокса
        sb.Draw(diamond, pos, null, EffectDrawing.Emission(pureWhite, 1.0f),
            0f, diamond.Size() * 0.5f, new Vector2((22f * pulse) / diamond.Width, (8.5f * pulse) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pos, null, EffectDrawing.Emission(pureWhite, 1.0f),
            MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((22f * pulse) / diamond.Width, (8.5f * pulse) / diamond.Height), SpriteEffects.None, 0f);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        bool suppressStarfield = TryGetActiveBoss(out MestarienMestari? skyBoss) && skyBoss.IsDesperatePureBlackBackdrop;
        if (!suppressStarfield && _skyFade > 0.03f && _skyFade > ScreenPostProcessSystem.DesaturateIntensity)
            EffectDrawing.DrawCrimsonStarfield(sb, screenOffset, _skyFade);

        if (!IsDrawingColored)
            return;

        _lastColoredPassFrame = Main.GameUpdateCount;

        bool desperateColored = false;
        bool desperateWhiteout = false;
        bool greenStarForm = false;
        if (TryGetActiveBoss(out MestarienMestari? boss))
        {
            desperateColored = boss.IsDesperateColoredPassActive;
            desperateWhiteout = boss.IsDesperateWhiteout;
            greenStarForm = boss.IsDesperateGreenStarPlayer;
        }

        int ringType = ModContent.ProjectileType<AlchemicalHazardRingProjectile>();
        int wallType = ModContent.ProjectileType<ConclaveCorridorWallProjectile>();
        int eyeType = ModContent.ProjectileType<ConclaveWatcherEyeProjectile>();
        int horizWallType = ModContent.ProjectileType<ConclaveHorizontalLaserWallProjectile>();
        int starType = ModContent.ProjectileType<ConclaveCrimsonStarProjectile>();
        int sweepType = ModContent.ProjectileType<ConclaveSweepingLaserProjectile>();
        int arbiterType = ModContent.ProjectileType<ArbiterSafeZoneCircleProjectile>();

        // Собираем все IDeferredColoredVisual без аллокаций в куче и сортируем по ColoredDrawOrder
        Span<DeferredDrawEntry> deferredBuffer = stackalloc DeferredDrawEntry[128];
        int deferredCount = 0;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.ModProjectile is IDeferredColoredVisual visual && deferredCount < deferredBuffer.Length)
            {
                DeferredDrawEntry entry = new(visual.ColoredDrawOrder, i);
                int j = deferredCount - 1;
                while (j >= 0 && deferredBuffer[j].Order > entry.Order)
                {
                    deferredBuffer[j + 1] = deferredBuffer[j];
                    j--;
                }
                deferredBuffer[j + 1] = entry;
                deferredCount++;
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

        bool hasCorridor = false;
        bool starsInverted = boss is not null && boss.IsDesperateAttack8WhiteFlash;

        // 0. Сплошной фон горизонтального коридора (под звёздами)
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.type == horizWallType && p.ModProjectile is ConclaveHorizontalLaserWallProjectile hWall && hWall.IsLeadWall)
            {
                hWall.DrawCorridorBackdrop(sb);
                starsInverted = hWall.IsWhiteoutActive;
                break;
            }
        }

        // 1. Фоновые элементы IDeferredColoredVisual (ColoredDrawOrder < 10)
        int splitIndex = 0;
        while (splitIndex < deferredCount && deferredBuffer[splitIndex].Order < 10)
        {
            if (Main.projectile[deferredBuffer[splitIndex].ProjIndex].ModProjectile is IDeferredColoredVisual bgVisual)
                bgVisual.DrawColoredPass(sb, targetTransform, desperateWhiteout);
            splitIndex++;
        }

        // 2. Существующие сценовые снаряды (Ultimate2 / Phase3) — строго как в оригинале
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active)
                continue;

            if (p.type == ringType && p.ModProjectile is AlchemicalHazardRingProjectile ring)
                ring.DrawRingVisual(sb, targetTransform);
            else if (p.type == wallType && p.ModProjectile is ConclaveCorridorWallProjectile wall)
            {
                hasCorridor = true;
                wall.DrawWallVisual(sb);
            }
            else if (p.type == horizWallType && p.ModProjectile is ConclaveHorizontalLaserWallProjectile hWall)
            {
                hasCorridor = true;
                hWall.DrawWallVisual(sb);
            }
            else if (p.type == starType && p.ModProjectile is ConclaveCrimsonStarProjectile star)
                star.DrawStarVisual(sb, starsInverted);
            else if (p.type == eyeType && p.ModProjectile is ConclaveWatcherEyeProjectile eye)
                eye.DrawEyeVisual(sb);
            else if (p.type == sweepType && p.ModProjectile is ConclaveSweepingLaserProjectile sweep)
                sweep.DrawBeamVisual(sb);
            else if (p.type == arbiterType && p.ModProjectile is ArbiterSafeZoneCircleProjectile arbiter)
                arbiter.DrawCircleVisual(sb);
        }

        // 3. Передний план IDeferredColoredVisual (ColoredDrawOrder >= 10)
        for (int i = splitIndex; i < deferredCount; i++)
        {
            if (Main.projectile[deferredBuffer[i].ProjIndex].ModProjectile is IDeferredColoredVisual fgVisual)
                fgVisual.DrawColoredPass(sb, targetTransform, desperateWhiteout);
        }

        // 4. Зелёная звезда-хитбокс игрока всегда поверх всего цветного слоя
        if (hasCorridor || desperateColored || greenStarForm)
            DrawPlayerHitboxStar(sb, starsInverted || desperateWhiteout);

        
        if (boss is not null && boss.TryGetSubliminalFlashText(out string flashText))
        {
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, Matrix.Identity);

            Texture2D pixel = Terraria.GameContent.TextureAssets.MagicPixel.Value;
            sb.Draw(pixel, new Rectangle(0, 0, canvasWidth, canvasHeight), Color.Black);

            DynamicSpriteFont font = Terraria.GameContent.FontAssets.DeathText.Value;
            Vector2 size = font.MeasureString(flashText);
            float scale = Math.Clamp(Main.screenWidth / 960f, 1.35f, 2.4f);
            Vector2 center = new(canvasWidth * 0.5f, canvasHeight * 0.5f);

            sb.DrawString(font, flashText, center, Color.White, 0f, size * 0.5f, scale, SpriteEffects.None, 0f);

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, targetTransform);
        }

        if (boss is not null && boss.TryGetSaltIntroScreenOverlay(out Color introOverlayColor))
        {
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);

            Texture2D pixel = Terraria.GameContent.TextureAssets.MagicPixel.Value;
            sb.Draw(pixel, new Rectangle(0, 0, canvasWidth, canvasHeight), introOverlayColor);

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, targetTransform);
        }

        sb.End();
    }
    public sealed class DesperateStarFormPlayer : ModPlayer
    {
        public override void SetControls()
        {
            if (MestarienScenePass.IsSaltIntroFrozen)
            {
                Player.controlLeft = false;
                Player.controlRight = false;
                Player.controlUp = false;
                Player.controlDown = false;
                Player.controlJump = false;
                Player.controlHook = false;
                Player.controlUseItem = false;
                Player.controlUseTile = false;
                Player.controlMount = false;
                Player.dashDelay = 10;
            }
        }

        public override void PreUpdateMovement()
        {
            if (MestarienScenePass.IsSaltIntroFrozen)
            {
                Player.velocity = Vector2.Zero;
                Player.gravity = 0f;
                return;
            }

            if (MestarienScenePass.IsBossFightActive)
            {
                if (Player.wingTimeMax > 0)
                    Player.wingTime = Player.wingTimeMax;
                if (Player.rocketTimeMax > 0)
                    Player.rocketTime = Player.rocketTimeMax;
            }
        }

        public override void HideDrawLayers(Terraria.DataStructures.PlayerDrawSet drawInfo)
        {
            if (MestarienScenePass.IsPlayerGreenStarFormActive)
            {
                foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
                    layer.Hide();
            }
        }
    }
}