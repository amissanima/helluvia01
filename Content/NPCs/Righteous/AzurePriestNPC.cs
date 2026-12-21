#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Righteous;

public sealed class AzurePriestNPC : AzurePunisherNpcBase
{
    private enum PriestState : byte
    {
        KeepDistance = 0,
        ChannelResurrection = 1,
        ChannelHeal = 2
    }

    private const int HealCastReleaseTick = 24;
    private const int HealCastTotalTicks = 38;
    private const int HealStreamDurationTicks = 28;
    private const int HealFlashDurationTicks = 18;

    public override string Texture => "helluvia01/Content/Assets/NPCs/Righteous/Prelate";
    public override float SpawnWeight => 0.75f;
    public override AlignmentPhase MinCorruptionToAppear => AlignmentPhase.Apostate;
    public override bool CanBeResurrected => false;
    protected override float BaseSpriteScale => 0.54f; // Существенно меньше Bulwark

    private PriestState State
    {
        get => (PriestState)(int)NPC.ai[0];
        set => NPC.ai[0] = (int)value;
    }

    private ref float StateTimer => ref NPC.ai[1];
    private ref float HealCooldown => ref NPC.ai[2];
    private ref float AuraPulseTimer => ref NPC.ai[3];

    private AzureAmbushSystem.FallenPunisherRecord? _activeResTarget;
    private Vector2 _syncedResTargetPos;

    // Состояние каста лечения (глифы + лазурный круг + зелёный кривой поток света)
    private int _healTargetNpcIndex = -1;
    private float _healChargeAlpha;
    private int _healFlashTicks;
    private int _healStreamTicks;
    private Vector2 _healStreamOrigin;
    private Vector2 _healStreamTarget;
    private float _healStreamArcSign = 1f;

    // Святой скачок за спину Bulwark при 50% HP
    private bool _hasTriggeredHolyBlink;
    private int _blinkVisualTicks;
    private Vector2 _blinkOriginWorld;
    private Vector2 _blinkDestWorld;
    private int _shieldFeedbackCooldown;

