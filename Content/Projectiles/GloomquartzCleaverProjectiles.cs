#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class GloomquartzEmpowerHoldout : ModProjectile
{
    public override string Texture => GloomquartzCleaver.AssetPath;

    private const int ChannelTicks = 195;       // 3.25 секунды (3.25 * 60)
    private const int PostBurstTicks = 16;
    private const int TotalTicks = ChannelTicks + PostBurstTicks;

    private static readonly Color ObsidianDark = new(16, 8, 26);
    private static readonly Color DeepAmethyst = new(168, 66, 255);
    private static readonly Color NeonLilac = new(226, 139, 255);
    private static readonly Color QuartzSpec = new(250, 242, 255);

    private int _age;
    private bool _empowered;
    private int ItemType => (int)Projectile.ai[0];
    private float BladeScale => 0.72f;
    private float BladeLength => 246f * BladeScale;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 950;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.velocity.X *= 0.88f;

        float channelT = MathHelper.Clamp(_age / (float)ChannelTicks, 0f, 1f);
        float lift = MathHelper.SmoothStep(0f, 18f, channelT);
        Projectile.Center = owner.MountedCenter + new Vector2(owner.direction * 10f, -lift);
        Projectile.rotation = -MathHelper.PiOver2;

        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, MathHelper.Pi - 0.12f * owner.direction);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, MathHelper.Pi + 0.12f * owner.direction);

        if (!Main.dedServ && !_empowered)
        {
            Vector2 bladeMid = Projectile.Center + new Vector2(0f, -BladeLength * 0.56f);
            Lighting.AddLight(bladeMid, new Vector3(0.75f, 0.28f, 1.25f) * (0.35f + 0.95f * channelT));

            int interval = channelT > 0.65f ? 2 : (channelT > 0.30f ? 3 : 5);
            if (_age % interval == 0)
            {
                float r = MathHelper.Lerp(70f, 165f, channelT);
                Vector2 off = Main.rand.NextVector2CircularEdge(r, r);
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.GloomquartzShardParticle : EffectDrawing.GloomquartzNeedleParticle,
                    bladeMid + off,
                    -off * (0.08f + 0.05f * channelT),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.15f + 0.45f * channelT),
                    lifetimeOverride: 16
                );
            }

            if (_age == 60 || _age == 120 || _age == 175)
            {
                float p = _age == 60 ? -0.35f : (_age == 120 ? -0.15f : 0.10f);
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = p, Volume = 0.62f }, bladeMid);
                EffectDrawing.SpawnParallaxNeedleWave(bladeMid, 12, 7f, 22f, DeepAmethyst, QuartzSpec, 0.89f, 7, 14, 0.95f);
            }
        }

        if (!_empowered && _age >= ChannelTicks)
        {
            _empowered = true;
            owner.GetModPlayer<GloomquartzPlayer>().ActivateEmpower();

            if (!Main.dedServ)
            {
                Vector2 bladeMid = Projectile.Center + new Vector2(0f, -BladeLength * 0.56f);
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.18f, Volume = 0.95f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.12f, Volume = 0.68f }, owner.MountedCenter);

                EffectDrawing.SpawnParallaxNeedleWave(bladeMid, 32, 12f, 44f, NeonLilac, QuartzSpec, 0.89f, 10, 20, 1.45f);
                ParticleSystem.SpawnBurst(EffectDrawing.GloomquartzShardParticle, bladeMid, 24, 4.5f, 17f, 0.85f, 1.65f);

                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        bladeMid, -Vector2.UnitY, 5.8f, 9f, 11, 850f
                    ));
                }
            }
        }

        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(GloomquartzCleaver.GlowAssetPath).Value;
        float time = Main.GlobalTimeWrappedHourly;

        bool flip = owner.direction < 0;
        Vector2 origin = new(58f, flip ? (tex.Height - 199f) : 199f);
        const float tipAngle = -0.7755f;
        float rot = -MathHelper.PiOver2 + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 bladeMid = Projectile.Center + new Vector2(0f, -BladeLength * 0.56f);
        float channelT = MathHelper.Clamp(_age / (float)ChannelTicks, 0f, 1f);
        float postFade = _empowered
            ? 1f - MathHelper.Clamp((_age - ChannelTicks) / (float)PostBurstTicks, 0f, 1f)
            : 1f;
        float env = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(channelT / 0.10f, 0f, 1f)) * postFade;

        Vector2 jitter = !_empowered && channelT > 0.35f
            ? Main.rand.NextVector2Circular(2.6f * channelT, 2.6f * channelT)
            : Vector2.Zero;

        EffectDrawing.DrawAccretionVortex(
            worldCenter: bladeMid,
            diameterPx: MathHelper.Lerp(78f, 210f, channelT),
            intensity: (0.45f + 0.70f * channelT) * env,
            suctionSpeed: 1.8f + 2.4f * channelT,
            darkColor: ObsidianDark,
            primaryColor: DeepAmethyst,
            coreColor: QuartzSpec
        );

        EffectDrawing.DrawVortexSuctionArms(
            Main.spriteBatch,
            bladeMid - Main.screenPosition,
            time * (1.4f + 1.6f * channelT),
            armCount: 5,
            outerRadiusPx: MathHelper.Lerp(48f, 128f, channelT),
            innerRadiusPx: 10f,
            twistRadians: 2.8f,
            maxThicknessPx: 4.5f + 3.2f * channelT,
            darkColor: ObsidianDark,
            glowColor: NeonLilac,
            coreColor: QuartzSpec,
            opacity: (0.55f + 0.40f * channelT) * env
        );

        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
            bladeMid,
            radiusPx: MathHelper.Lerp(42f, 108f, channelT),
            spinZ: time * (2.5f + 3.5f * channelT),
            pitchX: 1.16f,
            yawY: 0.24f,
            rollAfterZ: 0f,
            tint: NeonLilac * (0.85f * env),
            additive: true
        );

        if (channelT > 0.45f)
        {
            float ring2T = (channelT - 0.45f) / 0.55f;
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                bladeMid,
                radiusPx: MathHelper.Lerp(32f, 84f, ring2T),
                spinZ: -time * (3.8f + 2.5f * ring2T),
                pitchX: 0.65f,
                yawY: -0.72f,
                rollAfterZ: 0.4f,
                tint: QuartzSpec * (0.68f * ring2T * env),
                additive: true
            );
        }

        Vector2 screenPos = Projectile.Center - Main.screenPosition + jitter;
        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, rot, origin, BladeScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(DeepAmethyst, 1.4f + 1.6f * channelT), rot, origin, BladeScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(QuartzSpec, 0.35f + 0.95f * channelT), rot, origin, BladeScale, fx);

        if (channelT > 0.25f)
        {
            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch,
                (Projectile.Center + new Vector2(0f, -24f)) - Main.screenPosition,
                (Projectile.Center + new Vector2(0f, -BladeLength)) - Main.screenPosition,
                seed: MathF.Floor(time * 22f) * 5.3f + Projectile.identity,
                thicknessPx: (2.4f + 3.2f * channelT) * env,
                maxDisplacementPx: 12f + 14f * channelT,
                opacity: 0.94f * env,
                darkShadowColor: ObsidianDark,
                primaryGlowColor: NeonLilac,
                coreColor: QuartzSpec,
                spawnBranches: channelT > 0.55f
            );
        }

        if (!_empowered && Projectile.owner == Main.myPlayer)
        {
            EffectDrawing.DrawMeleeChargeBar(
                Main.spriteBatch,
                owner.Bottom + new Vector2(0f, 18f),
                channelT,
                widthPx: 68f,
                darkColor: ObsidianDark,
                fillColor: NeonLilac,
                coreColor: QuartzSpec
            );
        }

        if (_empowered)
        {
            float burstT = MathHelper.Clamp((_age - ChannelTicks) / (float)PostBurstTicks, 0f, 1f);
            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                bladeMid - Main.screenPosition,
                diameterPx: MathHelper.Lerp(110f, 340f, burstT),
                rotation: time * 2.2f,
                outerColor: ObsidianDark,
                innerColor: DeepAmethyst,
                coreColor: QuartzSpec,
                intensity: 1.10f * (1f - burstT * burstT),
                rayDensity: 1.55f,
                coreRadius: 0.16f
            );
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: bladeMid - Main.screenPosition,
                forwardRotation: -MathHelper.PiOver2,
                progress: burstT,
                maxLengthPx: 320f,
                maxThicknessPx: 24f,
                darkColor: ObsidianDark,
                glowColor: NeonLilac,
                coreColor: QuartzSpec,
                opacity: 1f - burstT * burstT,
                crossRatio: 0.78f
            );
        }

        return false;
    }
}

