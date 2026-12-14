#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

public sealed class MestarienScenePass : ModSystem, ICinematicScenePass
{
    private static float _skyFade;

    public int Priority => 50;

    public bool IsActive => IsDrawingColored || _skyFade > 0.01f;

    public static bool IsDrawingColored
    {
        get
        {
            if (Main.dedServ || Main.gameMenu)
                return false;

            int ringType = ModContent.ProjectileType<AlchemicalHazardRingProjectile>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.type == ringType)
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
    }

    public override void OnWorldUnload()
    {
        _skyFade = 0f;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        float target = IsCrimsonSkyActive ? 1f : 0f;
        _skyFade = MathHelper.Lerp(_skyFade, target, target > _skyFade ? 0.06f : 0.04f);
        if (_skyFade < 0.004f)
            _skyFade = 0f;
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (_skyFade > 0.01f)
            backgroundColor = Color.Lerp(backgroundColor, Color.Black, _skyFade);
    }

    public void DrawBackgroundLayer(SpriteBatch sb)
    {
        // Если LonginusCinematicSystem уже затемняет фон сильнее, не рисуем чёрный слой дважды
        if (_skyFade > 0.01f && _skyFade > ScreenPostProcessSystem.DesaturateIntensity)
            EffectDrawing.DrawBlackEclipseBackdrop(sb, _skyFade);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        // 1. Красные звёзды (без дублирования, если активен Longinus eclipse)
        if (_skyFade > 0.03f && _skyFade > ScreenPostProcessSystem.DesaturateIntensity)
            EffectDrawing.DrawCrimsonStarfield(sb, screenOffset, _skyFade);

        // 2. Цветные кольца перехода поверх ЧБ
        if (!IsDrawingColored)
            return;

        int ringType = ModContent.ProjectileType<AlchemicalHazardRingProjectile>();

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
            if (p.active && p.type == ringType && p.ModProjectile is AlchemicalHazardRingProjectile ring)
                ring.DrawRingVisual(sb, targetTransform);
        }

        sb.End();
    }
}