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

public sealed class MonolithPunchHoldout : ModProjectile
{
    public override string Texture => MonolithFistGauntlets.AssetPath;

    private static readonly Color GraniteSlate = new(14, 22, 42);
    private static readonly Color DeepSapphire = new(18, 92, 198);
    private static readonly Color ElectricCyan = new(46, 206, 255);
    private static readonly Color RuneBronze = new(232, 178, 92);
    private static readonly Color CoreWhite = new(236, 253, 255);

    private bool IsRightHand => (int)Projectile.ai[0] == 1;
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(10, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private Vector2 _aimDir = Vector2.UnitX;
    private Vector2 _punchImpactWorld;
    private bool _burstTriggered;

    private const float FistScale = 0.188f;          // -25% размера спрайта (0.25f -> 0.188f)
    private const float EnergyBladeReachPx = 322f;   // +20% дальности выпада (268f -> 322f)

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 850;

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 44;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 18;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.14f && t <= 0.78f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 start = owner.MountedCenter - _aimDir * 10f;
        Vector2 end = owner.MountedCenter + _aimDir * EnergyBladeReachPx;
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 76f, ref contact);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        Player owner = Main.player[Projectile.owner];
        bool pointBlank = Vector2.DistanceSquared(owner.MountedCenter, target.Center) <= 120f * 120f;
        if (pointBlank)
            modifiers.SourceDamage *= 1.25f;
        modifiers.ArmorPenetration += 10;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 12, 9f, 28f, ElectricCyan, CoreWhite, 0.89f, 7, 14, 1.12f,
                coneAngle: _aimAngle, coneSpread: 1.05f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.MonolithGraniteSparkParticle, target.Center, 6, 3.5f, 12f, 0.65f, 1.25f);
        }
    }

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
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (!Main.dedServ)
            {
                float pitch = IsRightHand ? -0.14f : -0.26f;
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.88f }, owner.MountedCenter);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // Гораздо более мягкий, контролируемый микро-шаг вперёд (~9px вместо 58px!)
        if (_age <= 3)
        {
            Vector2 step = _aimDir * 3.0f;
            step.Y *= 0.35f;
            var res = MeleeMotionHelper.SafeStepMove(owner, step, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            if (!res.HitAnyTile)
                owner.velocity = Vector2.Lerp(owner.velocity, _aimDir * 1.4f, 0.14f);
        }

        float punchCurve = t < 0.34f
            ? 1f - MathF.Pow(1f - (t / 0.34f), 3.0f)
            : 1f - MathF.Pow((t - 0.34f) / 0.66f, 1.55f);

        Vector2 perp = new(-_aimDir.Y, _aimDir.X);
        float handSideOff = (IsRightHand ? 4f : -4f) * _facing;
        float fistExtend = MathHelper.Lerp(-4f, 32f, punchCurve);
        Projectile.Center = owner.MountedCenter + _aimDir * fistExtend + perp * handSideOff;
        Projectile.rotation = _aimAngle;

        if (IsRightHand)
        {
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Quarter, (_aimAngle + MathHelper.Pi * 0.65f * _facing) - MathHelper.PiOver2);
        }
        else
        {
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Quarter, (_aimAngle + MathHelper.Pi * 0.65f * _facing) - MathHelper.PiOver2);
        }

        if (!_burstTriggered && _age == 3)
        {
            _burstTriggered = true;
            _punchImpactWorld = owner.MountedCenter + _aimDir * 38f;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.42f, Volume = 0.44f }, _punchImpactWorld);

                // Обратная волна от кулака назад В ПЕРСОНАЖА
                EffectDrawing.SpawnParallaxNeedleWave(
                    _punchImpactWorld, 14, 9f, 30f, ElectricCyan, CoreWhite, 0.89f, 7, 14, 1.15f,
                    coneAngle: _aimAngle + MathHelper.Pi, coneSpread: 1.05f
                );
                // Плотный выброс искр вперёд из начала лазера
                EffectDrawing.SpawnParallaxNeedleWave(
                    _punchImpactWorld, 12, 11f, 34f, ElectricCyan, CoreWhite, 0.89f, 7, 15, 1.22f,
                    coneAngle: _aimAngle, coneSpread: 0.65f
                );
                ParticleSystem.SpawnBurst(EffectDrawing.MonolithCyanNeedleParticle, _punchImpactWorld + _aimDir * 44f, 10, 6f, 20f, 0.72f, 1.32f);
                ParticleSystem.SpawnBurst(EffectDrawing.MonolithGraniteSparkParticle, owner.MountedCenter, 6, 3f, 10f, 0.60f, 1.15f);

                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        _punchImpactWorld, -_aimDir, 2.8f, 8f, 7, 700f
                    ));
                }
            }
        }

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.28f, 0.90f, 1.25f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(MonolithFistGauntlets.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float time = Main.GlobalTimeWrappedHourly;
        float snap = MathF.Floor(time * 26f);

        // 1. ОБЪЁМНЫЙ, МОЩНЫЙ ГРАНИТНЫЙ ЛАЗЕР-ЛЕЗВИЕ С ВЗРЫВНЫМ СОПЛОМ В НАЧАЛЕ (У КОСТЯШЕК!)
        if (_age >= 2)
        {
            float bladeT = MathHelper.Clamp((_age - 2) / (float)Math.Max(1, DurationTicks - 2), 0f, 1f);
            float bladeFade = 1f - bladeT * bladeT;
            float bladeExpand = 1f - MathF.Pow(1f - Math.Min(1f, bladeT * 2.3f), 2.6f);
            float muzzleOff = 34f;
            float curLen = MathHelper.Lerp(135f, EnergyBladeReachPx, bladeExpand);
            float beamLen = MathF.Max(80f, curLen - muzzleOff);

            Vector2 muzzleWorld = owner.MountedCenter + _aimDir * muzzleOff;
            Vector2 tipWorld = owner.MountedCenter + _aimDir * curLen;
            Vector2 bladeCenter = Vector2.Lerp(muzzleWorld, tipWorld, 0.50f);
            Vector2 baseFocusCenter = Vector2.Lerp(muzzleWorld, tipWorld, 0.24f);

            // 1А. Внешняя объёмная бушующая оболочка лазера (LiquidFlameArc.fx — густой сапфирово-циановый объём!)
            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch,
                worldCenter: bladeCenter,
                rotation: _aimAngle,
                lengthPx: beamLen * 1.08f,
                widthPx: 98f * bladeFade,
                opacity: 0.94f * bladeFade,
                seed: Projectile.identity * 3.7f + (IsRightHand ? 9.1f : 2.3f),
                darkColor: GraniteSlate,
                midColor: DeepSapphire,
                coreColor: ElectricCyan,
                flowSpeed: 12.0f,
                turbulence: 1.25f,
                heat: 0.52f
            );

            // 1Б. Кристаллическое граненое ядро-лезвие (ArcanePrismSlash.fx)
            EffectDrawing.DrawArcanePrismSlash(
                Main.spriteBatch,
                worldCenter: bladeCenter,
                rotation: _aimAngle,
                lengthPx: beamLen * 1.04f,
                widthPx: 78f * bladeFade,
                opacity: 0.96f * bladeFade,
                seed: Projectile.identity * 5.3f + (IsRightHand ? 7.1f : 1.9f),
                darkColor: GraniteSlate,
                facetColor: ElectricCyan,
                specColor: CoreWhite,
                facetDensity: 5.8f,
                shimmerSpeed: 8.2f,
                shatter: 0.62f
            );

            // 1В. СВЕРХМОЩНОЕ СЖАТОЕ ОСНОВАНИЕ В НАЧАЛЕ ЛАЗЕРА (прямо из костяшек кастета!)
            Texture2D diamond = EffectDrawing.SoftSharpDiamond;
            Texture2D star = EffectDrawing.PointedStarRay;
            Vector2 dOrig = diamond.Size() * 0.5f;
            Vector2 sOrig = star.Size() * 0.5f;

            // Плотный конус давления в первой половине лазера
            Main.spriteBatch.Draw(diamond, baseFocusCenter - Main.screenPosition, null,
                EffectDrawing.Emission(ElectricCyan, 0.88f * bladeFade),
                _aimAngle, dOrig, new Vector2((beamLen * 0.64f) / diamond.Width, (66f * bladeFade) / diamond.Height), SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(diamond, baseFocusCenter - Main.screenPosition, null,
                EffectDrawing.Emission(CoreWhite, 0.96f * bladeFade),
                _aimAngle, dOrig, new Vector2((beamLen * 0.52f) / diamond.Width, (24f * bladeFade) / diamond.Height), SpriteEffects.None, 0f);

            // Сквозной раскалённый стержень до самого острия
            Main.spriteBatch.Draw(star, bladeCenter - Main.screenPosition, null,
                EffectDrawing.Emission(ElectricCyan, 0.92f * bladeFade),
                _aimAngle, sOrig, new Vector2((beamLen * 1.02f) / star.Width, (22f * bladeFade) / star.Height), SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(star, bladeCenter - Main.screenPosition, null,
                EffectDrawing.Emission(CoreWhite, 0.98f * bladeFade),
                _aimAngle, sOrig, new Vector2((beamLen * 0.96f) / star.Width, (8.5f * bladeFade) / star.Height), SpriteEffects.None, 0f);

            // Лучевая вспышка-эмиттер и фокусирующая 3D-линза прямо в начале лазера!
            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                muzzleWorld - Main.screenPosition,
                diameterPx: MathHelper.Lerp(105f, 165f, bladeExpand) * (0.45f + 0.55f * bladeFade),
                rotation: time * 3.8f + Projectile.identity,
                outerColor: DeepSapphire,
                innerColor: ElectricCyan,
                coreColor: CoreWhite,
                intensity: 1.05f * bladeFade,
                rayDensity: 1.55f,
                coreRadius: 0.22f
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: muzzleWorld - Main.screenPosition,
                forwardRotation: _aimAngle,
                progress: bladeT * 0.85f,
                maxLengthPx: 175f,
                maxThicknessPx: 16f,
                darkColor: GraniteSlate,
                glowColor: ElectricCyan,
                coreColor: CoreWhite,
                opacity: bladeFade,
                crossRatio: 0.62f
            );

            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.SoftShockwaveRing,
                muzzleWorld + _aimDir * 14f,
                radiusPx: 44f + 16f * bladeExpand,
                spinZ: time * 6.0f,
                pitchX: 0f,
                yawY: 1.18f,
                rollAfterZ: _aimAngle,
                tint: CoreWhite * (0.85f * bladeFade),
                additive: true
            );

            // Две трещащие гранитные молнии вдоль всего объёма лазера
            Vector2 perp = new(-_aimDir.Y, _aimDir.X);
            EffectDrawing.DrawPureWhiteStormLightning(
                Main.spriteBatch,
                muzzleWorld - Main.screenPosition,
                tipWorld - Main.screenPosition,
                segments: 8,
                jagAmplitude: 18f,
                thickness: 3.6f * bladeFade,
                outerGlowColor: ElectricCyan,
                seed: snap * 6.3f + Projectile.identity,
                withFork: false,
                opacity: 0.94f * bladeFade
            );
            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch,
                (muzzleWorld + perp * 12f) - Main.screenPosition,
                (tipWorld - perp * 6f) - Main.screenPosition,
                seed: snap * 5.1f + Projectile.identity + 29f,
                thicknessPx: 2.6f * bladeFade,
                maxDisplacementPx: 16f,
                opacity: 0.84f * bladeFade,
                darkShadowColor: GraniteSlate,
                primaryGlowColor: RuneBronze,
                coreColor: CoreWhite,
                spawnBranches: false
            );

            // 2. SHOCKWAVE ОТ УДАРА В ПЕРСОНАЖА!
            Vector2 recoilRingWorld = Vector2.Lerp(owner.MountedCenter + _aimDir * 36f, owner.MountedCenter - _aimDir * 34f, bladeT);
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.SoftShockwaveRing,
                recoilRingWorld,
                radiusPx: MathHelper.Lerp(26f, 86f, bladeT),
                spinZ: time * 4.2f,
                pitchX: 0f,
                yawY: 1.16f,
                rollAfterZ: _aimAngle,
                tint: ElectricCyan * (0.92f * bladeFade),
                additive: true
            );

            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                owner.MountedCenter - _aimDir * (14f * bladeT),
                radiusPx: MathHelper.Lerp(18f, 64f, bladeT),
                spinZ: -time * 5.0f,
                pitchX: 0f,
                yawY: 1.18f,
                rollAfterZ: _aimAngle,
                tint: RuneBronze * (0.74f * bladeFade),
                additive: true
            );
        }

        // 3. Компактный гранитный кастет (-25% размера!) + glow-маска
        bool flip = _facing < 0;
        Vector2 origin = new(94f, flip ? (tex.Height - 159f) : 159f);
        const float tipAngle = -0.7622f;
        float drawRot = _aimAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, FistScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(ElectricCyan, 1.85f), drawRot, origin, FistScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(CoreWhite, 0.80f * env), drawRot, origin, FistScale, fx);

        return false;
    }
}

