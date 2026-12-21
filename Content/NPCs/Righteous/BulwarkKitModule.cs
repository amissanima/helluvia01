#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Righteous;

namespace helluvia01.Content.NPCs.Righteous;

public interface IBulwarkKitHost
{
    BulwarkKitModule BulwarkKit { get; }
    bool IsBulwarkKitEnabled { get; }
    PunisherSkillTier HostSkillTier { get; }
}

public sealed class BulwarkKitModule
{
    public enum KitState : byte
    {
        Advance = 0,
        SlamWindup = 1,
        ChargeWindup = 2,
        Charging = 3
    }

    private const float PointBlankBurstRangePx = 148f;
    private const float CrescentAttackRangePx = 365f;

    public KitState State { get; private set; } = KitState.Advance;
    public int StateTimer { get; private set; }
    public int ActionCooldown { get; private set; }
    public float ChargeAngle { get; private set; }

    public int AbsorbedProjectiles { get; private set; }
    public float MagnetPulseFlash { get; private set; }

    private int _postSlamAnimTicks;

    public bool HasTriggeredGuardianRoar { get; private set; }
    public bool IsGuardianRoarActive { get; private set; }
    public int GuardianRoarShieldMax { get; private set; }
    public int GuardianRoarShieldRemaining { get; private set; }

    public float GuardianRoarShieldRatio =>
        IsGuardianRoarActive && GuardianRoarShieldMax > 0
            ? Math.Clamp(GuardianRoarShieldRemaining / (float)GuardianRoarShieldMax, 0f, 1f)
            : 0f;

    public float GetMagnetRadiusPx(PunisherSkillTier tier) => tier >= PunisherSkillTier.Anathema ? 620f : 490f;

    public bool RequiresForcePhase => State is KitState.ChargeWindup or KitState.Charging;

    public bool CanTriggerGuardianRoar(PunisherSkillTier tier) =>
        tier >= PunisherSkillTier.Apostate && !HasTriggeredGuardianRoar && !IsGuardianRoarActive;

