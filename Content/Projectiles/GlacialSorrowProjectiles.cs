#nullable enable
using System;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// Детализированная ледяная сосулька-кинжал (DaggerDamageClass) с мягким homing.
/// ai[0]: 1f => сосулька из 4-го ПКМ-разреза (длиннее фаза разлёта вверх/вниз перед наведением).
/// </summary>
public sealed class GlacialSorrowIceKnife : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;

    private static readonly Color CryoDark = new(10, 24, 52);
    private static readonly Color DeepGlacier = new(24, 128, 224);
    private static readonly Color FrostCyan = new(86, 224, 255);
    private static readonly Color GlacialWhite = new(244, 253, 255);

    private bool FromFrostRift => Projectile.ai[0] > 0.5f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 560;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = 2;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 8;
        Projectile.timeLeft = 78;
    }

    private NPC? FindSoftHomingTarget(float maxRangePx, float minCos)
    {
        NPC? best = null;
        float bestDistSq = maxRangePx * maxRangePx;
        Vector2 curDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || !npc.CanBeChasedBy(Projectile))
                continue;

            Vector2 toNpc = npc.Center - Projectile.Center;
            float distSq = toNpc.LengthSquared();
            if (distSq >= bestDistSq || distSq < 16f)
                continue;

            if (minCos > -0.95f)
            {
                Vector2 dirTo = toNpc / MathF.Sqrt(distSq);
                if (Vector2.Dot(curDir, dirTo) < minCos)
                    continue;
            }

            bestDistSq = distSq;
            best = npc;
        }

        return best;
    }

    public override void AI()
    {
        _age++;

        int homingDelay = FromFrostRift ? 14 : 8;
        if (_age >= homingDelay && Projectile.velocity.LengthSquared() > 1f)
        {
            float range = FromFrostRift ? 420f : 340f;
            float coneCos = FromFrostRift ? -0.35f : 0.15f;
            NPC? target = FindSoftHomingTarget(range, coneCos);
            if (target != null)
            {
                float speed = Projectile.velocity.Length();
                Vector2 desiredDir = (target.Center - Projectile.Center).SafeNormalize(Projectile.velocity / speed);
                Vector2 currentDir = Projectile.velocity / speed;
                float turnWeight = FromFrostRift ? 0.044f : 0.036f;
                Vector2 blended = Vector2.Lerp(currentDir, desiredDir, turnWeight).SafeNormalize(desiredDir);
                Projectile.velocity = blended * speed;
            }
        }

        if (Projectile.velocity.LengthSquared() > 0.2f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ && Projectile.timeLeft % 5 == 0)
        {
            ParticleSystem.Spawn(
                Projectile.timeLeft % 10 == 0 ? EffectDrawing.GlacialFrostShardParticle : EffectDrawing.GlacialIceNeedleParticle,
                Projectile.Center,
                -Projectile.velocity * 0.18f + Main.rand.NextVector2Circular(1.4f, 1.4f),
                scaleMult: 0.64f,
                lifetimeOverride: 11
            );
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Frostburn2, 4 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<GlacialSorrow>());
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
            ParticleSystem.SpawnBurst(EffectDrawing.GlacialFrostShardParticle, Projectile.Center, 5, 2.5f, 9f, 0.55f, 1.0f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = MathHelper.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
        Vector2 dir = Projectile.rotation.ToRotationVector2();

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: Projectile.Center,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: 14f,
                darkOutlineColor: CryoDark,
                primaryGlowColor: FrostCyan,
                coreGlowColor: GlacialWhite,
                opacity: 0.90f * fade,
                darkAlpha: 0.62f
            );
        }

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D star = EffectDrawing.PointedStarRay;
        Vector2 dOrig = diamond.Size() * 0.5f;
        Vector2 sOrig = star.Size() * 0.5f;
        Vector2 pos = Projectile.Center - Main.screenPosition;

        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Surface(CryoDark, 0.95f * fade),
            Projectile.rotation, dOrig, new Vector2(40f / diamond.Width, 11.5f / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(DeepGlacier, 0.92f * fade),
            Projectile.rotation, dOrig, new Vector2(36f / diamond.Width, 8.6f / diamond.Height), SpriteEffects.None, 0f);

        Vector2 finBase = Projectile.Center - dir * 5f;
        for (int side = -1; side <= 1; side += 2)
        {
            float finAng = Projectile.rotation + side * 0.36f;
            Vector2 finScreen = (finBase + finAng.ToRotationVector2() * 4f) - Main.screenPosition;
            Main.spriteBatch.Draw(diamond, finScreen, null, EffectDrawing.Surface(CryoDark, 0.86f * fade),
                finAng, dOrig, new Vector2(18f / diamond.Width, 5.4f / diamond.Height), SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(diamond, finScreen, null, EffectDrawing.Emission(FrostCyan, 0.90f * fade),
                finAng, dOrig, new Vector2(15f / diamond.Width, 3.6f / diamond.Height), SpriteEffects.None, 0f);
        }

        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(FrostCyan, 0.96f * fade),
            Projectile.rotation, dOrig, new Vector2(33f / diamond.Width, 5.8f / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(star, pos, null, EffectDrawing.Emission(GlacialWhite, 0.98f * fade),
            Projectile.rotation, sOrig, new Vector2(32f / star.Width, 2.8f / star.Height), SpriteEffects.None, 0f);

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: (Projectile.Center + dir * 13f) - Main.screenPosition,
            forwardRotation: Projectile.rotation,
            progress: 0.20f,
            maxLengthPx: 36f * fade,
            maxThicknessPx: 5.5f,
            darkColor: CryoDark,
            glowColor: FrostCyan,
            coreColor: GlacialWhite,
            opacity: 0.82f * fade,
            crossRatio: 0.65f
        );

        return false;
    }
}