public sealed class GloomquartzCleaverHoldout : ModProjectile
{
    public override string Texture => GloomquartzCleaver.AssetPath;

    private const int BaseLmbFullChargeTicks = 90;
    private const int MinReleaseTicks = 14;

    private const int VerticalSwingTicks = 22;
    private const int ThrustSwingTicks = 18;
    private const int DoubleSpinSwingTicks = 28;

    private static readonly Color ObsidianDark = new(16, 8, 26);
    private static readonly Color DeepAmethyst = new(168, 66, 255);
    private static readonly Color NeonLilac = new(226, 139, 255);
    private static readonly Color QuartzSpec = new(250, 242, 255);

    private static readonly EffectDrawing.SwingTrailProfile HeavyQuartzTrail = new(
        OuterColor: ObsidianDark,
        MidColor: DeepAmethyst,
        CoreColor: QuartzSpec,
        InnerRadiusRatio: 0.22f,
        OuterRadiusRatio: 1.38f,
        ArcLengthRadians: 4.85f,
        Opacity: 0.98f
    );

    private static readonly EffectDrawing.SwingTrailProfile DoubleSpinQuartzTrail = HeavyQuartzTrail with
    {
        MidColor = NeonLilac,
        OuterRadiusRatio = 1.42f,
        ArcLengthRadians = 6.20f
    };

