#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Town;

/// <summary>Presentation only. Does not touch AI, frame selection, combat or chat.</summary>
public sealed class WitchOccultVisuals : GlobalNPC
{
    public override bool InstancePerEntity => true;
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation) =>
        entity.type == ModContent.NPCType<CovenantWitchNPC>();

    private int _moodTimer;
    private bool _unhappy;
    internal float FogAmount { get; private set; }
    internal int PolymorphCooldown { get; private set; }

    internal void StartPolymorphCooldown() => PolymorphCooldown = WitchOccultProfile.PolymorphCooldownTicks;

    private static int Clock(NPC npc, int period) =>
        (int)((Main.GameUpdateCount + (ulong)(npc.whoAmI * 41)) % (ulong)period);

    internal static float Pulse(int age, int life)
    {
        if (age < 0 || age >= life) return 0f;
        return MathHelper.SmoothStep(0f, 1f, Math.Min(age / 7f, (life - age) / 10f));
    }

    internal static float PixelAmount(NPC npc) =>
        Pulse(Clock(npc, WitchOccultProfile.PixelPeriod), WitchOccultProfile.PixelLifetime);

    public override void PostAI(NPC npc)
    {
        if (PolymorphCooldown > 0) PolymorphCooldown--;
        if (Main.dedServ || Main.gameMenu) return;

        Player viewer = Main.LocalPlayer;
        if (viewer.active && Vector2.DistanceSquared(viewer.Center, npc.Center) <
            WitchOccultProfile.VisualRange * WitchOccultProfile.VisualRange)
        {
            if (--_moodTimer <= 0)
            {
                _moodTimer = WitchOccultProfile.MoodPollTicks;
                // Terraria's actual happiness uses the speaking player's biome. This is
                // a local visual sample, not a change to prices or NPC happiness itself.
                _unhappy = npc.homeless || (Main.ShopHelper != null &&
                    Main.ShopHelper.GetShoppingSettings(viewer, npc).PriceAdjustment > WitchOccultProfile.UnhappyPrice);
            }
        }
        else
        {
            _moodTimer = 0;
            _unhappy = false;
        }
        FogAmount = MathHelper.Lerp(FogAmount, _unhappy ? 1f : 0f, 0.045f);
        if (FogAmount < 0.002f) FogAmount = 0f;
    }

    public override bool PreDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || Main.gameMenu || npc.IsABestiaryIconDummy) return true;
        // Both shaders are composited UNDER the vanilla sprite. The core sprite is never dissolved.
        WitchLocalShaderSystem.DrawBehind(npc, spriteBatch, screenPos, FogAmount);
        return true;
    }

    public override void PostDraw(NPC npc, SpriteBatch sb, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || Main.gameMenu || npc.IsABestiaryIconDummy) return;
        int age = Clock(npc, WitchOccultProfile.GlyphPeriod);
        float env = Pulse(age, WitchOccultProfile.GlyphLifetime);
        if (env <= 0.005f) return;
        int cycle = (int)(((Main.GameUpdateCount + (ulong)(npc.whoAmI * 41)) /
            (ulong)WitchOccultProfile.GlyphPeriod) % 4UL);
        Texture2D? glyph = EffectDrawing.GetOccultGlyph(cycle);
        if (glyph == null) return;
        float t = age / (float)WitchOccultProfile.GlyphLifetime;
        float side = (cycle & 1) == 0 ? -1f : 1f;
        Vector2 pos = npc.Center - screenPos + new Vector2(side * (36f + 6f * t), -12f - t * 18f);
        float scale = WitchOccultProfile.GlyphSize / Math.Max(glyph.Width, glyph.Height);
        float alpha = env * WitchOccultProfile.GlyphOpacity;
        sb.Draw(glyph, pos, null, EffectDrawing.Surface(WitchOccultProfile.Ink, alpha * 0.65f),
            side * 0.16f, glyph.Size() * 0.5f, scale * 1.12f, SpriteEffects.None, 0f);
        sb.Draw(glyph, pos, null, EffectDrawing.Emission(WitchOccultProfile.Rose, alpha),
            side * 0.16f, glyph.Size() * 0.5f, scale, SpriteEffects.None, 0f);
    }
}