/// <summary>
/// Морозный разрез по траектории 4-го ПКМ-блинка Glacial Sorrow:
/// режет врагов на линии и выстреливает сосульки вверх и вниз!
/// </summary>
public sealed class GlacialFrostRiftSlash : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TotalLifetime = 36;
    private static readonly Color CryoDark = new(10, 24, 52);
    private static readonly Color DeepGlacier = new(24, 128, 224);
    private static readonly Color FrostCyan = new(86, 224, 255);
    private static readonly Color GlacialWhite = new(244, 253, 255);

    private Vector2 StartWorld => new(Projectile.ai[0], Projectile.ai[1]);
    private Vector2 EndWorld => Projectile.Center;

    private int _age;
    private bool _iciclesReleased;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.timeLeft = TotalLifetime;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 2 && _age <= 18) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            StartWorld,
            EndWorld,
            78f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 2.15f;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Frostburn2, 6 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<GlacialSorrow>());
    }

    public override void AI()
    {
        _age++;

        Vector2 delta = EndWorld - StartWorld;
        float len = MathF.Max(48f, delta.Length());

        if (!_iciclesReleased && _age >= 4)
        {
            _iciclesReleased = true;

            if (Projectile.owner == Main.myPlayer)
            {
                int pairs = Math.Clamp((int)MathF.Round(len / 75f), 4, 6);
                int knifeType = ModContent.ProjectileType<GlacialSorrowIceKnife>();
                int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.62f));

                for (int i = 0; i < pairs; i++)
                {
                    float frac = pairs <= 1 ? 0.5f : MathHelper.Lerp(0.12f, 0.88f, i / (float)(pairs - 1));
                    Vector2 spawnPos = Vector2.Lerp(StartWorld, EndWorld, frac);

                    float upAngle = -MathHelper.PiOver2 + Main.rand.NextFloat(-0.24f, 0.24f);
                    float downAngle = MathHelper.PiOver2 + Main.rand.NextFloat(-0.24f, 0.24f);

                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        spawnPos + new Vector2(0f, -6f),
                        upAngle.ToRotationVector2() * 14.5f,
                        knifeType,
                        dmg,
                        2.0f,
                        Projectile.owner,
                        ai0: 1f
                    );
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        spawnPos + new Vector2(0f, 6f),
                        downAngle.ToRotationVector2() * 14.5f,
                        knifeType,
                        dmg,
                        2.0f,
                        Projectile.owner,
                        ai0: 1f
                    );
                }
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item27 with { Pitch = 0.28f, Volume = 0.92f }, Vector2.Lerp(StartWorld, EndWorld, 0.5f));
                for (int k = 0; k < 5; k++)
                {
                    Vector2 pt = Vector2.Lerp(StartWorld, EndWorld, k / 4f);
                    ParticleSystem.SpawnBurst(EffectDrawing.GlacialFrostShardParticle, pt, 5, 3f, 13f, 0.70f, 1.30f);
                }
            }
        }

        if (!Main.dedServ && _age <= 22 && _age % 2 == 0)
        {
            Vector2 pt = Vector2.Lerp(StartWorld, EndWorld, Main.rand.NextFloat());
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.GlacialFrostShardParticle : EffectDrawing.GlacialIceNeedleParticle,
                pt + Main.rand.NextVector2Circular(12f, 12f),
                new Vector2(Main.rand.NextFloat(-2f, 2f), Main.rand.NextBool() ? -Main.rand.NextFloat(5f, 11f) : Main.rand.NextFloat(5f, 11f)),
                scaleMult: Main.rand.NextFloat(0.70f, 1.25f),
                lifetimeOverride: 14
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Vector2 delta = EndWorld - StartWorld;
        float len = MathF.Max(48f, delta.Length());
        float rot = delta.ToRotation();
        Vector2 mid = Vector2.Lerp(StartWorld, EndWorld, 0.5f);

        float t = MathHelper.Clamp(_age / (float)TotalLifetime, 0f, 1f);
        float open = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(t / 0.14f, 0f, 1f));
        float fade = 1f - MathF.Pow(MathHelper.Clamp((t - 0.35f) / 0.65f, 0f, 1f), 1.65f);
        float env = open * fade;
        if (env <= 0.01f)
            return false;

        float width = MathHelper.Lerp(64f, 18f, t) * open;
        float time = Main.GlobalTimeWrappedHourly;

        Texture2D alchSeal = EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation);
        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            alchSeal,
            StartWorld,
            radiusPx: 42f + 22f * t,
            spinZ: time * 2.4f,
            pitchX: 0f,
            yawY: 1.08f,
            rollAfterZ: rot,
            tint: FrostCyan * (0.78f * env),
            additive: true
        );
        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            alchSeal,
            EndWorld,
            radiusPx: 50f + 28f * t,
            spinZ: -time * 2.8f,
            pitchX: 0f,
            yawY: 1.08f,
            rollAfterZ: rot,
            tint: GlacialWhite * (0.86f * env),
            additive: true
        );

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D star = EffectDrawing.PointedStarRay;
        Vector2 dOrig = diamond.Size() * 0.5f;
        Vector2 sOrig = star.Size() * 0.5f;

        Main.spriteBatch.Draw(diamond, mid - Main.screenPosition, null, EffectDrawing.Surface(CryoDark, 0.90f * env),
            rot, dOrig, new Vector2((len * 1.08f) / diamond.Width, (width * 1.05f) / diamond.Height), SpriteEffects.None, 0f);

        EffectDrawing.DrawArcanePrismSlash(
            Main.spriteBatch,
            worldCenter: mid,
            rotation: rot,
            lengthPx: len * 1.06f,
            widthPx: width * 1.28f,
            opacity: 0.98f * env,
            seed: Projectile.identity * 6.3f,
            darkColor: CryoDark,
            facetColor: FrostCyan,
            specColor: GlacialWhite,
            facetDensity: 8.6f,
            shimmerSpeed: 10.5f,
            shatter: 0.78f
        );

        EffectDrawing.DrawLiquidElementArc(
            Main.spriteBatch,
            worldCenter: mid,
            rotation: rot,
            lengthPx: len * 0.96f,
            widthPx: width * 0.78f,
            opacity: 0.68f * env,
            seed: Projectile.identity * 2.9f + 1.4f,
            darkColor: DeepGlacier,
            midColor: FrostCyan,
            coreColor: GlacialWhite,
            flowSpeed: 11.5f,
            turbulence: 1.45f,
            heat: 0.75f
        );

        Main.spriteBatch.Draw(star, mid - Main.screenPosition, null, EffectDrawing.Emission(GlacialWhite, 0.98f * env),
            rot, sOrig, new Vector2((len * 1.04f) / star.Width, MathF.Max(3.5f, width * 0.16f) / star.Height), SpriteEffects.None, 0f);

        EffectDrawing.DrawUltraHDLightning(
            Main.spriteBatch,
            StartWorld - Main.screenPosition,
            EndWorld - Main.screenPosition,
            seed: MathF.Floor(time * 24f) * 5.3f + Projectile.identity * 17.1f,
            thicknessPx: 3.4f * env,
            maxDisplacementPx: 18f * env,
            opacity: 0.90f * env,
            darkShadowColor: CryoDark,
            primaryGlowColor: FrostCyan,
            coreColor: GlacialWhite,
            spawnBranches: true
        );

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: StartWorld - Main.screenPosition,
            forwardRotation: rot,
            progress: t,
            maxLengthPx: 145f,
            maxThicknessPx: 14f,
            darkColor: CryoDark,
            glowColor: FrostCyan,
            coreColor: GlacialWhite,
            opacity: 0.90f * env,
            crossRatio: 0.72f
        );
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: EndWorld - Main.screenPosition,
            forwardRotation: rot + MathHelper.PiOver4,
            progress: t,
            maxLengthPx: 190f,
            maxThicknessPx: 18f,
            darkColor: CryoDark,
            glowColor: FrostCyan,
            coreColor: GlacialWhite,
            opacity: 0.96f * env,
            crossRatio: 0.78f
        );

        return false;
    }
}

