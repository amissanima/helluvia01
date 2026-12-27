#nullable enable
using System;
using System.Collections.Generic;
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

public sealed class StormtalonAerialSpinHoldout : ModProjectile
{
    public override string Texture => StormtalonGlaive.AssetPath;

    private const int TotalTicks = 34;
    private const float ShockRadiusPx = 500f;

    private static readonly Color StormDark = new(14, 18, 34);
    private static readonly Color RoyalBlue = new(34, 134, 255);
    private static readonly Color StormAmber = new(255, 192, 54);
    private static readonly Color ElectricCyan = new(92, 228, 255);
    private static readonly Color BoltWhite = new(252, 254, 244);

    private static readonly EffectDrawing.SwingTrailProfile OverheadSpinTrail = new(
        OuterColor: StormDark,
        MidColor: ElectricCyan,
        CoreColor: BoltWhite,
        InnerRadiusRatio: 0.42f,
        OuterRadiusRatio: 1.18f,
        ArcLengthRadians: 4.85f,
        Opacity: 0.94f
    );

    private struct ActiveShockArc
    {
        public Vector2 TargetWorld;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private readonly List<ActiveShockArc> _shockArcs = new(16);
    private int _age;
    private float _spinAngle;

    private int ItemType => (int)Projectile.ai[0];
    private float OverheadSpriteScale => 0.92f;
    private float SpinRadiusPx => 155f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;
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
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.timeLeft = TotalTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 nearest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(nearest, Projectile.Center) <= SpinRadiusPx * SpinRadiusPx;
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

        Vector2 overheadAnchor = owner.MountedCenter + new Vector2(0f, -38f * owner.gravDir);
        Projectile.Center = overheadAnchor;
        _spinAngle += 0.62f * owner.direction;

