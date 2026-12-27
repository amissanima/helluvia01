#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    /// <summary>
    /// Рисует ряд алых плазменных шипов вдоль всей задней (левой) стенки арены для Атаки 2.
    /// Использует единую палитру AxiomPlasmaPalette.Crimson и батч-шейдер PlasmaNeedleBatch.
    /// </summary>
    public static void DrawBackWallPlasmaSpikes(
        SpriteBatch sb,
        Rectangle arenaWorldRect,
        float spikeLengthPx,
        float reveal01)
    {
        float rev = Math.Clamp(reveal01, 0f, 1f);
        if (Main.dedServ || rev <= 0.01f || arenaWorldRect.IsEmpty)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float liveLen = spikeLengthPx * rev;
        float leftScreenX = arenaWorldRect.Left - Main.screenPosition.X;
        float topScreenY = arenaWorldRect.Top - Main.screenPosition.Y;
        float h = arenaWorldRect.Height;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        AxiomPlasmaPalette pal = AxiomPlasmaPalette.Crimson;

        // 1. Непрерывная светящаяся алая подложка вдоль левой кромки арены
        sb.Draw(pixel, new Vector2(leftScreenX, topScreenY), new Rectangle(0, 0, 1, 1),
            Emission(pal.Mid, 0.24f * rev), 0f, Vector2.Zero, new Vector2(liveLen * 1.15f, h), SpriteEffects.None, 0f);
        sb.Draw(pixel, new Vector2(leftScreenX, topScreenY), new Rectangle(0, 0, 1, 1),
            Surface(pal.Dark, 0.92f * rev), 0f, Vector2.Zero, new Vector2(10f * rev, h), SpriteEffects.None, 0f);
        DrawCrispLine(sb, new Vector2(leftScreenX + 10f * rev, topScreenY), new Vector2(leftScreenX + 10f * rev, topScreenY + h),
            2.0f, Emission(pal.Edge, 0.85f * rev));

        // 2. Плотный ряд острых плазменных шипов, торчащих из левой стенки вправо (+X)
        const float pitchY = 30f;
        int count = Math.Max(4, (int)MathF.Ceiling(h / pitchY));

        bool shaderBatch = BeginAxiomNeedleBatch(sb, localNeedleSort01: 0f);
        for (int i = 0; i <= count; i++)
        {
            float worldY = arenaWorldRect.Top + i * pitchY + 12f;
            if (worldY > arenaWorldRect.Bottom - 8f)
                break;

            float pulse = 0.88f + 0.12f * MathF.Sin(time * 7.2f + i * 0.75f);
            float len = liveLen * (i % 2 == 0 ? 1.18f : 0.92f) * pulse;
            float wid = (i % 2 == 0 ? 22f : 18f) * rev;

            // Смещаем центр иглы так, чтобы её основание было утоплено в левой стенке, а острие торчало в арену
            Vector2 spikeWorld = new(arenaWorldRect.Left + len * 0.42f, worldY);
            DrawAxiomSculptedNeedle(
                sb,
                spikeWorld,
                rotation: 0f, // Смотрит строго вправо (+X)
                lengthPx: len * 1.35f,
                widthPx: wid,
                colorMode: 0,
                heat01: 0.60f + 0.30f * pulse,
                seed01: (i * 0.173f) % 1f,
                alpha: rev,
                shaderBatchActive: shaderBatch
            );
        }
        EndAxiomNeedleBatch(sb, shaderBatch);
    }
}
