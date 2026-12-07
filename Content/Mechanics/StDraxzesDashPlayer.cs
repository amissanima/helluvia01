#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public sealed class StDraxzesDashPlayer : ModPlayer
{
    public bool IsDashing;

    public override void ResetEffects()
    {
        IsDashing = false;
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (IsDashing)
            modifiers.FinalDamage *= 0.70f;
    }
}
/// <summary>
/// Слой отрисовки крыльев и уменьшенного рунического круга за спиной героя на время рывка.
/// </summary>
public sealed class StDraxzesDashVisualLayer : PlayerDrawLayer
{
    private const string WingsTexturePath = "helluvia01/Content/Assets/StDraxzesDoubleChainsaw/SeraphicWings";

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.BackAcc);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;

        return drawInfo.drawPlayer.GetModPlayer<StDraxzesDashPlayer>().IsDashing;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        Vector2 center = player.MountedCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        Color darkCont = new(26, 20, 44);
        Color holyGold = new(255, 220, 110);
        Color celestialBlue = new(175, 230, 255);

        // 1. Малый рунический круг на герое (диаметр ~128 px вместо 285 px)
        Texture2D runeRing = EffectDrawing.SeraphicRuneRing;
        Vector2 runeOrigin = runeRing.Size() * 0.5f;
        float smallDiam = 128f;
        float runeScale = smallDiam / runeRing.Width;
        float runeRot = time * 2.2f;

        drawInfo.DrawDataCache.Add(new DrawData(
            runeRing,
            center,
            null,
            EffectDrawing.Surface(darkCont, 0.55f),
            runeRot,
            runeOrigin,
            runeScale * 1.03f,
            SpriteEffects.None,
            0
        ));

        drawInfo.DrawDataCache.Add(new DrawData(
            runeRing,
            center,
            null,
            EffectDrawing.Emission(holyGold, 0.9f),
            runeRot,
            runeOrigin,
            runeScale,
            SpriteEffects.None,
            0
        ));

        drawInfo.DrawDataCache.Add(new DrawData(
            runeRing,
            center,
            null,
            EffectDrawing.Emission(celestialBlue, 0.65f),
            -runeRot * 0.75f,
            runeOrigin,
            runeScale * 1.15f,
            SpriteEffects.None,
            0
        ));

        if (ModContent.HasAsset(WingsTexturePath))
        {
            Texture2D wingsTex = ModContent.Request<Texture2D>(WingsTexturePath, AssetRequestMode.ImmediateLoad).Value;

            // На исходном спрайте крепление слева, а крылья расправлены вправо (назад для персонажа, смотрящего влево)
            bool faceLeft = player.direction == -1;
            SpriteEffects wingsEffects = faceLeft ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

            // Точка крепления у спины персонажа (подстроена под левый зажим на спрайте)
            Vector2 wingsOrigin = new(
                faceLeft ? wingsTex.Width * 0.10f : wingsTex.Width * 0.90f,
                wingsTex.Height * 0.48f
            );

            // Масштабируем крылья в коде до аккуратного игрового размера (68 px в ширину; можно менять от 52f до 84f)
            const float targetWingsWidthPx = 68f;
            float baseScale = targetWingsWidthPx / wingsTex.Width;
            float flapPulse = 1f + MathF.Sin(time * 28f) * 0.06f;

            Vector2 wingsScale = new(baseScale, baseScale * flapPulse);
            Vector2 wingsPos = center + new Vector2(-player.direction * 3f, -2f);

            // Мягкое золотое свечение под крыльями
            drawInfo.DrawDataCache.Add(new DrawData(
                wingsTex,
                wingsPos,
                null,
                EffectDrawing.Emission(holyGold, 0.55f),
                player.fullRotation,
                wingsOrigin,
                wingsScale * 1.08f,
                wingsEffects,
                0
            ));

            // Основной спрайт крыльев
            drawInfo.DrawDataCache.Add(new DrawData(
                wingsTex,
                wingsPos,
                null,
                Color.White,
                player.fullRotation,
                wingsOrigin,
                wingsScale,
                wingsEffects,
                0
            ));
        }
    }
}