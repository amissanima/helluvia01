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
            if (!p.active)
                continue;

            if (p.type == ringType && p.ModProjectile is AlchemicalHazardRingProjectile ring)
                ring.DrawRingVisual(sb, targetTransform);
            else if (p.type == wallType && p.ModProjectile is ConclaveCorridorWallProjectile wall)
                wall.DrawWallVisual(sb);
            else if (p.type == horizWallType && p.ModProjectile is ConclaveHorizontalLaserWallProjectile hWall)
                hWall.DrawWallVisual(sb);
            else if (p.type == starType && p.ModProjectile is ConclaveCrimsonStarProjectile star)
                star.DrawStarVisual(sb);
            else if (p.type == eyeType && p.ModProjectile is ConclaveWatcherEyeProjectile eye)
                eye.DrawEyeVisual(sb);
        }

        sb.End();
    }
}