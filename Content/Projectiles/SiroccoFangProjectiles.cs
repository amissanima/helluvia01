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

/// <summary>
/// Чистый изогнутый песчано-оазисный полумесяц Sirocco Fang:
/// - Симметричные парные шейдерные дуги DrawSwingTrail + DrawSilkSteelTrail (бритвенно-острый нос, плавное сужение в оба рога);
/// - Две 17-точечные ленты DrawCurvedRibbonMesh по точной окружности полумесяца;
/// - Два тонких шлейфа от кончиков рогов вместо мутного центрального конуса.
/// </summary>
public sealed class SiroccoSandWave : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int WingTrailCap = 12;
    private readonly Vector2[] _upperWingTrail = new Vector2[WingTrailCap];
    private readonly Vector2[] _lowerWingTrail = new Vector2[WingTrailCap];
    private int _wingTrailCount;

    private static readonly Color BasaltDark = new(24, 14, 8);
    private static readonly Color SandAmber = new(248, 174, 56);
    private static readonly Color OasisCyan = new(44, 236, 218);
    private static readonly Color SunCrest = new(255, 248, 224);

    private static readonly EffectDrawing.SwingTrailProfile CrescentOuterTrail = new(
        OuterColor: BasaltDark,
        MidColor: SandAmber,
        CoreColor: SunCrest,
        InnerRadiusRatio: 0.58f,
        OuterRadiusRatio: 1.05f,
        ArcLengthRadians: 0.96f,
        Opacity: 0.96f
    );

    private static readonly EffectDrawing.SwingTrailProfile CrescentInnerCyanTrail = new(
        OuterColor: new Color(16, 48, 48),
        MidColor: OasisCyan,
        CoreColor: SunCrest,
        InnerRadiusRatio: 0.80f,
        OuterRadiusRatio: 1.03f,
        ArcLengthRadians: 0.86f,
        Opacity: 0.94f
    );

    private static readonly EffectDrawing.SilkSteelTrailProfile CrescentSilkTrail = new(
        OuterInkColor: BasaltDark,
        MidSteelColor: OasisCyan,
        CoreEdgeColor: SunCrest,
        InnerRadiusRatio: 0.72f,
        OuterRadiusRatio: 1.02f,
        ArcLengthRadians: 0.88f,
        FlowSpeed: 2.8f,
        InkTurbulence: 0.80f,
        SilkThreadDensity: 26f,
        EdgeSharpness: 6.8f,
        Opacity: 0.82f
    );

    private bool IsLongRmbSlash => Projectile.ai[0] > 0.5f;
    private int _age;
    private int _maxLife;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 850;
    }

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 6;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
        Projectile.timeLeft = 40;
    }

    private float CurrentArcRadius => IsLongRmbSlash ? 104f : 78f;

    public override void AI()
    {
        if (_age == 0)
        {
            _maxLife = IsLongRmbSlash ? 34 : 24;
            Projectile.timeLeft = _maxLife;
        }

        _age++;
        Projectile.velocity *= IsLongRmbSlash ? 0.978f : 0.962f;
        if (Projectile.velocity.LengthSquared() > 0.25f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        float radius = CurrentArcRadius;
        Vector2 fwd = Projectile.rotation.ToRotationVector2();
        Vector2 arcPivot = Projectile.Center - fwd * (radius * 0.78f);
        float hornAngle = 0.88f;
        Vector2 upperHorn = arcPivot + (Projectile.rotation - hornAngle).ToRotationVector2() * (radius * 0.94f);
        Vector2 lowerHorn = arcPivot + (Projectile.rotation + hornAngle).ToRotationVector2() * (radius * 0.94f);

        int keep = Math.Min(_wingTrailCount, WingTrailCap - 1);
        for (int i = keep; i > 0; i--)
        {
            _upperWingTrail[i] = _upperWingTrail[i - 1];
            _lowerWingTrail[i] = _lowerWingTrail[i - 1];
        }
        _upperWingTrail[0] = upperHorn;
        _lowerWingTrail[0] = lowerHorn;
        _wingTrailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.52f, 0.88f, 0.78f));
            if (_age % 2 == 0)
            {
                float randAng = Projectile.rotation + Main.rand.NextFloat(-0.82f, 0.82f);
                Vector2 sparkPos = arcPivot + randAng.ToRotationVector2() * (radius * Main.rand.NextFloat(0.84f, 1.02f));
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.SiroccoOasisStarParticle : EffectDrawing.SiroccoSandNeedleParticle,
                    sparkPos,
                    -Projectile.velocity * 0.18f + Main.rand.NextVector2Circular(1.8f, 1.8f),
                    scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                    lifetimeOverride: 13
                );
            }
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 perp = (Projectile.rotation + MathHelper.PiOver2).ToRotationVector2();
        float halfSpan = IsLongRmbSlash ? 82f : 62f;
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            Projectile.Center - perp * halfSpan,
            Projectile.Center + perp * halfSpan,
            42f,
            ref contact
        );
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<SiroccoFang>());

        if (!IsLongRmbSlash && Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            if (owner.HeldItem.ModItem is SiroccoFang sf && sf.Profile.Charges is { } charges)
            {
                if (owner.GetModPlayer<MeleeChargeRefundTracker>().TryConsumeRefundSlot(Projectile.identity))
                    ReduceChargeCooldownOnHitLayer.AdvanceChargePool(owner, owner.HeldItem, charges, 2 * 60);
            }
        }

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 12, 8f, 24f, OasisCyan, SunCrest, 0.89f, 7, 14, 1.05f,
                coneAngle: Projectile.rotation, coneSpread: 1.1f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.SiroccoOasisStarParticle, target.Center, 8, 3f, 11f, 0.65f, 1.2f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fadeIn = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(_age / 4f, 0f, 1f));
        float fadeOut = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(Projectile.timeLeft / 10f, 0f, 1f));
        float alpha = fadeIn * fadeOut;
        if (alpha <= 0.01f)
            return false;

        float grow = MathHelper.Lerp(0.76f, 1.08f, MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(_age / 7f, 0f, 1f)));
        float radius = CurrentArcRadius * grow;
        Vector2 fwd = Projectile.rotation.ToRotationVector2();
        Vector2 arcPivot = Projectile.Center - fwd * (radius * 0.78f);

        // 1. Два тонких воздушных роговых шлейфа от острых концов полумесяца (без грязного конуса сзади!)
        if (_wingTrailCount >= 2)
        {
            float wingW = IsLongRmbSlash ? 14f : 10f;
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: _upperWingTrail[0],
                trailWorld: _upperWingTrail.AsSpan(0, _wingTrailCount),
                maxWidthPx: wingW,
                darkOutlineColor: BasaltDark,
                primaryGlowColor: SandAmber,
                coreGlowColor: OasisCyan,
                opacity: 0.72f * alpha,
                darkAlpha: 0.45f
            );
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: _lowerWingTrail[0],
                trailWorld: _lowerWingTrail.AsSpan(0, _wingTrailCount),
                maxWidthPx: wingW,
                darkOutlineColor: BasaltDark,
                primaryGlowColor: SandAmber,
                coreGlowColor: OasisCyan,
                opacity: 0.72f * alpha,
                darkAlpha: 0.45f
            );
        }

        // 2. Симметричный шейдерный полумесяц (2 зеркальные полудуги сходятся на бритвенном острие!)
        for (int dir = -1; dir <= 1; dir += 2)
        {
            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: arcPivot,
                currentAngle: Projectile.rotation,
                swingDirection: dir,
                bladeLength: radius,
                perspectiveTilt: 0f,
                profile: CrescentOuterTrail,
                fadeMultiplier: alpha
            );

            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: arcPivot,
                currentAngle: Projectile.rotation,
                swingDirection: dir,
                bladeLength: radius * 1.01f,
                perspectiveTilt: 0f,
                profile: CrescentInnerCyanTrail,
                fadeMultiplier: alpha
            );

            EffectDrawing.DrawSilkSteelTrail(
                pivotWorldPos: arcPivot,
                currentAngle: Projectile.rotation,
                swingDirection: dir,
                bladeLength: radius * 0.99f,
                perspectiveTilt: 0f,
                profile: CrescentSilkTrail,
                fadeMultiplier: alpha
            );
        }

        // 3. Скульптурная 17-точечная лента-кромка строго по окружности (песчаное тело + оазисное острие)
        const int arcSamples = 17;
        Span<Vector2> bodyArc = stackalloc Vector2[arcSamples];
        Span<Vector2> edgeArc = stackalloc Vector2[arcSamples];
        const float halfArcRad = 0.92f;

        for (int i = 0; i < arcSamples; i++)
        {
            float u = (i / (float)(arcSamples - 1)) * 2f - 1f;
            float ang = Projectile.rotation + u * halfArcRad;
            Vector2 radial = ang.ToRotationVector2();
            float taper = 1f - 0.14f * u * u;
            bodyArc[i] = arcPivot + radial * (radius * 0.87f * taper);
            edgeArc[i] = arcPivot + radial * (radius * 0.99f * taper);
        }

        EffectDrawing.DrawCurvedRibbonMesh(
            worldPoints: bodyArc,
            maxWidthPx: IsLongRmbSlash ? 26f : 20f,
            darkColor: BasaltDark,
            primaryColor: SandAmber,
            coreColor: SunCrest,
            scrollSpeed: 5.5f,
            turbulence: 0.95f,
            opacity: 0.86f * alpha
        );

        EffectDrawing.DrawCurvedRibbonMesh(
            worldPoints: edgeArc,
            maxWidthPx: IsLongRmbSlash ? 13f : 10f,
            darkColor: new Color(10, 34, 38),
            primaryColor: OasisCyan,
            coreColor: SunCrest,
            scrollSpeed: 7.2f,
            turbulence: 0.65f,
            opacity: 0.96f * alpha
        );

        // 4. Чистый блик-искра точно на вершине режущей дуги
        Vector2 noseWorld = arcPivot + fwd * (radius * 0.99f);
        Texture2D star = EffectDrawing.PointedStarRay;
        Vector2 starOrig = star.Size() * 0.5f;
        Vector2 noseScreen = noseWorld - Main.screenPosition;
        float glintSpan = (IsLongRmbSlash ? 74f : 56f) * alpha;

        Main.spriteBatch.Draw(star, noseScreen, null, EffectDrawing.Emission(OasisCyan, 0.88f * alpha),
            Projectile.rotation + MathHelper.PiOver2, starOrig,
            new Vector2(glintSpan / star.Width, 6.0f / star.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(star, noseScreen, null, EffectDrawing.Emission(SunCrest, 0.96f * alpha),
            Projectile.rotation + MathHelper.PiOver2, starOrig,
            new Vector2((glintSpan * 0.72f) / star.Width, 2.8f / star.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(star, noseScreen, null, EffectDrawing.Emission(SunCrest, 0.78f * alpha),
            Projectile.rotation, starOrig,
            new Vector2((glintSpan * 0.42f) / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);

        return false;
    }
}

public sealed class SiroccoVaultHoldout : ModProjectile
{
    public override string Texture => SiroccoFang.AssetPath;

    private const int BackflipTicks = 12;
    private const int MaxAirWaitTicks = 16;
    private const int StanceTicks = 7;
    private const int DashTicks = 9;
    private const float DashDistancePx = 300f;
    private const int ReboundFollowTicks = 16;

    private static readonly Color BasaltDark = new(28, 16, 8);
    private static readonly Color SandAmber = new(245, 168, 52);
    private static readonly Color OasisCyan = new(44, 232, 214);
    private static readonly Color SunCrest = new(255, 246, 215);

    private static readonly EffectDrawing.MinaBossPalette SiroccoDashPalette = new(
        ObsidianVoid: BasaltDark,
        DeepViolet: new Color(118, 62, 16),
        ArcaneViolet: SandAmber,
        AmuletRuby: OasisCyan,
        AmuletGold: SunCrest,
        EyeAmber: SandAmber,
        HotCore: SunCrest
    );

    private static readonly EffectDrawing.BurningShockwaveProfile SiroccoImpactWave =
        EffectDrawing.BurningShockwaveProfile.SeraphicGold with
        {
            CoreColor = SunCrest,
            MidColor = OasisCyan,
            TrailColor = SandAmber,
            StartRadiusPx = 18f,
            MaxRadiusPx = 215f,
            EdgeThicknessPx = 20f,
            TrailLengthPx = 92f,
            EdgeJaggednessPx = 18f,
            NoiseFrequency = 8.6f,
            TrailTurbulence = 0.72f,
            FlowSpeed = 5.0f,
            ExpandEasePower = 2.35f
        };

    private static readonly EffectDrawing.SwingTrailProfile BackflipSlashTrail = new(
        OuterColor: BasaltDark,
        MidColor: SandAmber,
        CoreColor: SunCrest,
        InnerRadiusRatio: 0.22f,
        OuterRadiusRatio: 1.24f,
        ArcLengthRadians: 3.60f,
        Opacity: 0.96f
    );

    private static readonly EffectDrawing.SwingTrailProfile DashUppercutTrail = new(
        OuterColor: BasaltDark,
        MidColor: OasisCyan,
        CoreColor: SunCrest,
        InnerRadiusRatio: 0.20f,
        OuterRadiusRatio: 1.32f,
        ArcLengthRadians: 3.85f,
        Opacity: 1.0f
    );

    private static readonly EffectDrawing.SilkSteelTrailProfile DashSilkTrail = new(
        OuterInkColor: BasaltDark,
        MidSteelColor: OasisCyan,
        CoreEdgeColor: SunCrest,
        InnerRadiusRatio: 0.50f,
        OuterRadiusRatio: 1.22f,
        ArcLengthRadians: 3.10f,
        FlowSpeed: 2.3f,
        InkTurbulence: 0.85f,
        SilkThreadDensity: 26f,
        EdgeSharpness: 6.2f,
        Opacity: 0.85f
    );

    private enum VaultPhase
    {
        Backflip = 0,
        WaitLanding = 1,
        LowStance = 2,
        RisingDash = 3,
        ReboundFinish = 4
    }

    private VaultPhase _phase = VaultPhase.Backflip;
    private int _phaseTicks;
    private int _facing = 1;
    private float _aimAngle;
    private float _dashAngle;
    private Vector2 _dashDir = Vector2.UnitX;
    private Vector2 _dashStartWorld;
    private int _dashPortalAge = -1;
    private float _bladeAngle;
    private float _dashTraveledPx;
    private bool _longSlashFired;
    private bool _reboundedOnHit;
    private Vector2 _impactWorld;

    private int ItemType => (int)Projectile.ai[0];
    private float BladeScale => 0.56f;
    private float BladeLength => 264f * BladeScale;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;
    }

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 140;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => (_phase == VaultPhase.RisingDash || _phase == VaultPhase.Backflip) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_phase != VaultPhase.RisingDash && _phase != VaultPhase.Backflip)
            return false;

        Player owner = Main.player[Projectile.owner];
        Vector2 dir = _bladeAngle.ToRotationVector2();
        Vector2 start = owner.MountedCenter - dir * 18f;
        Vector2 end = owner.MountedCenter + dir * (BladeLength + 34f);
        float contact = 0f;

        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 52f, ref contact))
            return true;

        if (_phase == VaultPhase.RisingDash)
        {
            Vector2 front = owner.MountedCenter + _dashDir * 70f;
            return Vector2.DistanceSquared(Vector2.Clamp(front, targetHitbox.TopLeft(), targetHitbox.BottomRight()), front) <= 64f * 64f;
        }

        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= _phase == VaultPhase.RisingDash ? 3.50f : 2.15f;
        modifiers.Knockback *= 1.45f;
        if (_phase == VaultPhase.RisingDash)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!_reboundedOnHit && _phase == VaultPhase.RisingDash)
        {
            _reboundedOnHit = true;
            _impactWorld = target.Center;
            _phase = VaultPhase.ReboundFinish;
            _phaseTicks = 0;

            Player owner = Main.player[Projectile.owner];
            Vector2 reboundDir = (-_dashDir).SafeNormalize(new Vector2(-_facing, 0f));
            owner.velocity = new Vector2(reboundDir.X * 10.8f, Math.Min(-6.2f, reboundDir.Y * 7.5f - 3.5f));
            owner.immune = true;
            owner.immuneTime = Math.Max(owner.immuneTime, 18);
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f, Volume = 0.95f }, target.Center);
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.35f, Volume = 0.65f }, target.Center);

                EffectDrawing.SpawnParallaxNeedleWave(
                    target.Center, 24, 10f, 34f, OasisCyan, SunCrest, 0.89f, 9, 18, 1.32f
                );
                EffectDrawing.SpawnParallaxNeedleWave(
                    target.Center, 16, 8f, 26f, SandAmber, SunCrest, 0.89f, 8, 16, 1.15f
                );
                ParticleSystem.SpawnBurst(EffectDrawing.SiroccoOasisStarParticle, target.Center, 16, 4f, 15f, 0.75f, 1.50f);

                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        target.Center, _dashDir, 6.2f, 9f, 10, 850f
                    ));
                }
            }
        }
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.fullRotation = 0f;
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

        Projectile.timeLeft = 6;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (_dashPortalAge >= 0)
            _dashPortalAge++;

        if (_phase == VaultPhase.Backflip && _phaseTicks == 0)
        {
            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
            _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            owner.ChangeDir(_facing);

            owner.velocity = new Vector2(-_facing * 9.2f, -6.8f);
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.30f, Volume = 0.85f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.Bottom, 14, 7f, 22f, SandAmber, SunCrest, 0.89f, 7, 14, 0.95f
                );
                ParticleSystem.SpawnBurst(EffectDrawing.SiroccoSandNeedleParticle, owner.Bottom, 10, 3f, 11f, 0.65f, 1.20f);
            }
        }

        _phaseTicks++;
        owner.ChangeDir(_facing);

        if (_phase == VaultPhase.Backflip)
        {
            float t = MathHelper.Clamp(_phaseTicks / (float)BackflipTicks, 0f, 1f);
            owner.fullRotationOrigin = owner.Size * 0.5f;
            owner.fullRotation = -_facing * MathHelper.TwoPi * MathHelper.SmoothStep(0f, 1f, t);

            float forward = _facing > 0 ? 0f : MathHelper.Pi;
            _bladeAngle = forward + MathHelper.Lerp(-2.25f, 1.65f, MathHelper.SmoothStep(0f, 1f, t)) * _facing;
            Projectile.Center = owner.MountedCenter;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.2f * _facing);

            if (!_longSlashFired && _phaseTicks == 4)
            {
                _longSlashFired = true;
                if (Projectile.owner == Main.myPlayer)
                {
                    Vector2 slashDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(new Vector2(_facing, 0f));
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        owner.MountedCenter + slashDir * 34f,
                        slashDir * 26f,
                        ModContent.ProjectileType<SiroccoSandWave>(),
                        (int)MathF.Round(Projectile.damage * 2.25f),
                        Projectile.knockBack,
                        Projectile.owner,
                        ai0: 1f
                    );
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.48f, Volume = 0.88f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(
                        owner.MountedCenter, 16, 10f, 30f, OasisCyan, SunCrest, 0.89f, 7, 15, 1.15f,
                        coneAngle: _aimAngle, coneSpread: 0.95f
                    );
                }
            }

            if (_phaseTicks >= BackflipTicks)
            {
                owner.fullRotation = 0f;
                _phase = VaultPhase.WaitLanding;
                _phaseTicks = 0;
            }
            return;
        }

        if (_phase == VaultPhase.WaitLanding)
        {
            owner.fullRotation = 0f;
            bool grounded = owner.velocity.Y == 0f || Collision.SolidCollision(owner.BottomLeft + new Vector2(2f, 0f), owner.width - 4, 8);
            _bladeAngle = (_facing > 0 ? 0f : MathHelper.Pi) + 1.85f * _facing;
            Projectile.Center = owner.MountedCenter;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);

            if (grounded || _phaseTicks >= MaxAirWaitTicks)
            {
                _phase = VaultPhase.LowStance;
                _phaseTicks = 0;
                owner.velocity.X *= 0.22f;
                if (grounded)
                    owner.velocity.Y = 0f;

                if (!Main.dedServ)
                {
                    ParticleSystem.SpawnBurst(EffectDrawing.SiroccoSandNeedleParticle, owner.Bottom, 10, 3f, 10f, 0.65f, 1.15f);
                    SoundEngine.PlaySound(SoundID.Item1 with { Pitch = -0.35f, Volume = 0.72f }, owner.MountedCenter);
                }
            }
            return;
        }

        if (_phase == VaultPhase.LowStance)
        {
            owner.velocity.X *= 0.70f;
            if (owner.velocity.Y > 0.5f)
                owner.velocity.Y *= 0.65f;

            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 toCursor = Main.MouseWorld - owner.MountedCenter;
                _dashDir = toCursor.SafeNormalize(new Vector2(_facing, 0f));
                _dashAngle = _dashDir.ToRotation();
                if (MathF.Abs(toCursor.X) > 10f)
                    _facing = Math.Sign(toCursor.X);
            }

            _bladeAngle = _dashAngle + 2.15f * _facing;
            Projectile.Center = owner.MountedCenter - _dashDir * 8f + new Vector2(0f, 4f);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.18f * _facing);

            if (_phaseTicks >= StanceTicks)
            {
                _phase = VaultPhase.RisingDash;
                _phaseTicks = 0;
                _dashTraveledPx = 0f;
                _dashStartWorld = owner.MountedCenter;
                _dashPortalAge = 0;
                Projectile.ResetLocalNPCHitImmunity();

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.18f, Volume = 0.95f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(
                        owner.MountedCenter, 22, 12f, 38f, OasisCyan, SunCrest, 0.89f, 8, 17, 1.30f,
                        coneAngle: _dashAngle + MathHelper.Pi, coneSpread: 1.0f
                    );
                    ParticleSystem.SpawnBurst(EffectDrawing.SiroccoOasisStarParticle, owner.MountedCenter, 12, 3.5f, 13f, 0.70f, 1.35f);
                }
            }
            return;
        }

        if (_phase == VaultPhase.RisingDash)
        {
            float t = MathHelper.Clamp(_phaseTicks / (float)DashTicks, 0f, 1f);
            float stepPx = DashDistancePx / DashTicks;
            var moveRes = MeleeMotionHelper.SafeStepMove(owner, _dashDir * stepPx, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            Vector2 safeMove = moveRes.ActualDelta;
            owner.velocity = new Vector2(moveRes.HitWallX ? 0f : _dashDir.X * 7.5f, moveRes.HitWallY ? 0f : _dashDir.Y * 7.5f);
            owner.immune = true;
            owner.immuneTime = Math.Max(owner.immuneTime, 6);
            _dashTraveledPx += safeMove.Length();

            float swingEase = MathHelper.SmoothStep(0f, 1f, t);
            _bladeAngle = _dashAngle + MathHelper.Lerp(1.75f, -1.85f, swingEase) * _facing;
            Projectile.rotation = _bladeAngle;
            Projectile.Center = owner.MountedCenter + _bladeAngle.ToRotationVector2() * 14f;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.15f * _facing);

            if (!Main.dedServ)
            {
                ParticleSystem.Spawn(
                    _phaseTicks % 2 == 0 ? EffectDrawing.SiroccoOasisStarParticle : EffectDrawing.SiroccoSandNeedleParticle,
                    owner.MountedCenter + Main.rand.NextVector2Circular(18f, 18f),
                    -_dashDir * Main.rand.NextFloat(5f, 12f),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                    lifetimeOverride: 15
                );
            }

            if (_phaseTicks >= DashTicks || _dashTraveledPx >= DashDistancePx || safeMove.Length() < stepPx * 0.25f)
            {
                owner.velocity *= 0.45f;
                _phase = VaultPhase.ReboundFinish;
                _phaseTicks = 0;
            }
            return;
        }

        float finishT = MathHelper.Clamp(_phaseTicks / (float)ReboundFollowTicks, 0f, 1f);
        _bladeAngle = _dashAngle + MathHelper.Lerp(-1.85f, -1.25f, finishT) * _facing;
        Projectile.Center = owner.MountedCenter;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);

        if (_phaseTicks >= ReboundFollowTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(SiroccoFang.GlowAssetPath).Value;

        bool flip = _facing < 0;
        Vector2 origin = new(63f, flip ? (tex.Height - 195f) : 195f);
        const float tipAngle = -0.7979f;
        float rot = _bladeAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        if (_dashPortalAge >= 0 && _dashPortalAge < 22)
        {
            float p = _dashPortalAge / 22f;
            EffectDrawing.DrawMinaDashLaunchPortal(
                Main.spriteBatch,
                worldOrigin: _dashStartWorld,
                dashAngle: _dashAngle,
                progress: p,
                seed: Projectile.identity * 3.7f,
                isSuddenStrike: false,
                palette: SiroccoDashPalette
            );
        }

        if (_phase == VaultPhase.Backflip)
        {
            float t = MathHelper.Clamp(_phaseTicks / (float)BackflipTicks, 0f, 1f);
            float env = MathF.Sin(t * MathHelper.Pi);

            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: Projectile.Center,
                currentAngle: _bladeAngle,
                swingDirection: _facing,
                bladeLength: BladeLength * 1.12f,
                perspectiveTilt: 0.18f,
                profile: BackflipSlashTrail,
                fadeMultiplier: Math.Max(0.28f, env)
            );
            EffectDrawing.DrawSilkSteelTrail(
                pivotWorldPos: Projectile.Center,
                currentAngle: _bladeAngle,
                swingDirection: _facing,
                bladeLength: BladeLength * 1.08f,
                perspectiveTilt: 0.18f,
                profile: DashSilkTrail,
                fadeMultiplier: Math.Max(0.25f, env)
            );

            Vector2 mid = Projectile.Center + _bladeAngle.ToRotationVector2() * (BladeLength * 0.62f);
            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch, mid, _bladeAngle, BladeLength * 1.28f, 48f, 0.92f * env,
                Projectile.identity * 2.1f, BasaltDark, SandAmber, SunCrest, flowSpeed: 8.5f, turbulence: 1.2f, heat: 0.50f
            );
        }

        if (_phase == VaultPhase.LowStance)
        {
            float t = MathHelper.Clamp(_phaseTicks / (float)StanceTicks, 0f, 1f);
            Player owner = Main.player[Projectile.owner];
            EffectDrawing.DrawVortexSuctionArms(
                Main.spriteBatch, owner.MountedCenter - Main.screenPosition, Main.GlobalTimeWrappedHourly * 1.8f,
                armCount: 5, outerRadiusPx: 64f, innerRadiusPx: 10f, twistRadians: 2.6f, maxThicknessPx: 5.5f,
                darkColor: BasaltDark, glowColor: OasisCyan, coreColor: SunCrest, opacity: 0.85f * t
            );
        }

        if (_phase == VaultPhase.RisingDash)
        {
            float t = MathHelper.Clamp(_phaseTicks / (float)DashTicks, 0f, 1f);
            float env = MathF.Sin(t * MathHelper.Pi);

            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: Projectile.Center,
                currentAngle: _bladeAngle,
                swingDirection: -_facing,
                bladeLength: BladeLength * 1.22f,
                perspectiveTilt: 0.12f,
                profile: DashUppercutTrail,
                fadeMultiplier: Math.Max(0.45f, env)
            );
            EffectDrawing.DrawSilkSteelTrail(
                pivotWorldPos: Projectile.Center,
                currentAngle: _bladeAngle,
                swingDirection: -_facing,
                bladeLength: BladeLength * 1.18f,
                perspectiveTilt: 0.12f,
                profile: DashSilkTrail,
                fadeMultiplier: Math.Max(0.40f, env)
            );

            Vector2 mid = Projectile.Center + _bladeAngle.ToRotationVector2() * (BladeLength * 0.65f);
            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch, mid, _bladeAngle, BladeLength * 1.42f, 62f, 0.96f,
                Projectile.identity * 4.3f, BasaltDark, SandAmber, SunCrest, flowSpeed: 9.2f, turbulence: 1.25f, heat: 0.62f
            );

            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch,
                _dashStartWorld - Main.screenPosition,
                Projectile.Center - Main.screenPosition,
                seed: (int)(Main.GameUpdateCount / 2) * 5.1f + Projectile.identity,
                thicknessPx: 4.5f,
                maxDisplacementPx: 14f,
                opacity: 0.88f,
                darkShadowColor: BasaltDark,
                primaryGlowColor: OasisCyan,
                coreColor: SunCrest,
                spawnBranches: false
            );
        }

        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, rot, origin, BladeScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(OasisCyan, 1.50f), rot, origin, BladeScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(SunCrest, 0.65f), rot, origin, BladeScale, fx);

        if (_reboundedOnHit && _phase == VaultPhase.ReboundFinish)
        {
            float p = MathHelper.Clamp(_phaseTicks / (float)ReboundFollowTicks, 0f, 1f);
            float fade = 1f - p * p;

            EffectDrawing.DrawBurningShockwave(
                Main.spriteBatch,
                _impactWorld,
                p,
                in SiroccoImpactWave,
                opacity: 1.05f
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: _impactWorld - Main.screenPosition,
                forwardRotation: _dashAngle,
                progress: p,
                maxLengthPx: 260f,
                maxThicknessPx: 22f,
                darkColor: BasaltDark,
                glowColor: OasisCyan,
                coreColor: SunCrest,
                opacity: fade,
                crossRatio: 0.72f
            );
        }

        return false;
    }
}
