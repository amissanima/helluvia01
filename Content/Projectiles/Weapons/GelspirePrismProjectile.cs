#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// ПКМ-кристалл арбалета Gelspire («Гель-Призма», живёт 6 сек):
/// Летит в точку курсора (или крепится прямо к поражённому врагу!)
/// и расщепляет каждый пролетевший ЛКМ-болт на 3 заряженных рикошетящих гель-болта с приоритетом на мобов!
/// </summary>
public sealed class GelspirePrismProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private static readonly List<NPC> _splitTargetScratch = new(16);

    private bool _deployed;
    private bool _hasTargetPoint;
    private Vector2 _targetPointWorld;
    private Vector2 _launchDir;
    private int _attachedNpcIndex = -1;
    private Vector2 _attachedOffset;
    private int _deployAge;
    private float _splitFlash;
    private float _seed;

    public bool IsDeployed => _deployed;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
    }

    public override bool? CanDamage() => !_deployed;

    public override void AI()
    {
        if (_splitFlash > 0f)
            _splitFlash = MathF.Max(0f, _splitFlash - 0.08f);

        if (!_deployed)
        {
            if (!_hasTargetPoint)
            {
                _hasTargetPoint = true;
                _seed = Projectile.identity * 19.3f + 4.1f;
                _targetPointWorld = new Vector2(Projectile.ai[0], Projectile.ai[1]);
                _launchDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            }

            Vector2 toTarget = _targetPointWorld - Projectile.Center;
            float step = MathF.Max(20f, Projectile.velocity.Length() * 1.15f);
            if (_targetPointWorld != Vector2.Zero && (toTarget.LengthSquared() <= step * step || Vector2.Dot(toTarget, _launchDir) <= 0f))
            {
                Projectile.Center = _targetPointWorld;
                DeployAtCurrentPos(-1);
            }
            return;
        }

        _deployAge++;
        Projectile.velocity = Vector2.Zero;

        if (_attachedNpcIndex >= 0)
        {
            if (_attachedNpcIndex >= Main.maxNPCs || !Main.npc[_attachedNpcIndex].active || Main.npc[_attachedNpcIndex].life <= 0)
                _attachedNpcIndex = -1;
            else
                Projectile.Center = Main.npc[_attachedNpcIndex].Center + _attachedOffset;
        }

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.82f, 0.25f, 1.05f));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!_deployed)
            DeployAtCurrentPos(target.whoAmI);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (!_deployed)
            DeployAtCurrentPos(-1);
        return false;
    }

    private void DeployAtCurrentPos(int attachNpc)
    {
        GelspireProfile cfg = Profile?.Gelspire ?? new GelspireProfile();
        _deployed = true;
        _attachedNpcIndex = attachNpc;
        _attachedOffset = attachNpc >= 0 && attachNpc < Main.maxNPCs
            ? (Projectile.Center - Main.npc[attachNpc].Center)
            : Vector2.Zero;

        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.extraUpdates = 0;
        Projectile.timeLeft = Math.Max(60, cfg.PrismDurationTicks);
        _splitFlash = 0.85f;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            if (i == Projectile.whoAmI) continue;
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Projectile.owner && p.type == Type)
                p.Kill();
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.25f, Volume = 0.80f }, Projectile.Center);
            EffectDrawing.SpawnGelspirePrismSplit(Projectile.Center, 0f);
        }
    }

    public void SplitIncomingBolt(Vector2 incomingVelocity, int baseDamage, float knockback)
    {
        _splitFlash = 1.0f;
        GelspireProfile cfg = Profile?.Gelspire ?? new GelspireProfile();
        float baseAngle = incomingVelocity.SafeNormalize(Vector2.UnitX).ToRotation();
        float speed = MathF.Max(cfg.BoltBaseSpeed * 1.10f, incomingVelocity.Length() * 1.08f);

        if (Projectile.owner == Main.myPlayer)
        {
            _splitTargetScratch.Clear();
            const float searchSq = 720f * 720f;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                if (NPCID.Sets.CountsAsCritter[npc.type])
                    continue;
                if (Vector2.DistanceSquared(Projectile.Center, npc.Center) <= searchSq)
                    _splitTargetScratch.Add(npc);
            }

            Vector2 c = Projectile.Center;
            // Приоритет на обычных мобов (!boss) и прямую видимость!
            _splitTargetScratch.Sort((a, b) =>
            {
                float sa = Vector2.DistanceSquared(c, a.Center) * (a.boss ? 1.45f : 0.72f) * (Collision.CanHitLine(c, 4, 4, a.position, a.width, a.height) ? 0.55f : 1f);
                float sb = Vector2.DistanceSquared(c, b.Center) * (b.boss ? 1.45f : 0.72f) * (Collision.CanHitLine(c, 4, 4, b.position, b.width, b.height) ? 0.55f : 1f);
                return sa.CompareTo(sb);
            });

            int splitCount = Math.Max(2, cfg.PrismSplitBoltCount);
            int boltType = ModContent.ProjectileType<GelspireBoltProjectile>();
            int splitBaseDmg = Math.Max(1, (int)MathF.Round(baseDamage * cfg.PrismSplitDamageRatio));

            for (int k = 0; k < splitCount; k++)
            {
                float fanOffset = (k - (splitCount - 1) * 0.5f) * 0.34f;
                Vector2 dir;
                if (_splitTargetScratch.Count > 0)
                {
                    NPC chosen = _splitTargetScratch[k % _splitTargetScratch.Count];
                    float aimToNpc = (chosen.Center - Projectile.Center).ToRotation() + (k >= _splitTargetScratch.Count ? fanOffset * 0.45f : 0f);
                    dir = aimToNpc.ToRotationVector2();
                }
                else
                {
                    dir = (baseAngle + fanOffset).ToRotationVector2();
                }

                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center + dir * 10f,
                    dir * speed,
                    boltType,
                    splitBaseDmg,
                    knockback,
                    Projectile.owner,
                    ai0: 1f,
                    ai1: 1f,
                    ai2: SourceItemType
                );
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = 0.35f, Volume = 0.78f }, Projectile.Center);
            EffectDrawing.SpawnGelspirePrismSplit(Projectile.Center, baseAngle);
            ParticleSystem.SpawnBurst(EffectDrawing.GelspireRubyGelParticle, Projectile.Center, 7, 3f, 12f, 0.75f, 1.35f);
            ParticleSystem.SpawnBurst(EffectDrawing.GelspireVioletGelParticle, Projectile.Center, 7, 3f, 12f, 0.75f, 1.35f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float open01 = _deployed
            ? MathHelper.SmoothStep(0f, 1f, Math.Clamp(_deployAge / 10f, 0f, 1f)) * Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f)
            : 0.72f;

        EffectDrawing.DrawGelspirePrism(
            Main.spriteBatch,
            Projectile.Center,
            open01,
            _splitFlash,
            _seed
        );
        return false;
    }
}
