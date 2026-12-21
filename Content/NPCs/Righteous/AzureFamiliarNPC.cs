#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Righteous;

public sealed class AzureFamiliarNPC : AzurePunisherNpcBase, IBulwarkKitHost
{
    public override string Texture => "helluvia01/Content/Assets/NPCs/Righteous/Wisp";
    public override float SpawnWeight => 1.1f;
    public override AlignmentPhase MinCorruptionToAppear => AlignmentPhase.Apostate;
    public override bool CanBeResurrected => false;
    protected override float BaseSpriteScale => 0.36f; // Мелкий юркий фамильяр меньше игрока

    public bool HasGodGivenCourage { get; private set; }

    public BulwarkKitModule BulwarkKit { get; } = new();
    public bool IsBulwarkKitEnabled => HasGodGivenCourage && NPC.active && !NPC.dontTakeDamage;
    public PunisherSkillTier HostSkillTier => UnlockedSkillTier;

    private ref float DashCooldown => ref NPC.ai[0];
    private int _slashCooldown;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        NPCID.Sets.TrailCacheLength[Type] = 5;
        NPCID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        NPC.width = 20;
        NPC.height = 28;
        NPC.damage = 18;
        NPC.defense = 6;
        NPC.lifeMax = 165;
        NPC.knockBackResist = 0.75f;
        NPC.noGravity = true;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath6;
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

        if (!HasGodGivenCourage && HasSkill(PunisherSkillTier.Apostate) &&
            AzureAmbushSystem.HasBulwarkDiedInAmbush && !AzureAmbushSystem.IsAnyBulwarkAlive())
        {
            AwakenGodGivenCourage();
        }

        bool forcePhase = HasGodGivenCourage && BulwarkKit.RequiresForcePhase;
        UpdatePhasing(target, forcePhase);

        if (HasGodGivenCourage)
        {
            Lighting.AddLight(NPC.Center, 0.50f, 0.85f, 1.0f);
            BulwarkKit.UpdateAI(NPC, target, UnlockedSkillTier, TargetCorruptionRatio, IsPhasing, baseAdvanceSpeed: 5.4f, attackScale: 0.62f);
            ClampInsideAzureArena();
            return;
        }

        Vector2 toTarget = target.Center - NPC.Center;
        Vector2 dir = toTarget.SafeNormalize(Vector2.UnitX);
        NPC.velocity = Vector2.Lerp(NPC.velocity, dir * 6.8f, 0.09f);
        NPC.spriteDirection = NPC.direction = dir.X >= 0f ? 1 : -1;

        if (DashCooldown > 0f) DashCooldown--;
        if (_slashCooldown > 0) _slashCooldown--;

        float distSq = toTarget.LengthSquared();

        if (_slashCooldown <= 0 && distSq < 88f * 88f)
        {
            Animator.TriggerOneShotAttack(22);
            _slashCooldown = 36;
        }

        if (HasSkill(PunisherSkillTier.Anathema) && DashCooldown <= 0f && distSq < 170f * 170f)
        {
            NPC.velocity = dir * 11.5f;
            Animator.TriggerOneShotAttack(20);
            DashCooldown = 110f;
        }

        ClampInsideAzureArena();
    }

    protected override void UpdateAnimation()
    {
        if (HasGodGivenCourage)
        {
            BulwarkKit.UpdateAnimator(Animator, NPC);
            return;
        }

        Animator.PlayLocomotion(NPC.velocity, moveThreshold: 2.5f, dashThreshold: 8.5f, animSpeed: 0.18f);
    }

    private void AwakenGodGivenCourage()
    {
        HasGodGivenCourage = true;
        NPC.netUpdate = true;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.55f, Volume = 0.90f }, NPC.Center);
            CombatText.NewText(NPC.Hitbox, new Color(255, 226, 148), "GOD-GIVEN COURAGE!", dramatic: true);
        }
    }

    public override void ModifyHitByProjectile(Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        base.ModifyHitByProjectile(projectile, ref modifiers);
        if (HasGodGivenCourage)
            BulwarkKit.ModifyProjectileHit(ref modifiers);
    }

    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        if (!HasGodGivenCourage)
            return;

        BulwarkKit.OnProjectileAbsorbed(NPC, UnlockedSkillTier, TargetCorruptionRatio);
        BulwarkKit.OnHostDamaged(NPC, damageDone);
    }

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
    {
        if (HasGodGivenCourage)
            BulwarkKit.OnHostDamaged(NPC, damageDone);
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
    {
        Animator.TriggerOneShotAttack(18);
        if (HasGodGivenCourage)
            ApplyRighteousDebuffs(target, TargetCorruptionRatio, baseBrandTicks: 150, baseShackleTicks: 120);
        else if (HasSkill(PunisherSkillTier.Anathema))
            ApplyRighteousDebuffs(target, TargetCorruptionRatio, baseBrandTicks: 90);
    }

    public override void OnKill()
    {
        if (HasGodGivenCourage)
            BulwarkKit.BreakGuardianRoar(NPC);

        base.OnKill();
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        base.SendExtraAI(writer);
        writer.Write(HasGodGivenCourage);
        BulwarkKit.WriteExtraAI(writer);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        base.ReceiveExtraAI(reader);
        HasGodGivenCourage = reader.ReadBoolean();
        BulwarkKit.ReadExtraAI(reader);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (HasGodGivenCourage)
        {
            BulwarkKit.DrawVisuals(spriteBatch, NPC, UnlockedSkillTier);
            EffectDrawing.DrawGodGivenCourageAura(spriteBatch, NPC.Center);
        }

        Color tint = HasGodGivenCourage
            ? Color.Lerp(drawColor, new Color(255, 238, 175), 0.42f)
            : Color.Lerp(drawColor, Color.White, 0.25f);

        DrawPunisherSprite(
            spriteBatch, screenPos, tint, alpha: 0.96f,
            drawAfterimages: HasGodGivenCourage || PhaseVisualAlpha > 0.2f || Animator.IsPlayingOneShotAttack,
            afterimageColor: HasGodGivenCourage ? new Color(255, 226, 148) : new Color(115, 226, 255),
            afterimageOpacity: 0.38f
        );
        return false;
    }
}
