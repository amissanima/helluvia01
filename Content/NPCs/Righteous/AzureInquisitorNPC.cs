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

    public override string Texture => $"Terraria/Images/NPC_{NPCID.SkeletonSniper}";
    public override float SpawnWeight => 0.90f;
    public override AlignmentPhase MinCorruptionToAppear => AlignmentPhase.Apostate;

    private InquisitorState State
    {
        get => (InquisitorState)(int)NPC.ai[0];
        set => NPC.ai[0] = (int)value;
    }

    private ref float StateTimer => ref NPC.ai[1];
    private ref float CycleCount => ref NPC.ai[2];
    private ref float AimAngle => ref NPC.ai[3];

    // Невероятная ловкость (Heretic+): срабатывает при потере >30% HP
    private int _damageSinceAgility;
    private int _agilityCooldown;
    private Vector2 _wallTargetWorld;
    private float _slideDir;
    private int _wallKickBurstTicks;
    private Vector2 _wallKickOrigin;

    private bool IsInAgilitySequence =>
        State is InquisitorState.AgilityWallLeap or InquisitorState.AgilityWallKickFlight or InquisitorState.AgilityLandingSlide;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.SkeletonSniper];
        NPCID.Sets.TrailCacheLength[Type] = 7;
        NPCID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        NPC.width = 32;
        NPC.height = 50;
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

        // Триггер невероятной ловкости при потере >30% HP (с Heretic+)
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

        // Выбираем ближайшую стенку арены (левую или правую)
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
            // Отталкивается от стенки и летит к центру арены!
            _wallKickOrigin = NPC.Center;
            _wallKickBurstTicks = 20;

            Vector2 arenaCenter = AzureAmbushSystem.IsArenaLocked && !AzureAmbushSystem.ArenaWorldRect.IsEmpty
                ? AzureAmbushSystem.ArenaWorldRect.Center.ToVector2()
                : target.Center;

            Vector2 flightTarget = new(arenaCenter.X, arenaCenter.Y - 120f);
            Vector2 delta = flightTarget - NPC.Center;
            const float flightTicks = 32f;

            // Баллистическая дуга к центру арены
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

        // Быстрый залп в полёте прямо в игрока (3 выстрела)
        if (StateTimer is 8f or 15f or 22f)
            FireQuickCrossbowBurst(target, boltCount: 1, speed: 21f, spreadRad: 0f);

        if (StateTimer >= 32f)
        {
            // Приземление -> скольжение вперёд с 3 быстрыми залпами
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

        // 3 быстрых залпа во время скольжения
        if (StateTimer is 6f or 16f or 26f)
        {
            int boltsPerVolley = HasSkill(PunisherSkillTier.Anathema) ? 3 : 2;
            FireQuickCrossbowBurst(target, boltCount: boltsPerVolley, speed: 20.5f, spreadRad: 0.085f);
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

    private void FireQuickCrossbowBurst(Player target, int boltCount, float speed, float spreadRad)
    {
        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.15f, Volume = 0.90f }, NPC.Center);

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 lead = target.Center + target.velocity * 7f;
        Vector2 dir = (lead - NPC.Center).SafeNormalize(new Vector2(NPC.direction, 0f));
        int boltDmg = Math.Max(22, (int)(NPC.damage * 0.56f));

        for (int i = 0; i < boltCount; i++)
        {
            float offset = (i - (boltCount - 1) * 0.5f) * spreadRad;
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center,
                dir.RotatedBy(offset) * speed,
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
            AimAngle = (target.Center - NPC.Center).ToRotation();
            NPC.netUpdate = true;
        }
    }

    private void RunCrossbowAim(Player target)
    {
        NPC.velocity *= 0.84f;
        NPC.spriteDirection = NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;

        if (StateTimer <= 28f)
        {
            Vector2 lead = target.Center + target.velocity * 9f;
            AimAngle = (lead - NPC.Center).ToRotation();
        }

        int shots = HasSkill(PunisherSkillTier.Apostate) ? 2 : 1;
        bool fireFirst = StateTimer == 40f;
        bool fireSecond = shots >= 2 && StateTimer == 52f;

        if ((fireFirst || fireSecond) && Main.netMode != NetmodeID.MultiplayerClient)
        {
            float boltSpeed = HasSkill(PunisherSkillTier.Anathema) ? 24f : 19.5f;
            int boltDmg = Math.Max(28, (int)(NPC.damage * 0.72f));
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center,
                AimAngle.ToRotationVector2() * boltSpeed,
                ModContent.ProjectileType<AzureInquisitorBoltProjectile>(),
                boltDmg,
                4f,
                Main.myPlayer,
                ai0: TargetCorruptionRatio
            );
        }

        if ((fireFirst || fireSecond) && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.35f, Volume = 1.0f }, NPC.Center);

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
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 predict = target.Center + target.velocity * 18f;
                Vector2 toTarget = predict - NPC.Center;
                Vector2 throwVel = new(Math.Clamp(toTarget.X / 30f, -14f, 14f), Math.Clamp(toTarget.Y / 30f - 5.2f, -13f, 6f));

                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    NPC.Center,
                    throwVel,
                    ModContent.ProjectileType<AzureAlchemicalPhialProjectile>(),
                    Math.Max(14, NPC.damage / 4),
                    1f,
                    Main.myPlayer,
                    ai0: TargetCorruptionRatio
                );
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item106 with { Pitch = 0.15f, Volume = 0.9f }, NPC.Center);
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

        if (State == InquisitorState.CrossbowAim && StateTimer < 40f)
            EffectDrawing.DrawPunisherLungeTelegraph(spriteBatch, NPC.Center, AimAngle, 680f, Math.Clamp(StateTimer / 40f, 0f, 1f));

        Texture2D tex = TextureAssets.Npc[Type].Value;
        Vector2 origin = NPC.frame.Size() * 0.5f;
        SpriteEffects fx = NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        if (IsInAgilitySequence)
        {
            for (int i = 0; i < NPC.oldPos.Length; i++)
            {
                float k = (1f - i / (float)NPC.oldPos.Length) * 0.50f;
                Vector2 oldCenter = NPC.oldPos[i] + NPC.Size * 0.5f - screenPos;
                spriteBatch.Draw(tex, oldCenter, NPC.frame, new Color(115, 226, 255) * k, NPC.rotation, origin, NPC.scale, fx, 0f);
            }
        }

        Color tint = Color.Lerp(drawColor, new Color(170, 232, 255), IsInAgilitySequence ? 0.65f : 0.35f);
        spriteBatch.Draw(tex, NPC.Center - screenPos, NPC.frame, tint, NPC.rotation, origin, NPC.scale, fx, 0f);
        return false;
    }
}