    private static readonly EffectDrawing.SilkSteelTrailProfile QuartzSilkTrail = new(
        OuterInkColor: ObsidianDark,
        MidSteelColor: NeonLilac,
        CoreEdgeColor: QuartzSpec,
        InnerRadiusRatio: 0.48f,
        OuterRadiusRatio: 1.32f,
        ArcLengthRadians: 3.80f,
        FlowSpeed: 2.5f,
        InkTurbulence: 0.88f,
        SilkThreadDensity: 28f,
        EdgeSharpness: 6.4f,
        Opacity: 0.88f
    );

    private bool IsEmpoweredCast => Projectile.ai[0] > 0.5f;
    private int ItemType => (int)Projectile.ai[1];
    private int ComboStep => IsEmpoweredCast ? (int)Projectile.ai[2] : 0;

    private int ActiveSwingDuration => ComboStep switch
    {
        1 => ThrustSwingTicks,
        2 => DoubleSpinSwingTicks,
        _ => VerticalSwingTicks
    };

    private int _scaledMaxChargeTicks = BaseLmbFullChargeTicks;
    private bool _releasing;
    private int _chargeTicks;
    private float _lockedChargeRatio;
    private int _swingTicks;
    private int _hitstopTimer;
    private int _facing = 1;
    private float _aimAngle;
    private float _bladeAngle;
    private float _thrustExtendPx;
    private bool _fullChargeChimed;
    private bool _peakEffectTriggered;
    private bool _secondSpinBurstTriggered;
    private bool _recoilHopApplied;