    private int ResurrectionDurationTicks => HasSkill(PunisherSkillTier.Anathema) ? 255 : 315;
    private bool IsProtectedByGuardianRoar => AzureAmbushSystem.TryGetActiveGuardianRoarHost(out _, out _);

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        NPCID.Sets.TrailCacheLength[Type] = 5;
        NPCID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        NPC.width = 28;
        NPC.height = 44;
        NPC.damage = 24;
        NPC.defense = 16;
        NPC.lifeMax = 560;
        NPC.knockBackResist = 0.15f;
        NPC.noGravity = true;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath52;
        NPC.aiStyle = -1;
    }

    public override void AI()
    {
        NPC.TargetClosest(faceTarget: true);
        if (NPC.target < 0 || NPC.target >= Main.maxPlayers)
        {
            NPC.active = false;
            return;
        }

        Player target = Main.player[NPC.target];
        if (!target.active || target.dead)
        {
            NPC.velocity.Y -= 0.3f;
            NPC.EncourageDespawn(20);
            return;
        }

        if (target.TryGetModPlayer(out RighteousnessPlayer rp))
            TargetCorruptionRatio = Math.Max(TargetCorruptionRatio, rp.CorruptionRatio);

        UpdatePhasing(target, forcePhase: State is PriestState.ChannelResurrection or PriestState.ChannelHeal);
        Lighting.AddLight(NPC.Center, 0.45f, 0.85f, 0.95f);

        if (_healFlashTicks > 0) _healFlashTicks--;
        if (_healStreamTicks > 0) _healStreamTicks--;
        if (_blinkVisualTicks > 0) _blinkVisualTicks--;
        if (_shieldFeedbackCooldown > 0) _shieldFeedbackCooldown--;

        // Плавная видимость ангельского круга и глифов во время каста лечения
        float targetCharge = State == PriestState.ChannelHeal ? 1f : 0f;
        _healChargeAlpha = MathHelper.Lerp(_healChargeAlpha, targetCharge, targetCharge > _healChargeAlpha ? 0.18f : 0.12f);

        if (!_hasTriggeredHolyBlink && NPC.life <= NPC.lifeMax * 0.50f)
            TriggerHolyBlinkBehindBulwark(target);

        AuraPulseTimer++;
        if (AuraPulseTimer >= 45f)
        {
            AuraPulseTimer = 0f;
            BuffAllSquadAllies();
        }

        if (HealCooldown > 0f)
            HealCooldown--;

        switch (State)
        {
            case PriestState.KeepDistance:
                RunKeepDistance(target, speedMult: 1f);

                if (HealCooldown <= 0f && TryBeginHealCast())
                    break;

                if (HasSkill(PunisherSkillTier.Apostate) && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    if (AzureAmbushSystem.TryReserveCorpseForResurrection(NPC.whoAmI, out var corpse) && corpse != null)
                    {
                        _activeResTarget = corpse;
                        _syncedResTargetPos = corpse.DeathWorldPos;
                        State = PriestState.ChannelResurrection;
                        StateTimer = 0f;
                        NPC.netUpdate = true;

                        if (!Main.dedServ)
                            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.4f, Volume = 1.0f }, NPC.Center);
                    }
                }
                break;

            case PriestState.ChannelHeal:
                RunHealChannel(target);
                break;

            case PriestState.ChannelResurrection:
                RunResurrectionChannel(target);
                break;
        }

        ClampInsideAzureArena();
    }

    protected override void UpdateAnimation()
    {
        if (State == PriestState.ChannelResurrection)
        {
            Animator.PlayCastLoop(animSpeed: 0.16f);
            return;
        }

        if (State == PriestState.ChannelHeal)
        {
            if (StateTimer < HealCastReleaseTick)
                Animator.SetAttackFrame(AzurePunisherAnimator.AttackWindupFrame, allowHurtOverride: true);
            else if (StateTimer < HealCastReleaseTick + 6)
                Animator.SetAttackFrame(AzurePunisherAnimator.AttackStrikeFrame);
            else if (StateTimer < HealCastReleaseTick + 11)
                Animator.SetAttackFrame(AzurePunisherAnimator.AttackImpactFrame);
            else
                Animator.SetAttackFrame(AzurePunisherAnimator.AttackRecoveryFrame);
            return;
        }

        if (_blinkVisualTicks > 14)
        {
            Animator.PlayDash(fullSpeed: true);
            return;
        }

        Animator.PlayLocomotion(NPC.velocity, moveThreshold: 2.2f, dashThreshold: 6.0f, animSpeed: 0.13f);
    }

    /// <summary>
    /// Приоритет #1: максимально далеко от игрока внутри арены.
    /// Приоритет #2: всегда держаться за спиной Bulwark относительно игрока, но НЕ в упор к нему (190..270 px за ним).
    /// </summary>
    private void RunKeepDistance(Player target, float speedMult)
    {
        Rectangle arena = AzureAmbushSystem.IsArenaLocked && !AzureAmbushSystem.ArenaWorldRect.IsEmpty
            ? AzureAmbushSystem.ArenaWorldRect
            : new Rectangle((int)target.Center.X - 680, (int)target.Center.Y - 400, 1360, 800);

        const int margin = 72;
        float minX = arena.Left + margin;
        float maxX = arena.Right - margin;
        float minY = arena.Top + margin;
        float maxY = arena.Bottom - margin;

        Vector2 ClampArena(Vector2 p) => new(Math.Clamp(p.X, minX, maxX), Math.Clamp(p.Y, minY, maxY));

        Vector2 desired;
        if (TryFindBulwarkCarrier(out NPC? bulwark) && bulwark != null)
        {
            Vector2 awayFromPlayer = (bulwark.Center - target.Center).SafeNormalize(new Vector2(-target.direction, 0f));
            Vector2 perp = new(-awayFromPlayer.Y, awayFromPlayer.X);

            // Перебираем несколько безопасных точек за спиной Bulwark (на дистанции 210..340 px за ним)
            // и выбираем ту, которая МАКСИМАЛЬНО далеко от игрока внутри границ арены
            float bestScore = float.MinValue;
            desired = ClampArena(bulwark.Center + awayFromPlayer * 240f + new Vector2(0f, -70f));

            ReadOnlySpan<float> backDists = [215f, 285f, 360f];
            ReadOnlySpan<float> sideOffsets = [0f, -120f, 120f, -210f, 210f];

            for (int b = 0; b < backDists.Length; b++)
            {
                for (int s = 0; s < sideOffsets.Length; s++)
                {
                    Vector2 candidate = ClampArena(bulwark.Center + awayFromPlayer * backDists[b] + perp * sideOffsets[s] + new Vector2(0f, -45f));
                    float distPlayer = Vector2.Distance(candidate, target.Center);
                    float distBulwark = Vector2.Distance(candidate, bulwark.Center);

                    // Штраф за прилипание в упор к Bulwark (< 165 px) и бонус за нахождение строго за его спиной
                    float behindDot = Vector2.Dot((candidate - bulwark.Center).SafeNormalize(awayFromPlayer), awayFromPlayer);
                    float hugPenalty = distBulwark < 165f ? (165f - distBulwark) * 2.4f : 0f;
                    float tooFarFromBulwarkPenalty = distBulwark > 430f ? (distBulwark - 430f) * 0.45f : 0f;

                    float score = distPlayer * 1.35f + behindDot * 170f - hugPenalty - tooFarFromBulwarkPenalty;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        desired = candidate;
                    }
                }
            }

            // Мягкое отталкивание, если Bulwark сам влетел слишком близко к Priest
            Vector2 fromBulwark = NPC.Center - bulwark.Center;
            float curDistBulwark = fromBulwark.Length();
            if (curDistBulwark < 155f)
            {
                Vector2 push = curDistBulwark > 1f ? (fromBulwark / curDistBulwark) : awayFromPlayer;
                desired = ClampArena(desired + push * (155f - curDistBulwark));
            }
        }
        else
        {
            // Без Bulwark отступает в самую дальнюю от игрока точку арены
            ReadOnlySpan<Vector2> corners =
            [
                new(minX, minY + 40f),
                new(maxX, minY + 40f),
                new(minX, maxY - 90f),
                new(maxX, maxY - 90f),
                new((minX + maxX) * 0.5f, minY + 35f)
            ];

            desired = corners[0];
            float bestDistSq = -1f;
            for (int i = 0; i < corners.Length; i++)
            {
                float dSq = Vector2.DistanceSquared(corners[i], target.Center);
                if (dSq > bestDistSq)
                {
                    bestDistSq = dSq;
                    desired = corners[i];
                }
            }
        }

        Vector2 toGoal = desired - NPC.Center;
        float maxSpeed = 8.4f * speedMult;
        Vector2 desiredVel = toGoal.SafeNormalize(Vector2.Zero) * Math.Min(maxSpeed, toGoal.Length() * 0.085f);
        NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, 0.11f);
        NPC.spriteDirection = NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
    }

    private bool TryBeginHealCast()
    {
        int bestIdx = -1;
        float lowestRatio = 0.88f;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.ModNPC is not AzurePunisherNpcBase)
                continue;

            float ratio = n.life / (float)Math.Max(1, n.lifeMax);
            if (ratio < lowestRatio)
            {
                lowestRatio = ratio;
                bestIdx = i;
            }
        }

        if (bestIdx < 0)
            return false;

        _healTargetNpcIndex = bestIdx;
        State = PriestState.ChannelHeal;
        StateTimer = 0f;
        NPC.netUpdate = true;

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.50f, Volume = 0.65f }, NPC.Center);

        return true;
    }

    private void RunHealChannel(Player target)
    {
        // Во время каста лечения Priest плавно удерживает дистанцию (не лезет к игроку)
        RunKeepDistance(target, speedMult: 0.42f);
        StateTimer++;

        if (StateTimer == HealCastReleaseTick)
        {
            NPC? allyNpc = (_healTargetNpcIndex >= 0 && _healTargetNpcIndex < Main.maxNPCs && Main.npc[_healTargetNpcIndex].active)
                ? Main.npc[_healTargetNpcIndex]
                : null;

            if (allyNpc != null && allyNpc.ModNPC is AzurePunisherNpcBase ally)
            {
                float healFraction = HasSkill(PunisherSkillTier.Anathema) ? 0.30f : 0.22f;
                int healAmount = Math.Max(40, (int)MathF.Round(allyNpc.lifeMax * healFraction));

                if (Main.netMode != NetmodeID.MultiplayerClient)
                    ally.ReceivePriestHeal(healAmount);

                _healStreamOrigin = NPC.Center;
                _healStreamTarget = allyNpc.Center;
                _healStreamArcSign = Main.rand.NextBool() ? 1f : -1f;
                _healStreamTicks = HealStreamDurationTicks;
                _healFlashTicks = HealFlashDurationTicks;

                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.32f, Volume = 0.80f }, allyNpc.Center);
            }

            HealCooldown = HasSkill(PunisherSkillTier.Anathema) ? 145f : 200f;
            NPC.netUpdate = true;
        }

        if (StateTimer >= HealCastTotalTicks)
        {
            _healTargetNpcIndex = -1;
            State = PriestState.KeepDistance;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    private void TriggerHolyBlinkBehindBulwark(Player target)
    {
        _hasTriggeredHolyBlink = true;
        _blinkOriginWorld = NPC.Center;

        Vector2 destination;
        if (TryFindBulwarkCarrier(out NPC? bulwark) && bulwark != null)
        {
            Vector2 awayFromPlayer = (bulwark.Center - target.Center).SafeNormalize(new Vector2(-target.direction, 0f));
            destination = bulwark.Center + awayFromPlayer * 210f + new Vector2(0f, -45f);
        }
        else
        {
            Vector2 away = (NPC.Center - target.Center).SafeNormalize(Vector2.UnitX);
            destination = target.Center + away * 520f + new Vector2(0f, -90f);
        }

        if (AzureAmbushSystem.IsArenaLocked && !AzureAmbushSystem.ArenaWorldRect.IsEmpty)
        {
            Rectangle r = AzureAmbushSystem.ArenaWorldRect;
            int pad = AzureAmbushConfig.ArenaPaddingPx + 56;
            destination.X = Math.Clamp(destination.X, r.Left + pad, r.Right - pad);
            destination.Y = Math.Clamp(destination.Y, r.Top + pad, r.Bottom - pad);
        }

        NPC.Center = destination;
        NPC.velocity = Vector2.Zero;
        _blinkDestWorld = NPC.Center;
        _blinkVisualTicks = 28;
        NPC.netUpdate = true;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.35f, Volume = 1.0f }, _blinkOriginWorld);
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 0.90f }, _blinkDestWorld);
            CombatText.NewText(NPC.Hitbox, new Color(255, 232, 148), "HOLY BLINK!", dramatic: true);
        }
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        base.ModifyIncomingHit(ref modifiers);

        if (IsProtectedByGuardianRoar)
        {
            modifiers.FinalDamage *= 0f;
            modifiers.SetMaxDamage(1);
            modifiers.DisableCrit();
            modifiers.HideCombatText();
        }
    }

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone) => HandleIncomingHitReaction(damageDone);
    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone) => HandleIncomingHitReaction(damageDone);

    private void HandleIncomingHitReaction(int damageDone)
    {
        if (IsProtectedByGuardianRoar)
        {
            if (damageDone > 0)
                NPC.life = Math.Min(NPC.lifeMax, NPC.life + damageDone);

            if (!Main.dedServ && _shieldFeedbackCooldown <= 0)
            {
                _shieldFeedbackCooldown = 18;
                SoundEngine.PlaySound(SoundID.NPCHit4 with { Pitch = 0.55f, Volume = 0.75f }, NPC.Center);
                CombatText.NewText(NPC.Hitbox, new Color(255, 226, 148), "SHIELDED", dramatic: false);
            }
            return;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
            AzureAmbushSystem.TryTriggerGuardianRoarFromPriestHit();
    }

    private void RunResurrectionChannel(Player target)
    {
        NPC.velocity *= 0.85f;
        NPC.spriteDirection = NPC.direction = _syncedResTargetPos.X >= NPC.Center.X ? 1 : -1;
        StateTimer++;

        if (!Main.dedServ && StateTimer % 35 == 0)
            SoundEngine.PlaySound(SoundID.Item4 with { Pitch = MathHelper.Lerp(-0.2f, 0.55f, StateTimer / ResurrectionDurationTicks), Volume = 0.7f }, _syncedResTargetPos);

        if (StateTimer >= ResurrectionDurationTicks)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && _activeResTarget != null)
                AzureAmbushSystem.CompleteResurrection(NPC.whoAmI, _activeResTarget, target);

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.45f, Volume = 1.0f }, _syncedResTargetPos);

            _activeResTarget = null;
            State = PriestState.KeepDistance;
            StateTimer = 0f;
            HealCooldown = 120f;
            NPC.netUpdate = true;
        }
    }

    private void BuffAllSquadAllies()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || i == NPC.whoAmI || n.ModNPC is not AzurePunisherNpcBase ally)
                continue;

            ally.ApplyPriestBenediction(135);
        }
    }

    private static bool TryFindBulwarkCarrier(out NPC? carrier)
    {
        carrier = null;
        int primaryType = ModContent.NPCType<AzureBulwarkNPC>();

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.type == primaryType)
            {
                carrier = n;
                return true;
            }
        }

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.ModNPC is IBulwarkKitHost host && host.IsBulwarkKitEnabled)
            {
                carrier = n;
                return true;
            }
        }

        return false;
    }

    public override void OnKill()
    {
        AzureAmbushSystem.ReleaseResurrectionReservation(NPC.whoAmI);
        base.OnKill();
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        base.SendExtraAI(writer);
        writer.WriteVector2(_syncedResTargetPos);
        writer.Write(_hasTriggeredHolyBlink);
        writer.Write((short)_healTargetNpcIndex);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        base.ReceiveExtraAI(reader);
        _syncedResTargetPos = reader.ReadVector2();
        _hasTriggeredHolyBlink = reader.ReadBoolean();
        _healTargetNpcIndex = reader.ReadInt16();
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        // 1. За спиной Priest: лазурный ангельский круг + зелёные и лазурные глифы + мягкая вспышка при лечении
        float flash01 = _healFlashTicks / (float)HealFlashDurationTicks;
        if (_healChargeAlpha > 0.02f || flash01 > 0.02f)
            EffectDrawing.DrawPriestHealAuraAndGlyphs(spriteBatch, NPC.Center, _healChargeAlpha, flash01);

        // 2. Зелёная рассеянная изогнутая энергия лечения от Priest к исцеляемой цели
        if (_healStreamTicks > 0)
        {
            Vector2 liveTarget = (_healTargetNpcIndex >= 0 && _healTargetNpcIndex < Main.maxNPCs && Main.npc[_healTargetNpcIndex].active)
                ? Main.npc[_healTargetNpcIndex].Center
                : _healStreamTarget;
            float progress = 1f - (_healStreamTicks / (float)HealStreamDurationTicks);
            EffectDrawing.DrawPriestHealStream(spriteBatch, _healStreamOrigin, liveTarget, progress, _healStreamArcSign);
        }

        if (State == PriestState.ChannelResurrection)
            EffectDrawing.DrawPriestResurrectionChannel(spriteBatch, NPC.Center, _syncedResTargetPos, Math.Clamp(StateTimer / ResurrectionDurationTicks, 0f, 1f));

        if (_blinkVisualTicks > 0)
            EffectDrawing.DrawPriestHolyBlink(spriteBatch, _blinkOriginWorld, _blinkDestWorld, _blinkVisualTicks / 28f);

        if (AzureAmbushSystem.TryGetActiveGuardianRoarHost(out _, out BulwarkKitModule? kit) && kit != null)
            EffectDrawing.DrawGuardianAegisShield(spriteBatch, NPC.Center, 34f, kit.GuardianRoarShieldRatio, isSource: false);

        EffectDrawing.DrawPunisherPhaseAura(spriteBatch, NPC.Center, 0.28f + 0.35f * PhaseVisualAlpha, NPC.velocity);
        Color tint = Color.Lerp(drawColor, Color.White, 0.32f);
        DrawPunisherSprite(
            spriteBatch, screenPos, tint,
            drawAfterimages: _blinkVisualTicks > 0 || PhaseVisualAlpha > 0.15f,
            afterimageColor: new Color(255, 232, 148),
            afterimageOpacity: 0.40f
        );
        return false;
    }
}