public sealed class GlacialSorrowSlashHoldout : ModProjectile
{
    public override string Texture => GlacialSorrow.AssetPath;

    private static readonly Color CryoDark = new(10, 24, 52);
    private static readonly Color DeepGlacier = new(24, 128, 224);
    private static readonly Color FrostCyan = new(86, 224, 255);
    private static readonly Color GlacialWhite = new(244, 253, 255);

    private int ComboStep => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(6, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _startBladeAngle;
    private float _bladeAngle;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.65f;
    private float _sweepSpan = 3.45f;
    private float _iceExtensionPx;

    private const float DaggerScale = 0.28f;
    private const float BaseReachPx = 158f;
    private float TotalReachPx => BaseReachPx + _iceExtensionPx;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 750;

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 44;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 12;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.08f && t <= 0.88f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        float reach = TotalReachPx * 1.06f;

        if (ComboStep == 5)
        {
            Vector2 near360 = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near360, owner.MountedCenter) <= reach * reach;
        }

        Vector2 dir = _bladeAngle.ToRotationVector2();
        float contact = 0f;
        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), owner.MountedCenter - dir * 12f, owner.MountedCenter + dir * reach, 60f, ref contact))
            return true;

        Vector2 aimDir = _aimAngle.ToRotationVector2();
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), owner.MountedCenter, owner.MountedCenter + aimDir * reach, 56f, ref contact);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float extBonus = 0.15f * (_iceExtensionPx / GlacialSorrowPlayer.MaxIceExtensionPx);
        float stepMult = ComboStep == 5 ? 1.18f : (ComboStep == 4 ? 1.12f : 1.0f);
        modifiers.SourceDamage *= (1f + extBonus) * stepMult;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Frostburn2, 4 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 12, 9f, 28f, FrostCyan, GlacialWhite, 0.89f, 6, 13, 1.08f, coneAngle: _bladeAngle, coneSpread: 1.0f);
            ParticleSystem.SpawnBurst(EffectDrawing.GlacialFrostShardParticle, target.Center, 6, 3.5f, 12f, 0.65f, 1.25f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 3)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        float swept = Math.Clamp(MathF.Abs(_bladeAngle - _startBladeAngle), 0.45f, ComboStep == 5 ? 5.60f : 3.60f);
        DaggerTrailAfterglowSystem.Emit(
            Projectile.owner, owner.MountedCenter, Vector2.Zero,
            TotalReachPx, _bladeAngle, _swingDir * 0.15f, _swingDir, swept,
            _planeRot, _scaleY, 0.84f, 0.44f, Projectile.identity * 4.3f + ComboStep * 7.1f,
            CryoDark, FrostCyan, GlacialWhite, maxAge: 11
        );
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -9f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            var gp = owner.GetModPlayer<GlacialSorrowPlayer>();
            gp.ExtendIceBlade();
            _iceExtensionPx = gp.IceBladeExtensionPx;

            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
            _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            switch (ComboStep)
            {
                case 0:
                    _swingDir = -_facing; _planeRot = _aimAngle - 0.58f * _facing; _scaleY = 0.56f;
                    _startBladeAngle = _aimAngle + 1.75f * _facing; _sweepSpan = 3.55f;
                    break;
                case 1:
                    _swingDir = _facing; _planeRot = _aimAngle + 0.58f * _facing; _scaleY = 0.56f;
                    _startBladeAngle = _aimAngle - 1.75f * _facing; _sweepSpan = 3.55f;
                    break;
                case 2:
                    _swingDir = _facing; _planeRot = _aimAngle; _scaleY = 0.36f;
                    _startBladeAngle = _aimAngle - 2.15f * _facing; _sweepSpan = 4.30f;
                    break;
                case 3:
                    _swingDir = -_facing; _planeRot = 0f; _scaleY = 0.96f;
                    _startBladeAngle = _aimAngle + 1.85f * _facing; _sweepSpan = 3.65f;
                    break;
                case 4:
                    _swingDir = -_facing; _planeRot = _aimAngle; _scaleY = 0.40f;
                    _startBladeAngle = _aimAngle + 2.25f * _facing; _sweepSpan = 4.50f;
                    break;
                default:
                    _swingDir = _facing; _planeRot = _aimAngle + 0.32f * _facing; _scaleY = 0.68f;
                    _startBladeAngle = _aimAngle - 1.40f * _facing; _sweepSpan = MathHelper.TwoPi * 1.12f;
                    break;
            }

            if (!Main.dedServ)
            {
                float pitch = 0.44f + (_iceExtensionPx / GlacialSorrowPlayer.MaxIceExtensionPx) * 0.25f;
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.76f }, owner.MountedCenter);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float ease = EaseOutExpo(t);
        _bladeAngle = _startBladeAngle + _swingDir * _sweepSpan * ease;

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        Projectile.Center = owner.MountedCenter + _bladeAngle.ToRotationVector2() * 14f;
        Projectile.rotation = _bladeAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);

        if (!Main.dedServ)
        {
            float localAng = _bladeAngle - _planeRot;
            Vector2 tip = owner.MountedCenter + new Vector2(MathF.Cos(localAng) * TotalReachPx, MathF.Sin(localAng) * TotalReachPx * _scaleY).RotatedBy(_planeRot);
            ParticleSystem.Spawn(
                _age % 2 == 0 ? EffectDrawing.GlacialFrostShardParticle : EffectDrawing.GlacialIceNeedleParticle,
                tip + Main.rand.NextVector2Circular(10f, 10f),
                _bladeAngle.ToRotationVector2() * Main.rand.NextFloat(5f, 12f) + Main.rand.NextVector2Circular(2.5f, 2.5f),
                scaleMult: Main.rand.NextFloat(0.65f, 1.18f),
                lifetimeOverride: 13
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(GlacialSorrow.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(t / 0.16f, 0f, 1f)) * (1f - MathF.Pow(MathHelper.Clamp((t - 0.65f) / 0.35f, 0f, 1f), 1.8f));
        float swept = Math.Clamp(MathF.Abs(_bladeAngle - _startBladeAngle), 0.40f, ComboStep == 5 ? 5.65f : 3.80f);
        Vector2 pivot = owner.MountedCenter;
        float reach = TotalReachPx;

        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, pivot, reach, _bladeAngle, _swingDir, swept,
            _planeRot, _scaleY, env, 0.48f, Projectile.identity * 4.3f + ComboStep * 7.1f,
            CryoDark, DeepGlacier, FrostCyan
        );
        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, pivot, reach * 1.03f, _bladeAngle, _swingDir, swept * 0.78f,
            _planeRot, _scaleY, env * 0.92f, 0.18f, Projectile.identity * 9.7f + ComboStep * 3.3f,
            DeepGlacier, FrostCyan, GlacialWhite
        );

        float localAng = _bladeAngle - _planeRot;
        Vector2 projVec = new Vector2(MathF.Cos(localAng), MathF.Sin(localAng) * _scaleY).RotatedBy(_planeRot);
        float projLenRatio = projVec.Length();
        float visualAngle = projVec.ToRotation();
        Vector2 vDir = visualAngle.ToRotationVector2();
        float physicalBladeLen = 258f * DaggerScale * projLenRatio;

        if (_iceExtensionPx >= 8f)
        {
            float extRatio = _iceExtensionPx / GlacialSorrowPlayer.MaxIceExtensionPx;
            float extLen = (_iceExtensionPx + 48f) * projLenRatio;
            Vector2 iceStart = pivot + vDir * (14f + physicalBladeLen * 0.64f);

            EffectDrawing.DrawDetailedGlacialBladeExtension(
                Main.spriteBatch,
                startWorld: iceStart,
                rotation: visualAngle,
                lengthPx: extLen,
                widthPx: (24f + 22f * extRatio) * env,
                growth01: extRatio,
                opacity: env,
                seed: Projectile.identity * 5.7f + ComboStep * 2.1f,
                darkColor: CryoDark,
                deepColor: DeepGlacier,
                frostColor: FrostCyan,
                coreColor: GlacialWhite
            );
        }

        EffectDrawing.DrawWeaponIn25DPlane(
            Main.spriteBatch,
            tex: tex,
            glowTex: glowTex,
            pivotWorld: pivot,
            bladeAngleInPlane: _bladeAngle,
            tipAngle: -0.7803f,
            gripOrigin: new Vector2(67f, 188f),
            uniformScale: DaggerScale,
            flipVertically: _swingDir < 0,
            planeRotation: _planeRot,
            scaleY: _scaleY,
            lightColor: lightColor,
            glowPrimaryColor: FrostCyan,
            glowPrimaryIntensity: 1.85f,
            glowCoreColor: GlacialWhite,
            glowCoreIntensity: 0.90f * env,
            radialOffsetPx: 14f
        );

        return false;
    }
}

