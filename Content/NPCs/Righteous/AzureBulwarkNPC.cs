#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.NPCs.Righteous;

public sealed class AzureBulwarkNPC : AzurePunisherNpcBase, IBulwarkKitHost
{
    public override string Texture => $"Terraria/Images/NPC_{NPCID.Paladin}";
    public override float SpawnWeight => 0.90f;
    public override AlignmentPhase MinCorruptionToAppear => AlignmentPhase.Apostate;

    public BulwarkKitModule BulwarkKit { get; } = new();
    public bool IsBulwarkKitEnabled => NPC.active && !NPC.dontTakeDamage;
    public PunisherSkillTier HostSkillTier => UnlockedSkillTier;

    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.Paladin];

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

        BulwarkKit.UpdateAI(NPC, target, UnlockedSkillTier, TargetCorruptionRatio, IsPhasing, baseAdvanceSpeed: 3.3f);
        ClampInsideAzureArena();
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

        Texture2D tex = TextureAssets.Npc[Type].Value;
        Vector2 origin = NPC.frame.Size() * 0.5f;
        SpriteEffects fx = NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        Color tint = Color.Lerp(drawColor, new Color(135, 224, 255), 0.35f + 0.35f * BulwarkKit.MagnetPulseFlash);
        spriteBatch.Draw(tex, NPC.Center - screenPos, NPC.frame, tint, NPC.rotation, origin, NPC.scale * 1.12f, fx, 0f);
        return false;
    }
}
