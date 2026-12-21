#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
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
        ChannelResurrection = 1
    }

    public override string Texture => $"Terraria/Images/NPC_{NPCID.RuneWizard}";
    public override float SpawnWeight => 0.75f;
    public override AlignmentPhase MinCorruptionToAppear => AlignmentPhase.Apostate;
    public override bool CanBeResurrected => false;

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
    private int _healBeamVisualTicks;
    private Vector2 _lastHealTargetPos;

    // Святой скачок (Holy Blink за спину Bulwark при потере 50% HP)
    private bool _hasTriggeredHolyBlink;
    private int _blinkVisualTicks;
    private Vector2 _blinkOriginWorld;
    private Vector2 _blinkDestWorld;
    private int _shieldFeedbackCooldown;

    private int ResurrectionDurationTicks => HasSkill(PunisherSkillTier.Anathema) ? 255 : 315;

    private bool IsProtectedByGuardianRoar => AzureAmbushSystem.TryGetActiveGuardianRoarHost(out _, out _);

    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.RuneWizard];

    public override void SetDefaults()
    {
        NPC.width = 34;
        NPC.height = 52;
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

        UpdatePhasing(target, forcePhase: State == PriestState.ChannelResurrection);
        Lighting.AddLight(NPC.Center, 0.55f, 0.85f, 1.0f);

        if (_healBeamVisualTicks > 0) _healBeamVisualTicks--;
        if (_blinkVisualTicks > 0) _blinkVisualTicks--;
        if (_shieldFeedbackCooldown > 0) _shieldFeedbackCooldown--;

        // Святой скачок активируется сразу, как только Priest теряет 50% HP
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

        if (State == PriestState.KeepDistance)
        {
            RunKeepDistance(target);

            if (HealCooldown <= 0f)
                TryHealMostWoundedAlly();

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
        }
        else
        {
            RunResurrectionChannel(target);
        }

        ClampInsideAzureArena();
    }

    private void TriggerHolyBlinkBehindBulwark(Player target)
    {
        _hasTriggeredHolyBlink = true;
        _blinkOriginWorld = NPC.Center;

        Vector2 destination;
        if (TryFindBulwarkCarrier(out NPC? bulwark) && bulwark != null)
        {
            // Строго за спину Bulwark (или смелого Familiar) относительно игрока
            Vector2 awayFromPlayer = (bulwark.Center - target.Center).SafeNormalize(new Vector2(-target.direction, 0f));
            destination = bulwark.Center + awayFromPlayer * 112f;
        }
        else
        {
            // Fallback если щитоносца нет в живых — блинк на противоположную сторону от игрока
            Vector2 away = (NPC.Center - target.Center).SafeNormalize(Vector2.UnitX);
            destination = target.Center + away * 440f + new Vector2(0f, -90f);
        }

        if (AzureAmbushSystem.IsArenaLocked && !AzureAmbushSystem.ArenaWorldRect.IsEmpty)
        {
            Rectangle r = AzureAmbushSystem.ArenaWorldRect;
            int pad = AzureAmbushConfig.ArenaPaddingPx + 42;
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

        // Пока активен щит от Рёва Bulwark, урон по Priest блокируется (щит тратится только от ударов по Bulwark)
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
            // Возвращаем минимальный 1 HP от SetMaxDamage(1) — щит на Priest абсолютно не тратится от ударов по нему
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

        // Как только Priest получает урон — Bulwark (с Apostate+) мгновенно запускает Рёв Хранителя!
        if (Main.netMode != NetmodeID.MultiplayerClient)
            AzureAmbushSystem.TryTriggerGuardianRoarFromPriestHit();
    }

    private void RunKeepDistance(Player target)
    {
        Vector2 away = (NPC.Center - target.Center).SafeNormalize(Vector2.UnitX);
        Vector2 desired = target.Center + away * 450f + new Vector2(0f, -110f);

        if (TryFindBulwarkCarrier(out NPC? bulwark) && bulwark != null)
        {
            Vector2 behindBulwark = bulwark.Center + (bulwark.Center - target.Center).SafeNormalize(away) * 190f;
            desired = Vector2.Lerp(desired, behindBulwark, 0.65f);
        }

        Vector2 toGoal = desired - NPC.Center;
        Vector2 desiredVel = toGoal.SafeNormalize(Vector2.Zero) * Math.Min(7.2f, toGoal.Length() * 0.06f);
        NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, 0.09f);
        NPC.spriteDirection = NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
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

    private void TryHealMostWoundedAlly()
    {
        NPC? best = null;
        float lowestRatio = 0.85f;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.ModNPC is not AzurePunisherNpcBase)
                continue;

            float ratio = n.life / (float)Math.Max(1, n.lifeMax);
            if (ratio < lowestRatio)
            {
                lowestRatio = ratio;
                best = n;
            }
        }

        if (best == null || best.ModNPC is not AzurePunisherNpcBase ally)
            return;

        float healFraction = HasSkill(PunisherSkillTier.Anathema) ? 0.30f : 0.22f;
        int healAmount = Math.Max(40, (int)MathF.Round(best.lifeMax * healFraction));

        if (Main.netMode != NetmodeID.MultiplayerClient)
            ally.ReceivePriestHeal(healAmount);

        _lastHealTargetPos = best.Center;
        _healBeamVisualTicks = 28;
        HealCooldown = HasSkill(PunisherSkillTier.Anathema) ? 150f : 210f;

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.25f, Volume = 0.85f }, best.Center);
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

        // Fallback: смелый Familiar с God-given Courage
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
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        base.ReceiveExtraAI(reader);
        _syncedResTargetPos = reader.ReadVector2();
        _hasTriggeredHolyBlink = reader.ReadBoolean();
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (State == PriestState.ChannelResurrection)
            EffectDrawing.DrawPriestResurrectionChannel(spriteBatch, NPC.Center, _syncedResTargetPos, Math.Clamp(StateTimer / ResurrectionDurationTicks, 0f, 1f));

        if (_healBeamVisualTicks > 0)
            EffectDrawing.DrawPriestHealTether(spriteBatch, NPC.Center, _lastHealTargetPos, _healBeamVisualTicks / 28f);

        if (_blinkVisualTicks > 0)
            EffectDrawing.DrawPriestHolyBlink(spriteBatch, _blinkOriginWorld, _blinkDestWorld, _blinkVisualTicks / 28f);

        if (AzureAmbushSystem.TryGetActiveGuardianRoarHost(out _, out BulwarkKitModule? kit) && kit != null)
            EffectDrawing.DrawGuardianAegisShield(spriteBatch, NPC.Center, 44f, kit.GuardianRoarShieldRatio, isSource: false);

        Texture2D tex = TextureAssets.Npc[Type].Value;
        Vector2 origin = NPC.frame.Size() * 0.5f;
        SpriteEffects fx = NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        EffectDrawing.DrawPunisherPhaseAura(spriteBatch, NPC.Center, 0.45f + 0.4f * PhaseVisualAlpha, NPC.velocity);
        Color tint = Color.Lerp(drawColor, new Color(255, 244, 200), 0.55f);
        spriteBatch.Draw(tex, NPC.Center - screenPos, NPC.frame, tint, NPC.rotation, origin, NPC.scale, fx, 0f);
        return false;
    }
}
