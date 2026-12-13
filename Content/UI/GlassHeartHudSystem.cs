#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;

namespace helluvia01.Content.UI;

public sealed class GlassHeartHudSystem : ModSystem
{
    // UI-only profile: logical UI pixels, not world pixels. Tune here without touching damage logic.
    private sealed record HudLayout(int Width = 94, int Height = 99,
        int SideMargin = 10, float VerticalAnchor = .55f, bool RightSide = false,
        int IconSize = 32, int TopSafeMargin = 132, int BottomSafeMargin = 70, float BackgroundOpacity = .16f);
    private static readonly HudLayout Layout = new();
    private static readonly Color Immediate = new(255, 158, 158);
    private static readonly Color Deferred = new(173, 221, 246);
    private static readonly Color Muted = new(175, 186, 205);

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ) return;
        int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (index < 0) index = layers.Count;
        layers.Insert(index, new LegacyGameInterfaceLayer("helluvia01: Glass Heart", DrawHud, InterfaceScaleType.UI));
    }

    private static bool DrawHud()
    {
        if (Main.gameMenu || Main.mapFullscreen || Main.playerInventory || Main.ingameOptionsWindow ||
            Main.drawingPlayerChat || Main.LocalPlayer is not { active: true, dead: false } p)
            return true;
        var state = p.GetModPlayer<GlassHeartPlayer>();
        if (!state.Equipped && !state.Broken && state.Pending <= 0 && state.LastHitTicks <= 0) return true;

        var cfg = GlassHeartProfile.Default;
        var l = Layout;
        float uiScale = Math.Max(.01f, Main.UIScale);
        int screenW = (int)(Main.screenWidth / uiScale);
        int screenH = (int)(Main.screenHeight / uiScale);
        int w = Math.Min(l.Width, screenW - 2 * l.SideMargin);
        int h = l.Height;
        int transientHeight = state.LastHitTicks > 0 ? 34 : 0;
        int maxY = screenH - h - transientHeight - l.BottomSafeMargin;
        if (w < 70 || maxY < l.TopSafeMargin) return true;
        // The right side is reserved for vanilla health, mana and the minimap.
        bool right = l.RightSide && Main.mapStyle != 1 && l.TopSafeMargin <= maxY;
        int x = right ? screenW - w - l.SideMargin : l.SideMargin;
        int y = Math.Clamp((int)(screenH * l.VerticalAnchor) - h / 2, l.TopSafeMargin, maxY);
        var sb = Main.spriteBatch;
        var pixel = TextureAssets.MagicPixel.Value;
        void Box(Rectangle r, Color c, float alpha = 1f) => sb.Draw(pixel, r, EffectDrawing.Surface(c, alpha));
        void Label(string s, float dy, Color c, float scale)
        {
            float measured = FontAssets.MouseText.Value.MeasureString(s).X;
            if (measured > 0) scale = Math.Min(scale, (w - 8f) / measured);
            Utils.DrawBorderString(sb, s, new Vector2(x + (w - measured * scale) * .5f, y + dy), c, scale);
        }
        float occupied = Math.Clamp(state.Pending / (float)Math.Max(1, state.Capacity), 0f, 1f);
        bool warning = !state.Broken && occupied >= .8f;
        Color accent = state.Broken || warning ? Immediate : Deferred;
        int bw = w - 12;
        Box(new Rectangle(x, y, w, h), new Color(13, 19, 30), l.BackgroundOpacity);
        var icon = EffectDrawing.Texture("helluvia01/Content/Particles/Accessories/GlassHeart_Crystal").Value;
        var cracks = EffectDrawing.Texture("helluvia01/Content/Particles/Accessories/GlassHeart_Cracks").Value;
        Rectangle heartRect = new(x + (w - l.IconSize) / 2, y + 3, l.IconSize, l.IconSize);
        sb.Draw(icon, heartRect, EffectDrawing.Surface(Color.White, state.Broken ? .22f : 1f));
        if (state.Pending > 0 || state.Broken)
        {
            int frame = state.Broken ? 3 : Math.Clamp((int)(occupied * 4f), 0, 3);
            int ch = cracks.Height / 4;
            sb.Draw(cracks, heartRect, new Rectangle(0, frame * ch, cracks.Width, ch),
                EffectDrawing.Surface(Color.White, state.Broken ? .48f : .95f));
        }
        Label(state.Broken ? "shattered" : $"{state.Free}/{state.Capacity}", 36, accent, .82f);
        Box(new Rectangle(x + 6, y + 54, bw, 4), new Color(45, 59, 76));
        if (!state.Broken && state.Free > 0)
        {
            int filled = Math.Clamp((int)(bw * state.Free / (float)Math.Max(1, state.Capacity)), 1, bw);
            Box(new Rectangle(x + 6, y + 54, filled, 4), accent);
        }
        int marker = Math.Clamp((int)(bw * cfg.Damage.RescueMinimumFreePercent / 100f), 0, bw - 1);
        Box(new Rectangle(x + 6 + marker, y + 52, 1, 8), Color.White, .9f);
        string status = state.Broken ? "after combat" : !state.CanDefer ? "inactive" :
            warning ? "shatter risk" : state.RescueReady ? "save ready" : "no save";
        Color statusColor = state.Broken || warning ? Immediate : state.CanDefer && state.RescueReady ? Deferred : Muted;
        if (!state.Broken) Label($"stored {state.Pending}", 63, Muted, .72f);
        Label(status, 80, statusColor, .72f);

        if (state.LastHitTicks > 0)
        {
            float opacity = Math.Clamp(state.LastHitTicks / 35f, 0f, 1f);
            Color red = Color.Lerp(Color.Transparent, Immediate, opacity);
            Color blue = Color.Lerp(Color.Transparent, Deferred, opacity);
            if (state.LastRescue)
                Label("saved at 1 HP", h + 2, blue, .72f);
            else if (state.LastReleased > 0)
                Label($"-{state.LastImmediate} burst", h + 2, red, .72f);
            else
            {
                Label($"-{state.LastImmediate} now", h + 2, red, .75f);
                Label($"+{state.LastDeferred} stored", h + 17, blue, .75f);
            }
        }
        return true;
    }
}
