#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет Infernum-сбалансированным лайфстилом с капом и аурой регенерации от меток Nethermaw:
/// - Щупальца хилят мягко (1–2 HP) в пределах общего пула (макс. 12 HP / 5с + уважает Moon Bite и player.lifeSteal);
/// - За каждую метку на враге в радиусе 700px владелец получает +3 HP/сек регенерации!
/// </summary>
public sealed class NethermawPlayer : ModPlayer
{
    private const float MaxLifestealCap = 12f;
    private const float LifestealRegenPerTick = 2.4f / 60f; // 12 HP за 5 секунд

    private float _lifestealPool = MaxLifestealCap;
    public int NearbyMarkedStacks { get; private set; }
    public Vector2 NearestMarkedWorldPos { get; private set; }
    public bool HasNearbyMarkedTarget { get; private set; }

    public override void ResetEffects()
    {
        _lifestealPool = MathF.Min(MaxLifestealCap, _lifestealPool + LifestealRegenPerTick);
        NearbyMarkedStacks = 0;
        HasNearbyMarkedTarget = false;
    }

    public override void UpdateLifeRegen()
    {
        const float radiusSq = 700f * 700f;
        int totalStacks = 0;
        float closestSq = float.MaxValue;
        Vector2 closestPos = Vector2.Zero;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            float dSq = Vector2.DistanceSquared(Player.Center, npc.Center);
            if (dSq > radiusSq)
                continue;

            if (npc.TryGetGlobalNPC(out NethermawMarkGlobalNPC mark))
            {
                int stacks = mark.GetStacksFor(Player.whoAmI);
                if (stacks > 0)
                {
                    totalStacks += stacks;
                    if (dSq < closestSq)
                    {
                        closestSq = dSq;
                        closestPos = npc.Center;
                    }
                }
            }
        }

        NearbyMarkedStacks = Math.Min(10, totalStacks);
        HasNearbyMarkedTarget = NearbyMarkedStacks > 0;
        NearestMarkedWorldPos = closestPos;

        if (NearbyMarkedStacks > 0)
        {
            // В Terraria lifeRegen = 2 ед. на 1 HP/сек => +3 HP/сек за каждую метку = +6 * stacks!
            Player.lifeRegen += NearbyMarkedStacks * 6;
        }
    }

    /// <summary>
    /// Мягкий Infernum-лайфстил щупалец: 1–2 HP, с жёстким внутренним капом и проверкой Moon Bite / player.lifeSteal.
    /// </summary>
    public bool TryApplyInfernumLifesteal(int desiredHeal, Vector2 siphonOriginWorld)
    {
        if (desiredHeal <= 0 || Player.dead || Player.moonLeech || Player.statLife >= Player.statLifeMax2)
            return false;
        if (Player.lifeSteal <= 0f || _lifestealPool < 1f)
            return false;

        int actualHeal = Math.Min(desiredHeal, (int)MathF.Floor(_lifestealPool));
        actualHeal = Math.Min(actualHeal, Player.statLifeMax2 - Player.statLife);
        if (actualHeal <= 0)
            return false;

        _lifestealPool = MathF.Max(0f, _lifestealPool - actualHeal);
        Player.lifeSteal = MathF.Max(0f, Player.lifeSteal - actualHeal * 1.35f);
        Player.statLife += actualHeal;
        if (Player.whoAmI == Main.myPlayer)
            Player.HealEffect(actualHeal, broadcast: true);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnNethermawLifeSiphon(siphonOriginWorld, Player.whoAmI);
            Vector2 dir = (Player.MountedCenter - siphonOriginWorld).SafeNormalize(Vector2.UnitY);
            ParticleSystem.Spawn(
                EffectDrawing.NethermawIchorParticle,
                siphonOriginWorld,
                dir * 12f + Main.rand.NextVector2Circular(2.2f, 2.2f),
                scaleMult: 1.25f,
                lifetimeOverride: 20
            );
        }

        return true;
    }

    public override void UpdateDead()
    {
        _lifestealPool = MaxLifestealCap;
        NearbyMarkedStacks = 0;
        HasNearbyMarkedTarget = false;
    }

    public override void OnEnterWorld()
    {
        _lifestealPool = MaxLifestealCap;
        NearbyMarkedStacks = 0;
        HasNearbyMarkedTarget = false;
    }
}

/// <summary>
/// Хранит стакающиеся метки ПКМ арбалета Nethermaw на врагах (длительность 18 сек, до 5 стаков):
/// - Все щупальца бьют ИСКЛЮЧИТЕЛЬНО помеченную цель (+20% DPS);
/// - +1 дополнительное щупальце за каждую метку на цели;
/// - +3 HP/сек реген игроку в радиусе 700px за каждую метку.
/// </summary>
public sealed class NethermawMarkGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private readonly int[] _stacksByPlayer = new int[Main.maxPlayers];
    private readonly int[] _ticksByPlayer = new int[Main.maxPlayers];
    private float _popFlash;

    public void ApplyMark(int ownerIndex, int durationTicks, int maxStacks)
    {
        if ((uint)ownerIndex >= Main.maxPlayers)
            return;

        _stacksByPlayer[ownerIndex] = Math.Clamp(_stacksByPlayer[ownerIndex] + 1, 1, Math.Max(1, maxStacks));
        _ticksByPlayer[ownerIndex] = Math.Max(60, durationTicks);
        _popFlash = 1.0f;
    }

    public int GetStacksFor(int ownerIndex) =>
        (uint)ownerIndex < Main.maxPlayers && _ticksByPlayer[ownerIndex] > 0
            ? _stacksByPlayer[ownerIndex]
            : 0;

    public static NPC? FindMarkedTargetInRange(int ownerIndex, Vector2 originWorld, float maxRangePx, out int outStacks)
    {
        outStacks = 0;
        if ((uint)ownerIndex >= Main.maxPlayers)
            return null;

        float maxRangeSq = maxRangePx * maxRangePx;
        NPC? best = null;
        int bestStacks = 0;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            float dSq = Vector2.DistanceSquared(originWorld, npc.Center);
            if (dSq > maxRangeSq)
                continue;

            if (npc.TryGetGlobalNPC(out NethermawMarkGlobalNPC m))
            {
                int st = m.GetStacksFor(ownerIndex);
                if (st > 0 && (st > bestStacks || (st == bestStacks && dSq < bestDistSq)))
                {
                    best = npc;
                    bestStacks = st;
                    bestDistSq = dSq;
                }
            }
        }

        outStacks = bestStacks;
        return best;
    }

    public override void ResetEffects(NPC npc)
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            if (_ticksByPlayer[i] > 0)
            {
                _ticksByPlayer[i]--;
                if (_ticksByPlayer[i] <= 0)
                    _stacksByPlayer[i] = 0;
            }
        }

        if (_popFlash > 0f)
            _popFlash = MathF.Max(0f, _popFlash - 0.08f);
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ)
            return;

        int local = Main.myPlayer;
        int stacks = GetStacksFor(local);
        if (stacks <= 0)
            return;

        float fade = Math.Clamp(_ticksByPlayer[local] / 30f, 0f, 1f);
        Player lp = Main.player[local];
        bool inRegenRange = lp.active && !lp.dead && Vector2.DistanceSquared(lp.Center, npc.Center) <= 700f * 700f;

        EffectDrawing.DrawNethermawMarkOnNpc(spriteBatch, npc, stacks, fade, _popFlash, inRegenRange ? lp.MountedCenter : (Vector2?)null);
    }
}