        float armWobble = MathF.Sin(_spinAngle) * 0.22f;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, MathHelper.Pi + armWobble);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, MathHelper.Pi - armWobble);

        for (int i = _shockArcs.Count - 1; i >= 0; i--)
        {
            ActiveShockArc arc = _shockArcs[i];
            arc.Age++;
            if (arc.Age >= arc.MaxAge)
                _shockArcs.RemoveAt(i);
            else
                _shockArcs[i] = arc;
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(overheadAnchor, new Vector3(0.55f, 0.90f, 1.15f));
            if (_age == 1 || _age % 10 == 0)
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.45f, Volume = 0.55f }, overheadAnchor);

            if (_age % 2 == 0)
            {
                float a = _spinAngle;
                Vector2 rim = overheadAnchor + new Vector2(MathF.Cos(a) * SpinRadiusPx, MathF.Sin(a) * SpinRadiusPx * 0.30f);
                Vector2 tangent = new Vector2(-MathF.Sin(a), MathF.Cos(a) * 0.30f).SafeNormalize(Vector2.UnitX) * owner.direction;
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.StormtalonAmberNeedleParticle : EffectDrawing.StormNeedleParticle,
                    rim,
                    tangent * Main.rand.NextFloat(5f, 11f),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.15f),
                    lifetimeOverride: 14
                );
            }
        }

        if (_age == 8 || _age == 17 || _age == 26)
            DischargeShockPulse(owner, overheadAnchor);

        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    private void DischargeShockPulse(Player owner, Vector2 origin)
    {
        float radiusSq = ShockRadiusPx * ShockRadiusPx;
        int shockDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.65f));
        int critChance = (int)owner.GetTotalCritChance(DamageClass.Melee);
        bool hitAny = false;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.CanBeChasedBy() && npc.type != NPCID.TargetDummy)
                continue;

            Vector2 closest = Vector2.Clamp(origin, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
            if (Vector2.DistanceSquared(origin, closest) > radiusSq)
                continue;

            hitAny = true;

            if (Projectile.owner == Main.myPlayer)
            {
                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= origin.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, shockDmg, 1.5f, hitDir, crit, DamageClass.Melee);
            }

            if (!Main.dedServ)
            {
                _shockArcs.Add(new ActiveShockArc
                {
                    TargetWorld = npc.Center,
                    Age = 0,
                    MaxAge = 10,
                    Seed = Main.rand.NextFloat(1f, 99f)
                });

                EffectDrawing.SpawnParallaxNeedleWave(
                    npc.Center, 10, 7f, 22f, ElectricCyan, BoltWhite, 0.89f, 7, 14, 0.95f
                );
                ParticleSystem.SpawnBurst(EffectDrawing.StormStarParticle, npc.Center, 6, 3f, 11f, 0.65f, 1.25f);
            }
        }

        if (hitAny && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item93 with { Pitch = 0.25f, Volume = 0.55f }, origin);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(StormtalonGlaive.GlowAssetPath).Value;
        Vector2 originCenter = tex.Size() * 0.5f;
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        float fadeIn = MathHelper.Clamp(_age / 5f, 0f, 1f);
        float fadeOut = MathHelper.Clamp((TotalTicks - _age) / 6f, 0f, 1f);
        float env = fadeIn * fadeOut;

        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            EffectDrawing.SoftVortexSwirl,
            Projectile.Center,
            radiusPx: SpinRadiusPx * 1.15f,
            spinZ: _spinAngle,
            pitchX: 1.24f,
            yawY: 0f,
            rollAfterZ: 0f,
            tint: ElectricCyan * (0.78f * env),
            additive: true
        );
        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            EffectDrawing.CelestialOccultSeal,
            Projectile.Center,
            radiusPx: SpinRadiusPx * 1.05f,
            spinZ: -_spinAngle * 0.72f,
            pitchX: 1.24f,
            yawY: 0f,
            rollAfterZ: 0f,
            tint: StormAmber * (0.65f * env),
            additive: true
        );

        EffectDrawing.DrawSwingTrail(
            pivotWorldPos: Projectile.Center,
            currentAngle: _spinAngle,
            swingDirection: Main.player[Projectile.owner].direction,
            bladeLength: SpinRadiusPx * 0.96f,
            perspectiveTilt: 0.85f,
            profile: OverheadSpinTrail,
            fadeMultiplier: env,
            customTiltScaleY: 0.30f
        );

        EffectDrawing.DrawSphericalLightningCage(
            Main.spriteBatch, screenCenter, 68f, time * 2.2f, Projectile.identity * 2.3f,
            frontHalf: false, darkColor: StormDark, glowColor: ElectricCyan, coreColor: BoltWhite,
            arcCount: 3, opacity: 0.80f * env, thicknessPx: 2.2f
        );

        float cos = MathF.Cos(_spinAngle);
        float sin = MathF.Sin(_spinAngle);
        Vector2 ellipseDir = new(cos, sin * 0.30f);
        float visualAngle = ellipseDir.ToRotation();
        float foreshortenX = MathHelper.Lerp(0.74f, 1.08f, MathF.Abs(cos));
        float foreshortenY = MathHelper.Lerp(0.84f, 1.04f, MathF.Abs(cos));
        Vector2 scale2D = new(OverheadSpriteScale * foreshortenX, OverheadSpriteScale * foreshortenY);

        float drawRot = visualAngle + MathHelper.PiOver4;
        Main.EntitySpriteDraw(tex, screenCenter, null, Color.White * env, drawRot, originCenter, scale2D, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, screenCenter, null, EffectDrawing.Emission(ElectricCyan, 1.55f * env), drawRot, originCenter, scale2D, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, screenCenter, null, EffectDrawing.Emission(StormAmber, 0.72f * env), drawRot, originCenter, scale2D, SpriteEffects.None);

        float snap = MathF.Floor(time * 24f);
        for (int k = 0; k < 2; k++)
        {
            float a0 = _spinAngle + k * MathHelper.Pi;
            float a1 = a0 + 1.55f;
            Vector2 p0 = Projectile.Center + new Vector2(MathF.Cos(a0) * SpinRadiusPx * 0.96f, MathF.Sin(a0) * SpinRadiusPx * 0.30f);
            Vector2 p1 = Projectile.Center + new Vector2(MathF.Cos(a1) * SpinRadiusPx * 0.96f, MathF.Sin(a1) * SpinRadiusPx * 0.30f);

            EffectDrawing.DrawPureWhiteStormLightning(
                Main.spriteBatch,
                p0 - Main.screenPosition,
                p1 - Main.screenPosition,
                segments: 6,
                jagAmplitude: 14f,
                thickness: 2.8f * env,
                outerGlowColor: k == 0 ? ElectricCyan : StormAmber,
                seed: snap * 6.1f + k * 19.3f,
                withFork: false,
                opacity: 0.94f * env
            );
        }

        for (int i = 0; i < _shockArcs.Count; i++)
        {
            ActiveShockArc arc = _shockArcs[i];
            float arcFade = 1f - (arc.Age / (float)arc.MaxAge);
            Vector2 dstScreen = arc.TargetWorld - Main.screenPosition;

            EffectDrawing.DrawVoltaicBeamArc(
                Main.spriteBatch,
                Projectile.Center,
                arc.TargetWorld,
                widthPx: 34f * arcFade,
                opacity: 0.75f * arcFade,
                seed: arc.Seed,
                darkColor: StormDark,
                arcColor: StormAmber,
                coreColor: BoltWhite,
                jaggedness: 0.50f,
                boltFreq: 8.0f,
                snapRate: 24f
            );

            EffectDrawing.DrawPureWhiteStormLightning(
                Main.spriteBatch,
                screenCenter,
                dstScreen,
                segments: 8,
                jagAmplitude: 28f,
                thickness: 4.4f * arcFade,
                outerGlowColor: i % 2 == 0 ? ElectricCyan : RoyalBlue,
                seed: snap * 7.3f + arc.Seed,
                withFork: true,
                opacity: 0.98f * arcFade
            );

            EffectDrawing.DrawSymmetricStar(Main.spriteBatch, dstScreen, 95f * arcFade, 9.5f * arcFade, ElectricCyan, 0.94f * arcFade);
        }

        return false;
    }
}

