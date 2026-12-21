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
using helluvia01.Content.Projectiles.Righteous;

namespace helluvia01.Content.NPCs.Righteous;

public sealed class AzureInquisitorNPC : AzurePunisherNpcBase
{
    private enum InquisitorState : byte
    {
        Reposition = 0,
        CrossbowAim = 1,
        ThrowPhial = 2,
        AgilityWallLeap = 3,
        AgilityWallKickFlight = 4,
        AgilityLandingSlide = 5
    }

    public override string Texture => "helluvia01/Content/Assets/NPCs/Righteous/Arbalist";
    public override float SpawnWeight => 0.90f;
    public override AlignmentPhase MinCorruptionToAppear => AlignmentPhase.Apostate;
    protected override float BaseSpriteScale => 0.52f; // Аккуратный человеческий размер на фоне Bulwark

    private InquisitorState State
    {
        get => (InquisitorState)(int)NPC.ai[0];
        set => NPC.ai[0] = (int)value;
    }

    private ref float StateTimer => ref NPC.ai[1];
    private ref float CycleCount => ref NPC.ai[2];
    private ref float AimAngle => ref NPC.ai[3];

    private int _damageSinceAgility;
    private int _agilityCooldown;
    private Vector2 _wallTargetWorld;
    private float _slideDir;
    private int _wallKickBurstTicks;
    private Vector2 _wallKickOrigin;
    private int _quickShotFlashTicks;

    private bool IsInAgilitySequence =>
        State is InquisitorState.AgilityWallLeap or InquisitorState.AgilityWallKickFlight or InquisitorState.AgilityLandingSlide;

    /// <summary>
    /// Точная мировая позиция дула арбалета по пропорциям спрайтшита Arbalist
    /// (+0.265 ширины кадра вперёд по направлению взгляда, -0.125 высоты кадра вверх к плечу/арбалету).
    /// </summary>
    private Vector2 GetCrossbowMuzzleWorldPos()
    {
        float frameW = 85f;
        float frameH = 85.33f;

        if (!Main.dedServ && TextureAssets.Npc[Type] is { IsLoaded: true } asset)
        {
            frameW = asset.Value.Width;
            frameH = asset.Value.Height / (float)AzurePunisherAnimator.TotalFrames;
        }

        float scale = BaseSpriteScale * NPC.scale;
        int facing = NPC.spriteDirection != 0 ? NPC.spriteDirection : (NPC.direction != 0 ? NPC.direction : 1);
        Vector2 localOffset = new(
            frameW * 0.265f * facing * scale,
            -frameH * 0.125f * scale
        );
        return NPC.Center + localOffset.RotatedBy(NPC.rotation);
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        NPCID.Sets.TrailCacheLength[Type] = 7;
        NPCID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        NPC.width = 28;
        NPC.height = 46;
        NPC.damage = 76;
        NPC.defense = 14;
        NPC.lifeMax = 440;
        NPC.knockBackResist = 0.35f;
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
            NPC.EncourageDespawn(20);
            return;
        }

        if (target.TryGetModPlayer(out RighteousnessPlayer rp))
            TargetCorruptionRatio = Math.Max(TargetCorruptionRatio, rp.CorruptionRatio);

        if (_agilityCooldown > 0) _agilityCooldown--;
        if (_wallKickBurstTicks > 0) _wallKickBurstTicks--;
        if (_quickShotFlashTicks > 0) _quickShotFlashTicks--;

        if (!IsInAgilitySequence && _agilityCooldown <= 0 && HasSkill(PunisherSkillTier.Heretic))
        {
            int threshold = Math.Max(1, (int)MathF.Round(NPC.lifeMax * 0.30f));
            if (_damageSinceAgility >= threshold)
                StartAcrobaticEvasion(target);
        }

        UpdatePhasing(target, forcePhase: IsInAgilitySequence);
        StateTimer++;

        switch (State)
        {
            case InquisitorState.Reposition: RunReposition(target); break;
            case InquisitorState.CrossbowAim: RunCrossbowAim(target); break;
            case InquisitorState.ThrowPhial: RunThrowPhial(target); break;
            case InquisitorState.AgilityWallLeap: RunAgilityWallLeap(target); break;
            case InquisitorState.AgilityWallKickFlight: RunAgilityWallKickFlight(target); break;
            case InquisitorState.AgilityLandingSlide: RunAgilityLandingSlide(target); break;
        }

