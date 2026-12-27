#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет боевыми бонусами арбалета Stigmata на владельце:
/// 1) Пакт "Blood Choir" (только если внутри замкнутой площади гвоздей на ПКМ был враг):
///    - Полностью убирает необходимость заряжать арбалет (скорострельность напрямую влияет на скорость атаки!),
///    - Даёт +25% скорострельности, +2с длительности за каждого врага внутри площади,
///      +15% скорости передвижения, +22% Occult Damage, +12% входящего урона;
/// 2) Бонусы за каждую связанную цель в сети цепей:
///    +8% скорости передвижения и +4% урона за каждого связанного врага,
///    и на 8% меньше урона от связанных врагов!
/// </summary>
public sealed class StigmataPlayer : ModPlayer
{
    private const int MaxLinkedOwnerStacks = 8;

    private int _bloodChoirTicks;
    private int _bloodChoirMaxTicks = 240;
    private float _occultDamageBonus = 0.22f;
    private float _attackSpeedBonus = 0.25f;
    private float _drawSpeedBonus = 0.15f;
    private float _choirMoveSpeedBonus = 0.15f;
    private float _vulnerability = 0.12f;

    public int ActiveLinkedEnemyCount { get; private set; }
    public bool IsBloodChoirActive => _bloodChoirTicks > 0;
    public int BloodChoirRemainingTicks => _bloodChoirTicks;
    public float BloodChoirDrawSpeedBonus => _bloodChoirTicks > 0 ? _drawSpeedBonus : 0f;
    public float BloodChoirAttackSpeedBonus => _bloodChoirTicks > 0 ? _attackSpeedBonus : 0f;
    public float BloodChoirRatio => _bloodChoirMaxTicks > 0
        ? Math.Clamp(_bloodChoirTicks / (float)_bloodChoirMaxTicks, 0f, 1f)
        : 0f;

    public void ActivateBloodChoir(
        int durationTicks,
        float occultBonus,
        float drawSpeedBonus,
        float moveSpeedBonus,
        float vulnerability,
        float attackSpeedBonus = 0.25f)
    {
        _bloodChoirMaxTicks = Math.Clamp(durationTicks, 120, 1200);
        _bloodChoirTicks = _bloodChoirMaxTicks;
        _occultDamageBonus = Math.Clamp(occultBonus, 0f, 1f);
        _drawSpeedBonus = Math.Clamp(drawSpeedBonus, 0f, 0.65f);
        _attackSpeedBonus = Math.Clamp(attackSpeedBonus, 0f, 1.0f);
        _choirMoveSpeedBonus = Math.Clamp(moveSpeedBonus, 0f, 0.60f);
        _vulnerability = Math.Clamp(vulnerability, 0f, 0.50f);
    }

    public int ResolveDrawTicks(int baseDrawTicks)
    {
        if (IsBloodChoirActive)
            return 0; // Blood Choir полностью убирает зарядку арбалета!
        float speedMult = 1f + BloodChoirDrawSpeedBonus;
        return Math.Max(14, (int)MathF.Round(baseDrawTicks / MathF.Max(1f, speedMult)));
    }

    public override void ResetEffects()
    {
        if (_bloodChoirTicks > 0)
            _bloodChoirTicks--;

        ActiveLinkedEnemyCount = Math.Min(MaxLinkedOwnerStacks, StigmataLinkGlobalNPC.CountLinkedForPlayer(Player.whoAmI));
    }

    public override void PostUpdateEquips()
    {
        if (ActiveLinkedEnemyCount > 0)
            Player.GetDamage(DamageClass.Generic) += 0.04f * ActiveLinkedEnemyCount;

        if (_bloodChoirTicks <= 0)
            return;

        Player.GetDamage<OccultDamageClass>() += _occultDamageBonus;
        // +25% скорострельности под действием баффа Blood Choir!
        Player.GetAttackSpeed(DamageClass.Generic) += _attackSpeedBonus;

        if (!Main.dedServ && Main.GameUpdateCount % 6 == 0)
        {
            Vector2 off = Main.rand.NextVector2CircularEdge(26f, 26f);
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.StigmataBloodParticle : EffectDrawing.UmbralDarkWispParticle,
                Player.MountedCenter + off,
                new Vector2(off.X * 0.04f, -1.6f),
                scaleMult: Main.rand.NextFloat(0.65f, 1.15f),
                lifetimeOverride: 16
            );
        }
    }

    public override void PostUpdateRunSpeeds()
    {
        float speedBonus = 0.08f * ActiveLinkedEnemyCount + (_bloodChoirTicks > 0 ? _choirMoveSpeedBonus : 0f);
        if (speedBonus > 0.001f)
        {
            Player.moveSpeed += speedBonus;
            Player.maxRunSpeed *= 1f + speedBonus;
            Player.accRunSpeed *= 1f + speedBonus;
        }
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        int srcNpc = modifiers.DamageSource.SourceNPCIndex;
        if (srcNpc >= 0 && srcNpc < Main.maxNPCs)
        {
            NPC attacker = Main.npc[srcNpc];
            if (attacker.active && attacker.TryGetGlobalNPC(out StigmataLinkGlobalNPC link) && link.IsLinkedBy(Player.whoAmI))
                modifiers.SourceDamage *= 0.92f;
        }

        if (_bloodChoirTicks > 0)
            modifiers.FinalDamage *= 1f + _vulnerability;
    }

    public override void UpdateDead()
    {
        _bloodChoirTicks = 0;
        ActiveLinkedEnemyCount = 0;
    }

    public override void OnEnterWorld()
    {
        _bloodChoirTicks = 0;
        ActiveLinkedEnemyCount = 0;
    }
}

