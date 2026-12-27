#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Состояние игрока внутри 700px святой области Caelum Sanctum:
/// -30% получаемого урона, +30% святого урона (FaithDamage), 1x обновление Holy Protection на область.
/// Плюс хранит список до 6 врагов, связанных белой пульсирующей нитью!
/// </summary>
public sealed class CaelumSanctumPlayer : ModPlayer
{
    public struct HolyThreadLink
    {
        public int NpcWhoAmI;
        public int NpcType;
        public int RemainingTicks;
        public int BaseCrossDamage;
        public float BaseKnockback;
        public int SourceItemType;
        public bool CanSpawnDeathEcho;
        public bool EchoSpawned;
    }

    private readonly List<HolyThreadLink> _linkedEnemies = new(8);
    private bool _inSanctuaryThisTick;
    private float _sanctuaryDr = 0.30f;
    private float _sanctuaryFaithBonus = 0.30f;

    public bool IsInSanctuary => _inSanctuaryThisTick;
    public IReadOnlyList<HolyThreadLink> LinkedEnemies => _linkedEnemies;

    public void ApplySanctuaryPresence(float damageReduction, float faithDamageBonus)
    {
        _inSanctuaryThisTick = true;
        _sanctuaryDr = MathF.Max(_sanctuaryDr, damageReduction);
        _sanctuaryFaithBonus = MathF.Max(_sanctuaryFaithBonus, faithDamageBonus);
    }

