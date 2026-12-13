#nullable enable
using System;
using System.IO;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Town;

/// <summary>
/// Vanilla town AI creates this once instead of a ShadowBeamFriendly. Damage is applied
/// once by the server, with NPC-on-NPC strike hooks, not by an extra damaging projectile.
/// </summary>
public sealed class CovenantWitchRitual : ModProjectile
{
    private enum RitualKind : byte { Lightning = 1, Ray = 2, Polymorph = 3, Cancelled = 4 }
    private int _age;
    private int _targetType;
    private long _targetStamp, _casterStamp;
    private Vector2 _impact;
    private bool _resolved, _playedImpact;
    private int CasterIndex => (int)Projectile.ai[2] - 1;
    private int TargetIndex => (int)Projectile.ai[0] - 1;
    private RitualKind Kind => (RitualKind)(int)Projectile.ai[1];
    private bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.ShadowBeamFriendly;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = WitchOccultProfile.CastLifetime + 10;
        Projectile.netImportant = true;
        Projectile.npcProj = true;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void OnSpawn(IEntitySource source)
    {
        _impact = Projectile.Center;
        if (!Authority) return;
        NPC? caster = (source as EntitySource_Parent)?.Entity as NPC;
        // Defensive compatibility for a vanilla spawn source that doesn't expose Entity.
        if (caster?.ModNPC is not CovenantWitchNPC)
        {
            float best = 50f * 50f;
            caster = null;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC candidate = Main.npc[i];
                if (!candidate.active || candidate.ModNPC is not CovenantWitchNPC) continue;
                float d = Vector2.DistanceSquared(candidate.Center, Projectile.Center);
                if (d < best) { best = d; caster = candidate; }
            }
        }
        if (caster == null || !caster.active) { Cancel(); return; }
        Projectile.ai[2] = caster.whoAmI + 1;
        _casterStamp = caster.GetGlobalNPC<WitchTargetStamp>().Stamp;
        NPC? target = PickTarget(caster, Projectile.velocity);
        if (target == null) { Cancel(); return; }
        Projectile.ai[0] = target.whoAmI + 1;
        Projectile.ai[1] = Main.rand.NextBool() ? (float)RitualKind.Lightning : (float)RitualKind.Ray;
        _targetType = target.type;
        _targetStamp = target.GetGlobalNPC<WitchTargetStamp>().Stamp;
        _impact = target.Center;
        Projectile.netUpdate = true;
    }

    private static bool ValidEnemy(NPC enemy) => enemy.active && enemy.life > 0 && !enemy.friendly &&
        !enemy.townNPC && enemy.damage > 0 && !enemy.dontTakeDamage && !enemy.immortal && enemy.CanBeChasedBy();

    private static bool InRange(NPC caster, NPC enemy, float range) =>
        Vector2.DistanceSquared(caster.Center, enemy.Center) < range * range &&
        (enemy.noTileCollide || Collision.CanHit(caster.Center, 0, 0, enemy.Center, 0, 0));

    private static NPC? PickTarget(NPC caster, Vector2 velocity)
    {
        Vector2 aim = velocity.SafeNormalize(new Vector2(caster.spriteDirection == 0 ? 1 : caster.spriteDirection, 0));
        NPC? result = null;
        float best = float.MaxValue;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC enemy = Main.npc[i];
            if (!ValidEnemy(enemy) || !InRange(caster, enemy, WitchOccultProfile.TargetRange)) continue;
            Vector2 delta = enemy.Center - caster.Center;
            float alignment = Vector2.Dot(delta.SafeNormalize(aim), aim);
            // Follows the direction already chosen by vanilla town attack AI.
            if (alignment < 0.35f) continue;
            float score = delta.Length() + (1f - alignment) * 420f;
            if (score < best) { result = enemy; best = score; }
        }
        return result;
    }

    private static NPC? GetNpc(int index) => index >= 0 && index < Main.maxNPCs && Main.npc[index].active
        ? Main.npc[index] : null;

    private void Cancel()
    {
        Projectile.ai[1] = (float)RitualKind.Cancelled;
        _resolved = true;
        Projectile.netUpdate = true;
    }

    public override void AI()
    {
        if (Kind == RitualKind.Cancelled) { Projectile.Kill(); return; }
        _age++;
        NPC? target = GetNpc(TargetIndex);
        if (!_resolved && target != null)
        {
            if (!Authority || (target.type == _targetType && target.GetGlobalNPC<WitchTargetStamp>().Stamp == _targetStamp))
                _impact = target.Center;
        }
        if (Authority && !_resolved && _age >= WitchOccultProfile.CastWindup) Resolve();
        if (!Main.dedServ && Kind != RitualKind.Cancelled && TargetIndex >= 0 &&
            GetNpc(CasterIndex)?.ModNPC is CovenantWitchNPC witch)
            witch.ShowRitualPose(_age, _resolved, _impact.X);

        if (_resolved && !_playedImpact && !Main.dedServ && Kind != RitualKind.Cancelled)
        {
            _playedImpact = true;
            SoundEngine.PlaySound(Kind == RitualKind.Polymorph ? SoundID.Item8 : SoundID.Item122, _impact);
            for (int i = 0; i < 10; i++)
            {
                Dust dust = Dust.NewDustPerfect(_impact, DustID.GemRuby, Main.rand.NextVector2Circular(2.4f, 2.4f),
                    80, WitchOccultProfile.Rose, 0.8f);
                dust.noGravity = true;
            }
        }
        if (_age >= WitchOccultProfile.CastLifetime) Projectile.Kill();
    }

    // Conservative allow-list, rather than insta-killing boss limbs, event objectives,
    // modded multipart encounters or progression-sensitive scripted enemies.
    private static bool CanPolymorph(NPC target) => !target.boss && target.realLife < 0 &&
        !target.SpawnedFromStatue && target.lifeMax <= 3000 && target.type is
        NPCID.Zombie or NPCID.DemonEye or NPCID.BlueSlime or NPCID.CaveBat or NPCID.JungleBat or
        NPCID.Skeleton or NPCID.Harpy or NPCID.Hellbat or NPCID.IceBat or NPCID.ArmoredSkeleton or
        NPCID.PossessedArmor or NPCID.Wraith or NPCID.WanderingEye or NPCID.IceSlime or
        NPCID.JungleSlime or NPCID.Hornet;

    private void Resolve()
    {
        if (!Authority || _resolved) return;
        // Mark before invoking NPC hooks (reentrancy / repeat-packet guard).
        _resolved = true;
        NPC? caster = GetNpc(CasterIndex);
        NPC? target = GetNpc(TargetIndex);
        if (caster == null || caster.ModNPC is not CovenantWitchNPC ||
            caster.GetGlobalNPC<WitchTargetStamp>().Stamp != _casterStamp ||
            target == null || target.type != _targetType || target.GetGlobalNPC<WitchTargetStamp>().Stamp != _targetStamp ||
            !ValidEnemy(target) || !InRange(caster, target, WitchOccultProfile.TargetRange + 48f))
        { Cancel(); return; }
        _impact = target.Center;
        WitchOccultVisuals state = caster.GetGlobalNPC<WitchOccultVisuals>();
        bool tryMorph = CanPolymorph(target) && state.PolymorphCooldown == 0 &&
            Main.rand.NextFloat() < WitchOccultProfile.PolymorphChance;
        if (tryMorph)
        {
            Vector2 bottom = target.Bottom;
            // Normal engine death runs the original NPC's loot table, coin drops,
            // PreKill/OnKill and death events BEFORE the replacement is spawned.
            // Never call NPCLoot() manually; never transform the living target first.
            target.StrikeInstantKill();
            if (!target.active && target.life <= 0)
            {
                state.StartPolymorphCooldown();
                Projectile.ai[1] = (float)RitualKind.Polymorph;
                int critterType = Main.rand.NextBool() ? NPCID.Bunny : NPCID.Squirrel;
                int id = NPC.NewNPC(Projectile.GetSource_FromAI(), (int)bottom.X, (int)bottom.Y, critterType);
                if (id >= 0 && id < Main.maxNPCs && Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: id);
            }
            // If another mod vetoes the death, do NOT spawn a critter or apply a second hit.
        }
        else
        {
            int direction = target.Center.X >= caster.Center.X ? 1 : -1;
            caster.StrikeOtherNPC(target, Math.Max(1, Projectile.damage), Projectile.knockBack,
                direction, crit: false, randomizeDamage: true);
        }
        Projectile.netUpdate = true;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_age);
        writer.Write(_impact.X); writer.Write(_impact.Y);
        writer.Write(_resolved);
    }
    public override void ReceiveExtraAI(BinaryReader reader)
    {
        int age = reader.ReadInt32();
        _impact = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _resolved = reader.ReadBoolean();
        _age = Math.Max(_age, age);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || Kind == RitualKind.Cancelled || Projectile.ai[0] <= 0f) return false;
        SpriteBatch sb = Main.spriteBatch;
        Vector2 aim = (_impact - Projectile.Center).SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX));
        Vector2 sealCenter = Projectile.Center + aim * 12f - Main.screenPosition;
        float sealAlpha = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(_age / 5f, 0f, 1f)) *
            MathHelper.Clamp((27f - _age) / 12f, 0f, 1f);
        EffectDrawing.DrawOccultPentagramSeal(sb, sealCenter, WitchOccultProfile.SealRadius,
            aim.ToRotation(), _age * 0.035f, sealAlpha * 0.72f,
            WitchOccultProfile.Ink, WitchOccultProfile.Crimson, WitchOccultProfile.Ivory,
            flashProgress: 0f, profile: WitchOccultProfile.Seal);
        if (!_resolved) return false;
        float phase = MathHelper.Clamp((_age - WitchOccultProfile.CastWindup) /
            (float)(WitchOccultProfile.CastLifetime - WitchOccultProfile.CastWindup), 0f, 1f);
        float fade = MathF.Pow(1f - phase, 1.8f);
        Vector2 end = _impact - Main.screenPosition;
        if (Kind == RitualKind.Ray && EffectDrawing.VolumetricRaysShader != null)
        {
            EffectDrawing.DrawGodRayPillar(_impact, WitchOccultProfile.LightningHeight + 50f,
                WitchOccultProfile.RayWidth, directionAngle: -MathHelper.PiOver2,
                spreadAngle: 0.17f, rayDensity: 10f,
                darkColor: WitchOccultProfile.Ink, primaryColor: WitchOccultProfile.Crimson,
                coreColor: WitchOccultProfile.Ivory, intensity: fade * 0.7f);
        }
        else if (Kind == RitualKind.Polymorph)
        {
            EffectDrawing.DrawOccultPentagramSeal(sb, end, 16f + phase * 14f, -MathHelper.PiOver2,
                phase * 1.2f, fade * 0.8f, WitchOccultProfile.Ink, WitchOccultProfile.Rose,
                WitchOccultProfile.Ivory, profile: WitchOccultProfile.Seal);
            EffectDrawing.DrawUltraHDLightning(sb, end - new Vector2(0f, WitchOccultProfile.LightningHeight * 0.6f), end,
                Projectile.identity * 0.37f, 1.9f, 12f, fade * 0.7f,
                WitchOccultProfile.Ink, WitchOccultProfile.Rose, WitchOccultProfile.Ivory, false);
        }
        else
        {
            EffectDrawing.DrawUltraHDLightning(sb, end - new Vector2(0f, WitchOccultProfile.LightningHeight), end,
                Projectile.identity * 0.37f + (int)(_age / 4) * 0.7f, 2.1f, 19f, fade * 0.9f,
                WitchOccultProfile.Ink, WitchOccultProfile.Crimson, WitchOccultProfile.Ivory, true);
        }
        return false;
    }
}