public sealed class StormtalonCursorBolt : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int DurationTicks = 24;
    private const float BlastRadiusPx = 155f;

    private static readonly Color StormDark = new(14, 18, 34);
    private static readonly Color RoyalBlue = new(34, 134, 255);
    private static readonly Color StormAmber = new(255, 192, 54);
    private static readonly Color ElectricCyan = new(92, 228, 255);
    private static readonly Color BoltWhite = new(252, 254, 244);

    private static readonly EffectDrawing.BurningShockwaveProfile StormBoltImpactWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = BoltWhite,
            MidColor = ElectricCyan,
            TrailColor = RoyalBlue,
            StartRadiusPx = 16f,
            MaxRadiusPx = 195f,
            EdgeThicknessPx = 18f,
            TrailLengthPx = 82f,
            EdgeJaggednessPx = 18f,
            NoiseFrequency = 9.2f,
            TrailTurbulence = 0.72f,
            FlowSpeed = 5.0f,
            ExpandEasePower = 2.35f
        };

    private int _age;
    private float _seed;
    private Vector2 _skyOrigin;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 44;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = DurationTicks;
    }

    public override bool? CanDamage() => _age <= 4 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 nearest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        if (Vector2.DistanceSquared(nearest, Projectile.Center) <= BlastRadiusPx * BlastRadiusPx)
            return true;

        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            _skyOrigin,
            Projectile.Center,
            54f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<StormtalonGlaive>());
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _seed = Projectile.identity * 13.1f + 4.2f;
            _skyOrigin = Projectile.Center + new Vector2(Main.rand.NextFloat(-75f, 75f), -640f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.10f, Volume = 0.92f }, Projectile.Center);
                SoundEngine.PlaySound(SoundID.Item93 with { Pitch = -0.20f, Volume = 0.72f }, Projectile.Center);

                EffectDrawing.SpawnParallaxNeedleWave(
                    Projectile.Center, 22, 10f, 36f, ElectricCyan, BoltWhite, 0.89f, 9, 18, 1.25f
                );
                EffectDrawing.SpawnParallaxNeedleWave(
                    Projectile.Center, 12, 8f, 26f, StormAmber, BoltWhite, 0.89f, 8, 16, 1.05f
                );
                ParticleSystem.SpawnBurst(EffectDrawing.StormStarParticle, Projectile.Center, 14, 3.5f, 15f, 0.75f, 1.50f);
                ParticleSystem.SpawnBurst(EffectDrawing.StormRingParticle, Projectile.Center, 3, 1f, 3f, 0.9f, 1.4f);

                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        Projectile.Center, Vector2.UnitY, 5.2f, 9f, 10, 950f
                    ));
                }
            }
        }

        _age++;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.65f, 0.92f, 1.25f) * (1f - _age / (float)DurationTicks));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float fade = MathF.Pow(1f - t, 1.28f);
        float ease = 1f - MathF.Pow(1f - t, 2.4f);
        float time = Main.GlobalTimeWrappedHourly;
        float boltStep = MathF.Floor(time * 28f) + _age / 2;

        Vector2 skyScreen = _skyOrigin - Main.screenPosition;
        Vector2 impactScreen = Projectile.Center - Main.screenPosition;
        float strikeAngle = (Projectile.Center - _skyOrigin).ToRotation();

        EffectDrawing.DrawAccretionVortex(
            worldCenter: _skyOrigin,
            diameterPx: 145f * (0.65f + 0.35f * fade),
            intensity: 0.85f * fade,
            suctionSpeed: 2.6f,
            darkColor: StormDark,
            primaryColor: ElectricCyan,
            coreColor: BoltWhite
        );

        EffectDrawing.DrawVoltaicBeamArc(
            Main.spriteBatch,
            _skyOrigin,
            Projectile.Center,
            widthPx: 68f * (0.40f + 0.60f * fade),
            opacity: 0.72f * fade,
            seed: _seed,
            darkColor: StormDark,
            arcColor: RoyalBlue,
            coreColor: BoltWhite,
            jaggedness: 0.40f,
            boltFreq: 9.0f,
            snapRate: 24f
        );

        for (int s = 0; s < 3; s++)
        {
            EffectDrawing.DrawPureWhiteStormLightning(
                Main.spriteBatch,
                skyScreen + new Vector2((s - 1) * 18f, 0f),
                impactScreen,
                segments: 12,
                jagAmplitude: s == 1 ? 26f : 42f,
                thickness: (s == 1 ? 6.2f : 3.4f) * (0.45f + 0.55f * fade),
                outerGlowColor: s == 1 ? ElectricCyan : RoyalBlue,
                seed: boltStep * 7.7f + _seed + s * 31.3f,
                withFork: true,
                opacity: (s == 1 ? 1.0f : 0.84f) * fade
            );
        }

        EffectDrawing.DrawUltraHDLightning(
            Main.spriteBatch,
            skyScreen,
            impactScreen,
            seed: boltStep * 5.3f + _seed + 91f,
            thicknessPx: 3.4f * fade,
            maxDisplacementPx: 22f,
            opacity: 0.88f * fade,
            darkShadowColor: StormDark,
            primaryGlowColor: StormAmber,
            coreColor: BoltWhite,
            spawnBranches: true
        );

        EffectDrawing.DrawBurningShockwave(
            Main.spriteBatch,
            Projectile.Center,
            t,
            in StormBoltImpactWave,
            opacity: 1.05f
        );

        EffectDrawing.DrawSapphireRays(
            Main.spriteBatch,
            impactScreen,
            diameterPx: MathHelper.Lerp(90f, 240f, ease),
            rotation: time * 2.2f + _seed,
            outerColor: RoyalBlue,
            innerColor: ElectricCyan,
            coreColor: BoltWhite,
            intensity: 0.95f * fade,
            rayDensity: 1.55f,
            coreRadius: 0.16f
        );

        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            EffectDrawing.CelestialOccultSeal,
            Projectile.Center,
            radiusPx: MathHelper.Lerp(32f, 118f, ease),
            spinZ: time * 4.5f + _seed,
            pitchX: 1.15f,
            yawY: 0.25f,
            rollAfterZ: 0f,
            tint: ElectricCyan * (0.82f * fade),
            additive: true
        );

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: impactScreen,
            forwardRotation: strikeAngle,
            progress: t,
            maxLengthPx: 265f,
            maxThicknessPx: 20f,
            darkColor: StormDark,
            glowColor: ElectricCyan,
            coreColor: BoltWhite,
            opacity: fade,
            crossRatio: 0.78f
        );

        return false;
    }
}

