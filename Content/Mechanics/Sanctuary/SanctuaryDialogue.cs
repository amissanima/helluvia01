using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;

namespace helluvia01.Content.Mechanics.Sanctuary;

internal readonly record struct DialogueAction(string Label, string Status, bool Enabled,
    int Progress = 0, int Goal = 0, int Preview = 0);

public abstract class SanctuarySpeaker : SanctuaryResident
{
    internal abstract string Title { get; }
    internal abstract string Portrait { get; }
    internal virtual Texture2D PortraitArt => ModContent.Request<Texture2D>(Portrait,
        ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
    internal abstract Rectangle PortraitFrame { get; }
    internal abstract DialogueAction Action { get; }
    internal abstract void Accept();

    public override void SetChatButtons(ref string button, ref string button2)
    {
        var action = Action;
        button = action.Enabled ? action.Label : action.Status;
        button2 = "";
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (firstButton) Accept();
    }
}

public sealed class SanctuaryDialogue : ModSystem
{
    private static readonly TooltipProfile Silver = new(
        new Color(178, 215, 255), new Color(58, 76, 131), new Color(255, 249, 220),
        CardBackground: new Color(12, 14, 28, 248), ShowRuneWatermark: false,
        WaveSpeed: 2.8f, BobAmplitude: .45f, EmberCount: 4);

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.gameMenu || !SanctuaryAccess.Active) return;
        int id = Main.LocalPlayer.talkNPC;
        if (id < 0 || id >= Main.maxNPCs || !Main.npc[id].active ||
            Main.npc[id].ModNPC is not SanctuarySpeaker speaker) return;

        int index = layers.FindIndex(layer => layer.Name == "Vanilla: NPC / Sign Dialog");
        if (index < 0) return; // NPC chat hooks still work with alternate UI mods.
        layers[index] = new LegacyGameInterfaceLayer("helluvia01: Sanctuary dialogue", () =>
        {
            if (Main.LocalPlayer.talkNPC == id) Draw(speaker);
            return true;
        }, InterfaceScaleType.UI);
    }

    internal static void Close()
    {
        Main.LocalPlayer.SetTalkNPC(-1);
        Main.npcChatText = "";
    }

    private static void Draw(SanctuarySpeaker speaker)
    {
        Player player = Main.LocalPlayer;
        if (player.dead || !speaker.NPC.active || player.Distance(speaker.NPC.Center) > 200 ||
            Main.keyState.IsKeyDown(Keys.Escape))
        {
            Close();
            return;
        }

        var action = speaker.Action;
        var font = FontAssets.MouseText.Value;
        var viewport = Main.instance.GraphicsDevice.Viewport;
        int screen = (int)(viewport.Width / Main.UIScale);
        int width = Math.Min(650, screen - 24);
        int portrait = width >= 500 ? 112 : 0;
        int inner = width - 40 - portrait;
        const float scale = .94f;
        int step = (int)Math.Ceiling(font.LineSpacing * scale);
        var lines = new List<string>();
        string line = "";
        foreach (string word in Main.npcChatText.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string joined = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && font.MeasureString(joined).X * scale > inner)
            {
                lines.Add(line);
                line = word;
            }
            else line = joined;
        }
        lines.Add(line);
        int body = Math.Max(96, step * lines.Count + 35 + (action.Goal > 0 ? 16 : 0));
        int height = 68 + body + 73;
        int top = Math.Clamp((int)(viewport.Height / Main.UIScale) - height - 12, 8, 56);
        Rectangle card = new((screen - width) / 2, top, width, height);
        Point mouse = Main.MouseScreen.ToPoint();
        if (card.Contains(mouse)) player.mouseInterface = true;
        CustomTooltipRenderer.DrawCustomCard(card, speaker.Title, Silver);

        int x = card.Left + 20 + portrait;
        int y = card.Top + 68;
        if (portrait > 0)
        {
            Vector2 center = new(card.Left + 71, y + body / 2 - 4);
            var ring = EffectDrawing.SeraphicRuneRing;
            Main.spriteBatch.Draw(ring, center, null, EffectDrawing.Emission(Silver.PrimaryColor, .34f),
                Main.GlobalTimeWrappedHourly * .20f, ring.Size() / 2f, 104f / ring.Width, SpriteEffects.None, 0);
            var art = speaker.PortraitArt;
            Rectangle frame = speaker.PortraitFrame;
            Main.spriteBatch.Draw(art, center, frame, Color.White, 0,
                new Vector2(frame.Width / 2, frame.Height / 2), 96f / frame.Height, SpriteEffects.None, 0);
        }
        foreach (string text in lines)
        {
            Utils.DrawBorderString(Main.spriteBatch, text, new Vector2(x, y), Color.White, scale);
            y += step;
        }

        if (action.Goal > 0)
        {
            var bar = new Rectangle(x, card.Bottom - 112, inner, 7);
            var pixel = TextureAssets.MagicPixel.Value;
            Main.spriteBatch.Draw(pixel, bar, new Color(42, 49, 74));
            int current = inner * action.Progress / action.Goal;
            int projected = inner * Math.Min(action.Goal, action.Progress + action.Preview) / action.Goal;
            if (projected > current)
                Main.spriteBatch.Draw(pixel, new Rectangle(x + current, bar.Y, projected - current, 7),
                    new Color(83, 117, 153));
            if (current > 0)
                Main.spriteBatch.Draw(pixel, new Rectangle(x, bar.Y, current, 7), new Color(104, 217, 255));
        }
        string status = action.Status;
        Utils.DrawBorderString(Main.spriteBatch, status, new Vector2(x, card.Bottom - 100),
            action.Enabled ? new Color(146, 234, 241) : new Color(168, 180, 214),
            Math.Min(.82f, inner / font.MeasureString(status).X));

        CustomTooltipRenderer.DrawCardDivider(card.Left + 18, card.Bottom - 77, width - 36, Silver, true);
        int buttonWidth = (width - 40) * 2 / 3;
        Rectangle accept = new(card.Left + 19, card.Bottom - 59, buttonWidth, 34);
        Rectangle leave = new(accept.Right + 6, accept.Top, card.Right - accept.Right - 24, 34);
        if (Button(accept, action.Label, action.Enabled, mouse)) speaker.Accept();
        else if (Button(leave, "До встречи", true, mouse)) Close();
    }

    private static bool Button(Rectangle box, string label, bool enabled, Point mouse)
    {
        bool hover = enabled && box.Contains(mouse);
        var font = FontAssets.MouseText.Value;
        float scale = Math.Min(.93f, (box.Width - 10) / font.MeasureString(label).X);
        int left = box.Center.X - (int)(font.MeasureString(label).X * scale / 2);
        if (hover)
            CustomTooltipRenderer.DrawCardTitle(label, left, box.Top + 5, box.Right - left, Silver, scale);
        else
            Utils.DrawBorderString(Main.spriteBatch, label, new Vector2(left, box.Top + 5),
                enabled ? Silver.PrimaryColor : new Color(115, 124, 149), scale);
        if (!hover || !Main.mouseLeft || !Main.mouseLeftRelease) return false;
        Main.mouseLeftRelease = false;
        return true;
    }
}
