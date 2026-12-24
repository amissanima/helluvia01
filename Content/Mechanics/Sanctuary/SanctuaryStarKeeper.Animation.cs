using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed partial class SanctuaryStarKeeper
{
    private const int FrameCount = 28, IdleCount = 24;
    private const int WalkFirst = 2, WalkCount = 14, WalkTicks = 5;
    private const int Listen = 16, HandToChest = 17, LowerHand = 18;
    // 19–22 are reserved for chair poses. The waterfall has no chair.
    private const int Guard = 23, CastTicks = 8, CastDuration = 5 * CastTicks;
    private int _step, _pose, _idle;
    private bool _resting;
    private ReLogic.Content.Asset<Texture2D>? _idleSheet;

    public override void FindFrame(int frameHeight)
    {
        if (Main.dedServ || frameHeight <= 0) return;
        _resting = false;
        if (!_walking) _step = 0;
        if (_cast > 0) _pose = Guard + (CastDuration - _cast) / CastTicks;
        else if (_talk > 0)
            _pose = _talk < 18 ? Listen : _talk < 42 ? HandToChest : _talk < 56 ? LowerHand : Listen;
        else if (_walking)
        {
            _pose = WalkFirst + _step / WalkTicks;
            _step = (_step + 1) % (WalkCount * WalkTicks);
        }
        else
        {
            _resting = true;
            _pose = 0;
            _idle = (int)(Main.GameUpdateCount / 5UL % IdleCount);
        }
        NPC.frame.Y = _pose * frameHeight;
        NPC.frame.Height = frameHeight;
    }

    private int _reportedRow = -1;
    private bool _reportedIdle;
    internal string DrawStatus { get; private set; } = "ещё не отрисована";
    internal ulong LastDrawTick { get; private set; }

    internal override void DrawResident(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D sheet = _resting
            ? (_idleSheet ??= ModContent.Request<Texture2D>(Texture + "_Idle", ReLogic.Content.AssetRequestMode.ImmediateLoad)).Value
            : Art;
        int height = sheet.Height / (_resting ? IdleCount : FrameCount);
        int row = _resting ? _idle : _pose;
        var source = new Rectangle(0, row * height, sheet.Width, height);
        // Both sheets face right. The sole ends two pixels above the frame edge.
        var anchor = new Vector2(sheet.Width / 2f, height - 2);
        var position = NPC.Bottom - screenPos;
        // A two-pixel contact shadow sits inside the light marble edge.
        if (row != 1 || _resting)
        {
            var pixel = TextureAssets.MagicPixel.Value;
            spriteBatch.Draw(pixel, position - new Vector2(10, 1), new Rectangle(0,0,1,1),
                new Color(40, 35, 75) * .22f, 0f, Vector2.Zero, new Vector2(20, 2), SpriteEffects.None, 0f);
            spriteBatch.Draw(pixel, position - new Vector2(7, 1), new Rectangle(0,0,1,1),
                new Color(35, 30, 65) * .32f, 0f, Vector2.Zero, new Vector2(14, 1), SpriteEffects.None, 0f);
        }
        // The painted waterfall is bright even where tile lighting is dim.
        drawColor = Color.Lerp(drawColor, Color.White, 0.55f);
        spriteBatch.Draw(sheet, position, source, drawColor, 0f, anchor, SpriteScale,
            NPC.spriteDirection < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        if (_cast > 0 && !_resting && row >= Guard)
            DrawBlessing(spriteBatch, position, row - Guard, screenPos);
        LastDrawTick = Main.GameUpdateCount;
        if (row != _reportedRow || _resting != _reportedIdle)
        {
            _reportedRow = row;
            _reportedIdle = _resting;
            DrawStatus = $"{sheet.Width}×{sheet.Height}, кадр {row}";
        }
    }

    // Orb centre in each of KeeperV3's five casting poses, relative to the soles.
    private static readonly Vector2[] Orb = {
        new(9,-32), new(12,-33), new(14,-35), new(16,-38), new(11,-30)
    };

    private void DrawBlessing(SpriteBatch batch, Vector2 feet, int pose, Vector2 screen)
    {
        float t = 1f - _cast / (float)CastDuration;
        float pulse = MathF.Sin(t * MathHelper.Pi);
        var tint = SanctuaryBlessings.Colors[_gift];
        var hub = feet + Orb[pose] * new Vector2(NPC.spriteDirection, 1) * SpriteScale;
        var bloom = EffectDrawing.SoftBloomCircle;
        var star = EffectDrawing.SoftSharpDiamond;
        batch.Draw(bloom, hub, null, EffectDrawing.Emission(tint, .85f * pulse),
            0f, bloom.Size() / 2f, (30 + 72 * pulse) / bloom.Width, SpriteEffects.None, 0f);
        for (int i = 0; i < 2; i++)
            batch.Draw(star, hub, null, EffectDrawing.Emission(Color.White, pulse),
                i * MathHelper.PiOver2 + t * .45f, star.Size() / 2f,
                new Vector2(48f / star.Width, 7f / star.Height) * pulse, SpriteEffects.None, 0f);

        for (int i = 0; i < 9; i++)
        {
            float a = MathHelper.TwoPi * (i / 9f + .65f * t);
            float travel = MathHelper.SmoothStep(0f, 1f, (t - .45f - i * .012f) / .42f);
            var point = Vector2.Lerp(hub, Main.LocalPlayer.Center - screen, travel);
            point += new Vector2(MathF.Cos(a), .65f * MathF.Sin(a)) * (12 + i) * pulse;
            batch.Draw(star, point, null, EffectDrawing.Emission(tint, pulse), a,
                star.Size() / 2f, new Vector2(10f / star.Width, 5f / star.Height), SpriteEffects.None, 0f);
        }
    }
}