public sealed class StormtalonTempestDiveHoldout : ModProjectile
{
    public override string Texture => StormtalonGlaive.AssetPath;

    private const int TicksPerSpin = 10;
    private const int SpinPhaseCount = 4;
    private const int TotalSpinTicks = TicksPerSpin * SpinPhaseCount;
    private const int LungeTicks = 16;

    private static readonly Color StormDark = new(14, 18, 34);
    private static readonly Color StormAmber = new(255, 192, 54);
    private static readonly Color ElectricCyan = new(92, 228, 255);
    private static readonly Color BoltWhite = new(252, 254, 244);

    private static readonly EffectDrawing.SwingTrailProfile HorizontalSpinTrail = new(
        OuterColor: StormDark,
        MidColor: ElectricCyan,
        CoreColor: BoltWhite,
        InnerRadiusRatio: 0.28f,
        OuterRadiusRatio: 1.28f,
        ArcLengthRadians: 5.95f,
        Opacity: 0.96f
    );

    private static readonly EffectDrawing.SwingTrailProfile VerticalSpinTrail = HorizontalSpinTrail with
    {
        MidColor = StormAmber,
        OuterRadiusRatio = 1.32f,
        ArcLengthRadians = 6.10f
    };

    private static readonly EffectDrawing.SilkSteelTrailProfile SpiralSilkTrail = new(
        OuterInkColor: StormDark,
        MidSteelColor: StormAmber,
        CoreEdgeColor: BoltWhite,
        InnerRadiusRatio: 0.50f,
        OuterRadiusRatio: 1.24f,
        ArcLengthRadians: 3.80f,
        FlowSpeed: 2.8f,
        InkTurbulence: 0.80f,
        SilkThreadDensity: 26f,
        EdgeSharpness: 6.2f,
        Opacity: 0.85f
    );

