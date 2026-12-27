#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Общий интерфейс для оружия с разделением ПКМ на «быстрый клик» (установка объекта)
/// и «зажатие ПКМ» (мгновенный сброс всех активных объектов: зеркала Vespera, клоны Epitaph и т.д.).
/// </summary>
public interface IRmbTapHoldHandler
{
    int RmbHoldRecallTicks => 26; // ~0.43 сек удержания для сброса
    bool HasRecallableEntities(Player player);
    Color HoldRingColor => Color.White;
    void OnRmbTap(Player player);
    void OnRmbHoldRecall(Player player);
}

public sealed class RmbHoldRecallPlayer : ModPlayer
{
    private bool _wasRmbDown;
    private bool _gestureActive;
    private bool _recallTriggered;
    private int _holdTicks;
    private int _activeThreshold = 26;
    private Color _ringColor = Color.White;

    public bool IsShowingHoldRing => _gestureActive && !_recallTriggered && _holdTicks >= 5;
    public float HoldProgress01 => Math.Clamp(_holdTicks / (float)Math.Max(1, _activeThreshold), 0f, 1f);
    public Color RingColor => _ringColor;

    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        if (!Player.active || Player.dead || Player.CCed || Player.noItems
            || Player.HeldItem.ModItem is not IRmbTapHoldHandler handler)
        {
            ResetGesture();
            _wasRmbDown = Main.mouseRight;
            return;
        }

        bool rmbDown = Main.mouseRight && !Player.mouseInterface && !Main.mapFullscreen;
        bool justPressed = rmbDown && !_wasRmbDown;
        bool justReleased = !rmbDown && _wasRmbDown;
        _wasRmbDown = rmbDown;

        _activeThreshold = Math.Max(12, handler.RmbHoldRecallTicks);
        _ringColor = handler.HoldRingColor;

        if (justPressed)
        {
            if (!handler.HasRecallableEntities(Player))
            {
                // Если активных объектов (зеркал/клонов) нет — ставим мгновенно в первый кадр без задержки!
                handler.OnRmbTap(Player);
                _gestureActive = false;
                _recallTriggered = true;
                _holdTicks = 0;
                return;
            }

            _gestureActive = true;
            _recallTriggered = false;
            _holdTicks = 0;
        }

        if (_gestureActive && rmbDown && !_recallTriggered)
        {
            _holdTicks++;
            if (_holdTicks >= _activeThreshold)
            {
                _recallTriggered = true;
                _gestureActive = false;
                _holdTicks = 0;
                handler.OnRmbHoldRecall(Player);
            }
        }
        else if (justReleased)
        {
            if (_gestureActive && !_recallTriggered)
                handler.OnRmbTap(Player);

            ResetGesture();
        }
    }

    private void ResetGesture()
    {
        _gestureActive = false;
        _recallTriggered = false;
        _holdTicks = 0;
    }

    public override void UpdateDead()
    {
        ResetGesture();
        _wasRmbDown = false;
    }

    public override void OnEnterWorld()
    {
        ResetGesture();
        _wasRmbDown = false;
    }
}

public sealed class RmbHoldRecallVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawHoldRingAfterProjectiles;
    public override void Unload() => On_Main.DrawProjectiles -= DrawHoldRingAfterProjectiles;

    private static void DrawHoldRingAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (Main.dedServ || Main.LocalPlayer == null || !Main.LocalPlayer.active)
            return;

        if (!Main.LocalPlayer.TryGetModPlayer(out RmbHoldRecallPlayer rp) || !rp.IsShowingHoldRing)
            return;

        float p = rp.HoldProgress01;
        Vector2 sc = Main.LocalPlayer.MountedCenter - Main.screenPosition + new Vector2(0f, -44f);
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Main.spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        const float w = 48f;
        Vector2 left = sc + new Vector2(-w * 0.5f, 0f);
        Main.spriteBatch.Draw(ribbon, left - new Vector2(2f, 0f), null, EffectDrawing.Surface(new Color(8, 6, 12), 0.90f), 0f, ribOrig, new Vector2((w + 4f) / ribbon.Width, 7.5f / ribbon.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(ribbon, left, null, EffectDrawing.Emission(rp.RingColor, 0.95f), 0f, ribOrig, new Vector2((w * p) / ribbon.Width, 3.8f / ribbon.Height), SpriteEffects.None, 0f);

        Main.spriteBatch.End();
    }
}
