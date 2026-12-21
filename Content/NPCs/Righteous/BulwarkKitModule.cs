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

/// <summary>
/// Контракт для любого NPC, владеющего набором навыков Bulwark
/// (сам AzureBulwarkNPC, а также AzureFamiliarNPC с навыком God-given Courage).
/// </summary>
public interface IBulwarkKitHost
{
    BulwarkKitModule BulwarkKit { get; }
    bool IsBulwarkKitEnabled { get; }
    PunisherSkillTier HostSkillTier { get; }
}

/// <summary>
/// Вынесенный модуль всех навыков Azure Bulwark без дублирования кода:
/// - Магнитное перенаправление снарядов игрока + снижение урона + ответный залп каждые 5 снарядов;
/// - Удар по большой площади и таранный рывок (Apostate+);
/// - Рёв Хранителя (Apostate+): щит на Priest и на себя (тратится только ударами по носителю) +
///   привязка камеры и зум 125%, пока носитель не потеряет 50% своего Max HP.
/// </summary>
public sealed class BulwarkKitModule
{
    public enum KitState : byte
    {
        Advance = 0,
        SlamWindup = 1,
        ChargeWindup = 2,
        Charging = 3
    }

    public KitState State { get; private set; } = KitState.Advance;
    public int StateTimer { get; private set; }
    public int ActionCooldown { get; private set; }
    public float ChargeAngle { get; private set; }

    public int AbsorbedProjectiles { get; private set; }
    public float MagnetPulseFlash { get; private set; }

    // Рёв Хранителя (Guardian Roar)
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

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Pitch = -0.15f, Volume = 1.0f }, host.Center);
            CombatText.NewText(host.Hitbox, new Color(115, 226, 255), "AEGIS SHATTERED!", dramatic: true);
        }
    }

    public void UpdateAI(NPC host, Player target, PunisherSkillTier tier, float corruptionRatio, bool isPhasing, float baseAdvanceSpeed)
    {
        if (MagnetPulseFlash > 0f)
            MagnetPulseFlash = Math.Max(0f, MagnetPulseFlash - 0.08f);

        StateTimer++;
        if (ActionCooldown > 0)
            ActionCooldown--;

        switch (State)
        {
            case KitState.Advance:
                RunAdvance(host, target, tier, isPhasing, baseAdvanceSpeed);
                break;

            case KitState.SlamWindup:
                RunSlamWindup(host, corruptionRatio);
                break;

            case KitState.ChargeWindup:
                RunChargeWindup(host, target);
                break;

            case KitState.Charging:
                RunCharging(host, corruptionRatio);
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

        if (dist <= 185f)
        {
            State = KitState.SlamWindup;
            StateTimer = 0;
            host.netUpdate = true;
        }
        else if (tier >= PunisherSkillTier.Apostate && dist >= 275f)
        {
            State = KitState.ChargeWindup;
            StateTimer = 0;
            ChargeAngle = dir.ToRotation();
            host.netUpdate = true;
        }
    }

    private void RunSlamWindup(NPC host, float corruptionRatio)
    {
        host.velocity *= 0.82f;
        if (StateTimer >= 26)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                int slamDmg = Math.Max(14, (int)(host.damage * 0.75f));
                Projectile.NewProjectile(
                    host.GetSource_FromAI(),
                    host.Center,
                    Vector2.Zero,
                    ModContent.ProjectileType<AzureBulwarkSlamProjectile>(),
                    slamDmg,
                    8f,
                    Main.myPlayer,
                    ai0: corruptionRatio
                );
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f, Volume = 0.95f }, host.Center);

            State = KitState.Advance;
            StateTimer = 0;
            ActionCooldown = 115;
            host.netUpdate = true;
        }
    }

    private void RunChargeWindup(NPC host, Player target)
    {
        host.velocity *= 0.80f;
        if (StateTimer <= 20)
            ChargeAngle = (target.Center - host.Center).ToRotation();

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

    private void RunCharging(NPC host, float corruptionRatio)
    {
        if (StateTimer >= 32)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.NewProjectile(
                    host.GetSource_FromAI(),
                    host.Center,
                    Vector2.Zero,
                    ModContent.ProjectileType<AzureBulwarkSlamProjectile>(),
                    Math.Max(12, (int)(host.damage * 0.65f)),
                    6f,
                    Main.myPlayer,
                    ai0: corruptionRatio
                );
            }

            host.velocity *= 0.45f;
            State = KitState.Advance;
            StateTimer = 0;
            ActionCooldown = 140;
            host.netUpdate = true;
        }
    }

    public void ModifyProjectileHit(ref NPC.HitModifiers modifiers)
    {
        // Сниженный урон во время перехвата снарядов игрока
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

/// <summary>
/// Глобальный перехватчик: пока рядом любой активный IBulwarkKitHost (Bulwark или смелый Familiar),
/// все обычные снаряды игрока строго перенаправляются в него.
/// </summary>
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
