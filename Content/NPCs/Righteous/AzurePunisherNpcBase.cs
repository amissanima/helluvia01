#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Buffs.Righteous;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.NPCs.Righteous;

public enum PunisherSkillTier : byte
{
    Base = 0,       // < 40% Корапта
    Heretic = 1,    // 40% .. 69%
    Apostate = 2,   // 70% .. 94%
    Anathema = 3    // 95% .. 100%
}

public abstract class AzurePunisherNpcBase : ModNPC, IAzurePunisherNPC
{
    public virtual float SpawnWeight => 1f;
    public virtual AlignmentPhase MinCorruptionToAppear => AlignmentPhase.Apostate;
    public virtual bool CanBeResurrected => true;

    public float TargetCorruptionRatio { get; protected set; } = 0.70f;
    public bool IsPhasing { get; private set; }
    public float PhaseVisualAlpha { get; private set; }
    public int BenedictionTicks { get; private set; }
    public bool HasPriestBenediction => BenedictionTicks > 0;

    public PunisherSkillTier UnlockedSkillTier => TargetCorruptionRatio switch
    {
        >= 0.94f => PunisherSkillTier.Anathema,
        >= 0.69f => PunisherSkillTier.Apostate,
        >= 0.39f => PunisherSkillTier.Heretic,
        _ => PunisherSkillTier.Base
    };

    protected bool HasSkill(PunisherSkillTier tier) => UnlockedSkillTier >= tier;

    private int _phaseHoldTicks;

    public virtual void OnSpawnedFromAzurePortal(Player target, float corruptionRatio)
    {
        TargetCorruptionRatio = Math.Clamp(corruptionRatio, 0f, 1f);
        ApplyProgressionScaling(TargetCorruptionRatio);
        NPC.netUpdate = true;
    }

    protected virtual void ApplyProgressionScaling(float corruptionRatio)
    {
        float lifeScale = 1f;
        float dmgScale = 1f;

        if (NPC.downedMoonlord)
        {
            lifeScale = 9.5f;
            dmgScale = 2.6f;
        }
        else if (NPC.downedPlantBoss)
        {
            lifeScale = 4.6f;
            dmgScale = 1.95f;
        }
        else if (NPC.downedMechBossAny)
        {
            lifeScale = 2.8f;
            dmgScale = 1.55f;
        }
        else if (Main.hardMode)
        {
            lifeScale = 1.9f;
            dmgScale = 1.30f;
        }

        lifeScale *= MathHelper.Lerp(1f, 1.25f, corruptionRatio);

        NPC.lifeMax = Math.Max(120, (int)MathF.Round(NPC.lifeMax * lifeScale));
        NPC.life = NPC.lifeMax;
        NPC.damage = Math.Max(15, (int)MathF.Round(NPC.damage * dmgScale));
    }

    public void ApplyPriestBenediction(int durationTicks)
    {
        BenedictionTicks = Math.Max(BenedictionTicks, durationTicks);
    }

    public void ReceivePriestHeal(int amount)
    {
        if (amount <= 0 || !NPC.active || NPC.life <= 0)
            return;

        int actual = Math.Min(amount, NPC.lifeMax - NPC.life);
        if (actual <= 0)
            return;

        NPC.life += actual;
        NPC.HealEffect(actual, broadcast: true);
        NPC.netUpdate = true;
    }

    protected void TickBenediction()
    {
        if (BenedictionTicks <= 0)
            return;

        BenedictionTicks--;

        if (Main.netMode != NetmodeID.MultiplayerClient && BenedictionTicks % 30 == 0 && NPC.life < NPC.lifeMax)
        {
            int tickHeal = Math.Max(4, (int)MathF.Round(NPC.lifeMax * 0.012f));
            NPC.life = Math.Min(NPC.lifeMax, NPC.life + tickHeal);
        }
    }