    public void ActivateGuardianRoar(NPC host)
    {
        HasTriggeredGuardianRoar = true;
        IsGuardianRoarActive = true;
        GuardianRoarShieldMax = Math.Max(1, (int)MathF.Round(host.lifeMax * 0.50f));
        GuardianRoarShieldRemaining = GuardianRoarShieldMax;
        host.netUpdate = true;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Roar with { Pitch = -0.25f, Volume = 1.0f }, host.Center);
            SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.25f, Volume = 0.85f }, host.Center);
            ScreenPostProcessSystem.TriggerFisheye(host.Center, strength: -0.42f, radius: 0.95f, decay: 0.12f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 226, 148), 0.26f, 2, 20, host.Center);
            CombatText.NewText(host.Hitbox, new Color(255, 226, 148), "GUARDIAN'S ROAR!", dramatic: true);
        }
    }

    public void OnHostDamaged(NPC host, int damageDone)
    {
        if (!IsGuardianRoarActive || damageDone <= 0)
            return;

        GuardianRoarShieldRemaining = Math.Max(0, GuardianRoarShieldRemaining - damageDone);
        if (GuardianRoarShieldRemaining <= 0)
            BreakGuardianRoar(host);
        else
            host.netUpdate = true;
    }

    public void BreakGuardianRoar(NPC host)
    {
        if (!IsGuardianRoarActive)
            return;

        IsGuardianRoarActive = false;
        GuardianRoarShieldRemaining = 0;
        AzureAmbushSystem.ClearRoarCameraFocus(host.whoAmI);
        host.netUpdate = true;

        if (host.ModNPC is AzurePunisherNpcBase punisher)
            punisher.Animator.TriggerStagger(24);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Pitch = -0.15f, Volume = 1.0f }, host.Center);
            CombatText.NewText(host.Hitbox, new Color(115, 226, 255), "AEGIS SHATTERED!", dramatic: true);
        }
    }

    public void UpdateAI(
        NPC host,
        Player target,
        PunisherSkillTier tier,
        float corruptionRatio,
        bool isPhasing,
        float baseAdvanceSpeed,
        float attackScale = 1.0f)
    {
        if (MagnetPulseFlash > 0f)
            MagnetPulseFlash = Math.Max(0f, MagnetPulseFlash - 0.08f);

        if (_postSlamAnimTicks > 0)
            _postSlamAnimTicks--;

        StateTimer++;
        if (ActionCooldown > 0)
            ActionCooldown--;

        switch (State)
        {
            case KitState.Advance:
                RunAdvance(host, target, tier, isPhasing, baseAdvanceSpeed);
                break;

            case KitState.SlamWindup:
                RunSlamWindup(host, target, corruptionRatio, attackScale);
                break;

            case KitState.ChargeWindup:
                RunChargeWindup(host, target);
                break;

            case KitState.Charging:
                RunCharging(host, target, corruptionRatio, attackScale);
                break;
        }
    }

    public void UpdateAnimator(AzurePunisherAnimator animator, NPC host)
    {
        if (_postSlamAnimTicks > 0)
        {
            animator.SetAttackFrame(_postSlamAnimTicks > 8
                ? AzurePunisherAnimator.AttackImpactFrame
                : AzurePunisherAnimator.AttackRecoveryFrame);
            return;
        }

        switch (State)
        {
            case KitState.SlamWindup:
                animator.SetAttackFrame(StateTimer < 16
                    ? AzurePunisherAnimator.AttackWindupFrame
                    : AzurePunisherAnimator.AttackStrikeFrame);
                break;

            case KitState.ChargeWindup:
                animator.PlayDash(fullSpeed: false, animSpeed: 0.14f);
                break;

            case KitState.Charging:
                animator.PlayDash(fullSpeed: true);
                break;

            default:
                animator.PlayLocomotion(host.velocity, moveThreshold: 2.0f, dashThreshold: 7.5f, animSpeed: 0.12f);
                break;
        }
    }

    private void RunAdvance(NPC host, Player target, PunisherSkillTier tier, bool isPhasing, float baseAdvanceSpeed)
    {
        Vector2 toTarget = target.Center - host.Center;
        float dist = toTarget.Length();
        Vector2 dir = toTarget.SafeNormalize(Vector2.UnitX);

        float speed = isPhasing ? baseAdvanceSpeed * 1.32f : baseAdvanceSpeed;
        host.velocity = Vector2.Lerp(host.velocity, dir * speed, 0.08f);
        host.spriteDirection = host.direction = dir.X >= 0f ? 1 : -1;

        if (ActionCooldown > 0)
            return;

        // В упор — круговой взрыв святой энергии; на средней дистанции — святой полумесяц размером с Bulwark
        if (dist <= CrescentAttackRangePx)
        {
            State = KitState.SlamWindup;
            StateTimer = 0;
            host.netUpdate = true;
        }
        else if (tier >= PunisherSkillTier.Apostate)
        {
            State = KitState.ChargeWindup;
            StateTimer = 0;
            ChargeAngle = dir.ToRotation();
            host.netUpdate = true;
        }
    }

    private void RunSlamWindup(NPC host, Player target, float corruptionRatio, float attackScale)
    {
        host.velocity *= 0.82f;
        host.spriteDirection = host.direction = target.Center.X >= host.Center.X ? 1 : -1;

        if (StateTimer >= 24)
        {
            float distToPlayer = Vector2.Distance(host.Center, target.Center);
            if (distToPlayer <= PointBlankBurstRangePx * Math.Max(0.75f, attackScale))
                EmitPointBlankHolyBurst(host, corruptionRatio, attackScale);
            else
                LaunchHolyCrescent(host, target, corruptionRatio, attackScale);

            _postSlamAnimTicks = 16;
            State = KitState.Advance;
            StateTimer = 0;
            ActionCooldown = 108;
            host.netUpdate = true;
        }
    }

    private void RunChargeWindup(NPC host, Player target)
    {
        host.velocity *= 0.80f;
        if (StateTimer <= 20)
            ChargeAngle = (target.Center - host.Center).ToRotation();

        host.spriteDirection = host.direction = MathF.Cos(ChargeAngle) >= 0f ? 1 : -1;

        if (StateTimer >= 36)
        {
            State = KitState.Charging;
            StateTimer = 0;
            host.velocity = ChargeAngle.ToRotationVector2() * 14.5f;

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.45f, Volume = 0.70f }, host.Center);

            host.netUpdate = true;
        }
    }

    private void RunCharging(NPC host, Player target, float corruptionRatio, float attackScale)
    {
        if (StateTimer >= 32)
        {
            float distToPlayer = Vector2.Distance(host.Center, target.Center);
            if (distToPlayer <= PointBlankBurstRangePx * 1.15f)
                EmitPointBlankHolyBurst(host, corruptionRatio, attackScale);
            else
                LaunchHolyCrescent(host, target, corruptionRatio, attackScale);

            _postSlamAnimTicks = 16;
            host.velocity *= 0.45f;
            State = KitState.Advance;
            StateTimer = 0;
            ActionCooldown = 135;
            host.netUpdate = true;
        }
    }

    private static void EmitPointBlankHolyBurst(NPC host, float corruptionRatio, float attackScale)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            int burstDmg = Math.Max(18, (int)(host.damage * 0.82f));
            Projectile.NewProjectile(
                host.GetSource_FromAI(),
                host.Center,
                Vector2.Zero,
                ModContent.ProjectileType<AzureBulwarkHolyBurstProjectile>(),
                burstDmg,
                7f,
                Main.myPlayer,
                ai0: corruptionRatio,
                ai1: attackScale
            );
        }
    }

    private static void LaunchHolyCrescent(NPC host, Player target, float corruptionRatio, float attackScale)
    {
        Vector2 dir = (target.Center - host.Center).SafeNormalize(new Vector2(host.direction, 0f));

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f, Volume = 0.95f }, host.Center);

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            int crescentDmg = Math.Max(16, (int)(host.damage * 0.75f));
            float speed = AzureBulwarkCrescentProjectile.Profile.Speed ?? 14.5f;
            Projectile.NewProjectile(
                host.GetSource_FromAI(),
                host.Center + dir * (30f * attackScale),
                dir * speed,
                ModContent.ProjectileType<AzureBulwarkCrescentProjectile>(),
                crescentDmg,
                5f,
                Main.myPlayer,
                ai0: corruptionRatio,
                ai1: attackScale
            );
        }
    }

    public void ModifyProjectileHit(ref NPC.HitModifiers modifiers)
    {
        modifiers.FinalDamage *= 0.58f;
    }

    public void OnProjectileAbsorbed(NPC host, PunisherSkillTier tier, float corruptionRatio)
    {
        MagnetPulseFlash = 1f;
        AbsorbedProjectiles++;

        if (AbsorbedProjectiles >= 5)
        {
            AbsorbedProjectiles = 0;
            FireRetaliationBolts(host, tier, corruptionRatio);
        }
    }

    private static void FireRetaliationBolts(NPC host, PunisherSkillTier tier, float corruptionRatio)
    {
        if (host.target < 0 || host.target >= Main.maxPlayers)
            return;

        Player target = Main.player[host.target];
        if (!target.active || target.dead)
            return;

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.2f, Volume = 0.9f }, host.Center);

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 dir = (target.Center - host.Center).SafeNormalize(Vector2.UnitX);
        int count = tier >= PunisherSkillTier.Anathema ? 3 : 1;
        int projDmg = Math.Max(12, (int)(host.damage * 0.65f));

        for (int i = 0; i < count; i++)
        {
            float spread = (i - (count - 1) * 0.5f) * 0.18f;
            Vector2 vel = dir.RotatedBy(spread) * 13.5f;
            Projectile.NewProjectile(
                host.GetSource_FromAI(),
                host.Center,
                vel,
                ModContent.ProjectileType<AzureRetaliationBoltProjectile>(),
                projDmg,
                2f,
                Main.myPlayer,
                ai0: corruptionRatio
            );
        }
    }

    public void DrawVisuals(SpriteBatch sb, NPC host, PunisherSkillTier tier)
    {
        EffectDrawing.DrawBulwarkMagnetField(sb, host.Center, GetMagnetRadiusPx(tier), MagnetPulseFlash, AbsorbedProjectiles / 5f);

        if (IsGuardianRoarActive)
            EffectDrawing.DrawGuardianAegisShield(sb, host.Center, Math.Max(host.width, host.height) * 0.85f, GuardianRoarShieldRatio, isSource: true);

        if (State == KitState.ChargeWindup)
            EffectDrawing.DrawPunisherLungeTelegraph(sb, host.Center, ChargeAngle, 420f, Math.Clamp(StateTimer / 36f, 0f, 1f));
    }

    public void WriteExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)State);
        writer.Write(StateTimer);
        writer.Write(ActionCooldown);
        writer.Write(ChargeAngle);
        writer.Write(AbsorbedProjectiles);
        writer.Write(HasTriggeredGuardianRoar);
        writer.Write(IsGuardianRoarActive);
        writer.Write(GuardianRoarShieldMax);
        writer.Write(GuardianRoarShieldRemaining);
    }

    public void ReadExtraAI(BinaryReader reader)
    {
        State = (KitState)reader.ReadByte();
        StateTimer = reader.ReadInt32();
        ActionCooldown = reader.ReadInt32();
        ChargeAngle = reader.ReadSingle();
        AbsorbedProjectiles = reader.ReadInt32();
        HasTriggeredGuardianRoar = reader.ReadBoolean();
        IsGuardianRoarActive = reader.ReadBoolean();
        GuardianRoarShieldMax = reader.ReadInt32();
        GuardianRoarShieldRemaining = reader.ReadInt32();
    }
}