public sealed class StigmataLinkGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private static bool _isPropagatingSharedDamage;
    private static readonly List<NPC> _linkedScratch = new(16);

    private readonly int[] _linkedTicksByPlayer = new int[Main.maxPlayers];
    private float _sharePulse;

    public void ApplyLink(int ownerIndex, int durationTicks)
    {
        if ((uint)ownerIndex >= Main.maxPlayers)
            return;
        _linkedTicksByPlayer[ownerIndex] = Math.Max(_linkedTicksByPlayer[ownerIndex], durationTicks);
    }

    public bool IsLinkedBy(int ownerIndex) =>
        (uint)ownerIndex < Main.maxPlayers && _linkedTicksByPlayer[ownerIndex] > 0;

    public bool IsLinkedByAny()
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            if (_linkedTicksByPlayer[i] > 0)
                return true;
        }
        return false;
    }

    public static int CountLinkedForPlayer(int ownerIndex)
    {
        if ((uint)ownerIndex >= Main.maxPlayers)
            return 0;

        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (npc.TryGetGlobalNPC(out StigmataLinkGlobalNPC link) && link._linkedTicksByPlayer[ownerIndex] > 0)
                count++;
        }
        return count;
    }

    public static void CollectLinkedForPlayer(int ownerIndex, List<NPC> results, int excludeNpcIndex = -1)
    {
        if ((uint)ownerIndex >= Main.maxPlayers)
            return;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == excludeNpcIndex)
                continue;
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (npc.TryGetGlobalNPC(out StigmataLinkGlobalNPC link) && link._linkedTicksByPlayer[ownerIndex] > 0)
                results.Add(npc);
        }
    }

    public override void ResetEffects(NPC npc)
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            if (_linkedTicksByPlayer[i] > 0)
                _linkedTicksByPlayer[i]--;
        }

        if (_sharePulse > 0f)
            _sharePulse = MathF.Max(0f, _sharePulse - 0.08f);
    }

    public override void PostAI(NPC npc)
    {
        if (!IsLinkedByAny())
            return;

        float slowFactor = npc.boss ? 0.92f : 0.80f;
        npc.velocity *= slowFactor;
    }

    public override void ModifyHitPlayer(NPC npc, Player target, ref Player.HurtModifiers modifiers)
    {
        if (IsLinkedBy(target.whoAmI))
            modifiers.SourceDamage *= 0.92f;
    }

    public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
    {
        PropagateSharedDamage(npc, player.whoAmI, damageDone);
    }

    public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        if (projectile.type == ModContent.ProjectileType<StigmataDeathSoulProjectile>())
            return;
        PropagateSharedDamage(npc, projectile.owner, damageDone);
    }

    private void PropagateSharedDamage(NPC victim, int attackerIndex, int damageDone)
    {
        if (_isPropagatingSharedDamage || damageDone <= 1 || (uint)attackerIndex >= Main.maxPlayers)
            return;
        if (!IsLinkedBy(attackerIndex))
            return;
        if (attackerIndex != Main.myPlayer)
            return;

        Player owner = Main.player[attackerIndex];
        if (!owner.active)
            return;

        _linkedScratch.Clear();
        CollectLinkedForPlayer(attackerIndex, _linkedScratch, excludeNpcIndex: victim.whoAmI);
        if (_linkedScratch.Count == 0)
            return;

        float ratio = _linkedScratch.Count <= 3 ? 0.30f : (0.90f / _linkedScratch.Count);
        int sharedDmg = Math.Max(1, (int)MathF.Round(damageDone * ratio));

        _isPropagatingSharedDamage = true;
        try
        {
            for (int i = 0; i < _linkedScratch.Count; i++)
            {
                NPC other = _linkedScratch[i];
                if (!other.active || other.life <= 0)
                    continue;

                int hitDir = other.Center.X >= victim.Center.X ? 1 : -1;
                owner.ApplyDamageToNPC(other, sharedDmg, 0f, hitDir, crit: false, ModContent.GetInstance<OccultDamageClass>());

                if (other.TryGetGlobalNPC(out StigmataLinkGlobalNPC otherLink))
                    otherLink._sharePulse = 1.0f;

                if (!Main.dedServ)
                    EffectDrawing.SpawnStigmataSharePulse(victim.Center, other.Center);
            }
        }
        finally
        {
            _isPropagatingSharedDamage = false;
        }
    }

    public override void OnKill(NPC npc)
    {
        int soulDmg = Math.Clamp((int)MathF.Round(npc.lifeMax * 0.25f), 1, 50000);
        int soulProjType = ModContent.ProjectileType<StigmataDeathSoulProjectile>();

        for (int pIdx = 0; pIdx < Main.maxPlayers; pIdx++)
        {
            if (_linkedTicksByPlayer[pIdx] <= 0)
                continue;

            Player owner = Main.player[pIdx];
            if (!owner.active)
                continue;

            _linkedScratch.Clear();
            CollectLinkedForPlayer(pIdx, _linkedScratch, excludeNpcIndex: npc.whoAmI);
            if (_linkedScratch.Count == 0)
                continue;

            if (pIdx == Main.myPlayer)
            {
                for (int i = 0; i < _linkedScratch.Count; i++)
                {
                    NPC target = _linkedScratch[i];
                    Vector2 dir = (target.Center - npc.Center).SafeNormalize(Vector2.UnitY);
                    Projectile.NewProjectile(
                        npc.GetSource_Death(),
                        npc.Center,
                        dir * 14f,
                        soulProjType,
                        soulDmg,
                        3f,
                        pIdx,
                        ai0: target.whoAmI,
                        ai1: 0f,
                        ai2: 0f
                    );
                }
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.NPCDeath52 with { Pitch = 0.25f, Volume = 0.78f }, npc.Center);
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ)
            return;

        int local = Main.myPlayer;
        if ((uint)local >= Main.maxPlayers || _linkedTicksByPlayer[local] <= 0)
            return;

        float fade = Math.Clamp(_linkedTicksByPlayer[local] / 25f, 0f, 1f);
        EffectDrawing.DrawStigmataLinkedNpcBrand(spriteBatch, npc, fade, _sharePulse);
    }
}