    private float BladeScale => 0.72f;
    private float BladeLength => 246f * BladeScale;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1100;
    }

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 60;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (!_releasing)
            return false;

        float t = _swingTicks / (float)ActiveSwingDuration;
        if (ComboStep == 2)
            return (t >= 0.05f && t <= 0.90f) ? null : false;

        return (t >= 0.08f && t <= 0.74f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_releasing)
            return false;

        Player owner = Main.player[Projectile.owner];
        Vector2 dir = _bladeAngle.ToRotationVector2();

        // +25% области поражения меча без изменения размера самого спрайта!
        const float HitAreaMult = 1.25f;

        if (ComboStep == 1)
        {
            float reach = (BladeLength * 1.48f + _thrustExtendPx) * HitAreaMult;
            float contact = 0f;
            return Collision.CheckAABBvLineCollision(
                targetHitbox.TopLeft(),
                targetHitbox.Size(),
                owner.MountedCenter - dir * 16f,
                owner.MountedCenter + dir * reach,
                68f * HitAreaMult,
                ref contact
            );
        }

        if (ComboStep == 2)
        {
            Vector2 nearest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            float rx = BladeLength * 1.36f * HitAreaMult;
            float ry = BladeLength * 0.65f * HitAreaMult;
            Vector2 d = nearest - Projectile.Center;
            return (d.X * d.X) / (rx * rx) + (d.Y * d.Y) / (ry * ry) <= 1f;
        }

        float vReach = BladeLength * MathHelper.Lerp(1.12f, 1.58f, _lockedChargeRatio) * HitAreaMult;
        float vWidth = MathHelper.Lerp(64f, 134f, _lockedChargeRatio) * HitAreaMult;
        float c0 = 0f;
        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), owner.MountedCenter, owner.MountedCenter + dir * vReach, vWidth, ref c0))
            return true;

        if (_lockedChargeRatio >= 0.55f)
        {
            Vector2 slamCenter = owner.MountedCenter + _aimAngle.ToRotationVector2() * (BladeLength * 1.05f);
            float areaRadius = MathHelper.Lerp(165f, 290f, _lockedChargeRatio) * HitAreaMult;
            Vector2 nearest = Vector2.Clamp(slamCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearest, slamCenter) <= areaRadius * areaRadius;
        }

        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float empowerMult = IsEmpoweredCast ? 1.25f : 1.0f;
        float chargeScale = MathHelper.Lerp(1.15f, 3.15f, _lockedChargeRatio * _lockedChargeRatio);

        if (ComboStep == 1)
        {
            modifiers.SourceDamage *= chargeScale * empowerMult * 1.12f;
            modifiers.ArmorPenetration += 18;
            modifiers.Knockback *= 1.45f;
        }
        else if (ComboStep == 2)
        {
            modifiers.SourceDamage *= chargeScale * empowerMult * 0.78f;
            modifiers.ArmorPenetration += 14;
        }
        else
        {
            modifiers.SourceDamage *= chargeScale * empowerMult;
            modifiers.ArmorPenetration += (int)MathF.Round(6f + 14f * _lockedChargeRatio);
        }

        if (_lockedChargeRatio >= 0.95f)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (_hitstopTimer == 0 && ComboStep != 2)
            _hitstopTimer = _lockedChargeRatio >= 0.85f ? 4 : 2;

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 16, 9f, 30f, DeepAmethyst, QuartzSpec, 0.89f, 8, 17, 1.25f,
                coneAngle: _aimAngle, coneSpread: 1.25f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.GloomquartzShardParticle, target.Center, 12, 4f, 15f, 0.80f, 1.50f);
        }
    }

    private void ApplyHeavyWeaponHop(Player owner, float extraUpward = 0f, float forwardBoost = 0f)
    {
        if (_recoilHopApplied)
            return;
        _recoilHopApplied = true;

        float hopVelY = -(4.8f + 1.4f * _lockedChargeRatio + extraUpward);
        owner.velocity.Y = Math.Min(owner.velocity.Y, hopVelY);
        if (forwardBoost != 0f)
            owner.velocity.X += _facing * forwardBoost;
        owner.fallStart = (int)(owner.position.Y / 16f);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 6;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (_hitstopTimer > 0)
        {
            _hitstopTimer--;
            owner.ChangeDir(_facing);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.16f * _facing);
            Projectile.Center = owner.MountedCenter;
            return;
        }

        if (!_releasing)
        {
            if (_chargeTicks == 0)
            {
                int baseCharge = IsEmpoweredCast
                    ? (int)MathF.Round(BaseLmbFullChargeTicks / 1.5f)
                    : BaseLmbFullChargeTicks;
                _scaledMaxChargeTicks = MeleeChargeHelper.GetScaledChargeTicks(owner, baseCharge, DamageClass.Melee);
            }

            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 toCursor = Main.MouseWorld - owner.MountedCenter;
                _aimAngle = toCursor.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
                _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            }
            else if (_chargeTicks == 0)
            {
                _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
                _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            }

            owner.ChangeDir(_facing);
            _chargeTicks++;
            owner.velocity.X *= 0.94f;

            float chargeRatio = MathHelper.Clamp(_chargeTicks / (float)Math.Max(1, _scaledMaxChargeTicks), 0f, 1f);
            float baseForward = _facing > 0 ? 0f : MathHelper.Pi;

            if (ComboStep == 1)
            {
                _bladeAngle = _aimAngle;
                Projectile.Center = owner.MountedCenter - _aimAngle.ToRotationVector2() * (14f + 22f * chargeRatio);
            }
            else if (ComboStep == 2)
            {
                _bladeAngle = baseForward + MathHelper.Lerp(2.15f, 2.85f, MathHelper.SmoothStep(0f, 1f, chargeRatio)) * _facing;
                Projectile.Center = owner.MountedCenter + new Vector2(-_facing * 8f, 2f);
            }
            else
            {
                _bladeAngle = baseForward + MathHelper.Lerp(-1.65f, -2.55f, MathHelper.SmoothStep(0f, 1f, chargeRatio)) * _facing;
                Projectile.Center = owner.MountedCenter + new Vector2(-_facing * (4f + 6f * chargeRatio), -4f);
            }

            Projectile.rotation = _bladeAngle;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.18f * _facing);

            if (!Main.dedServ)
            {
                Lighting.AddLight(Projectile.Center, new Vector3(0.75f, 0.28f, 1.15f) * (0.45f + 0.85f * chargeRatio));

                int interval = chargeRatio > 0.6f ? 3 : 5;
                if (_chargeTicks % interval == 0)
                {
                    Vector2 bladeMid = Projectile.Center + _bladeAngle.ToRotationVector2() * (BladeLength * 0.62f);
                    Vector2 offset = Main.rand.NextVector2CircularEdge(68f + 42f * chargeRatio, 68f + 42f * chargeRatio);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(2) ? EffectDrawing.GloomquartzShardParticle : EffectDrawing.GloomquartzNeedleParticle,
                        bladeMid + offset,
                        -offset * 0.11f,
                        scaleMult: Main.rand.NextFloat(0.65f, 1.15f + 0.35f * chargeRatio),
                        lifetimeOverride: 14
                    );
                }

                if (!_fullChargeChimed && _chargeTicks >= _scaledMaxChargeTicks)
                {
                    _fullChargeChimed = true;
                    Vector2 bladeMid = Projectile.Center + _bladeAngle.ToRotationVector2() * (BladeLength * 0.60f);
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = IsEmpoweredCast ? 0.22f : 0.08f, Volume = 0.85f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(bladeMid, 16, 8f, 26f, NeonLilac, QuartzSpec, 0.89f, 8, 15, 1.05f);
                    ParticleSystem.SpawnBurst(EffectDrawing.GloomquartzShardParticle, bladeMid, 12, 3.5f, 12f, 0.80f, 1.40f);
                }
            }

            bool holding = Projectile.owner == Main.myPlayer
                ? Main.mouseLeft && !Main.mapFullscreen && !owner.mouseInterface
                : owner.channel;

            if ((!holding && _chargeTicks >= MinReleaseTicks) || _chargeTicks >= _scaledMaxChargeTicks)
            {
                _releasing = true;
                _lockedChargeRatio = chargeRatio;
                _swingTicks = 0;

                if (ComboStep == 2)
                    Projectile.localNPCHitCooldown = 11;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f - 0.12f * chargeRatio, Volume = 0.95f }, owner.MountedCenter);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            owner.MountedCenter, _aimAngle.ToRotationVector2(), 3.6f + 5.2f * chargeRatio, 8f, 10, 850f
                        ));
                    }
                }
            }
            return;
        }

        _swingTicks++;
        int duration = ActiveSwingDuration;
        float t = MathHelper.Clamp(_swingTicks / (float)duration, 0f, 1f);
        owner.ChangeDir(_facing);

        if (ComboStep == 1)
        {
            float thrustCurve = t < 0.45f
                ? 1f - MathF.Pow(1f - (t / 0.45f), 2.8f)
                : 1f - MathF.Pow((t - 0.45f) / 0.55f, 1.6f);

            _bladeAngle = _aimAngle;
            _thrustExtendPx = thrustCurve * (88f + 56f * _lockedChargeRatio);
            Projectile.rotation = _bladeAngle;
            Projectile.Center = owner.MountedCenter + _aimAngle.ToRotationVector2() * _thrustExtendPx;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.14f * _facing);

            if (_swingTicks <= 6)
            {
                Vector2 push = _aimAngle.ToRotationVector2() * 14f;
                MeleeMotionHelper.SafeStepMove(owner, push, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            }

            if (!_peakEffectTriggered && _swingTicks == 5)
            {
                _peakEffectTriggered = true;
                ApplyHeavyWeaponHop(owner, extraUpward: 0.4f, forwardBoost: 2.2f);

                if (!Main.dedServ)
                {
                    Vector2 tipWorld = Projectile.Center + _aimAngle.ToRotationVector2() * (BladeLength * 1.05f);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f, Volume = 0.95f }, tipWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(
                        tipWorld, 26, 12f, 44f, NeonLilac, QuartzSpec, 0.89f, 9, 18, 1.42f,
                        coneAngle: _aimAngle, coneSpread: 0.85f
                    );
                    ParticleSystem.SpawnBurst(EffectDrawing.GloomquartzShardParticle, tipWorld, 16, 4f, 16f, 0.85f, 1.55f);
                }
            }
        }
        else if (ComboStep == 2)
        {
            float baseForward = _facing > 0 ? 0f : MathHelper.Pi;
            _bladeAngle = baseForward + (2.65f - MathHelper.TwoPi * 2f * t) * _facing;
            Projectile.rotation = _bladeAngle;
            Projectile.Center = owner.MountedCenter + new Vector2(_facing * 18f, 0f);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.16f * _facing);

            if (_swingTicks <= duration - 5)
            {
                Vector2 step = new(_facing * 7.8f, 0f);
                MeleeMotionHelper.SafeStepMove(owner, step, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            }

            if (!_peakEffectTriggered && _swingTicks == 6)
            {
                _peakEffectTriggered = true;
                ApplyHeavyWeaponHop(owner, extraUpward: 0.8f, forwardBoost: 2.5f);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.10f, Volume = 0.95f }, Projectile.Center);
                    EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 18, 9f, 32f, DeepAmethyst, QuartzSpec, 0.89f, 8, 16, 1.25f);
                }
            }

            if (!_secondSpinBurstTriggered && _swingTicks == duration / 2)
            {
                _secondSpinBurstTriggered = true;
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.08f, Volume = 0.95f }, Projectile.Center);
                    EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 22, 10f, 38f, NeonLilac, QuartzSpec, 0.89f, 9, 18, 1.38f);
                    ParticleSystem.SpawnBurst(EffectDrawing.GloomquartzShardParticle, Projectile.Center, 14, 4f, 16f, 0.80f, 1.55f);
                }
            }
        }
        else
        {
            float swingCurve = t < 0.62f ? MathF.Pow(t / 0.62f, 2.15f) : 1f;
            float forward = _facing > 0 ? 0f : MathHelper.Pi;
            _bladeAngle = forward + MathHelper.Lerp(-2.55f, 1.55f, swingCurve) * _facing;
            float extend = MathF.Sin(Math.Min(1f, t / 0.72f) * MathHelper.Pi) * (24f + 22f * _lockedChargeRatio);

            Projectile.rotation = _bladeAngle;
            Projectile.Center = owner.MountedCenter + _aimAngle.ToRotationVector2() * extend;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.16f * _facing);

            if (!_peakEffectTriggered && _swingTicks == 8)
            {
                _peakEffectTriggered = true;
                ApplyHeavyWeaponHop(owner, extraUpward: 0.2f, forwardBoost: 1.4f);

                if (!Main.dedServ)
                {
                    Vector2 slamCenter = owner.MountedCenter + _aimAngle.ToRotationVector2() * (BladeLength * 0.92f);
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 0.82f }, slamCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(slamCenter, 30, 12f, 46f, DeepAmethyst, QuartzSpec, 0.89f, 10, 22, 1.48f);
                    ParticleSystem.SpawnBurst(EffectDrawing.GloomquartzShardParticle, slamCenter, 22, 4.5f, 18f, 0.85f, 1.70f);
                }
            }
        }

        if (_swingTicks >= duration)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(GloomquartzCleaver.GlowAssetPath).Value;
        float time = Main.GlobalTimeWrappedHourly;

        bool flip = _facing < 0;
        Vector2 origin = new(58f, flip ? (tex.Height - 199f) : 199f);
        const float tipAngle = -0.7755f;
        float rot = _bladeAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        float chargeRatio = _releasing
            ? _lockedChargeRatio
            : MathHelper.Clamp(_chargeTicks / (float)Math.Max(1, _scaledMaxChargeTicks), 0f, 1f);

        Vector2 jitter = !_releasing && chargeRatio > 0.25f
            ? Main.rand.NextVector2Circular(2.4f * chargeRatio, 2.4f * chargeRatio)
            : Vector2.Zero;

        Vector2 bladeDir = _bladeAngle.ToRotationVector2();
        Vector2 bladeMid = Projectile.Center + bladeDir * (BladeLength * 0.52f);

        if (_releasing)
        {
            float t = MathHelper.Clamp(_swingTicks / (float)ActiveSwingDuration, 0f, 1f);
            float fade = t < 0.68f ? 1f : 1f - ((t - 0.68f) / 0.32f);

            if (ComboStep == 1)
            {
                Vector2 lanceMid = Projectile.Center + bladeDir * (BladeLength * 0.85f);

                EffectDrawing.DrawArcanePrismSlash(
                    Main.spriteBatch,
                    worldCenter: lanceMid,
                    rotation: _bladeAngle,
                    lengthPx: BladeLength * (1.75f + 0.45f * chargeRatio),
                    widthPx: (72f + 36f * chargeRatio) * fade,
                    opacity: 0.90f * fade,
                    seed: Projectile.identity * 4.3f,
                    darkColor: ObsidianDark,
                    facetColor: DeepAmethyst,
                    specColor: QuartzSpec,
                    facetDensity: 5.5f,
                    shimmerSpeed: 6.5f,
                    shatter: 0.65f
                );

                EffectDrawing.Draw3DGyroscopeQuad(
                    Main.spriteBatch,
                    EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                    Projectile.Center + bladeDir * 42f,
                    radiusPx: 74f + 46f * t,
                    spinZ: time * 5.2f,
                    pitchX: 0f,
                    yawY: 1.18f,
                    rollAfterZ: _bladeAngle,
                    tint: NeonLilac * (0.85f * fade),
                    additive: true
                );

                EffectDrawing.DrawUltraHDLightning(
                    Main.spriteBatch,
                    Projectile.Center - Main.screenPosition,
                    (Projectile.Center + bladeDir * (BladeLength * 1.55f)) - Main.screenPosition,
                    seed: MathF.Floor(time * 26f) * 5.7f + Projectile.identity,
                    thicknessPx: 4.8f * fade,
                    maxDisplacementPx: 20f,
                    opacity: 0.96f * fade,
                    darkShadowColor: ObsidianDark,
                    primaryGlowColor: NeonLilac,
                    coreColor: QuartzSpec,
                    spawnBranches: true
                );

                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: (Projectile.Center + bladeDir * (BladeLength * 1.15f)) - Main.screenPosition,
                    forwardRotation: _bladeAngle,
                    progress: t,
                    maxLengthPx: 340f,
                    maxThicknessPx: 24f,
                    darkColor: ObsidianDark,
                    glowColor: NeonLilac,
                    coreColor: QuartzSpec,
                    opacity: fade,
                    crossRatio: 0.45f
                );
            }
            else if (ComboStep == 2)
            {
                EffectDrawing.DrawSwingTrail(
                    pivotWorldPos: Projectile.Center,
                    currentAngle: _bladeAngle,
                    swingDirection: -_facing,
                    bladeLength: BladeLength * 1.32f,
                    perspectiveTilt: 0.78f,
                    profile: DoubleSpinQuartzTrail,
                    fadeMultiplier: fade,
                    customTiltScaleY: 0.34f
                );
                EffectDrawing.DrawSilkSteelTrail(
                    pivotWorldPos: Projectile.Center,
                    currentAngle: _bladeAngle,
                    swingDirection: -_facing,
                    bladeLength: BladeLength * 1.24f,
                    perspectiveTilt: 0.78f,
                    profile: QuartzSilkTrail,
                    fadeMultiplier: fade
                );

                EffectDrawing.Draw3DGyroscopeQuad(
                    Main.spriteBatch,
                    EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                    Projectile.Center,
                    radiusPx: BladeLength * 1.14f,
                    spinZ: _bladeAngle,
                    pitchX: 1.22f,
                    yawY: 0f,
                    rollAfterZ: 0f,
                    tint: NeonLilac * (0.78f * fade),
                    additive: true
                );

                EffectDrawing.DrawArcanePrismSlash(
                    Main.spriteBatch,
                    worldCenter: bladeMid,
                    rotation: _bladeAngle,
                    lengthPx: BladeLength * 1.30f,
                    widthPx: 54f * fade,
                    opacity: 0.82f * fade,
                    seed: Projectile.identity * 7.7f,
                    darkColor: ObsidianDark,
                    facetColor: DeepAmethyst,
                    specColor: QuartzSpec,
                    facetDensity: 5.5f,
                    shimmerSpeed: 7.2f,
                    shatter: 0.55f
                );
            }
            else
            {
                EffectDrawing.DrawSwingTrail(
                    pivotWorldPos: Projectile.Center,
                    currentAngle: _bladeAngle,
                    swingDirection: _facing,
                    bladeLength: BladeLength * (1.14f + 0.28f * chargeRatio),
                    perspectiveTilt: 0.14f,
                    profile: HeavyQuartzTrail,
                    fadeMultiplier: fade
                );

                EffectDrawing.DrawArcanePrismSlash(
                    Main.spriteBatch,
                    worldCenter: Projectile.Center + bladeDir * (BladeLength * 0.68f),
                    rotation: _bladeAngle,
                    lengthPx: BladeLength * (1.26f + 0.36f * chargeRatio),
                    widthPx: (52f + 44f * chargeRatio) * fade,
                    opacity: 0.88f * fade,
                    seed: Projectile.identity * 6.3f,
                    darkColor: ObsidianDark,
                    facetColor: DeepAmethyst,
                    specColor: QuartzSpec,
                    facetDensity: 5.2f,
                    shimmerSpeed: 6.0f,
                    shatter: 0.35f + 0.45f * chargeRatio
                );

                if (_swingTicks >= 7)
                {
                    float slamT = MathHelper.Clamp((_swingTicks - 7) / (float)(ActiveSwingDuration - 7), 0f, 1f);
                    float slamFade = 1f - slamT * slamT;
                    Vector2 slamCenter = owner.MountedCenter + _aimAngle.ToRotationVector2() * (BladeLength * 0.92f);

                    EffectDrawing.DrawSapphireRays(
                        Main.spriteBatch,
                        slamCenter - Main.screenPosition,
                        diameterPx: MathHelper.Lerp(160f, 440f * (0.65f + 0.35f * chargeRatio), slamT),
                        rotation: time * 1.8f,
                        outerColor: ObsidianDark,
                        innerColor: DeepAmethyst,
                        coreColor: QuartzSpec,
                        intensity: 1.15f * slamFade,
                        rayDensity: 1.45f,
                        coreRadius: 0.16f
                    );

                    EffectDrawing.DrawSharpCrossFlare(
                        screenPos: slamCenter - Main.screenPosition,
                        forwardRotation: _aimAngle,
                        progress: slamT,
                        maxLengthPx: 340f * (0.65f + 0.35f * chargeRatio),
                        maxThicknessPx: 26f,
                        darkColor: ObsidianDark,
                        glowColor: NeonLilac,
                        coreColor: QuartzSpec,
                        opacity: slamFade,
                        crossRatio: 0.65f
                    );
                }
            }
        }
        else if (chargeRatio > 0.10f)
        {
            EffectDrawing.DrawAccretionVortex(
                worldCenter: bladeMid,
                diameterPx: 70f + 82f * chargeRatio,
                intensity: 0.78f * chargeRatio,
                suctionSpeed: 1.8f + 1.8f * chargeRatio,
                darkColor: ObsidianDark,
                primaryColor: IsEmpoweredCast ? NeonLilac : DeepAmethyst,
                coreColor: QuartzSpec
            );

            EffectDrawing.DrawVortexSuctionArms(
                Main.spriteBatch,
                bladeMid - Main.screenPosition,
                time * (1.3f + 0.9f * chargeRatio),
                armCount: 4,
                outerRadiusPx: 42f + 46f * chargeRatio,
                innerRadiusPx: 8f,
                twistRadians: 2.5f,
                maxThicknessPx: 4.5f + 2.5f * chargeRatio,
                darkColor: ObsidianDark,
                glowColor: NeonLilac,
                coreColor: QuartzSpec,
                opacity: 0.80f * chargeRatio
            );

            // Мягкая кристаллическая аура строго в габаритах лезвия (без торчащего фиолетового лазера)
            EffectDrawing.DrawArcanePrismSlash(
                Main.spriteBatch,
                worldCenter: bladeMid,
                rotation: _bladeAngle,
                lengthPx: BladeLength * 0.84f,
                widthPx: 26f + 22f * chargeRatio,
                opacity: 0.54f * chargeRatio,
                seed: Projectile.identity * 3.9f,
                darkColor: ObsidianDark,
                facetColor: DeepAmethyst,
                specColor: QuartzSpec,
                facetDensity: 4.8f,
                shimmerSpeed: 4.2f + 4.0f * chargeRatio,
                shatter: chargeRatio * 0.45f
            );

            if (chargeRatio >= 0.45f)
            {
                EffectDrawing.Draw3DGyroscopeQuad(
                    Main.spriteBatch,
                    EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                    bladeMid,
                    radiusPx: 36f + 44f * chargeRatio,
                    spinZ: time * 3.8f,
                    pitchX: 0.82f,
                    yawY: 0.45f,
                    rollAfterZ: _bladeAngle,
                    tint: NeonLilac * (0.72f * chargeRatio),
                    additive: true
                );

                Vector2 p0 = (Projectile.Center + bladeDir * (BladeLength * 0.18f)) - Main.screenPosition;
                Vector2 p1 = (Projectile.Center + bladeDir * (BladeLength * 0.88f)) - Main.screenPosition;
                EffectDrawing.DrawUltraHDLightning(
                    Main.spriteBatch,
                    p0,
                    p1,
                    seed: MathF.Floor(time * 22f) * 4.7f + Projectile.identity,
                    thicknessPx: 2.8f + 2.6f * chargeRatio,
                    maxDisplacementPx: 14f + 12f * chargeRatio,
                    opacity: 0.92f * chargeRatio,
                    darkShadowColor: ObsidianDark,
                    primaryGlowColor: NeonLilac,
                    coreColor: QuartzSpec,
                    spawnBranches: true
                );
            }
        }

        Vector2 screenPos = Projectile.Center - Main.screenPosition + jitter;
        Vector2 drawScale = ComboStep == 2 && _releasing
            ? new Vector2(BladeScale * 1.12f, BladeScale * 0.54f)
            : new Vector2(BladeScale, BladeScale);

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, rot, origin, drawScale, fx);
        float empowerGlow = IsEmpoweredCast ? 0.85f : 0f;
        float glowBoost = 1.25f + 1.35f * chargeRatio + empowerGlow;
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(DeepAmethyst, glowBoost), rot, origin, drawScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(QuartzSpec, 0.45f + 0.75f * chargeRatio + empowerGlow * 0.4f), rot, origin, drawScale, fx);

        if (!_releasing && Projectile.owner == Main.myPlayer)
        {
            EffectDrawing.DrawMeleeChargeBar(
                Main.spriteBatch,
                owner.Bottom + new Vector2(0f, 18f),
                chargeRatio,
                widthPx: IsEmpoweredCast ? 58f : 48f,
                darkColor: ObsidianDark,
                fillColor: IsEmpoweredCast ? NeonLilac : DeepAmethyst,
                coreColor: QuartzSpec
            );
        }

        return false;
    }
}