public sealed class MonolithThrustFlightHoldout : ModProjectile
{
    public override string Texture => MonolithFistGauntlets.AssetPath;

    private const int FlightDurationTicks = 129; // Ровно 2.15 секунды
    private const int ImpactFollowTicks = 20;
    private const int TotalTicks = FlightDurationTicks + ImpactFollowTicks;
    private const float SuperPunchReachPx = 426f; // +20% дальности выпада (355f -> 426f)

    private static readonly Color GraniteSlate = new(14, 22, 42);
    private static readonly Color DeepSapphire = new(18, 92, 198);
    private static readonly Color ElectricCyan = new(46, 206, 255);
    private static readonly Color RuneBronze = new(232, 178, 92);
    private static readonly Color CoreWhite = new(236, 253, 255);

    private static readonly EffectDrawing.BurningShockwaveProfile MonolithBlastWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = CoreWhite,
            MidColor = ElectricCyan,
            TrailColor = GraniteSlate,
            StartRadiusPx = 22f,
            MaxRadiusPx = 340f,
            EdgeThicknessPx = 28f,
            TrailLengthPx = 136f,
            EdgeJaggednessPx = 22f,
            NoiseFrequency = 8.4f,
            TrailTurbulence = 0.72f,
            FlowSpeed = 5.4f,
            ExpandEasePower = 2.25f
        };

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private Vector2 _aimDir = Vector2.UnitX;
    private bool _impactDelivered;
    private Vector2 _impactOriginWorld;

    private const float FistScale = 0.21f; // -25% размера спрайта (0.28f -> 0.21f)

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1300;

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
        Projectile.timeLeft = TotalTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        int impAge = _age - FlightDurationTicks;
        return (impAge >= 0 && impAge <= 5) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_impactDelivered)
            return false;

        Vector2 start = _impactOriginWorld - _aimDir * 24f;
        Vector2 end = _impactOriginWorld + _aimDir * SuperPunchReachPx;
        float contact = 0f;
        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 132f, ref contact))
            return true;

        Vector2 blastCenter = _impactOriginWorld + _aimDir * 150f;
        Vector2 nearest = Vector2.Clamp(blastCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(nearest, blastCenter) <= 210f * 210f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 6.20f;
        modifiers.ArmorPenetration += 20;
        modifiers.Knockback *= 2.0f;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
    }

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

        if (_age <= FlightDurationTicks)
        {
            float flight01 = _age / (float)FlightDurationTicks;
            Vector2 toCursor = Projectile.owner == Main.myPlayer
                ? (Main.MouseWorld - owner.MountedCenter)
                : _aimDir * 200f;

            float distToCursor = toCursor.Length();
            if (distToCursor > 6f)
            {
                _aimDir = toCursor / distToCursor;
                _aimAngle = _aimDir.ToRotation();
            }
            _facing = _aimDir.X >= 0f ? 1 : -1;
            owner.ChangeDir(_facing);

            float targetSpeed = Math.Clamp(distToCursor * 0.14f, 5.5f, 16.5f + 3.0f * flight01);
            Vector2 desiredVel = distToCursor > 18f ? _aimDir * targetSpeed : Vector2.Zero;
            owner.velocity = Vector2.Lerp(owner.velocity, desiredVel, 0.22f);
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);

            Projectile.Center = owner.MountedCenter + _aimDir * 14f;
            Projectile.rotation = _aimAngle;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (_aimAngle + MathHelper.Pi) - MathHelper.PiOver2);

            if (!Main.dedServ)
            {
                Lighting.AddLight(owner.MountedCenter, new Vector3(0.28f, 0.88f, 1.25f) * (0.80f + 0.40f * flight01));

                if (_age == 1 || _age % 18 == 0)
                    SoundEngine.PlaySound(SoundID.Item34 with { Pitch = -0.20f + 0.35f * flight01, Volume = 0.58f }, owner.MountedCenter);

                Vector2 exhaustOrigin = owner.MountedCenter - _aimDir * 18f;
                for (int k = 0; k < 2; k++)
                {
                    Vector2 jetVel = (-_aimDir).RotatedByRandom(0.45f) * Main.rand.NextFloat(8f, 17f);
                    ParticleSystem.Spawn(
                        k == 0 ? EffectDrawing.MonolithCyanNeedleParticle : EffectDrawing.MonolithGraniteSparkParticle,
                        exhaustOrigin + Main.rand.NextVector2Circular(10f, 10f),
                        jetVel,
                        scaleMult: Main.rand.NextFloat(0.70f, 1.30f),
                        lifetimeOverride: 15
                    );
                }

                if (_age == FlightDurationTicks - 16)
                {
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.35f, Volume = 0.80f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 14, 8f, 24f, ElectricCyan, CoreWhite, 0.89f, 7, 14, 1.05f);
                }
            }
            return;
        }

        if (!_impactDelivered)
        {
            _impactDelivered = true;
            if (Projectile.owner == Main.myPlayer)
            {
                _aimDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_aimDir);
                _aimAngle = _aimDir.ToRotation();
            }
            _facing = _aimDir.X >= 0f ? 1 : -1;
            _impactOriginWorld = owner.MountedCenter;

            Vector2 recoilVel = -_aimDir * 17.5f;
            recoilVel.Y = MathF.Min(recoilVel.Y, -4.5f);
            owner.velocity = recoilVel;
            owner.immune = true;
            owner.immuneTime = Math.Max(owner.immuneTime, 18);
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 1.0f }, _impactOriginWorld);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.10f, Volume = 0.85f }, _impactOriginWorld);

                Vector2 blastCenter = _impactOriginWorld + _aimDir * 140f;
                EffectDrawing.SpawnParallaxNeedleWave(blastCenter, 34, 14f, 52f, ElectricCyan, CoreWhite, 0.89f, 10, 22, 1.55f, coneAngle: _aimAngle, coneSpread: 1.2f);
                EffectDrawing.SpawnParallaxNeedleWave(_impactOriginWorld, 20, 11f, 38f, RuneBronze, CoreWhite, 0.89f, 9, 18, 1.32f, coneAngle: _aimAngle + MathHelper.Pi, coneSpread: 1.1f);
                ParticleSystem.SpawnBurst(EffectDrawing.MonolithGraniteSparkParticle, blastCenter, 24, 5f, 19f, 0.85f, 1.70f);
                ParticleSystem.SpawnBurst(EffectDrawing.MonolithCyanNeedleParticle, blastCenter, 22, 7f, 22f, 0.80f, 1.50f);

                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        blastCenter, _aimDir, 8.5f, 11f, 12, 1050f
                    ));
                }
            }
        }

        owner.ChangeDir(_facing);
        Projectile.Center = owner.MountedCenter + _aimDir * 20f;
        Projectile.rotation = _aimAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _aimAngle - MathHelper.PiOver2 - 0.14f * _facing);

        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(MonolithFistGauntlets.GlowAssetPath).Value;
        float time = Main.GlobalTimeWrappedHourly;

        if (_age <= FlightDurationTicks)
        {
            float flight01 = _age / (float)FlightDurationTicks;
            Vector2 exhaustCenter = owner.MountedCenter - _aimDir * 68f;

            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch,
                worldCenter: exhaustCenter,
                rotation: _aimAngle + MathHelper.Pi,
                lengthPx: 118f + 46f * flight01,
                widthPx: 46f + 22f * flight01,
                opacity: 0.92f,
                seed: Projectile.identity * 4.3f,
                darkColor: GraniteSlate,
                midColor: ElectricCyan,
                coreColor: CoreWhite,
                flowSpeed: 12.5f,
                turbulence: 1.25f,
                heat: 0.55f + 0.35f * flight01
            );

            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                owner.MountedCenter - _aimDir * 22f,
                radiusPx: 34f + 16f * flight01,
                spinZ: time * 6.0f,
                pitchX: 0f,
                yawY: 1.18f,
                rollAfterZ: _aimAngle,
                tint: ElectricCyan * 0.85f,
                additive: true
            );

            if (Projectile.owner == Main.myPlayer)
            {
                EffectDrawing.DrawMeleeChargeBar(
                    Main.spriteBatch,
                    owner.Bottom + new Vector2(0f, 18f),
                    flight01,
                    widthPx: 64f,
                    darkColor: GraniteSlate,
                    fillColor: flight01 > 0.82f ? CoreWhite : ElectricCyan,
                    coreColor: CoreWhite
                );
            }
        }
        else
        {
            float impT = MathHelper.Clamp((_age - FlightDurationTicks) / (float)ImpactFollowTicks, 0f, 1f);
            float impFade = 1f - impT * impT;
            Vector2 muzzleWorld = _impactOriginWorld + _aimDir * 24f;
            Vector2 tipWorld = _impactOriginWorld + _aimDir * SuperPunchReachPx;
            Vector2 blastCenter = _impactOriginWorld + _aimDir * 150f;

            // Объёмная реактивная пушка: LiquidFlameArc + ArcanePrismSlash + мощнейшее ядро в основании!
            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch,
                worldCenter: Vector2.Lerp(muzzleWorld, tipWorld, 0.50f),
                rotation: _aimAngle,
                lengthPx: SuperPunchReachPx * 1.15f,
                widthPx: 165f * impFade,
                opacity: 0.96f * impFade,
                seed: Projectile.identity * 5.9f,
                darkColor: GraniteSlate,
                midColor: DeepSapphire,
                coreColor: ElectricCyan,
                flowSpeed: 13.5f,
                turbulence: 1.30f,
                heat: 0.75f
            );

            EffectDrawing.DrawArcanePrismSlash(
                Main.spriteBatch,
                worldCenter: Vector2.Lerp(muzzleWorld, tipWorld, 0.50f),
                rotation: _aimAngle,
                lengthPx: SuperPunchReachPx * 1.12f,
                widthPx: 138f * impFade,
                opacity: 0.98f * impFade,
                seed: Projectile.identity * 7.7f,
                darkColor: GraniteSlate,
                facetColor: ElectricCyan,
                specColor: CoreWhite,
                facetDensity: 5.8f,
                shimmerSpeed: 9.0f,
                shatter: 0.74f
            );

            EffectDrawing.DrawPureWhiteStormLightning(
                Main.spriteBatch,
                muzzleWorld - Main.screenPosition,
                tipWorld - Main.screenPosition,
                segments: 10,
                jagAmplitude: 24f,
                thickness: 5.5f * impFade,
                outerGlowColor: ElectricCyan,
                seed: MathF.Floor(time * 26f) * 7.1f + Projectile.identity,
                withFork: true,
                opacity: impFade
            );

            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, blastCenter, impT, in MonolithBlastWave, opacity: 1.20f);

            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                muzzleWorld - Main.screenPosition,
                diameterPx: MathHelper.Lerp(150f, 360f, impT),
                rotation: time * 2.8f,
                outerColor: DeepSapphire,
                innerColor: ElectricCyan,
                coreColor: CoreWhite,
                intensity: 1.15f * impFade,
                rayDensity: 1.60f,
                coreRadius: 0.20f
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: blastCenter - Main.screenPosition,
                forwardRotation: _aimAngle,
                progress: impT,
                maxLengthPx: 390f,
                maxThicknessPx: 30f,
                darkColor: GraniteSlate,
                glowColor: ElectricCyan,
                coreColor: CoreWhite,
                opacity: impFade,
                crossRatio: 0.58f
            );
        }

        bool flip = _facing < 0;
        Vector2 origin = new(94f, flip ? (tex.Height - 159f) : 159f);
        const float tipAngle = -0.7622f;
        float drawRot = _aimAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, FistScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(ElectricCyan, 2.15f), drawRot, origin, FistScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(CoreWhite, 1.05f), drawRot, origin, FistScale, fx);

        return false;
    }
}
