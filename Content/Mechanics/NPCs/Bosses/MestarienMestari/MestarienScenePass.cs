#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using System;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

public sealed class MestarienScenePass : ModSystem, ICinematicScenePass
{
    private static float _skyFade;
    private static float _whiteBackdropFade;
    private static float _cameraLockBlend;
    private static Vector2 _lockedCameraCenter;
    private static uint _lastColoredPassFrame;

    public int Priority => 50;

    public bool IsActive => IsDrawingColored || _skyFade > 0.01f || _whiteBackdropFade > 0.01f;

    public static bool IsDeferredToColoredPass =>
        IsDrawingColored && (Main.GameUpdateCount - _lastColoredPassFrame <= 2);

    public static bool IsWhiteBackdropActive
    {
        get
        {
            if (Main.dedServ || Main.gameMenu)
                return false;

            int bossType = ModContent.NPCType<MestarienMestari>();
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (npc.active && npc.type == bossType && npc.ModNPC is MestarienMestari boss && boss.IsWhiteBackdropActive)
                    return true;
            }
            return false;
        }
    }

    public static bool IsDrawingColored
    {
        get
        {
            if (Main.dedServ || Main.gameMenu)
                return false;

            int ringType = ModContent.ProjectileType<AlchemicalHazardRingProjectile>();
            int wallType = ModContent.ProjectileType<ConclaveCorridorWallProjectile>();
            int horizWallType = ModContent.ProjectileType<ConclaveHorizontalLaserWallProjectile>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && (p.type == ringType || p.type == wallType || p.type == horizWallType))
                    return true;
            }

            return false;
        }
    }

    public static bool IsCrimsonSkyActive
    {
        get
        {
            if (Main.dedServ || Main.gameMenu)
                return false;

            int bossType = ModContent.NPCType<MestarienMestari>();
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (npc.active && npc.type == bossType && npc.ModNPC is MestarienMestari boss && boss.IsCrimsonStarSkyActive)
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

        _skyFade = 0f;
        _whiteBackdropFade = 0f;
        _cameraLockBlend = 0f;
    }

    public override void OnWorldUnload()
    {
        _skyFade = 0f;
        _whiteBackdropFade = 0f;
        _cameraLockBlend = 0f;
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
        int horizType = ModContent.ProjectileType<ConclaveHorizontalLaserWallProjectile>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.type == horizType && p.ModProjectile is ConclaveHorizontalLaserWallProjectile hw && hw.IsCameraAnchor)
            {
                _lockedCameraCenter = hw.ArenaCenter;
                hasLock = true;
                break;
            }
        }

        if (hasLock)
            _cameraLockBlend = Math.Min(1f, _cameraLockBlend + 0.14f);
        else
            _cameraLockBlend = Math.Max(0f, _cameraLockBlend - 0.08f);

        if (_cameraLockBlend <= 0.001f)
            return;

        Vector2 lockedTopLeft = _lockedCameraCenter - new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Main.screenPosition = _cameraLockBlend >= 0.99f
            ? lockedTopLeft
            : Vector2.Lerp(Main.screenPosition, lockedTopLeft, _cameraLockBlend);
    }
    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (_skyFade > 0.01f)
            backgroundColor = Color.Lerp(backgroundColor, Color.Black, _skyFade);
    }

    public void DrawBackgroundLayer(SpriteBatch sb)
    {
        if (_skyFade > 0.01f && _skyFade > ScreenPostProcessSystem.DesaturateIntensity)
            EffectDrawing.DrawBlackEclipseBackdrop(sb, _skyFade);

        if (_whiteBackdropFade > 0.01f)
            EffectDrawing.DrawConclaveWhiteBackdrop(sb, _whiteBackdropFade);
    }
    private static void DrawPlayerHitboxStar(SpriteBatch sb, bool onWhiteBackdrop = false)
    {
        Player lp = Main.LocalPlayer;
        if (lp is null || !lp.active || lp.dead)
            return;

        Vector2 pos = lp.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.92f + 0.08f * MathF.Sin(time * 14f);

        Color deepGreen = new(12, 145, 52);
        Color neonGreen = new(48, 255, 88);
        Color limeCore = new(210, 255, 195);
        Color pureWhite = Color.White;

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        Texture2D starRay = EffectDrawing.PointedStarRay;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;

        if (onWhiteBackdrop)
        {
            sb.Draw(bloom, pos, null, EffectDrawing.Surface(Color.Black, 0.85f),
                0f, bloom.Size() * 0.5f, (42f * pulse) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(starRay, pos, null, EffectDrawing.Surface(Color.Black, 0.95f),
                0f, starRay.Size() * 0.5f, new Vector2((60f * pulse) / starRay.Width, (15f * pulse) / starRay.Height), SpriteEffects.None, 0f);
            sb.Draw(starRay, pos, null, EffectDrawing.Surface(Color.Black, 0.95f),
                MathHelper.PiOver2, starRay.Size() * 0.5f, new Vector2((60f * pulse) / starRay.Width, (15f * pulse) / starRay.Height), SpriteEffects.None, 0f);
        }

        // 1. Мягкая зелёная аура
        sb.Draw(bloom, pos, null, EffectDrawing.Emission(deepGreen, 0.52f),
            0f, bloom.Size() * 0.5f, (72f * pulse) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, pos, null, EffectDrawing.Emission(neonGreen, 0.68f),
            0f, bloom.Size() * 0.5f, (36f * pulse) / bloom.Width, SpriteEffects.None, 0f);

        // 2. Белые заострённые лучи CrossFlare ПОД зелёной звездой (выступают острыми белыми краями)
        float outerLen = 54f * pulse;
        float outerThick = 11.5f * pulse;
        sb.Draw(starRay, pos, null, EffectDrawing.Emission(pureWhite, 0.95f),
            0f, starRay.Size() * 0.5f, new Vector2(outerLen / starRay.Width, outerThick / starRay.Height), SpriteEffects.None, 0f);
        sb.Draw(starRay, pos, null, EffectDrawing.Emission(pureWhite, 0.95f),
            MathHelper.PiOver2, starRay.Size() * 0.5f, new Vector2(outerLen / starRay.Width, outerThick / starRay.Height), SpriteEffects.None, 0f);

        // Диагональные белые острые шипы (чуть короче и тоньше, плавно дышат)
        float diagLen = 30f * pulse;
        float diagThick = 6.5f * pulse;
        sb.Draw(starRay, pos, null, EffectDrawing.Emission(pureWhite, 0.78f),
            MathHelper.PiOver4, starRay.Size() * 0.5f, new Vector2(diagLen / starRay.Width, diagThick / starRay.Height), SpriteEffects.None, 0f);
        sb.Draw(starRay, pos, null, EffectDrawing.Emission(pureWhite, 0.78f),
            -MathHelper.PiOver4, starRay.Size() * 0.5f, new Vector2(diagLen / starRay.Width, diagThick / starRay.Height), SpriteEffects.None, 0f);

        // 3. Тонкое кольцо ядра хитбокса (~22px)
        sb.Draw(ring, pos, null, EffectDrawing.Emission(neonGreen, 0.62f),
            time * 2.4f, ring.Size() * 0.5f, (22f * pulse) / ring.Width, SpriteEffects.None, 0f);

        // 4. Неоново-зелёное тело звезды поверх белой подложки
        EffectDrawing.DrawBlackCrimsonStar(
            sb: sb,
            screenCenter: pos,
            rotation: time * 1.15f,
            mainLengthPx: 32f * pulse,
            crossLengthPx: 32f * pulse,
            thicknessPx: 5.2f,
            intensity: 1.0f,
            outerGlowColor: neonGreen,
            rimColor: limeCore
        );

        // 5. Резкое белое ядро-ромб в самом центре (якорь взгляда)
        sb.Draw(diamond, pos, null, EffectDrawing.Emission(pureWhite, 1.0f),
            0f, diamond.Size() * 0.5f, new Vector2((16f * pulse) / diamond.Width, (6f * pulse) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pos, null, EffectDrawing.Emission(pureWhite, 1.0f),
            MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((16f * pulse) / diamond.Width, (6f * pulse) / diamond.Height), SpriteEffects.None, 0f);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (_skyFade > 0.03f && _skyFade > ScreenPostProcessSystem.DesaturateIntensity)
            EffectDrawing.DrawCrimsonStarfield(sb, screenOffset, _skyFade);

        if (!IsDrawingColored)
            return;

        

        _lastColoredPassFrame = Main.GameUpdateCount;

        int ringType = ModContent.ProjectileType<AlchemicalHazardRingProjectile>();
        int wallType = ModContent.ProjectileType<ConclaveCorridorWallProjectile>();
        int eyeType = ModContent.ProjectileType<ConclaveWatcherEyeProjectile>();
        int horizWallType = ModContent.ProjectileType<ConclaveHorizontalLaserWallProjectile>();
        int starType = ModContent.ProjectileType<ConclaveCrimsonStarProjectile>();
        int sweepType = ModContent.ProjectileType<ConclaveSweepingLaserProjectile>();
        int arbiterType = ModContent.ProjectileType<ArbiterSafeZoneCircleProjectile>();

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

        bool starsInverted = false;

        // 0. Сначала рисуем сплошной чёрный/белый фон горизонтального коридора, чтобы он гарантированно лежал ПОД звёздами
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

        if (hasCorridor)
            DrawPlayerHitboxStar(sb, starsInverted);

        sb.End();
    }
}