    protected void UpdatePhasing(Player target, bool forcePhase)
    {
        TickBenediction();

        bool blockedLine = !Collision.CanHitLine(
            NPC.position, NPC.width, NPC.height,
            target.position, target.width, target.height
        );
        bool insideTiles = Collision.SolidCollision(NPC.position, NPC.width, NPC.height);

        if (forcePhase || blockedLine || insideTiles)
            _phaseHoldTicks = Math.Max(_phaseHoldTicks, forcePhase ? 12 : 24);
        else if (_phaseHoldTicks > 0)
            _phaseHoldTicks--;

        IsPhasing = _phaseHoldTicks > 0;
        NPC.noTileCollide = IsPhasing;
        PhaseVisualAlpha = MathHelper.Lerp(PhaseVisualAlpha, IsPhasing ? 1f : 0f, 0.16f);

        if (IsPhasing && !Main.dedServ && Main.rand.NextBool(3))
        {
            Dust d = Dust.NewDustPerfect(
                NPC.Center + Main.rand.NextVector2Circular(NPC.width * 0.6f, NPC.height * 0.5f),
                DustID.DungeonSpirit,
                -NPC.velocity * 0.25f,
                Alpha: 100,
                Scale: 1.05f
            );
            d.noGravity = true;
        }
    }

    protected void ClampInsideAzureArena()
    {
        if (!AzureAmbushSystem.IsArenaLocked || AzureAmbushSystem.ArenaWorldRect.IsEmpty)
            return;

        Rectangle r = AzureAmbushSystem.ArenaWorldRect;
        int pad = AzureAmbushConfig.ArenaPaddingPx + 8;

        float minX = r.Left + pad;
        float maxX = r.Right - pad - NPC.width;
        float minY = r.Top + pad;
        float maxY = r.Bottom - pad - NPC.height;

        Vector2 p = NPC.position;
        if (p.X < minX) { p.X = minX; if (NPC.velocity.X < 0f) NPC.velocity.X *= -0.4f; }
        else if (p.X > maxX) { p.X = maxX; if (NPC.velocity.X > 0f) NPC.velocity.X *= -0.4f; }

        if (p.Y < minY) { p.Y = minY; if (NPC.velocity.Y < 0f) NPC.velocity.Y *= -0.4f; }
        else if (p.Y > maxY) { p.Y = maxY; if (NPC.velocity.Y > 0f) NPC.velocity.Y *= -0.4f; }

        NPC.position = p;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (HasPriestBenediction)
            modifiers.FinalDamage *= 0.62f;
    }

    public override void ModifyHitPlayer(Player target, ref Player.HurtModifiers modifiers)
    {
        if (HasPriestBenediction)
            modifiers.FinalDamage *= 1.35f;
    }

    public override void OnKill()
    {
        if (CanBeResurrected && AzureAmbushSystem.IsActive)
            AzureAmbushSystem.RecordFallenPunisher(Type, NPC.Center, TargetCorruptionRatio);
    }

    public static void ApplyRighteousDebuffs(Player target, float corruptionRatio, int baseBrandTicks, int baseShackleTicks = 0)
    {
        float durMult = MathHelper.Lerp(1.0f, 1.65f, Math.Clamp(corruptionRatio, 0f, 1f));

        if (baseBrandTicks > 0)
            target.AddBuff(ModContent.BuffType<SanctumBrandDebuff>(), (int)MathF.Round(baseBrandTicks * durMult));

        if (baseShackleTicks > 0)
            target.AddBuff(ModContent.BuffType<PenitentShackleDebuff>(), (int)MathF.Round(baseShackleTicks * durMult));
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(TargetCorruptionRatio);
        writer.Write(IsPhasing);
        writer.Write(BenedictionTicks);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        TargetCorruptionRatio = reader.ReadSingle();
        IsPhasing = reader.ReadBoolean();
        BenedictionTicks = reader.ReadInt32();
        NPC.noTileCollide = IsPhasing;
    }
}
