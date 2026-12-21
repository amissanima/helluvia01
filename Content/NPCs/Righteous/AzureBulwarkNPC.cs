#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.NPCs.Righteous;

public sealed class AzureBulwarkNPC : AzurePunisherNpcBase, IBulwarkKitHost
{
    public override string Texture => "helluvia01/Content/Assets/NPCs/Righteous/Warden";
    public override float SpawnWeight => 0.90f;
    public override AlignmentPhase MinCorruptionToAppear => AlignmentPhase.Apostate;
    protected override float BaseSpriteScale => 1.24f; // Крупный бронированный гигант — масштаб без уменьшения

    public BulwarkKitModule BulwarkKit { get; } = new();
    public bool IsBulwarkKitEnabled => NPC.active && !NPC.dontTakeDamage;
    public PunisherSkillTier HostSkillTier => UnlockedSkillTier;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        NPCID.Sets.TrailCacheLength[Type] = 6;
        NPCID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        NPC.width = 48;
        NPC.height = 64;
        NPC.damage = 38;
        NPC.defense = 46;
        NPC.lifeMax = 1450;
        NPC.knockBackResist = 0.02f;
        NPC.noGravity = true;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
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

        UpdatePhasing(target, forcePhase: BulwarkKit.RequiresForcePhase);
        Lighting.AddLight(NPC.Center, 0.30f, 0.72f, 1.0f);

        BulwarkKit.UpdateAI(NPC, target, UnlockedSkillTier, TargetCorruptionRatio, IsPhasing, baseAdvanceSpeed: 3.3f, attackScale: 1.0f);
        ClampInsideAzureArena();
    }

    protected override void UpdateAnimation()
    {
        BulwarkKit.UpdateAnimator(Animator, NPC);
    }

    public override void ModifyHitByProjectile(Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        base.ModifyHitByProjectile(projectile, ref modifiers);
        BulwarkKit.ModifyProjectileHit(ref modifiers);
    }

    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        BulwarkKit.OnProjectileAbsorbed(NPC, UnlockedSkillTier, TargetCorruptionRatio);
        BulwarkKit.OnHostDamaged(NPC, damageDone);
    }

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
    {
        BulwarkKit.OnHostDamaged(NPC, damageDone);
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
    {
        ApplyRighteousDebuffs(target, TargetCorruptionRatio, baseBrandTicks: 180, baseShackleTicks: 150);
    }

    public override void OnKill()
    {
        BulwarkKit.BreakGuardianRoar(NPC);
        AzureAmbushSystem.NotifyBulwarkDied();
        base.OnKill();
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        base.SendExtraAI(writer);
        BulwarkKit.WriteExtraAI(writer);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        base.ReceiveExtraAI(reader);
        BulwarkKit.ReadExtraAI(reader);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        BulwarkKit.DrawVisuals(spriteBatch, NPC, UnlockedSkillTier);

        Color tint = Color.Lerp(drawColor, Color.White, 0.22f + 0.35f * BulwarkKit.MagnetPulseFlash);
        DrawPunisherSprite(
            spriteBatch, screenPos, tint,
            drawAfterimages: BulwarkKit.State == BulwarkKitModule.KitState.Charging || PhaseVisualAlpha > 0.2f,
            afterimageOpacity: 0.42f
        );
        return false;
    }
}