public sealed class GlacialSorrowAcrobatHoldout : ModProjectile
{
    public override string Texture => GlacialSorrow.AssetPath;

    private const int Stage0SurgeTicks = 18;
    private const int Stage1DashTicks = 10;
    private const int Stage2BackflipsTicks = 33;
    private const int Stage3BlinkTicks = 11;
    private const int TrailCap = 14;

    private static readonly Color CryoDark = new(12, 28, 52);
    private static readonly Color FrostCyan = new(86, 224, 255);
    private static readonly Color GlacialWhite = new(244, 253, 255);

    private static readonly EffectDrawing.MinaBossPalette GlacialDashPalette = new(
        ObsidianVoid: CryoDark,
        DeepViolet: new Color(24, 68, 128),
        ArcaneViolet: FrostCyan,
        AmuletRuby: new Color(148, 242, 255),
        AmuletGold: GlacialWhite,
        EyeAmber: FrostCyan,
        HotCore: Color.White
    );

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int Stage => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];

    private int _age;
    private int _duration;
    private int _facing = 1;
    private Vector2 _startWorld;
    private Vector2 _cursorAnchor;
    private Vector2 _dashGoalWorld;
    private float _dashAngle;
    private bool _phase2FanFired;
    private bool _stage3BlinkExecuted;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 40;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Stage == 1 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Stage != 1)
            return false;

        Player owner = Main.player[Projectile.owner];
        Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, owner.MountedCenter) <= 64f * 64f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.65f;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Frostburn2, 5 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.fullRotation = 0f;
    }

    private void FireKnifeFan(Player owner, Vector2 origin, float centerAngle, int count, float totalSpreadRad, float speed, float damageMult)
    {
        if (Projectile.owner != Main.myPlayer)
            return;

        int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * damageMult));
        int knifeType = ModContent.ProjectileType<GlacialSorrowIceKnife>();

        for (int i = 0; i < count; i++)
        {
            float frac = count <= 1 ? 0f : (i / (float)(count - 1)) - 0.5f;
            float ang = centerAngle + frac * totalSpreadRad;
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                origin,
                ang.ToRotationVector2() * (speed * 0.5f),
                knifeType,
                dmg,
                2.0f,
                Projectile.owner
            );
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            owner.fullRotation = 0f;
            Projectile.Kill();
            return;
        }

        owner.GetModPlayer<GlacialSorrowPlayer>().KeepRmbProtectionActive(4);

        if (_age == 0)
        {
            _startWorld = owner.MountedCenter;
            _cursorAnchor = Projectile.owner == Main.myPlayer
                ? Main.MouseWorld
                : (_startWorld + Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction) * 280f);

            Vector2 toCursor = _cursorAnchor - _startWorld;
            _facing = toCursor.X >= 0f ? 1 : -1;
            _dashAngle = toCursor.SafeNormalize(new Vector2(_facing, 0f)).ToRotation();

            _duration = Stage switch
            {
                0 => Stage0SurgeTicks,
                1 => Stage1DashTicks,
                2 => Stage2BackflipsTicks,
                _ => Stage3BlinkTicks
            };
            Projectile.timeLeft = _duration;

            if (Stage == 0)
            {
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.50f, Volume = 0.85f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(_startWorld, 14, 9f, 30f, FrostCyan, GlacialWhite, 0.89f, 7, 14, 1.15f, coneAngle: _dashAngle + MathHelper.Pi, coneSpread: 1.0f);
                }
            }
            else if (Stage == 1)
            {
                float dist = MathF.Min(toCursor.Length(), 520f);
                _dashGoalWorld = _startWorld + _dashAngle.ToRotationVector2() * MathF.Max(140f, dist);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.65f, Volume = 0.95f }, _startWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(_startWorld, 20, 11f, 38f, FrostCyan, GlacialWhite, 0.89f, 8, 16, 1.30f, coneAngle: _dashAngle + MathHelper.Pi, coneSpread: 1.0f);
                }
            }
            else if (Stage == 2)
            {
                owner.velocity = new Vector2(-_facing * 10.5f, -7.2f);
                owner.fallStart = (int)(owner.position.Y / 16f);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.38f, Volume = 0.85f }, owner.MountedCenter);
            }
            else
            {
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.72f, Volume = 0.96f }, _startWorld);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)_duration, 0f, 1f);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = owner.MountedCenter;
        _trailCount = keep + 1;

        if (Stage == 0)
        {
            Vector2 liveTarget = Projectile.owner == Main.myPlayer ? Main.MouseWorld : _cursorAnchor;
            Vector2 toLive = liveTarget - owner.MountedCenter;
            float distLive = toLive.Length();
            Vector2 dirLive = toLive.SafeNormalize(_dashAngle.ToRotationVector2());

            if (MathF.Abs(toLive.X) > 6f)
                _facing = toLive.X >= 0f ? 1 : -1;
            _dashAngle = dirLive.ToRotation();

            owner.ChangeDir(_facing);
            owner.gravity = 0f;
            owner.fullRotationOrigin = owner.Size * 0.5f;
            owner.fullRotation = _facing * MathHelper.TwoPi * 2f * t;

            float surgeStep = MathF.Min(distLive, MathHelper.Lerp(21f, 13f, t));
            if (surgeStep > 2f)
            {
                var moveRes = MeleeMotionHelper.SafeStepMove(owner, dirLive * surgeStep, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
                owner.velocity = new Vector2(
                    moveRes.HitWallX ? 0f : dirLive.X * 7.5f,
                    moveRes.HitWallY ? 0f : dirLive.Y * 7.5f
                );
            }
            else
            {
                owner.velocity *= 0.80f;
            }
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (_age % 2 == 0)
            {
                float fireAng = dirLive.ToRotation() + Main.rand.NextFloat(-0.22f, 0.22f);
                FireKnifeFan(owner, owner.MountedCenter, fireAng, 2, 0.26f, 29f, 0.46f);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item1 with { Pitch = 0.65f, Volume = 0.42f }, owner.MountedCenter);
            }
        }
        else if (Stage == 1)
        {
            owner.ChangeDir(_facing);
            owner.fullRotation = 0f;
            owner.immune = true;
            owner.immuneTime = Math.Max(owner.immuneTime, 8);
            owner.immuneNoBlink = true;

            Vector2 toGoal = _dashGoalWorld - owner.MountedCenter;
            float dist = toGoal.Length();
            float stepPx = MathF.Max(46f, dist / Math.Max(1, _duration - _age + 1));
            Vector2 move = toGoal.SafeNormalize(_dashAngle.ToRotationVector2()) * MathF.Min(dist, stepPx);
            var dashRes = MeleeMotionHelper.SafeStepMove(owner, move, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(dashRes.HitWallX ? 0f : _dashAngle.ToRotationVector2().X * 6.5f, dashRes.HitWallY ? 0f : _dashAngle.ToRotationVector2().Y * 6.5f);

            if (!_phase2FanFired && (_age >= _duration - 2 || dist <= 28f))
            {
                _phase2FanFired = true;
                FireKnifeFan(owner, owner.MountedCenter, _dashAngle, count: 7, totalSpreadRad: 1.05f, speed: 30f, damageMult: 0.62f);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.55f, Volume = 0.90f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 20, 10f, 36f, FrostCyan, GlacialWhite, 0.89f, 8, 16, 1.28f, coneAngle: _dashAngle, coneSpread: 1.15f);
                    ParticleSystem.SpawnBurst(EffectDrawing.GlacialFrostShardParticle, owner.MountedCenter, 14, 4f, 15f, 0.70f, 1.35f);
                }
            }
        }
        else if (Stage == 2)
        {
            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 toCur = Main.MouseWorld - owner.MountedCenter;
                if (toCur.LengthSquared() > 16f)
                    _facing = toCur.X >= 0f ? 1 : -1;
            }
            owner.ChangeDir(_facing);
            owner.fullRotationOrigin = owner.Size * 0.5f;
            owner.fullRotation = -_facing * MathHelper.TwoPi * 3f * t;
            owner.velocity.X = MathHelper.Lerp(owner.velocity.X, -_facing * 9.5f, 0.16f);
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (_age == 3 || _age == 14 || _age == 25)
            {
                if (_age > 3)
                    owner.velocity.Y = MathF.Min(owner.velocity.Y, -6.2f);

                float aimToCursor = Projectile.owner == Main.myPlayer
                    ? (Main.MouseWorld - owner.MountedCenter).SafeNormalize(new Vector2(_facing, 0f)).ToRotation()
                    : (_facing > 0 ? 0f : MathHelper.Pi);

                FireKnifeFan(owner, owner.MountedCenter, aimToCursor, count: 5, totalSpreadRad: 0.72f, speed: 30f, damageMult: 0.56f);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.48f + (_age / 33f) * 0.20f, Volume = 0.78f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 12, 8f, 26f, FrostCyan, GlacialWhite, 0.89f, 7, 14, 1.05f, coneAngle: aimToCursor, coneSpread: 0.90f);
                }
            }
        }
        else
        {
            owner.ChangeDir(_facing);
            owner.fullRotation = 0f;
            owner.gravity = 0f;

            if (!_stage3BlinkExecuted && _age >= 2)
            {
                _stage3BlinkExecuted = true;
                Vector2 blinkStart = owner.MountedCenter;
                Vector2 blinkTarget = Projectile.owner == Main.myPlayer ? Main.MouseWorld : _cursorAnchor;
                Vector2 toBlink = blinkTarget - blinkStart;
                float wantDist = Math.Clamp(toBlink.Length(), 160f, 460f);
                Vector2 blinkDir = toBlink.SafeNormalize(_dashAngle.ToRotationVector2());
                _dashAngle = blinkDir.ToRotation();
                _facing = blinkDir.X >= 0f ? 1 : -1;

                MeleeMotionHelper.SafeBlink(owner, blinkDir, wantDist, fallThroughPlatforms: true);
                Vector2 blinkEnd = owner.MountedCenter;
                owner.velocity = blinkDir * 4.5f;

                if (Projectile.owner == Main.myPlayer)
                {
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        blinkEnd,
                        Vector2.Zero,
                        ModContent.ProjectileType<GlacialFrostRiftSlash>(),
                        Projectile.damage,
                        4.5f,
                        Projectile.owner,
                        ai0: blinkStart.X,
                        ai1: blinkStart.Y
                    );
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.80f, Volume = 0.95f }, blinkEnd);
                    EffectDrawing.SpawnParallaxNeedleWave(blinkStart, 18, 10f, 34f, FrostCyan, GlacialWhite, 0.89f, 7, 15, 1.25f, coneAngle: _dashAngle, coneSpread: 1.0f);
                    EffectDrawing.SpawnParallaxNeedleWave(blinkEnd, 22, 10f, 38f, FrostCyan, GlacialWhite, 0.89f, 8, 16, 1.35f, coneAngle: _dashAngle + MathHelper.Pi, coneSpread: 1.15f);
                    ParticleSystem.SpawnBurst(EffectDrawing.GlacialFrostShardParticle, blinkEnd, 14, 4f, 15f, 0.72f, 1.35f);
                }
            }
            else
            {
                owner.velocity *= 0.86f;
            }
        }

        Projectile.Center = owner.MountedCenter;

        if (!Main.dedServ && _age % 2 == 0)
        {
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.GlacialFrostShardParticle : EffectDrawing.GlacialIceNeedleParticle,
                owner.MountedCenter + Main.rand.NextVector2Circular(14f, 16f),
                -owner.velocity * 0.22f + Main.rand.NextVector2Circular(2.5f, 2.5f),
                scaleMult: Main.rand.NextFloat(0.65f, 1.15f),
                lifetimeOverride: 13
            );
        }

        if (_age >= _duration)
        {
            owner.fullRotation = 0f;
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        if ((Stage == 1 || Stage == 3) && _age <= 14)
        {
            EffectDrawing.DrawMinaDashLaunchPortal(
                Main.spriteBatch,
                worldOrigin: _startWorld,
                dashAngle: _dashAngle,
                progress: _age / 14f,
                seed: Projectile.identity * 4.7f,
                isSuddenStrike: true,
                palette: GlacialDashPalette
            );
        }

        if (_trailCount >= 2 && Stage != 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: _trail[0],
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: Stage == 1 ? 42f : 28f,
                darkOutlineColor: CryoDark,
                primaryGlowColor: FrostCyan,
                coreGlowColor: GlacialWhite,
                opacity: 0.90f,
                darkAlpha: 0.56f
            );
        }

        return false;
    }
}