    public void RefreshHolyProtectionOnce(Vector2 zoneCenter)
    {
        // Сбрасываем таймер перезарядки Holy Protection и мгновенно выдаём/обновляем бафф ShadowDodge (Holy Protection)!
        Player.shadowDodgeTimer = 0;
        Player.AddBuff(BuffID.ShadowDodge, 30 * 60);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 0.85f }, Player.Center);
            ParticleSystem.Spawn(EffectDrawing.SanctumRingParticle, Player.Center, Vector2.Zero, scaleMult: 1.85f, lifetimeOverride: 18);
            ParticleSystem.SpawnBurst(EffectDrawing.SanctumMoteParticle, Player.Center, 16, 2.5f, 8.5f, 1.0f, 1.8f);
            CombatText.NewText(Player.Hitbox, new Color(242, 246, 255), "Holy Protection Restored", dramatic: false);
        }
    }

    public void BindEnemyToHolyThread(
        NPC npc,
        int maxLinks,
        int durationTicks,
        int baseCrossDamage,
        float baseKnockback,
        int sourceItemType,
        bool canSpawnDeathEcho)
    {
        PruneInvalidLinks();

        for (int i = 0; i < _linkedEnemies.Count; i++)
        {
            HolyThreadLink link = _linkedEnemies[i];
            if (link.NpcWhoAmI == npc.whoAmI)
            {
                link.NpcType = npc.type;
                link.RemainingTicks = Math.Max(link.RemainingTicks, durationTicks);
                link.BaseCrossDamage = Math.Max(link.BaseCrossDamage, baseCrossDamage);
                link.BaseKnockback = MathF.Max(link.BaseKnockback, baseKnockback);
                if (canSpawnDeathEcho && !link.EchoSpawned)
                    link.CanSpawnDeathEcho = true;
                _linkedEnemies[i] = link;
                return;
            }
        }

        if (_linkedEnemies.Count >= Math.Max(1, maxLinks))
            _linkedEnemies.RemoveAt(0);

        _linkedEnemies.Add(new HolyThreadLink
        {
            NpcWhoAmI = npc.whoAmI,
            NpcType = npc.type,
            RemainingTicks = durationTicks,
            BaseCrossDamage = baseCrossDamage,
            BaseKnockback = baseKnockback,
            SourceItemType = sourceItemType,
            CanSpawnDeathEcho = canSpawnDeathEcho,
            EchoSpawned = false
        });
    }

    public bool TryGetLinkIndex(int npcWhoAmI, out int index)
    {
        for (int i = 0; i < _linkedEnemies.Count; i++)
        {
            if (_linkedEnemies[i].NpcWhoAmI == npcWhoAmI)
            {
                index = i;
                return true;
            }
        }
        index = -1;
        return false;
    }

    public void PropagateSharedDamage(NPC sourceNpc, int damageDone)
    {
        if (damageDone <= 0 || _linkedEnemies.Count <= 1)
            return;

        if (!TryGetLinkIndex(sourceNpc.whoAmI, out _))
            return;

        if (Player.whoAmI != Main.myPlayer && Main.netMode != NetmodeID.Server)
            return;

        DamageClass faith = ModContent.GetInstance<FaithDamageClass>();

        for (int i = 0; i < _linkedEnemies.Count; i++)
        {
            HolyThreadLink link = _linkedEnemies[i];
            if (link.NpcWhoAmI == sourceNpc.whoAmI || (uint)link.NpcWhoAmI >= Main.maxNPCs)
                continue;

            NPC other = Main.npc[link.NpcWhoAmI];
            if (!other.active || other.friendly || other.dontTakeDamage || other.life <= 0 || other.type != link.NpcType)
                continue;

            if (sourceNpc.realLife >= 0 && (other.whoAmI == sourceNpc.realLife || other.realLife == sourceNpc.realLife))
                continue;

            Player.ApplyDamageToNPC(other, damageDone, 0f, 0, crit: false, faith);

            if (!Main.dedServ)
            {
                ParticleSystem.SpawnBurst(EffectDrawing.SanctumMoteParticle, other.Center, 4, 1.5f, 5.5f, 0.7f, 1.25f);
                EffectDrawing.SpawnHolyThreadPulse(sourceNpc.Center, other.Center);
            }
        }
    }

    public void TryTriggerDeathEchoFor(NPC dyingNpc)
    {
        if (!TryGetLinkIndex(dyingNpc.whoAmI, out int idx))
            return;

        HolyThreadLink link = _linkedEnemies[idx];
        _linkedEnemies.RemoveAt(idx);

        if (!link.CanSpawnDeathEcho || link.EchoSpawned)
            return;

        if (Player.whoAmI != Main.myPlayer)
            return;

        // Ищем ближайшую живую цель (кроме умирающего)
        NPC? nextTarget = FindNearestLivingEnemy(dyingNpc.Center, dyingNpc.whoAmI, 950f);
        if (nextTarget == null)
            return;

        Vector2 dir = (nextTarget.Center - dyingNpc.Center).SafeNormalize(Vector2.UnitX);
        Projectile.NewProjectile(
            Player.GetSource_FromThis(),
            dyingNpc.Center,
            dir * 38f,
            ModContent.ProjectileType<CaelumSanctumNeedleCross>(),
            Math.Max(1, link.BaseCrossDamage),
            link.BaseKnockback,
            Player.whoAmI,
            ai0: 2f,                 // 2f = Echo-крест (сразу запущен, максимум 1 раз -> больше эхо не рождает!)
            ai1: nextTarget.whoAmI + 1,
            ai2: link.SourceItemType
        );

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.65f, Volume = 0.68f }, dyingNpc.Center);
            ParticleSystem.Spawn(EffectDrawing.SanctumRingParticle, dyingNpc.Center, Vector2.Zero, scaleMult: 1.25f, lifetimeOverride: 14);
            ParticleSystem.SpawnBurst(EffectDrawing.SanctumMoteParticle, dyingNpc.Center, 10, 2f, 8f, 0.85f, 1.55f);
        }
    }

    private static NPC? FindNearestLivingEnemy(Vector2 origin, int excludeWhoAmI, float maxRange)
    {
        NPC? best = null;
        float bestSq = maxRange * maxRange;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == excludeWhoAmI)
                continue;

            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0 || !npc.CanBeChasedBy())
                continue;

            float dSq = Vector2.DistanceSquared(origin, npc.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = npc;
            }
        }

        return best;
    }

    private void PruneInvalidLinks()
    {
        for (int i = _linkedEnemies.Count - 1; i >= 0; i--)
        {
            HolyThreadLink link = _linkedEnemies[i];
            if (link.RemainingTicks <= 0 || (uint)link.NpcWhoAmI >= Main.maxNPCs)
            {
                _linkedEnemies.RemoveAt(i);
                continue;
            }

            NPC npc = Main.npc[link.NpcWhoAmI];
            if (!npc.active || npc.life <= 0 || npc.type != link.NpcType)
                _linkedEnemies.RemoveAt(i);
        }
    }

    public override void ResetEffects()
    {
        _inSanctuaryThisTick = false;
        _sanctuaryDr = 0.30f;
        _sanctuaryFaithBonus = 0.30f;
    }

    public override void UpdateDead()
    {
        _inSanctuaryThisTick = false;
        _linkedEnemies.Clear();
    }

    public override void OnEnterWorld()
    {
        _inSanctuaryThisTick = false;
        _linkedEnemies.Clear();
    }

    public override void PostUpdate()
    {
        for (int i = _linkedEnemies.Count - 1; i >= 0; i--)
        {
            HolyThreadLink link = _linkedEnemies[i];
            link.RemainingTicks--;
            if (link.RemainingTicks <= 0 || (uint)link.NpcWhoAmI >= Main.maxNPCs)
            {
                _linkedEnemies.RemoveAt(i);
                continue;
            }

            NPC npc = Main.npc[link.NpcWhoAmI];
            if (!npc.active || npc.life <= 0 || npc.type != link.NpcType)
            {
                _linkedEnemies.RemoveAt(i);
                continue;
            }

            _linkedEnemies[i] = link;
        }
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (_inSanctuaryThisTick)
            modifiers.FinalDamage *= (1f - _sanctuaryDr);
    }

    public override void ModifyWeaponDamage(Item item, ref StatModifier damage)
    {
        if (_inSanctuaryThisTick && item.DamageType.CountsAsClass<FaithDamageClass>())
            damage *= (1f + _sanctuaryFaithBonus);
    }
}