    private enum TempestPhase
    {
        FourStepSpin = 0,
        UppercutJump = 1
    }

    private TempestPhase _phase = TempestPhase.FourStepSpin;
    private int _phaseTicks;
    private int _facing = 1;
    private float _startAngle;
    private float _currentAngle;
    private bool _boltCalled;

    private int ItemType => (int)Projectile.ai[0];
    private float BladeScale => 0.70f;
    private float BladeLength => 222f * BladeScale;

    private int CurrentSpinIndex => Math.Clamp(_phaseTicks / TicksPerSpin, 0, SpinPhaseCount - 1);
    private bool IsHorizontalSpin => _phase == TempestPhase.FourStepSpin && (CurrentSpinIndex % 2 == 0);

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
        Projectile.localNPCHitCooldown = 7;
        Projectile.timeLeft = TotalSpinTicks + LungeTicks + 6;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 dir = _currentAngle.ToRotationVector2();
        Vector2 start = owner.MountedCenter - dir * 24f;
        Vector2 end = owner.MountedCenter + dir * (BladeLength + (_phase == TempestPhase.UppercutJump ? 40f : 22f));
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 48f, ref contact);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (_phase == TempestPhase.UppercutJump)
        {
            modifiers.SourceDamage *= 2.10f;
            modifiers.Knockback *= 1.55f;
        }
        else
        {
            modifiers.SourceDamage *= 0.80f;
        }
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

        if (_phase == TempestPhase.FourStepSpin && _phaseTicks == 0)
        {
            _startAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
            _facing = MathF.Cos(_startAngle) >= 0f ? 1 : -1;
            owner.ChangeDir(_facing);

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.30f, Volume = 0.85f }, owner.MountedCenter);
        }

        _phaseTicks++;
        Projectile.timeLeft = 4;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (_phase == TempestPhase.FourStepSpin)
        {
            int spinIdx = CurrentSpinIndex;
            float localT = (_phaseTicks - spinIdx * TicksPerSpin) / (float)TicksPerSpin;

            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 toCursor = Main.MouseWorld - owner.MountedCenter;
                if (MathF.Abs(toCursor.X) > 10f)
                    _facing = Math.Sign(toCursor.X);

                Vector2 dir = toCursor.SafeNormalize(new Vector2(_facing, 0f));
                float targetVx = dir.X * 14.5f;
                float targetVy = dir.Y < 0f ? (dir.Y * 8.6f - 0.55f) : (dir.Y * 12.2f);

                owner.velocity.X = MathHelper.Lerp(owner.velocity.X, targetVx, 0.27f);
                owner.velocity.Y = MathHelper.Lerp(owner.velocity.Y, targetVy, dir.Y < 0f ? 0.20f : 0.25f);
            }

            owner.ChangeDir(_facing);
            int spinDir = (spinIdx % 2 == 0) ? _facing : -_facing;
            _currentAngle = _startAngle + spinDir * MathHelper.TwoPi * localT;

            Projectile.rotation = _currentAngle;
            Projectile.Center = owner.MountedCenter + _currentAngle.ToRotationVector2() * 14f;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _currentAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _currentAngle - MathHelper.PiOver2 - 0.22f * _facing);

            if (!Main.dedServ)
            {
                if (_phaseTicks % TicksPerSpin == 0 && _phaseTicks < TotalSpinTicks)
                {
                    float pitch = 0.26f + spinIdx * 0.08f;
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.85f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(
                        owner.MountedCenter, 10, 7f, 22f, IsHorizontalSpin ? ElectricCyan : StormAmber, BoltWhite, 0.89f, 6, 13, 0.95f
                    );
                }

                Vector2 tip = Projectile.Center + _currentAngle.ToRotationVector2() * BladeLength;
                ParticleSystem.Spawn(
                    IsHorizontalSpin ? EffectDrawing.StormNeedleParticle : EffectDrawing.StormtalonAmberNeedleParticle,
                    tip,
                    -owner.velocity * 0.22f + Main.rand.NextVector2Circular(4f, 4f),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.25f),
                    lifetimeOverride: 13
                );
            }

            if (_phaseTicks >= TotalSpinTicks)
            {
                _phase = TempestPhase.UppercutJump;
                _phaseTicks = 0;
                Projectile.ResetLocalNPCHitImmunity();
                Projectile.localNPCHitCooldown = -1;

                owner.velocity = new Vector2(_facing * 9.0f, -11.6f);
                owner.fallStart = (int)(owner.position.Y / 16f);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.15f, Volume = 0.95f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(
                        owner.MountedCenter, 20, 10f, 34f, ElectricCyan, BoltWhite, 0.89f, 8, 16, 1.22f
                    );
                }
            }
            return;
        }

        float lungeT = MathHelper.Clamp(_phaseTicks / (float)LungeTicks, 0f, 1f);
        float ease = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(lungeT / 0.62f, 0f, 1f));
        float baseForward = _facing > 0 ? 0f : MathHelper.Pi;
        _currentAngle = baseForward + MathHelper.Lerp(1.75f, -1.95f, ease) * _facing;
        float lungeExtend = MathF.Sin(lungeT * MathHelper.Pi) * 38f;

        owner.ChangeDir(_facing);
        Projectile.rotation = _currentAngle;
        Projectile.Center = owner.MountedCenter + _currentAngle.ToRotationVector2() * (14f + lungeExtend);
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _currentAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _currentAngle - MathHelper.PiOver2 - 0.2f * _facing);

        if (!_boltCalled && _phaseTicks == 4)
        {
            _boltCalled = true;
            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 delta = Main.MouseWorld - owner.MountedCenter;
                Vector2 boltTarget = owner.MountedCenter + delta.SafeNormalize(new Vector2(_facing, 0f)) * Math.Min(delta.Length(), 760f);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    boltTarget,
                    Vector2.Zero,
                    ModContent.ProjectileType<StormtalonCursorBolt>(),
                    (int)MathF.Round(Projectile.damage * 2.05f),
                    Projectile.knockBack * 1.45f,
                    Projectile.owner
                );
            }
        }

        if (_phaseTicks >= LungeTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(StormtalonGlaive.GlowAssetPath).Value;

        bool flip = _facing < 0;
        Vector2 origin = new(91f, flip ? (tex.Height - 164f) : 164f);
        const float tipAngle = -0.7981f;
        float rot = _currentAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        float fade = _phase == TempestPhase.FourStepSpin
            ? 1f
            : 1f - MathHelper.Clamp((_phaseTicks - 6) / (float)(LungeTicks - 6), 0f, 1f);

        bool horiz = IsHorizontalSpin;
        int spinDir = _phase == TempestPhase.FourStepSpin
            ? ((CurrentSpinIndex % 2 == 0) ? _facing : -_facing)
            : -_facing;

        EffectDrawing.DrawSwingTrail(
            pivotWorldPos: Projectile.Center,
            currentAngle: _currentAngle,
            swingDirection: spinDir,
            bladeLength: BladeLength * 1.16f,
            perspectiveTilt: horiz ? 0.78f : 0.0f,
            profile: horiz ? HorizontalSpinTrail : VerticalSpinTrail,
            fadeMultiplier: Math.Max(0.28f, fade),
            customTiltScaleY: horiz ? 0.34f : 1.0f
        );
        EffectDrawing.DrawSilkSteelTrail(
            pivotWorldPos: Projectile.Center,
            currentAngle: _currentAngle,
            swingDirection: spinDir,
            bladeLength: BladeLength * 1.12f,
            perspectiveTilt: horiz ? 0.78f : 0.0f,
            profile: SpiralSilkTrail,
            fadeMultiplier: Math.Max(0.25f, fade)
        );

        Vector2 bladeStart = Projectile.Center + _currentAngle.ToRotationVector2() * (BladeLength * 0.22f);
        Vector2 bladeEnd = Projectile.Center + _currentAngle.ToRotationVector2() * (BladeLength * 1.08f);
        EffectDrawing.DrawVoltaicBeamArc(
            Main.spriteBatch,
            bladeStart,
            bladeEnd,
            widthPx: 38f * Math.Max(0.3f, fade),
            opacity: 0.90f * Math.Max(0.3f, fade),
            seed: Projectile.identity * 5.7f,
            darkColor: StormDark,
            arcColor: horiz ? ElectricCyan : StormAmber,
            coreColor: BoltWhite,
            jaggedness: 0.50f,
            boltFreq: 7.5f,
            snapRate: 24f
        );

        EffectDrawing.DrawPureWhiteStormLightning(
            Main.spriteBatch,
            bladeStart - Main.screenPosition,
            bladeEnd - Main.screenPosition,
            segments: 6,
            jagAmplitude: 14f,
            thickness: 2.8f * Math.Max(0.35f, fade),
            outerGlowColor: ElectricCyan,
            seed: MathF.Floor(Main.GlobalTimeWrappedHourly * 26f) * 5.3f + Projectile.identity,
            withFork: false,
            opacity: 0.92f * Math.Max(0.35f, fade)
        );

        Vector2 drawScale = horiz
            ? new Vector2(BladeScale * 1.10f, BladeScale * 0.56f)
            : new Vector2(BladeScale, BladeScale);

        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, rot, origin, drawScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(ElectricCyan, 1.50f), rot, origin, drawScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(StormAmber, 0.78f), rot, origin, drawScale, fx);

        return false;
    }
}
