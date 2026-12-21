#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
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

    /// <summary>Базовый масштаб отрисовки 12-кадрового спрайта.</summary>
    protected virtual float BaseSpriteScale => 1.0f;

    public AzurePunisherAnimator Animator { get; } = new();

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

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = AzurePunisherAnimator.TotalFrames;
    }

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

    /// <summary>Переопределяется в конкретном карателе для привязки 12 кадров к его состояниям ИИ.</summary>
    protected virtual void UpdateAnimation()
    {
        Animator.PlayLocomotion(NPC.velocity);
    }

    public sealed override void FindFrame(int frameHeight)
    {
        Animator.TickTimers();
        UpdateAnimation();
        Animator.ApplyToVanillaFrame(NPC, frameHeight);
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (NPC.life > 0)
            Animator.TriggerHurt(9);
        else
            Animator.TriggerStagger(30);
    }

    /// <summary>
    /// Единая отрисовка 12-кадрового спрайта карателя.
    /// Спрайты смотрят ВПРАВО по умолчанию, поэтому отражаем при spriteDirection == -1.
    /// </summary>
    protected void DrawPunisherSprite(
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color tint,
        float alpha = 1f,
        float scaleOverride = -1f,
        bool drawAfterimages = false,
        Color? afterimageColor = null,
        float afterimageOpacity = 0.45f)
    {
        Texture2D tex = TextureAssets.Npc[Type].Value;
        Rectangle src = AzurePunisherAnimator.GetSourceRect(tex, Animator.CurrentFrame);
        Vector2 origin = src.Size() * 0.5f;
        SpriteEffects fx = NPC.spriteDirection < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        float scale = (scaleOverride > 0f ? scaleOverride : BaseSpriteScale) * NPC.scale;

        if (drawAfterimages && NPC.oldPos.Length > 0)
        {
            Color trailBase = afterimageColor ?? new Color(115, 226, 255);
            for (int i = 0; i < NPC.oldPos.Length; i++)
            {
                if (NPC.oldPos[i] == Vector2.Zero)
                    continue;

                float k = (1f - i / (float)NPC.oldPos.Length) * afterimageOpacity;
                Vector2 oldCenter = NPC.oldPos[i] + NPC.Size * 0.5f - screenPos;
                spriteBatch.Draw(tex, oldCenter, src, trailBase * k, NPC.rotation, origin, scale, fx, 0f);
            }
        }

        spriteBatch.Draw(tex, NPC.Center - screenPos, src, tint * alpha, NPC.rotation, origin, scale, fx, 0f);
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
