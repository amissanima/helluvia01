#nullable enable
using System;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

/// <summary>
/// Контракт для снарядов MinaTheWitchBoss, которые рисуются в цветном проходе
/// MinaScenePass поверх полноэкранного ЧБ / пересвета / тумана.
/// </summary>
public interface IMinaDeferredColoredVisual
{
    int ColoredDrawOrder { get; }
    void DrawColoredPass(SpriteBatch sb, Matrix targetTransform);
}

public sealed class MinaScenePass : ModSystem, ICinematicScenePass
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

    public int Priority => 55;
    public bool IsActive => IsDrawingColored || _eclipseFade > 0.01f;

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
            ScreenPostProcessSystem.RegisterScenePass(this);
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.UnregisterScenePass(this);

        _eclipseFade = 0f;
        _cameraZoom = 1f;
        _cameraLockBlend = 0f;
    }

    public override void OnWorldUnload()
    {
        _eclipseFade = 0f;
        _cameraZoom = 1f;
        _cameraLockBlend = 0f;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        bool wantsEclipse = TryGetActiveBoss(out MinaTheWitchBoss? boss) && boss.IsVioletEclipseSkyActive;
        float target = wantsEclipse ? 1f : 0f;
        _eclipseFade = MathHelper.Lerp(_eclipseFade, target, target > _eclipseFade ? 0.08f : 0.045f);
        if (_eclipseFade < 0.004f)
            _eclipseFade = 0f;
    }

    public override void ModifyScreenPosition()
    {
        if (Main.dedServ)
            return;

        bool hasLock = TryGetActiveBoss(out MinaTheWitchBoss? boss) && boss.TryGetCameraFocusLock(out _lockedCenter);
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

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (_eclipseFade > 0.01f)
            backgroundColor = Color.Lerp(backgroundColor, new Color(8, 2, 16), _eclipseFade);
    }

    public void DrawBackgroundLayer(SpriteBatch sb)
    {
        if (_eclipseFade > 0.01f && _eclipseFade > ScreenPostProcessSystem.DesaturateIntensity)
            EffectDrawing.DrawMinaVioletEclipseBackdrop(sb, _eclipseFade);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (_eclipseFade > 0.03f && _eclipseFade > ScreenPostProcessSystem.DesaturateIntensity)
            EffectDrawing.DrawMinaVioletStarfield(sb, screenOffset, _eclipseFade);

        if (!IsDrawingColored)
            return;

        _lastColoredFrame = Main.GameUpdateCount;

        Span<DeferredEntry> entries = stackalloc DeferredEntry[128];
        int count = 0;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.ModProjectile is IMinaDeferredColoredVisual visual && count < entries.Length)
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

        // 1. Фоновые круги / арены (ColoredDrawOrder < 10)
        int split = 0;
        while (split < count && entries[split].Order < 10)
        {
            if (Main.projectile[entries[split].ProjIndex].ModProjectile is IMinaDeferredColoredVisual bg)
                bg.DrawColoredPass(sb, targetTransform);
            split++;
        }

        // 2. Передний план: лазеры, глаза, узлы Axiom (ColoredDrawOrder >= 10)
        for (int i = split; i < count; i++)
        {
            if (Main.projectile[entries[i].ProjIndex].ModProjectile is IMinaDeferredColoredVisual fg)
                fg.DrawColoredPass(sb, targetTransform);
        }

        // 3. Поверх ЧБ-слоя во время 11+ Orbs Apotheosis — подсознательные вспышки текста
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
        // Как у MestarienMestari: даём бесконечное время крыльев, чтобы бой оставался честным и динамичным
        if (MinaScenePass.IsBossFightActive)
        {
            if (Player.wingTimeMax > 0)
                Player.wingTime = Player.wingTimeMax;
            if (Player.rocketTimeMax > 0)
                Player.rocketTime = Player.rocketTimeMax;
        }
    }
}
