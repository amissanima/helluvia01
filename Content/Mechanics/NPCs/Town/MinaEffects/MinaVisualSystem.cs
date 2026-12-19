using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using helluvia01.Content.Particles;
using helluvia01.Content.Mechanics.TinkerWands.Systems;
using static helluvia01.Content.NPCs.Town.MinaVisualProfile;

namespace helluvia01.Content.NPCs.Town;

public sealed partial class MinaTheWitch
{
    private float proximity, shop;
    private ulong? visualTick;

    public override bool PreDraw(SpriteBatch sb, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ) return false;
        bool dummy = NPC.IsABestiaryIconDummy;
        if (!dummy && visualTick != Main.GameUpdateCount)
        {
            visualTick = Main.GameUpdateCount;
            Player viewer = Main.LocalPlayer;
            bool open = viewer.talkNPC == NPC.whoAmI && Main.npcShop > 0 && Main.playerInventory;
            float target = open ? 1f : Math.Clamp((Far - viewer.Distance(NPC.Center)) / (Far - Near), 0f, 1f);
            proximity = MathHelper.Lerp(proximity, target, 0.09f);
            shop = Math.Clamp(shop + (open ? 0.035f : -0.048f), 0f, 1f);
        }
        float t = Main.GlobalTimeWrappedHourly;
        float reveal = dummy ? 0f : MathHelper.SmoothStep(0f, 1f, shop);
        float near = dummy ? 0f : proximity;
        int facing = NPC.spriteDirection == 1 ? -1 : 1;
        Vector2 foot = NPC.Bottom - screenPos + new Vector2(0, NPC.gfxOffY);
        Vector2 At(float x, float y) => foot + new Vector2((x - 28) * facing, y - 82) * Scale;
        Vector4 anchor = Anchors[pose];
        Vector2 gem = At(anchor.Z == 0 ? 26 : anchor.Z, anchor.W == 0 ? 56 : anchor.W);
        float beat = 0.5f + 0.5f * MathF.Sin(t * 3.1f);
        if (!dummy)
        {
            DrawEmbers(sb, foot, t, near);
            if (near > 0.02f || reveal > 0f)
                DrawSeal(sb, foot - new Vector2(0, SpriteHeight * 0.5f), gem, t, near, reveal);
        }
        sb.Draw(TextureAssets.Npc[Type].Value, foot, NPC.frame, drawColor, 0f,
            new Vector2(28,82), Scale, facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);

        float flash = pose == CastRelease ? 1f : pose == CastExtend ? 0.42f : 0f;
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 eye = At(anchor.X + i * 3.5f, anchor.Y);
            Bloom(sb, eye, Gold, 8 + flash * 7, 7 + flash * 5, EyeGlow + beat * 0.12f + flash * 0.3f);
            Bloom(sb, eye, Ivory, 3, 4, 0.91f);
        }
        if (anchor.Z != 0)
        {
            Bloom(sb, gem, Ruby, 12 + 6 * beat + 7 * near, 12 + 6 * beat + 7 * near, GemGlow + near * 0.3f);
            float glint = MathF.Pow(beat, 7);
            if (glint > 0.05f)
                EffectDrawing.DrawSharpCrossFlare(gem, 0.16f, 0.18f, 11 + 5 * near, 1.5f, Plum, Ruby, Ivory, glint * 0.8f);
        }
        if (flash > 0)
        {
            Vector2 palm = At(2, 53);
            Ring(sb, palm, 8, t * 2, 16, Gold, flash);
            Glyph(sb, palm, t * 2, 5, flash, 1);
            Bloom(sb, palm, Ivory, 18, 18, flash * 0.8f);
        }
        return false;
    }

    private static void Bloom(SpriteBatch sb, Vector2 p, Color color, float w, float h, float alpha)
    {
        Texture2D tex = EffectDrawing.SoftBloomCircle;
        sb.Draw(tex, p, null, EffectDrawing.Emission(color, alpha), 0f, tex.Size() * 0.5f,
            new Vector2(w / tex.Width, h / tex.Height), SpriteEffects.None, 0f);
    }
}
