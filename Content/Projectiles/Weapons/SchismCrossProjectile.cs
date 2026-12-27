#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Чёрный или Красный крест-прожектайл оккультного арбалета Schism:
/// - ai[0] == 0: Чёрный крест (Obsidian Vigil);
/// - ai[0] > 0.5f: Красный крест (Crimson Zeal);
/// - ai[1] > 0.5f (при Красном кресте после Чёрного): вызывает небольшой 145px взрыв на 150% урона при попадании!
/// </summary>
public sealed class SchismCrossProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private bool _configured;
    private bool _comboDetonated;

    private bool IsRedStance => Projectile.ai[0] > 0.5f;
    private bool IsBlackToRedCombo => IsRedStance && Projectile.ai[1] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 2;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    public override void AI()
    {
        if (!_configured)
        {
            _configured = true;
            Projectile.penetrate = IsRedStance ? 3 : 2;
        }

        _age++;
        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, IsRedStance ? new Vector3(1.22f, 0.16f, 0.28f) : new Vector3(0.58f, 0.62f, 0.78f));

            if (_age % (IsBlackToRedCombo ? 2 : 3) == 0)
            {
                ParticleSystem.Spawn(
                    IsBlackToRedCombo && Main.rand.NextBool(3)
                        ? EffectDrawing.SchismObsidianParticle
                        : (IsRedStance ? EffectDrawing.SchismCrimsonParticle : EffectDrawing.SchismObsidianParticle),
                    Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
                    -Projectile.velocity * 0.10f + Main.rand.NextVector2Circular(1.4f, 1.4f),
                    scaleMult: Main.rand.NextFloat(0.55f, IsBlackToRedCombo ? 1.25f : 1.05f),
                    lifetimeOverride: 12
                );
            }
        }
    }

    private void TriggerBlackToRedComboExplosion(Vector2 epicenter)
    {
        if (_comboDetonated || !IsBlackToRedCombo)
            return;
        _comboDetonated = true;

        SchismProfile cfg = Profile?.Schism ?? new SchismProfile();
        float radius = cfg.BlackToRedExplosionRadiusPx; // 145px небольшой взрыв!
        float radiusSq = radius * radius;
        Player owner = Main.player[Projectile.owner];

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int blastDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.BlackToRedExplosionDamageMult)); // 150% урона!
            int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epicenter, closest) > radiusSq)
                    continue;

                // Учитываем 25% пробитие брони Красной стойки!
                int penBonus = (int)MathF.Round(npc.defense * cfg.RedArmorPenRatio * 0.5f);
                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, blastDmg + penBonus, Projectile.knockBack * 1.15f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.05f, Volume = 0.88f }, epicenter);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.15f, Volume = 0.82f }, epicenter);
            EffectDrawing.SpawnSchismComboExplosion(epicenter, radius);
            if (Projectile.owner == Main.myPlayer && owner.active)
                WeaponScreenEffectSystem.AddCameraPunch(owner, epicenter, Vector2.Zero, 5.4f, 10f, 7, 1150f, "SchismComboBlast", owner.HeldItem, Profile?.ScreenEffectScale ?? 0.95f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (IsBlackToRedCombo)
            TriggerBlackToRedComboExplosion(target.Center);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(
                IsRedStance
                    ? SoundID.Item71 with { Pitch = 0.08f, Volume = 0.75f }
                    : SoundID.Item103 with { Pitch = 0.25f, Volume = 0.68f },
                target.Center
            );
            EffectDrawing.SpawnSchismCrossHit(target.Center, Projectile.rotation, IsRedStance);
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (IsBlackToRedCombo)
            TriggerBlackToRedComboExplosion(Projectile.Center);

        if (!Main.dedServ)
            EffectDrawing.SpawnSchismCrossHit(Projectile.Center, oldVelocity.ToRotation(), IsRedStance);
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawSchismCrossProjectile(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            IsRedStance,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}