public sealed class AzureBulwarkMagnetGlobalProjectile : GlobalProjectile
{
    public override void AI(Projectile projectile)
    {
        if (!projectile.friendly || projectile.hostile || projectile.damage <= 0)
            return;

        if (projectile.minion || projectile.sentry || projectile.bobber || projectile.counterweight)
            return;

        if (projectile.aiStyle is ProjAIStyleID.Hook or ProjAIStyleID.Whip or ProjAIStyleID.HeldProjectile or ProjAIStyleID.Yoyo or ProjAIStyleID.ShortSword)
            return;

        float speed = projectile.velocity.Length();
        if (speed < 1.5f)
            return;

        NPC? nearestCarrier = null;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.dontTakeDamage || n.ModNPC is not IBulwarkKitHost host || !host.IsBulwarkKitEnabled)
                continue;

            float radius = host.BulwarkKit.GetMagnetRadiusPx(host.HostSkillTier);
            float dSq = Vector2.DistanceSquared(projectile.Center, n.Center);
            if (dSq <= radius * radius && dSq < bestDistSq)
            {
                bestDistSq = dSq;
                nearestCarrier = n;
            }
        }

        if (nearestCarrier == null)
            return;

        Vector2 desiredDir = (nearestCarrier.Center - projectile.Center).SafeNormalize(Vector2.UnitX);
        projectile.velocity = Vector2.Lerp(projectile.velocity, desiredDir * speed, 0.38f).SafeNormalize(desiredDir) * speed;
        projectile.rotation = projectile.velocity.ToRotation();
    }
}