/// <summary>
/// Хранит Метку Серафима на NPC (+10% получаемого урона за стак, до 5 стаков, длится 60 секунд)
/// и транслирует урон/смерть по белой святой нити между связанными врагами (без рекурсии!).
/// </summary>
public sealed class CaelumSanctumGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private static bool _propagatingSharedDamage;

    private int _seraphStacks;
    private int _seraphTimer;
    private float _seraphPopFlash;

    public int SeraphStacks => _seraphTimer > 0 ? _seraphStacks : 0;

    public int ApplySeraphMark(int maxStacks, int durationTicks)
    {
        _seraphStacks = Math.Min(Math.Max(1, maxStacks), _seraphStacks + 1);
        _seraphTimer = Math.Max(_seraphTimer, durationTicks);
        _seraphPopFlash = 1f;
        return _seraphStacks;
    }

    public override void ResetEffects(NPC npc)
    {
        if (_seraphPopFlash > 0f)
            _seraphPopFlash = MathF.Max(0f, _seraphPopFlash - 0.07f);

        if (_seraphTimer > 0)
        {
            _seraphTimer--;
            if (_seraphTimer == 0)
                _seraphStacks = 0;
        }
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (_seraphTimer > 0 && _seraphStacks > 0)
            modifiers.FinalDamage *= (1f + 0.10f * _seraphStacks);
    }

    public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
    {
        ForwardDamageToHolyThreads(npc, damageDone);
    }

    public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        ForwardDamageToHolyThreads(npc, damageDone);
    }

    private static void ForwardDamageToHolyThreads(NPC npc, int damageDone)
    {
        if (_propagatingSharedDamage || damageDone <= 0)
            return;

        _propagatingSharedDamage = true;
        try
        {
            for (int p = 0; p < Main.maxPlayers; p++)
            {
                Player pl = Main.player[p];
                if (!pl.active || pl.dead)
                    continue;

                if (pl.TryGetModPlayer(out CaelumSanctumPlayer csp) && csp.LinkedEnemies.Count > 1)
                    csp.PropagateSharedDamage(npc, damageDone);
            }
        }
        finally
        {
            _propagatingSharedDamage = false;
        }
    }

    public override void OnKill(NPC npc)
    {
        for (int p = 0; p < Main.maxPlayers; p++)
        {
            Player pl = Main.player[p];
            if (!pl.active || pl.dead)
                continue;

            if (pl.TryGetModPlayer(out CaelumSanctumPlayer csp))
                csp.TryTriggerDeathEchoFor(npc);
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || !npc.active || npc.life <= 0)
            return;

        if (_seraphTimer > 0 && _seraphStacks > 0)
            EffectDrawing.DrawSeraphMarkOverNpc(spriteBatch, npc, _seraphStacks, _seraphPopFlash);
    }
}

/// <summary>
/// Рендерит белые святые пульсирующие нити между связанными врагами (до 6 одновременно) и импульсы урона по ним.
/// </summary>
public sealed class CaelumSanctumThreadRenderSystem : ModSystem
{
    public override void Load()
    {
        On_Main.DrawProjectiles += DrawHolyThreadsAfterProjectiles;
    }

    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawHolyThreadsAfterProjectiles;
        EffectDrawing.ClearHolyThreadPulses();
    }

    public override void ClearWorld() => EffectDrawing.ClearHolyThreadPulses();

    public override void PostUpdateProjectiles() => EffectDrawing.UpdateHolyThreadPulses();

    private static void DrawHolyThreadsAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (Main.dedServ)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        for (int p = 0; p < Main.maxPlayers; p++)
        {
            Player pl = Main.player[p];
            if (!pl.active || pl.dead)
                continue;

            if (pl.TryGetModPlayer(out CaelumSanctumPlayer csp) && csp.LinkedEnemies.Count >= 1)
                EffectDrawing.DrawCaelumSanctumHolyThreads(sb, csp.LinkedEnemies);
        }

        EffectDrawing.DrawAllHolyThreadPulses(sb);
        sb.End();
    }
}
