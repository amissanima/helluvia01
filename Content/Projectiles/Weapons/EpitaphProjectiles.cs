#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Неотвратимая самонаводящаяся острая чёрная комета, выпускаемая клонами лука Epitaph после каждого телепорта!
/// Проходит сквозь блоки, жёстко залочена на цель (приоритет боссам) — гарантированно долетает без промаха!
/// </summary>
public sealed class EpitaphBlackComet : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 16;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private int _lockedNpc = -1;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 1;
        Projectile.timeLeft = 220;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
    }

    public override void AI()
    {
        _age++;

        NPC? target = null;
        if (_lockedNpc >= 0 && _lockedNpc < Main.maxNPCs)
        {
            NPC cand = Main.npc[_lockedNpc];
            if (cand.active && !cand.friendly && !cand.dontTakeDamage && cand.life > 0)
                target = cand;
        }
        if (target == null)
        {
            target = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(Projectile.Center, 1950f);
            _lockedNpc = target != null ? target.whoAmI : -1;
        }

        if (target != null)
        {
            float speed = MathHelper.Lerp(22f, 36f, Math.Clamp(_age / 24f, 0f, 1f));
            Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * speed;
            float turnLerp = _age < 6 ? 0.08f : 0.28f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, turnLerp);
            if (Projectile.velocity.LengthSquared() > 1f)
                Projectile.velocity = Vector2.Normalize(Projectile.velocity) * speed;
        }

        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.95f, 0.12f, 0.24f));
            if (_age % 3 == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.EpitaphBloodAshParticle : EffectDrawing.UmbralDarkWispParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(7f, 7f),
                    -Projectile.velocity * 0.10f,
                    scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                    lifetimeOverride: 12
                );
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.10f, Volume = 0.72f }, target.Center);
            EffectDrawing.SpawnEpitaphCometImpact(target.Center, Projectile.rotation);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawEpitaphBlackComet(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Полностью идентичный тёмный клон игрока с багрово-красным свечением (ПКМ Epitaph, до 4 штук):
/// - Телепорт ЛКМ срабатывает только при точном наведении мышки в компактный хитбокс клона (радиус 19px — в 2 раза меньше старого круга)!
/// </summary>
public sealed class EpitaphCloneProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private int _age;
    private float _seed;
    private float _firePulse;
    private int _facingDir = 1;
    private Player? _visualDummy;

    public int AgeTicks => _age;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 44;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 60;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    /// <summary>
    /// Возвращает клона владельца, на которого прямо сейчас наведён курсор (строго внутри hoverRadiusPx).
    /// </summary>
    public static EpitaphCloneProjectile? FindHoveredClone(int owner, Vector2 cursorWorld, float hoverRadiusPx)
    {
        int cloneType = ModContent.ProjectileType<EpitaphCloneProjectile>();
        float maxDistSq = hoverRadiusPx * hoverRadiusPx;
        float bestDistSq = maxDistSq;
        EpitaphCloneProjectile? best = null;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != owner || p.type != cloneType)
                continue;
            if (p.ModProjectile is not EpitaphCloneProjectile cl)
                continue;

            float dSq = Vector2.DistanceSquared(p.Center, cursorWorld);
            if (dSq <= bestDistSq)
            {
                bestDistSq = dSq;
                best = cl;
            }
        }
        return best;
    }

    public void MoveToPositionAndPulse(Vector2 newCenter, int facingDir)
    {
        Projectile.Center = newCenter;
        _facingDir = facingDir >= 0 ? 1 : -1;
        _firePulse = 1.0f;
    }

    public void FireHomingBlackComet(Player owner, int damage, float knockback, EpitaphProfile cfg)
    {
        _firePulse = 1.0f;
        NPC? target = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(Projectile.Center, 1950f);
        Vector2 baseDir = target != null
            ? (target.Center - Projectile.Center).SafeNormalize(new Vector2(_facingDir, 0f))
            : (Main.MouseWorld - Projectile.Center).SafeNormalize(new Vector2(_facingDir, 0f));

        _facingDir = baseDir.X >= 0f ? 1 : -1;
        Vector2 launchDir = baseDir.RotatedBy(Main.rand.NextFloat(-0.34f, 0.34f));

        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                Projectile.Center,
                launchDir * (cfg.CometSpeed * 0.78f),
                ModContent.ProjectileType<EpitaphBlackComet>(),
                Math.Max(1, damage),
                knockback,
                owner.whoAmI
            );
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item73 with { Pitch = -0.25f, Volume = 0.65f }, Projectile.Center);
            EffectDrawing.SpawnEpitaphCometImpact(Projectile.Center, launchDir.ToRotation());
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        EpitaphProfile cfg = Profile?.Epitaph ?? new EpitaphProfile();
        if (_age == 0)
        {
            _seed = Projectile.identity * 23.7f + 1.9f;
            _facingDir = owner.direction >= 0 ? 1 : -1;
            EnforceCloneCap(Projectile.owner, cfg.MaxClones);
        }

        Projectile.timeLeft = 60;
        Projectile.velocity = Vector2.Zero;
        _age++;

        if (_firePulse > 0f)
            _firePulse = MathF.Max(0f, _firePulse - 0.06f);

        NPC? near = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(Projectile.Center, 900f);
        if (near != null)
            _facingDir = near.Center.X >= Projectile.Center.X ? 1 : -1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.85f, 0.10f, 0.22f));
            if (_age % 7 == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.EpitaphBloodAshParticle : EffectDrawing.UmbralDarkWispParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(18f, 24f),
                    new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(-2.2f, -0.5f)),
                    scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                    lifetimeOverride: 16
                );
            }
        }
    }

    private void EnforceCloneCap(int owner, int maxClones)
    {
        int count = 0;
        int oldestIdx = -1;
        int maxAge = -1;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != owner || p.type != Type) continue;
            count++;
            if (i != Projectile.whoAmI && p.ModProjectile is EpitaphCloneProjectile cl && cl.AgeTicks > maxAge)
            {
                maxAge = cl.AgeTicks;
                oldestIdx = i;
            }
        }
        if (count > maxClones && oldestIdx >= 0)
            Main.projectile[oldestIdx].Kill();
    }

    private void SyncVisualDummy(Player owner)
    {
        _visualDummy ??= new Player();
        Player d = _visualDummy;

        d.active = true;
        d.dead = false;
        d.invis = false;
        d.width = owner.width;
        d.height = owner.height;
        d.Center = Projectile.Center;
        d.direction = _facingDir;
        d.gravDir = 1f;
        d.velocity = Vector2.Zero;
        d.fullRotation = 0f;
        d.fullRotationOrigin = owner.fullRotationOrigin;

        d.skinVariant = owner.skinVariant;
        d.hair = owner.hair;
        d.head = owner.head;
        d.body = owner.body;
        d.legs = owner.legs;
        d.wings = owner.wings;
        d.wingFrame = owner.wingFrame;
        d.headFrame = owner.headFrame;
        d.bodyFrame = owner.bodyFrame;
        d.legFrame = owner.legFrame;
        d.front = owner.front;
        d.back = owner.back;
        d.shoe = owner.shoe;
        d.waist = owner.waist;
        d.neck = owner.neck;
        d.face = owner.face;
        d.balloon = owner.balloon;
        d.shield = owner.shield;
        d.handon = owner.handon;
        d.handoff = owner.handoff;

        d.cHead = owner.cHead;
        d.cBody = owner.cBody;
        d.cLegs = owner.cLegs;
        d.cWings = owner.cWings;

        for (int i = 0; i < d.armor.Length && i < owner.armor.Length; i++)
            d.armor[i] = owner.armor[i];
        for (int i = 0; i < d.dye.Length && i < owner.dye.Length; i++)
            d.dye[i] = owner.dye[i];

        d.skinColor = new Color(36, 10, 18);
        d.hairColor = new Color(24, 6, 12);
        d.eyeColor = new Color(255, 28, 58);
        d.shirtColor = new Color(22, 6, 12);
        d.underShirtColor = new Color(18, 4, 10);
        d.pantsColor = new Color(16, 4, 10);
        d.shoeColor = new Color(14, 4, 8);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        EpitaphProfile cfg = Profile?.Epitaph ?? new EpitaphProfile();
        float open01 = MathHelper.SmoothStep(0f, 1f, Math.Clamp(_age / 10f, 0f, 1f));
        bool isHovered = Projectile.owner == Main.myPlayer
            && FindHoveredClone(Projectile.owner, Main.MouseWorld, cfg.CloneHoverRadiusPx) == this;

        EffectDrawing.DrawEpitaphCloneAuraAndSeal(
            Main.spriteBatch,
            Projectile.Center,
            open01,
            _firePulse,
            isHovered,
            _seed,
            Main.GameViewMatrix.TransformationMatrix,
            hoverRadiusPx: cfg.CloneHoverRadiusPx
        );

        bool drewRealClone = false;
        try
        {
            SyncVisualDummy(owner);
            if (_visualDummy != null)
            {
                Main.spriteBatch.End();
                Main.PlayerRenderer.DrawPlayer(Main.Camera, _visualDummy, _visualDummy.position, 0f, _visualDummy.fullRotationOrigin, shadow: 0.34f);
                Main.spriteBatch.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.LinearClamp,
                    DepthStencilState.None,
                    RasterizerState.CullNone,
                    null,
                    Main.GameViewMatrix.TransformationMatrix
                );
                drewRealClone = true;
            }
        }
        catch
        {
            try
            {
                Main.spriteBatch.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.LinearClamp,
                    DepthStencilState.None,
                    RasterizerState.CullNone,
                    null,
                    Main.GameViewMatrix.TransformationMatrix
                );
            }
            catch { }
        }

        Vector2 sc = Projectile.Center - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D star = EffectDrawing.PointedStarRay;

        if (!drewRealClone)
        {
            Main.spriteBatch.Draw(bloom, sc, null, EffectDrawing.Surface(new Color(8, 0, 6), 0.94f * open01), 0f, bloom.Size() * 0.5f, new Vector2(28f / bloom.Width, 48f / bloom.Height), SpriteEffects.None, 0f);
        }

        Vector2 eyePos = sc + new Vector2(_facingDir * 5f, -11f);
        Main.spriteBatch.Draw(bloom, sc, null, EffectDrawing.Emission(new Color(238, 16, 48), 0.34f * open01), 0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(star, eyePos, null, EffectDrawing.Emission(new Color(255, 42, 74), 0.95f * open01), 0f, star.Size() * 0.5f, new Vector2(18f / star.Width, 3.2f / star.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(star, eyePos, null, EffectDrawing.Emission(Color.White, 0.92f * open01), 0f, star.Size() * 0.5f, new Vector2(9f / star.Width, 1.8f / star.Height), SpriteEffects.None, 0f);

        return false;
    }
}