        ClampInsideAzureArena();
    }

    protected override void UpdateAnimation()
    {
        switch (State)
        {
            case InquisitorState.CrossbowAim:
                if (StateTimer < 39f)
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackWindupFrame);
                else if (StateTimer < 45f || (StateTimer >= 52f && StateTimer < 57f))
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackStrikeFrame);
                else if (StateTimer < 52f || StateTimer < 61f)
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackImpactFrame);
                else
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackRecoveryFrame);
                break;

            case InquisitorState.ThrowPhial:
                if (StateTimer < 22f)
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackWindupFrame);
                else if (StateTimer < 30f)
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackStrikeFrame);
                else if (StateTimer < 37f)
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackImpactFrame);
                else
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackRecoveryFrame);
                break;

            case InquisitorState.AgilityWallLeap:
                Animator.PlayDash(fullSpeed: true);
                break;

            case InquisitorState.AgilityWallKickFlight:
            case InquisitorState.AgilityLandingSlide:
                if (_quickShotFlashTicks > 3)
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackStrikeFrame);
                else if (_quickShotFlashTicks > 0)
                    Animator.SetAttackFrame(AzurePunisherAnimator.AttackImpactFrame);
                else
                    Animator.PlayDash(fullSpeed: true);
                break;

            default:
                Animator.PlayLocomotion(NPC.velocity, moveThreshold: 2.6f, dashThreshold: 7.5f, animSpeed: 0.14f);
                break;
        }
    }

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone) => RecordDamage(damageDone);
    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone) => RecordDamage(damageDone);

    private void RecordDamage(int damageDone)
    {
        if (!IsInAgilitySequence && damageDone > 0)
            _damageSinceAgility += damageDone;
    }

    private void StartAcrobaticEvasion(Player target)
    {
        _damageSinceAgility = 0;
        State = InquisitorState.AgilityWallLeap;
        StateTimer = 0f;

        Rectangle arena = AzureAmbushSystem.IsArenaLocked && !AzureAmbushSystem.ArenaWorldRect.IsEmpty
            ? AzureAmbushSystem.ArenaWorldRect
            : new Rectangle((int)target.Center.X - 520, (int)target.Center.Y - 320, 1040, 640);

        float distLeft = MathF.Abs(NPC.Center.X - arena.Left);
        float distRight = MathF.Abs(arena.Right - NPC.Center.X);
        float wallX = distLeft <= distRight ? arena.Left + 46f : arena.Right - 46f;
        float wallY = Math.Clamp(NPC.Center.Y - 90f, arena.Top + 110f, arena.Bottom - 160f);

        _wallTargetWorld = new Vector2(wallX, wallY);
        NPC.netUpdate = true;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item24 with { Pitch = 0.45f, Volume = 0.90f }, NPC.Center);
            CombatText.NewText(NPC.Hitbox, new Color(115, 226, 255), "EVASIVE VAULT!", dramatic: false);
        }
    }

    private void RunAgilityWallLeap(Player target)
    {
        Vector2 toWall = _wallTargetWorld - NPC.Center;
        float dist = toWall.Length();
        NPC.velocity = toWall.SafeNormalize(Vector2.UnitX) * 23f;
        NPC.spriteDirection = NPC.direction = NPC.velocity.X >= 0f ? 1 : -1;
        NPC.rotation = NPC.velocity.ToRotation() * 0.12f;

        if (dist <= 44f || StateTimer >= 26f)
        {
            _wallKickOrigin = NPC.Center;
            _wallKickBurstTicks = 20;

            Vector2 arenaCenter = AzureAmbushSystem.IsArenaLocked && !AzureAmbushSystem.ArenaWorldRect.IsEmpty
                ? AzureAmbushSystem.ArenaWorldRect.Center.ToVector2()
                : target.Center;

            Vector2 flightTarget = new(arenaCenter.X, arenaCenter.Y - 120f);
            Vector2 delta = flightTarget - NPC.Center;
            const float flightTicks = 32f;

            NPC.velocity = new Vector2(delta.X / flightTicks, delta.Y / flightTicks - 4.4f);
            State = InquisitorState.AgilityWallKickFlight;
            StateTimer = 0f;
            NPC.netUpdate = true;

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.DoubleJump with { Pitch = 0.35f, Volume = 1.0f }, NPC.Center);
        }
    }

    private void RunAgilityWallKickFlight(Player target)
    {
        NPC.velocity.Y += 0.28f;
        NPC.spriteDirection = NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
        NPC.rotation += 0.18f * NPC.direction;

        if (StateTimer is 8f or 15f or 22f)
            FireQuickCrossbowBurst(target, boltCount: 1, baseSpeedPerUpdate: 11.8f, spreadRad: 0f, applyRecoilKick: false);

        if (StateTimer >= 32f)
        {
            _slideDir = target.Center.X >= NPC.Center.X ? 1f : -1f;
            NPC.velocity = new Vector2(_slideDir * 16.5f, 0f);
            NPC.rotation = _slideDir * -0.28f;
            State = InquisitorState.AgilityLandingSlide;
            StateTimer = 0f;
            NPC.netUpdate = true;

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Run with { Pitch = -0.2f, Volume = 0.85f }, NPC.Center);
        }
    }

    private void RunAgilityLandingSlide(Player target)
    {
        NPC.velocity.X *= 0.955f;
        NPC.velocity.Y = 0f;
        NPC.spriteDirection = NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
        NPC.rotation = _slideDir * -0.26f;

        if (!Main.dedServ && Main.rand.NextBool(2))
        {
            Dust d = Dust.NewDustPerfect(NPC.Bottom, DustID.DungeonSpirit, new Vector2(-_slideDir * 3.5f, -1.2f), Alpha: 90, Scale: 1.0f);
            d.noGravity = true;
        }

        if (StateTimer is 6f or 16f or 26f)
        {
            int boltsPerVolley = HasSkill(PunisherSkillTier.Anathema) ? 3 : 2;
            FireQuickCrossbowBurst(target, boltCount: boltsPerVolley, baseSpeedPerUpdate: 11.5f, spreadRad: 0.085f, applyRecoilKick: false);
        }

        if (StateTimer >= 38f)
        {
            NPC.rotation = 0f;
            _agilityCooldown = 180;
            State = InquisitorState.Reposition;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    private void FireQuickCrossbowBurst(Player target, int boltCount, float baseSpeedPerUpdate, float spreadRad, bool applyRecoilKick)
    {
        _quickShotFlashTicks = 6;
        Vector2 muzzle = GetCrossbowMuzzleWorldPos();
        Vector2 lead = target.Center + target.velocity * 6f;
        Vector2 dir = (lead - muzzle).SafeNormalize(new Vector2(NPC.direction, 0f));
        float shotAngle = dir.ToRotation();

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.22f, Volume = 0.95f }, muzzle);
            SoundEngine.PlaySound(SoundID.Item72 with { Pitch = 0.35f, Volume = 0.65f }, muzzle);
        }

        if (applyRecoilKick)
            NPC.velocity -= dir * 3.8f;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        // Эффект выстрела: shockwave + мини-взрыв на дуле + веер партиклов назад за спину
        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            muzzle,
            Vector2.Zero,
            ModContent.ProjectileType<AzureInquisitorShotVfxProjectile>(),
            0,
            0f,
            Main.myPlayer,
            ai0: 0f,
            ai1: shotAngle
        );

        int boltDmg = Math.Max(22, (int)(NPC.damage * 0.56f));
        for (int i = 0; i < boltCount; i++)
        {
            float offset = (i - (boltCount - 1) * 0.5f) * spreadRad;
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                muzzle,
                dir.RotatedBy(offset) * baseSpeedPerUpdate,
                ModContent.ProjectileType<AzureInquisitorBoltProjectile>(),
                boltDmg,
                3f,
                Main.myPlayer,
                ai0: TargetCorruptionRatio
            );
        }
    }

    private void RunReposition(Player target)
    {
        NPC.rotation = 0f;
        float side = NPC.Center.X >= target.Center.X ? 1f : -1f;
        Vector2 desired = target.Center + new Vector2(side * 420f, -85f);
        Vector2 toGoal = desired - NPC.Center;
        NPC.velocity = Vector2.Lerp(NPC.velocity, toGoal.SafeNormalize(Vector2.Zero) * Math.Min(8.2f, toGoal.Length() * 0.08f), 0.10f);
        NPC.spriteDirection = NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;

        if (StateTimer >= 72f)
        {
            CycleCount++;
            State = ((int)CycleCount % 3 == 0) ? InquisitorState.ThrowPhial : InquisitorState.CrossbowAim;
            StateTimer = 0f;
            Vector2 muzzle = GetCrossbowMuzzleWorldPos();
            AimAngle = (target.Center - muzzle).ToRotation();
            NPC.netUpdate = true;
        }
    }

    private void RunCrossbowAim(Player target)
    {
        NPC.velocity *= 0.84f;
        NPC.spriteDirection = NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
        Vector2 muzzle = GetCrossbowMuzzleWorldPos();

        if (StateTimer <= 28f)
        {
            Vector2 lead = target.Center + target.velocity * 7f;
            AimAngle = (lead - muzzle).ToRotation();
        }

        int shots = HasSkill(PunisherSkillTier.Apostate) ? 2 : 1;
        bool fireFirst = StateTimer == 40f;
        bool fireSecond = shots >= 2 && StateTimer == 52f;

        if (fireFirst || fireSecond)
        {
            Vector2 dir = AimAngle.ToRotationVector2();
            NPC.velocity -= dir * 4.2f; // Визуальная отдача мощного арбалета

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.35f, Volume = 1.0f }, muzzle);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.40f, Volume = 0.65f }, muzzle);
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                // Стрела летит с extraUpdates = 2 -> реальная скорость ~35..41 px/тик!
                float speedPerUpdate = HasSkill(PunisherSkillTier.Anathema) ? 13.6f : 11.6f;
                int boltDmg = Math.Max(28, (int)(NPC.damage * 0.72f));

                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    muzzle,
                    dir * speedPerUpdate,
                    ModContent.ProjectileType<AzureInquisitorBoltProjectile>(),
                    boltDmg,
                    4f,
                    Main.myPlayer,
                    ai0: TargetCorruptionRatio
                );

                // Shockwave + мини-взрыв на дуле + мощный выброс партиклов назад за спину
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    muzzle,
                    Vector2.Zero,
                    ModContent.ProjectileType<AzureInquisitorShotVfxProjectile>(),
                    0,
                    0f,
                    Main.myPlayer,
                    ai0: 0f,
                    ai1: AimAngle
                );
            }
        }

        if (StateTimer >= (shots >= 2 ? 64f : 50f))
        {
            State = InquisitorState.Reposition;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    private void RunThrowPhial(Player target)
    {
        NPC.velocity *= 0.85f;
        NPC.spriteDirection = NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;

        if (StateTimer == 22f)
        {
            Vector2 muzzle = GetCrossbowMuzzleWorldPos();
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 predict = target.Center + target.velocity * 18f;
                Vector2 toTarget = predict - muzzle;
                Vector2 throwVel = new(Math.Clamp(toTarget.X / 30f, -14f, 14f), Math.Clamp(toTarget.Y / 30f - 5.2f, -13f, 6f));

                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    muzzle,
                    throwVel,
                    ModContent.ProjectileType<AzureAlchemicalPhialProjectile>(),
                    Math.Max(14, NPC.damage / 4),
                    1f,
                    Main.myPlayer,
                    ai0: TargetCorruptionRatio
                );
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item106 with { Pitch = 0.15f, Volume = 0.9f }, muzzle);
        }

        if (StateTimer >= 44f)
        {
            State = InquisitorState.Reposition;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        base.SendExtraAI(writer);
        writer.Write(_damageSinceAgility);
        writer.Write(_agilityCooldown);
        writer.WriteVector2(_wallTargetWorld);
        writer.Write(_slideDir);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        base.ReceiveExtraAI(reader);
        _damageSinceAgility = reader.ReadInt32();
        _agilityCooldown = reader.ReadInt32();
        _wallTargetWorld = reader.ReadVector2();
        _slideDir = reader.ReadSingle();
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (_wallKickBurstTicks > 0)
            EffectDrawing.DrawWallKickBurst(spriteBatch, _wallKickOrigin, _wallKickBurstTicks / 20f);

        // Телеграф строго из дула арбалета!
        if (State == InquisitorState.CrossbowAim && StateTimer < 40f)
            EffectDrawing.DrawPunisherLungeTelegraph(spriteBatch, GetCrossbowMuzzleWorldPos(), AimAngle, 740f, Math.Clamp(StateTimer / 40f, 0f, 1f));

        Color tint = Color.Lerp(drawColor, Color.White, IsInAgilitySequence ? 0.45f : 0.22f);
        DrawPunisherSprite(
            spriteBatch, screenPos, tint,
            drawAfterimages: IsInAgilitySequence || PhaseVisualAlpha > 0.2f,
            afterimageOpacity: IsInAgilitySequence ? 0.50f : 0.35f
        );
        return false;
    }
}
