#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Mechanics.StarVessel;
using helluvia01.Content.NPCs.Bosses.SapphireArbiter.Attacks;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter;

public sealed partial class SapphireArbiterBoss
{
    private int GetScaledProjectileDamage(float mult = 1f)
    {
        int baseDmg = Main.masterMode ? 48 : (Main.expertMode ? 42 : 34);
        return Math.Max(10, (int)(baseDmg * mult));
    }

    private void RunAttackWaveState(Player target)
    {
        Rectangle arena = _vesselProfile.BuildArenaRect(_arenaCenter);
        IAxiomAttack attack = ActiveAttack;

        if (!_waveInitialized)
        {
            _waveInitialized = true;
            AxiomPhaseTuning phaseTuning = AxiomPhaseTuning.FromPhase(_currentPhase);
            attack.Begin(arena, _orbProfile, phaseTuning, GetScaledProjectileDamage(1.0f), NPC.whoAmI);
        }

        Vector2 desiredBossPos = attack.ResolveBossTargetPosition(_stateTimer, arena);
        HoverNear(desiredBossPos, 0.16f);

        attack.Update(_stateTimer, arena, target, NPC.Center, PulseCastVisual);

        // НОН-СТОП: после КАЖДОЙ атаки Axiom выпускает пост-атаковый выброс (кольца игл / дырявые круговые стенки)
        // и в тот же тик мгновенно начинает следующую атаку!
        if (attack.IsFinished)
        {
            AxiomPhaseTuning phaseTuning = AxiomPhaseTuning.FromPhase(_currentPhase);
            _interludeBurst.Trigger(
                NPC.Center,
                arena,
                _orbProfile,
                phaseTuning,
                GetScaledProjectileDamage(1.0f),
                NPC.whoAmI,
                _interludeSequence++
            );

            attack.Clear();
            _attackIndex++;
            _stateTimer = -1;
            _waveInitialized = false;
            NPC.netUpdate = true;
        }
    }

    private void RunPhase2TransitionState(Player target)
    {
        Rectangle arena = _vesselProfile.BuildArenaRect(_arenaCenter);

        if (!_waveInitialized)
        {
            _waveInitialized = true;
            AxiomPhaseTuning phaseTuning = AxiomPhaseTuning.FromPhase(AxiomBossPhase.Phase2);
            _phase2Transition.Begin(arena, _orbProfile, phaseTuning, GetScaledProjectileDamage(1.0f), NPC.whoAmI);
        }

        Vector2 desiredBossPos = _phase2Transition.ResolveBossTargetPosition(_stateTimer, arena);
        HoverNear(desiredBossPos, 0.16f);

        _phase2Transition.Update(_stateTimer, arena, target, NPC.Center, PulseCastVisual);

        if (_phase2Transition.IsFinished)
        {
            _currentPhase = AxiomBossPhase.Phase2;
            _phase2Transition.Clear();
            _attackIndex = 0; // Начинаем Фазу 2 ровно с её 1-й 3D-атаки!
            TransitionTo(BossState.AttackWave);
        }
    }

    public bool TryGetCustomArenaObb(out Vector2 centerWorld, out Vector2 halfExtentsPx, out float rotationRad)
    {
        if (_state is BossState.AttackWave or BossState.Phase2Transition && _waveInitialized)
            return ActiveAttack.TryGetCustomArenaObb(out centerWorld, out halfExtentsPx, out rotationRad);

        centerWorld = _arenaCenter;
        halfExtentsPx = Vector2.Zero;
        rotationRad = 0f;
        return false;
    }

    public bool TryParryEncounterHazard(Player player, Vector2 prevCenter, Vector2 curCenter, float parryRadius, out StarParryResult result)
    {
        if (_state == BossState.AttackWave)
        {
            if (ActiveAttack.TryParry(player, prevCenter, curCenter, parryRadius, out result))
                return true;
            return _interludeBurst.TryParry(player, prevCenter, curCenter, parryRadius, out result);
        }

        if (_state == BossState.Phase2Transition)
            return _phase2Transition.TryParry(player, prevCenter, curCenter, parryRadius, out result);

        result = default;
        return false;
    }

    public void CheckEncounterHazardCollisions(Player player, Vector2 prevCenter, float greenHitboxRadius)
    {
        if (_state == BossState.AttackWave)
        {
            ActiveAttack.CheckCollisions(player, prevCenter, greenHitboxRadius);
            _interludeBurst.CheckCollisions(player, prevCenter, greenHitboxRadius);
        }
        else if (_state == BossState.Phase2Transition)
        {
            _phase2Transition.CheckCollisions(player, prevCenter, greenHitboxRadius);
        }
    }

    public void DrawArenaUnderlay(SpriteBatch sb)
    {
        if (_state == BossState.AttackWave)
        {
            ActiveAttack.DrawUnderlay(sb);
            _interludeBurst.DrawUnderlay(sb);
        }
        else if (_state == BossState.Phase2Transition)
        {
            _phase2Transition.DrawUnderlay(sb);
        }
    }

    public void DrawArenaHazards(SpriteBatch sb)
    {
        if (_state == BossState.AttackWave)
        {
            ActiveAttack.DrawHazards(sb);
            _interludeBurst.DrawHazards(sb);
        }
        else if (_state == BossState.Phase2Transition)
        {
            _phase2Transition.DrawHazards(sb);
        }
    }
}
