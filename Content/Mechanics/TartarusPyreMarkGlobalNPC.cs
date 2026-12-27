#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Хранит метку ПКМ-лазера Tartarus Pyre на ВСЕХ поражённых врагах (per-player).
/// Основной столб пламени ЛКМ движется к помеченному врагу с НАИВЫСШИМ текущим HP,
/// а во всех остальных меченых выпускает языки огня из основного столба (30% урона)!
/// </summary>
public sealed class TartarusPyreMarkGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private readonly int[] _markTicksByPlayer = new int[Main.maxPlayers];
    private float _popFlash;

    public void ApplyMark(int ownerIndex, int durationTicks, bool clearOtherMarks = false)
    {
        if ((uint)ownerIndex >= Main.maxPlayers)
            return;

        if (clearOtherMarks)
            ClearMarksForPlayer(ownerIndex);

        _markTicksByPlayer[ownerIndex] = Math.Max(_markTicksByPlayer[ownerIndex], Math.Max(60, durationTicks));
        _popFlash = 1.0f;
    }

    public static void ClearMarksForPlayer(int ownerIndex)
    {
        if ((uint)ownerIndex >= Main.maxPlayers)
            return;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC other = Main.npc[i];
            if (!other.active || other.friendly)
                continue;
            if (other.TryGetGlobalNPC(out TartarusPyreMarkGlobalNPC g))
                g._markTicksByPlayer[ownerIndex] = 0;
        }
    }

    public bool HasMarkFor(int ownerIndex) =>
        (uint)ownerIndex < Main.maxPlayers && _markTicksByPlayer[ownerIndex] > 0;

    /// <summary>
    /// Возвращает активного меченого врага с НАИВЫСШИМ текущим HP (при равенстве — с наибольшим max HP / босса).
    /// </summary>
    public static NPC? FindHighestHpMarkedNpcForPlayer(int ownerIndex)
    {
        if ((uint)ownerIndex >= Main.maxPlayers)
            return null;

        NPC? best = null;
        int bestLife = -1;
        int bestLifeMax = -1;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            if (!npc.TryGetGlobalNPC(out TartarusPyreMarkGlobalNPC g) || g._markTicksByPlayer[ownerIndex] <= 0)
                continue;

            if (npc.life > bestLife
                || (npc.life == bestLife && npc.lifeMax > bestLifeMax)
                || (npc.life == bestLife && npc.lifeMax == bestLifeMax && npc.boss && best != null && !best.boss))
            {
                best = npc;
                bestLife = npc.life;
                bestLifeMax = npc.lifeMax;
            }
        }

        return best;
    }

    public static NPC? FindMarkedNpcForPlayer(int ownerIndex) =>
        FindHighestHpMarkedNpcForPlayer(ownerIndex);

    /// <summary>
    /// Собирает всех остальных активных меченых врагов (кроме главной цели с наивысшим HP) в пределах радиуса.
    /// </summary>
    public static void FillOtherMarkedNpcsForPlayer(int ownerIndex, int excludeNpcIndex, Vector2 originWorld, float maxRangePx, List<NPC> dest)
    {
        dest.Clear();
        if ((uint)ownerIndex >= Main.maxPlayers)
            return;

        float maxSq = maxRangePx * maxRangePx;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == excludeNpcIndex)
                continue;

            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            if (!npc.TryGetGlobalNPC(out TartarusPyreMarkGlobalNPC g) || g._markTicksByPlayer[ownerIndex] <= 0)
                continue;

            if (Vector2.DistanceSquared(originWorld, npc.Center) <= maxSq)
                dest.Add(npc);
        }
    }

    public override void ResetEffects(NPC npc)
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            if (_markTicksByPlayer[i] > 0)
                _markTicksByPlayer[i]--;
        }

        if (_popFlash > 0f)
            _popFlash = MathF.Max(0f, _popFlash - 0.08f);
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ)
            return;

        int local = Main.myPlayer;
        if ((uint)local >= Main.maxPlayers || _markTicksByPlayer[local] <= 0)
            return;

        float fade = Math.Clamp(_markTicksByPlayer[local] / 30f, 0f, 1f);
        EffectDrawing.DrawTartarusMarkOnNpc(spriteBatch, npc, fade, _popFlash);
    }
}
