#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Righteous;

namespace helluvia01.Content.NPCs.Righteous;

public sealed class AzureAdjudicatorNPC : AzurePunisherNpcBase
{
    private enum ActionState : byte
    {
        HoverStalk = 0,
        SpearVolley = 1,
        PhaseLungeWindup = 2,
        PhaseLungeDash = 3,
        VerdictSigilCast = 4
    }

    public override string Texture => "helluvia01/Content/Assets/NPCs/Righteous/Lancer";
    public override float SpawnWeight => 1.0f;
    public override AlignmentPhase MinCorruptionToAppear => AlignmentPhase.Apostate;
    protected override float BaseSpriteScale => 0.56f; // Существенно меньше Bulwark

    private ActionState State
    {
        get => (ActionState)(int)NPC.ai[0];
        set => NPC.ai[0] = (int)value;
    }

    private ref float StateTimer => ref NPC.ai[1];
    private ref float AttackCounter => ref NPC.ai[2];
    private ref float LungeAngle => ref NPC.ai[3];

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        NPCID.Sets.TrailCacheLength[Type] = 6;
        NPCID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        NPC.width = 28;
        NPC.height = 46;
        NPC.damage = 42;
        NPC.defense = 18;
        NPC.lifeMax = 520;
        NPC.knockBackResist = 0.20f;
        NPC.noGravity = true;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath52;
        NPC.value = Item.buyPrice(gold: 2);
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
            NPC.velocity.Y -= 0.35f;
            NPC.EncourageDespawn(20);
            return;
        }

        if (target.TryGetModPlayer(out RighteousnessPlayer rp))
            TargetCorruptionRatio = Math.Max(TargetCorruptionRatio, rp.CorruptionRatio);

        bool forcePhase = State is ActionState.PhaseLungeWindup or ActionState.PhaseLungeDash;
        UpdatePhasing(target, forcePhase);

        StateTimer++;
        Lighting.AddLight(NPC.Center, 0.25f, 0.65f, 0.95f);

        switch (State)
        {
            case ActionState.HoverStalk: RunHoverStalk(target); break;
            case ActionState.SpearVolley: RunSpearVolley(target); break;
            case ActionState.PhaseLungeWindup: RunPhaseLungeWindup(target); break;
            case ActionState.PhaseLungeDash: RunPhaseLungeDash(); break;
            case ActionState.VerdictSigilCast: RunVerdictSigilCast(target); break;
        }

        ClampInsideAzureArena();
    }

    protected override void UpdateAnimation()
    {
        switch (State)
        {
            case ActionState.SpearVolley:
            {
                const int firstShotTick = 24;
                const int cadence = 18;
                if (StateTimer < firstShotTick)
                {
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackWindupFrame);
                }
                else
                {
                    int localTick = (int)(StateTimer - firstShotTick) % cadence;
                    int frame = localTick < 5
                        ? AzurePunisherAnimator.AttackStrikeFrame
                        : localTick < 11
                            ? AzurePunisherAnimator.AttackImpactFrame
                            : AzurePunisherAnimator.AttackRecoveryFrame;
                    Animator.SetAttackFrame(frame);
                }
                break;
            }

            case ActionState.PhaseLungeWindup:
                Animator.SetAttackFrame(AzurePunisherAnimator.AttackWindupFrame);
                break;

            case ActionState.PhaseLungeDash:
                Animator.SetAttackFrame(StateTimer < 16f
                    ? AzurePunisherAnimator.AttackStrikeFrame
                    : StateTimer < 22f
                        ? AzurePunisherAnimator.AttackImpactFrame
                        : AzurePunisherAnimator.AttackRecoveryFrame);
                break;

            case ActionState.VerdictSigilCast:
                if (StateTimer < 22f)
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackWindupFrame);
                else if (StateTimer < 32f)
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackStrikeFrame);
                else if (StateTimer < 42f)
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackImpactFrame);
                else
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackRecoveryFrame);
                break;

            default:
                Animator.PlayLocomotion(NPC.velocity, moveThreshold: 2.8f, dashThreshold: 8.5f, animSpeed: 0.15f);
                break;
        }
    }

    private void RunHoverStalk(Player target)
    {
        float side = NPC.Center.X < target.Center.X ? -1f : 1f;
        float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 3.2f + NPC.whoAmI) * 34f;
        Vector2 desiredPos = target.Center + new Vector2(side * 270f, -95f + bob);

        Vector2 toGoal = desiredPos - NPC.Center;
        float maxSpeed = IsPhasing ? 10.5f : 8.0f;
        Vector2 desiredVel = toGoal.SafeNormalize(Vector2.Zero) * Math.Min(maxSpeed, toGoal.Length() * 0.08f);
        NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, 0.10f);
        NPC.spriteDirection = NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;

        int stalkDuration = HasSkill(PunisherSkillTier.Anathema) ? 78 : 96;
        if (StateTimer >= stalkDuration)
        {
            int nextIndex = ((int)AttackCounter) % 3;
            AttackCounter++;

            State = nextIndex switch
            {
                0 => ActionState.SpearVolley,
                1 => ActionState.PhaseLungeWindup,
                _ => ActionState.VerdictSigilCast
            };
            StateTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    private void RunSpearVolley(Player target)
    {
        NPC.velocity *= 0.90f;
        NPC.spriteDirection = NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;

        int shots = HasSkill(PunisherSkillTier.Anathema) ? 3 : 2;
        const int firstShotTick = 24;
        const int cadence = 18;

        int shotIdx = (int)(StateTimer - firstShotTick) / cadence;
        bool isShotTick = StateTimer >= firstShotTick && (int)(StateTimer - firstShotTick) % cadence == 0 && shotIdx < shots;

        if (isShotTick && Main.netMode != NetmodeID.MultiplayerClient)
        {
            Vector2 leadPos = target.Center + target.velocity * 12f;
            Vector2 dir = (leadPos - NPC.Center).SafeNormalize(new Vector2(NPC.direction, 0f));
            float spread = (shotIdx - (shots - 1) * 0.5f) * 0.09f;
            Vector2 vel = dir.RotatedBy(spread) * MathHelper.Lerp(14.5f, 18.0f, TargetCorruptionRatio);

            int projDamage = Math.Max(12, NPC.damage / 2);
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center + dir * 18f,
                vel,
                ModContent.ProjectileType<AzureJudicatorSpearProjectile>(),
                projDamage,
                2.5f,
                Main.myPlayer,
                ai0: TargetCorruptionRatio
            );
        }

        if (isShotTick && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item72 with { Pitch = 0.25f, Volume = 0.85f }, NPC.Center);

        if (StateTimer >= firstShotTick + shots * cadence + 18)
        {
            State = ActionState.HoverStalk;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    private void RunPhaseLungeWindup(Player target)
    {
        NPC.velocity *= 0.84f;
        NPC.spriteDirection = NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;

        if (StateTimer <= 22f)
            LungeAngle = (target.Center - NPC.Center).ToRotation();

        if (StateTimer == 1f && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.35f, Volume = 0.75f }, NPC.Center);

        if (StateTimer >= 34f)
        {
            State = ActionState.PhaseLungeDash;
            StateTimer = 0f;
            float dashSpeed = MathHelper.Lerp(17.5f, 22.0f, TargetCorruptionRatio);
            NPC.velocity = LungeAngle.ToRotationVector2() * dashSpeed;
            NPC.spriteDirection = NPC.direction = NPC.velocity.X >= 0f ? 1 : -1;

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.15f, Volume = 0.90f }, NPC.Center);

            NPC.netUpdate = true;
        }
    }

    private void RunPhaseLungeDash()
    {
        if (StateTimer >= 26f)
        {
            NPC.velocity *= 0.72f;
            State = ActionState.HoverStalk;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    private void RunVerdictSigilCast(Player target)
    {
        NPC.velocity *= 0.88f;
        NPC.spriteDirection = NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;

        if (StateTimer == 22f)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 sigilPos = target.Center + target.velocity * 14f;
                int projDamage = Math.Max(16, (int)(NPC.damage * 0.65f));
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    sigilPos,
                    Vector2.Zero,
                    ModContent.ProjectileType<AzureVerdictSigilProjectile>(),
                    projDamage,
                    0f,
                    Main.myPlayer,
                    ai0: TargetCorruptionRatio
                );
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item105 with { Pitch = 0.20f, Volume = 0.85f }, NPC.Center);
        }

        if (StateTimer >= 52f)
        {
            State = ActionState.HoverStalk;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
    {
        ApplyRighteousDebuffs(
            target,
            TargetCorruptionRatio,
            baseBrandTicks: 240,
            baseShackleTicks: State == ActionState.PhaseLungeDash ? 180 : 0
        );
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (PhaseVisualAlpha > 0.02f)
            EffectDrawing.DrawPunisherPhaseAura(spriteBatch, NPC.Center, PhaseVisualAlpha, NPC.velocity);

        if (State == ActionState.PhaseLungeWindup)
            EffectDrawing.DrawPunisherLungeTelegraph(spriteBatch, NPC.Center, LungeAngle, 460f, Math.Clamp(StateTimer / 34f, 0f, 1f));

        Color bodyColor = Color.Lerp(drawColor, Color.White, 0.28f + 0.35f * PhaseVisualAlpha);
        float alpha = MathHelper.Lerp(1f, 0.78f, PhaseVisualAlpha);

        DrawPunisherSprite(
            spriteBatch, screenPos, bodyColor, alpha,
            drawAfterimages: PhaseVisualAlpha > 0.1f || State == ActionState.PhaseLungeDash,
            afterimageOpacity: 0.45f * Math.Max(PhaseVisualAlpha, State == ActionState.PhaseLungeDash ? 1f : 0f)
        );
        return false;
    }
}
