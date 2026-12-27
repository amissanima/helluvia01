#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Стаки метки Надира на цели (до 15). Каждая метка = +1 рифт при активации ПКМ.
/// Не вечный эффект: сгорает спустя 8 секунд без обновления.
/// </summary>
public sealed class NadirMarkGlobalNPC : GlobalNPC
{
    public const int MaxMarks = 15;
    public const int MarkDurationTicks = 8 * 60;

    private static readonly Color VoidObsidian = new(6, 4, 18);
    private static readonly Color ElectricCyan = new(46, 216, 255);
    private static readonly Color DeepIndigo = new(82, 64, 255);
    private static readonly Color StarWhite = new(242, 252, 255);

    public override bool InstancePerEntity => true;

    public int Marks { get; private set; }
    public int DecayTimer { get; private set; }
    private float _hitPulse;

    public void AddMarks(int amount = 1)
    {
        if (amount <= 0)
            return;

        Marks = Math.Clamp(Marks + amount, 0, MaxMarks);
        DecayTimer = MarkDurationTicks;
        _hitPulse = 1f;
    }

    public int ConsumeMarks()
    {
        int consumed = Marks;
        Marks = 0;
        DecayTimer = 0;
        _hitPulse = 0f;
        return consumed;
    }

    public override void ResetEffects(NPC npc)
    {
        if (_hitPulse > 0f)
            _hitPulse = Math.Max(0f, _hitPulse - 0.09f);

        if (Marks > 0)
        {
            DecayTimer--;
            if (DecayTimer <= 0)
                Marks = 0;
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || Marks <= 0 || !npc.active)
            return;

        float fade = MathHelper.Clamp(DecayTimer / 30f, 0f, 1f);
        float ratio = Marks / (float)MaxMarks;
        float time = Main.GlobalTimeWrappedHourly;

        Vector2 anchor = npc.Top - new Vector2(0f, 24f) - screenPos;
        float size = (16f + 12f * ratio) * (1f + 0.35f * _hitPulse);
        float rot = MathHelper.PiOver4 + MathF.Sin(time * 4.2f + npc.whoAmI) * 0.08f;

        Texture2D shard = EffectDrawing.SoftDiamondShard;
        Vector2 origin = shard.Size() * 0.5f;
        Vector2 rayScale = new((size * 2.1f) / shard.Width, (4.2f + 2.4f * ratio) / shard.Height);

        // X-сигил разлома над помеченной целью
        for (int s = 0; s < 2; s++)
        {
            float a = rot + s * MathHelper.PiOver2;
            spriteBatch.Draw(shard, anchor, null, EffectDrawing.Surface(VoidObsidian, 0.90f * fade),
                a, origin, rayScale * new Vector2(1.12f, 1.55f), SpriteEffects.None, 0f);
            spriteBatch.Draw(shard, anchor, null, EffectDrawing.Emission(Color.Lerp(ElectricCyan, DeepIndigo, s * 0.55f), 0.95f * fade),
                a, origin, rayScale, SpriteEffects.None, 0f);
            spriteBatch.Draw(shard, anchor, null, EffectDrawing.Emission(StarWhite, 0.95f * fade),
                a, origin, rayScale * new Vector2(0.75f, 0.38f), SpriteEffects.None, 0f);
        }

        // Чёткий счётчик стаков рядом с сигилом
        string label = $"×{Marks}";
        Color textColor = Marks >= MaxMarks ? StarWhite : ElectricCyan;
        Utils.DrawBorderString(
            spriteBatch,
            label,
            anchor + new Vector2(size * 0.95f, -10f),
            textColor * fade,
            scale: 0.78f + 0.14f * _hitPulse
        );
    }
}

/// <summary>
/// Слой IMeleeSwingLayer: накладывает стаки метки Надира при каждом попадании ЛКМ (финишер даёт +2 стака).
/// </summary>
public sealed record NadirMarkApplyLayer(int NormalStacks = 1, int FinisherStacks = 2) : IMeleeSwingLayer
{
    public void OnHit(in MeleeSwingContext ctx, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!target.active || target.friendly)
            return;

        int stacks = ctx.IsFinisher ? FinisherStacks : NormalStacks;
        target.GetGlobalNPC<NadirMarkGlobalNPC>().AddMarks(stacks);
    }
}