public sealed class StigmataBloodChoirLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.BackAcc);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f
        && drawInfo.drawPlayer.active
        && !drawInfo.drawPlayer.dead
        && !drawInfo.drawPlayer.invis
        && drawInfo.drawPlayer.TryGetModPlayer(out StigmataPlayer sp)
        && sp.IsBloodChoirActive;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (!p.TryGetModPlayer(out StigmataPlayer sp))
            return;

        float fade = Math.Clamp(sp.BloodChoirRemainingTicks / 30f, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        float beat = EffectDrawing.EvaluateHeartbeatPulse(time, 2.2f);
        Vector2 screenCenter = drawInfo.Position - Main.screenPosition + p.Size * 0.5f + p.bodyPosition;

        Texture2D seal = EffectDrawing.CursedHexSeal;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        float radius = 44f + 5f * beat;

        drawInfo.DrawDataCache.Add(new DrawData(
            bloom, screenCenter, null,
            EffectDrawing.Surface(new Color(7, 1, 4), 0.52f * fade),
            0f, bloom.Size() * 0.5f, (radius * 2.15f) / bloom.Width, SpriteEffects.None, 0
        ));
        drawInfo.DrawDataCache.Add(new DrawData(
            seal, screenCenter, null,
            EffectDrawing.Surface(new Color(14, 2, 6), 0.85f * fade),
            time * 1.4f, seal.Size() * 0.5f, (radius * 2.08f) / seal.Width, SpriteEffects.None, 0
        ));
        drawInfo.DrawDataCache.Add(new DrawData(
            seal, screenCenter, null,
            EffectDrawing.Emission(new Color(235, 20, 54), (0.68f + 0.28f * beat) * fade),
            time * 1.4f, seal.Size() * 0.5f, (radius * 2.0f) / seal.Width, SpriteEffects.None, 0
        ));
    }
}
