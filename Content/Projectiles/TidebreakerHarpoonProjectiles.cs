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

public sealed class TidebreakerChainSlashHoldout : ModProjectile
{
    public override string Texture => TidebreakerHarpoon.AssetPath;

    private static readonly Color AbyssInk = new(8, 20, 36);
    private static readonly Color SeaAzure = new(36, 198, 245);
    private static readonly Color BiolumTurq = new(54, 232, 228);
    private static readonly Color FoamWhite = new(232, 253, 255);

    private static readonly EffectDrawing.SwingTrailProfile SeaSwingTrail = new(
        OuterColor: AbyssInk,
        MidColor: SeaAzure,
        CoreColor: FoamWhite,
        InnerRadiusRatio: 0.48f,
        OuterRadiusRatio: 1.05f,
        ArcLengthRadians: 3.65f,
        Opacity: 0.94f
    );

    private static readonly EffectDrawing.SilkSteelTrailProfile SeaSilkTrail = new(
        OuterInkColor: AbyssInk,
        MidSteelColor: BiolumTurq,
        CoreEdgeColor: FoamWhite,
        InnerRadiusRatio: 0.65f,
        OuterRadiusRatio: 1.03f,
        ArcLengthRadians: 2.65f,
        FlowSpeed: 2.2f,
        InkTurbulence: 0.85f,
        SilkThreadDensity: 24f,
        EdgeSharpness: 6.0f,
        Opacity: 0.78f
    );

    private int ComboStep => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];

    private int _age;
    private int _duration;
    private int _facing = 1;
    private float _aimAngle;
    private float _currentAngle;
    private float _currentReachPx;
    private Vector2 _harpoonWorldPos;
    private Vector2 _prevHarpoonPos;

    private float SpriteScale => 0.28f; // -50% размера гарпуна

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;
    }

    public override void SetDefaults()
    {
        Projectile.width = 36;
        Projectile.height = 36;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 36;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)Math.Max(1, _duration);
        return (t >= 0.14f && t <= 0.84f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 dir = _currentAngle.ToRotationVector2();
        Vector2 tipWorld = _harpoonWorldPos + dir * 36f;
        Vector2 baseWorld = ComboStep == 2
            ? owner.MountedCenter + dir * 24f
            : _harpoonWorldPos - dir * 36f;

        float contact = 0f;
        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), baseWorld, tipWorld, 42f, ref contact))
            return true;

        if (_prevHarpoonPos != Vector2.Zero && Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _prevHarpoonPos, tipWorld, 38f, ref contact))
            return true;

        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 0.92f,
            1 => 0.96f,
            2 => 1.24f,
            3 => 1.08f,
            _ => 1.32f
        };

        if (ComboStep == 2 || ComboStep == 4)
            modifiers.ArmorPenetration += 6;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 12, 8f, 26f, SeaAzure, FoamWhite, 0.89f, 7, 14, 1.05f,
                coneAngle: _currentAngle, coneSpread: 1.2f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.TidebreakerSeaStarParticle, target.Center, 7, 3f, 11f, 0.65f, 1.25f);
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
            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
            _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            // -25% скорости атаки ЛКМ: 18->24, 17->23, 13->17, 14->19
            _duration = ComboStep switch
            {
                0 or 1 => 24,
                2 => 23,
                3 => 17,
                _ => 19
            };
            Projectile.timeLeft = _duration;

            if (!Main.dedServ)
            {
                float pitch = ComboStep >= 3 ? 0.25f : (ComboStep == 2 ? -0.18f : -0.05f);
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.82f }, owner.MountedCenter);
            }
        }

        _prevHarpoonPos = _harpoonWorldPos;
        _age++;
        float t = MathHelper.Clamp(_age / (float)Math.Max(1, _duration), 0f, 1f);
        float ease = MathHelper.SmoothStep(0f, 1f, t);

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float reachEnv = MathF.Sin(t * MathHelper.Pi);

        if (ComboStep == 0 || ComboStep == 1)
        {
            float sign = ComboStep == 0 ? 1f : -1f;
            float sweepOffset = MathHelper.Lerp(-1.68f, 1.68f, ease) * sign * _facing;
            _currentReachPx = 72f + 192f * MathF.Pow(reachEnv, 0.68f); // +36px остриё = ~300px рендж

            Vector2 localDir = new(MathF.Cos(sweepOffset), MathF.Sin(sweepOffset) * 0.44f);
            Vector2 worldDir = localDir.RotatedBy(_aimAngle);
            _harpoonWorldPos = owner.MountedCenter + worldDir * _currentReachPx;
            _currentAngle = worldDir.ToRotation();
        }
        else if (ComboStep == 2)
        {
            float thrust = t < 0.42f
                ? 1f - MathF.Pow(1f - (t / 0.42f), 2.8f)
                : 1f - MathF.Pow((t - 0.42f) / 0.58f, 1.5f);
            _currentAngle = _aimAngle;
            _currentReachPx = 42f + 224f * thrust; // +36px остриё = ~302px рендж
            _harpoonWorldPos = owner.MountedCenter + _aimAngle.ToRotationVector2() * _currentReachPx;
        }
        else
        {
            bool firstDiag = ComboStep == 3;
            float sweepSign = firstDiag ? 1f : -1f;
            float diagTilt = (firstDiag ? 0.62f : -0.62f) * _facing;
            float sweep = MathHelper.Lerp(-1.55f, 1.55f, ease) * sweepSign * _facing;

            Vector2 localDir = new(MathF.Cos(sweep), MathF.Sin(sweep) * 0.48f);
            Vector2 tiltedDir = localDir.RotatedBy(_aimAngle + diagTilt);
            _currentReachPx = 70f + 190f * MathF.Pow(reachEnv, 0.65f);
            _harpoonWorldPos = owner.MountedCenter + tiltedDir * _currentReachPx;
            _currentAngle = tiltedDir.ToRotation();
        }

        Projectile.Center = _harpoonWorldPos;
        Projectile.rotation = _currentAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, (_harpoonWorldPos - owner.MountedCenter).ToRotation() - MathHelper.PiOver2);

        if (!Main.dedServ)
        {
            Lighting.AddLight(_harpoonWorldPos, new Vector3(0.24f, 0.84f, 1.08f));
            if (_age % 2 == 0)
            {
                Vector2 tip = _harpoonWorldPos + _currentAngle.ToRotationVector2() * 30f;
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.TidebreakerSeaStarParticle : EffectDrawing.TidebreakerWaterNeedleParticle,
                    tip,
                    (_harpoonWorldPos - _prevHarpoonPos) * 0.25f + Main.rand.NextVector2Circular(2.5f, 2.5f),
                    scaleMult: Main.rand.NextFloat(0.60f, 1.05f),
                    lifetimeOverride: 13
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(TidebreakerHarpoon.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)Math.Max(1, _duration), 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);

        bool flip = _facing < 0;
        const float tipAngle = -0.7727f;
        Vector2 origin = tex.Size() * 0.5f;
        float drawRot = _currentAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 dir = _currentAngle.ToRotationVector2();
        Vector2 pommelWorld = _harpoonWorldPos - dir * 28f;

        EffectDrawing.DrawNauticalChainTether(
            Main.spriteBatch,
            owner.MountedCenter,
            pommelWorld,
            sagPx: 3f * (1f - env),
            pulse01: 0.72f * env,
            opacity: 0.96f,
            scale: 0.36f
        );

        if (ComboStep == 2)
        {
            Vector2 mid = Vector2.Lerp(owner.MountedCenter, _harpoonWorldPos + dir * 34f, 0.55f);
            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch,
                worldCenter: mid,
                rotation: _aimAngle,
                lengthPx: _currentReachPx + 65f,
                widthPx: 46f * env,
                opacity: 0.95f * env,
                seed: Projectile.identity * 4.3f,
                darkColor: AbyssInk,
                midColor: SeaAzure,
                coreColor: FoamWhite,
                flowSpeed: 9.5f,
                turbulence: 1.15f,
                heat: 0.55f
            );

            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.SoftShockwaveRing,
                owner.MountedCenter + dir * 68f,
                radiusPx: 40f + 32f * t,
                spinZ: Main.GlobalTimeWrappedHourly * 4f,
                pitchX: 0f,
                yawY: 1.18f,
                rollAfterZ: _aimAngle,
                tint: BiolumTurq * (0.85f * env),
                additive: true
            );
        }
        else
        {
            int swingDir = (ComboStep == 0 || ComboStep == 3) ? _facing : -_facing;
            float ellipseTilt = ComboStep >= 3 ? (ComboStep == 3 ? 0.62f : -0.62f) * _facing : 0f;

            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: owner.MountedCenter,
                currentAngle: _currentAngle,
                swingDirection: swingDir,
                bladeLength: _currentReachPx + 34f,
                perspectiveTilt: 0.72f,
                profile: SeaSwingTrail,
                fadeMultiplier: env,
                ellipseRotation: _aimAngle + ellipseTilt,
                customTiltScaleY: 0.45f
            );

            EffectDrawing.DrawSilkSteelTrail(
                pivotWorldPos: owner.MountedCenter,
                currentAngle: _currentAngle,
                swingDirection: swingDir,
                bladeLength: _currentReachPx + 30f,
                perspectiveTilt: 0.72f,
                profile: SeaSilkTrail,
                fadeMultiplier: env
            );

            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch,
                worldCenter: _harpoonWorldPos,
                rotation: _currentAngle,
                lengthPx: 98f,
                widthPx: 36f * env,
                opacity: 0.92f * env,
                seed: Projectile.identity * 6.1f + ComboStep,
                darkColor: AbyssInk,
                midColor: BiolumTurq,
                coreColor: FoamWhite,
                flowSpeed: 8.5f,
                turbulence: 1.15f,
                heat: 0.45f
            );
        }

        Vector2 screenPos = _harpoonWorldPos - Main.screenPosition;
        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, SpriteScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(SeaAzure, 1.50f), drawRot, origin, SpriteScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(FoamWhite, 0.70f * env), drawRot, origin, SpriteScale, fx);

        return false;
    }
}

public sealed class TidebreakerThrownHarpoon : ModProjectile
{
    public override string Texture => TidebreakerHarpoon.AssetPath;

    private const float MaxChainBreakDistPx = 1000f;
    private const float ThrowGravity = 0.34f;
    private const int LodgedTickInterval = 15; // 1.01x урона каждые 15 тиков (4.04x/с) = ровно на +30% выше реального ДПС комбо ЛКМ (3.10x/с)!
    private const int MaxLodgedDurationTicks = 10 * 60;
    private const int TrailCap = 14;

    private static readonly Color AbyssInk = new(8, 20, 36);
    private static readonly Color SeaAzure = new(36, 198, 245);
    private static readonly Color BiolumTurq = new(54, 232, 228);
    private static readonly Color FoamWhite = new(232, 253, 255);

    private static readonly EffectDrawing.BurningShockwaveProfile RipOutWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = FoamWhite,
            MidColor = BiolumTurq,
            TrailColor = SeaAzure,
            StartRadiusPx = 18f,
            MaxRadiusPx = 240f,
            EdgeThicknessPx = 22f,
            TrailLengthPx = 108f,
            EdgeJaggednessPx = 20f,
            NoiseFrequency = 8.8f,
            TrailTurbulence = 0.78f,
            FlowSpeed = 5.4f,
            ExpandEasePower = 2.30f
        };

    private enum HarpoonState
    {
        Flying = 0,
        Lodged = 1,
        Returning = 2,
        RipBlastVisual = 3
    }

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private HarpoonState _state = HarpoonState.Flying;
    private int _lodgedNpc = -1;
    private Vector2 _lodgedOffset;
    private int _lodgedAge;
    private int _tickTimer;
    private float _pulse01;
    private int _blastAge;
    private Vector2 _blastWorld;

    public bool IsLodged => _state == HarpoonState.Lodged;
    private int ItemType => (int)Projectile.ai[0];
    private float SpriteScale => 0.30f; // -50% размера гарпуна (0.60f -> 0.30f)

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 180;
    }

    public override bool? CanDamage() => _state == HarpoonState.Flying ? null : false;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.35f;
        modifiers.ArmorPenetration += 6;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (_state == HarpoonState.Flying && target.active && target.life > 0)
        {
            _state = HarpoonState.Lodged;
            _lodgedNpc = target.whoAmI;
            _lodgedOffset = Vector2.Clamp(
                Projectile.Center - target.Center,
                new Vector2(-target.width * 0.35f, -target.height * 0.35f),
                new Vector2(target.width * 0.35f, target.height * 0.35f)
            );
            _lodgedAge = 0;
            _tickTimer = LodgedTickInterval / 2;
            _pulse01 = 1f;
            Projectile.velocity = Vector2.Zero;
            Projectile.tileCollide = false;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.25f, Volume = 0.65f }, target.Center);
                EffectDrawing.SpawnParallaxNeedleWave(target.Center, 16, 9f, 28f, SeaAzure, FoamWhite, 0.89f, 8, 16, 1.15f);
                ParticleSystem.SpawnBurst(EffectDrawing.TidebreakerSeaStarParticle, target.Center, 10, 3.5f, 13f, 0.70f, 1.35f);
            }
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_state == HarpoonState.Flying)
        {
            BeginReturn(snapped: false);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Dig with { Pitch = -0.25f, Volume = 0.75f }, Projectile.Center);
                ParticleSystem.SpawnBurst(EffectDrawing.TidebreakerWaterNeedleParticle, Projectile.Center, 10, 3f, 10f, 0.65f, 1.15f);
            }
        }
        return false;
    }

    public void TriggerRipOut(Player owner, int baseItemDamage, float knockback)
    {
        if (_state != HarpoonState.Lodged)
            return;

        Vector2 ripPos = Projectile.Center;
        if (_lodgedNpc >= 0 && _lodgedNpc < Main.maxNPCs)
        {
            NPC target = Main.npc[_lodgedNpc];
            if (target.active && !target.friendly && !target.dontTakeDamage && target.life > 0)
            {
                ripPos = target.Center;
                if (Projectile.owner == Main.myPlayer)
                {
                    int ripDamage = Math.Max(1, (int)MathF.Round(Math.Max(Projectile.damage, baseItemDamage) * 3.0f));
                    int hitDir = owner.Center.X >= target.Center.X ? 1 : -1;
                    owner.ApplyDamageToNPC(target, ripDamage, knockback * 1.6f, hitDir, crit: true, DamageClass.Melee);
                }
            }
        }

        _state = HarpoonState.RipBlastVisual;
        _blastAge = 0;
        _blastWorld = ripPos;
        Projectile.velocity = Vector2.Zero;
        Projectile.timeLeft = 22;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f, Volume = 0.95f }, ripPos);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.15f, Volume = 0.85f }, ripPos);

            EffectDrawing.SpawnParallaxNeedleWave(ripPos, 28, 12f, 44f, BiolumTurq, FoamWhite, 0.89f, 10, 20, 1.48f);
            EffectDrawing.SpawnParallaxNeedleWave(ripPos, 16, 10f, 34f, SeaAzure, FoamWhite, 0.89f, 9, 18, 1.25f);
            ParticleSystem.SpawnBurst(EffectDrawing.TidebreakerSeaStarParticle, ripPos, 18, 4.5f, 17f, 0.85f, 1.65f);

            if (Projectile.owner == Main.myPlayer)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    ripPos, (owner.Center - ripPos).SafeNormalize(Vector2.UnitX), 6.5f, 9f, 11, 950f
                ));
            }
        }
    }

    private void BeginReturn(bool snapped)
    {
        _state = HarpoonState.Returning;
        _lodgedNpc = -1;
        Projectile.tileCollide = false;
        if (snapped && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item37 with { Pitch = 0.35f, Volume = 0.80f }, Projectile.Center);
            CombatText.NewText(Projectile.Hitbox, SeaAzure, "CHAIN SNAPPED", dramatic: false);
            ParticleSystem.SpawnBurst(EffectDrawing.TidebreakerWaterNeedleParticle, Projectile.Center, 12, 4f, 12f, 0.70f, 1.25f);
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

        if (_pulse01 > 0f)
            _pulse01 = Math.Max(0f, _pulse01 - 0.06f);

        if (_state == HarpoonState.RipBlastVisual)
        {
            _blastAge++;
            Projectile.Center = Vector2.Lerp(_blastWorld, owner.MountedCenter, MathHelper.SmoothStep(0f, 1f, _blastAge / 18f));
            if (_blastAge >= 20)
                Projectile.Kill();
            return;
        }

        // При свапе оружия гарпун немедленно отцепляется и возвращается к игроку!
        if (owner.HeldItem.type != ItemType && (_state == HarpoonState.Flying || _state == HarpoonState.Lodged))
            BeginReturn(snapped: false);

        float distToPlayer = Vector2.Distance(owner.MountedCenter, Projectile.Center);

        if (_state == HarpoonState.Flying)
        {
            Projectile.timeLeft = 60;
            Projectile.velocity.Y = MathF.Min(22f, Projectile.velocity.Y + ThrowGravity);
            if (Projectile.velocity.LengthSquared() > 0.25f)
                Projectile.rotation = Projectile.velocity.ToRotation();

            int keep = Math.Min(_trailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _trail[i] = _trail[i - 1];
            _trail[0] = Projectile.Center;
            _trailCount = keep + 1;

            if (!Main.dedServ)
            {
                Lighting.AddLight(Projectile.Center, new Vector3(0.28f, 0.88f, 1.15f));
                if (Main.GameUpdateCount % 2 == 0)
                {
                    ParticleSystem.Spawn(
                        EffectDrawing.TidebreakerWaterNeedleParticle,
                        Projectile.Center + Main.rand.NextVector2Circular(6f, 6f),
                        -Projectile.velocity * 0.18f + Main.rand.NextVector2Circular(2f, 2f),
                        scaleMult: Main.rand.NextFloat(0.65f, 1.10f),
                        lifetimeOverride: 14
                    );
                }
            }

            if (distToPlayer > 760f)
                BeginReturn(snapped: false);
            return;
        }

        if (_state == HarpoonState.Lodged)
        {
            Projectile.timeLeft = 60;
            _lodgedAge++;

            if (_lodgedNpc < 0 || _lodgedNpc >= Main.maxNPCs)
            {
                BeginReturn(snapped: false);
                return;
            }

            NPC target = Main.npc[_lodgedNpc];
            if (!target.active || target.friendly || target.dontTakeDamage || target.life <= 0)
            {
                BeginReturn(snapped: false);
                return;
            }

            Projectile.Center = target.Center + _lodgedOffset;

            if (Vector2.Distance(owner.MountedCenter, Projectile.Center) > MaxChainBreakDistPx || _lodgedAge >= MaxLodgedDurationTicks)
            {
                BeginReturn(snapped: true);
                return;
            }

            _tickTimer++;
            if (_tickTimer >= LodgedTickInterval)
            {
                _tickTimer = 0;
                _pulse01 = 1f;

                if (Projectile.owner == Main.myPlayer)
                {
                    int tickDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.01f));
                    int critChance = (int)owner.GetTotalCritChance(DamageClass.Melee);
                    bool crit = Main.rand.Next(100) < critChance;
                    int hitDir = target.Center.X >= owner.Center.X ? 1 : -1;
                    owner.ApplyDamageToNPC(target, tickDmg, 0.5f, hitDir, crit, DamageClass.Melee);
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item21 with { Pitch = 0.25f, Volume = 0.35f }, Projectile.Center);
                    ParticleSystem.SpawnBurst(EffectDrawing.TidebreakerWaterNeedleParticle, Projectile.Center, 5, 3f, 10f, 0.60f, 1.05f);
                }
            }

            if (!Main.dedServ)
                Lighting.AddLight(Projectile.Center, new Vector3(0.28f, 0.88f, 1.15f));

            return;
        }

        // Фаза возврата к игроку (ускоренный возврат, особенно если игрок свапнул оружие!)
        Projectile.timeLeft = 40;
        Vector2 toOwner = owner.MountedCenter - Projectile.Center;
        float returnDist = toOwner.Length();
        if (returnDist <= 38f)
        {
            Projectile.Kill();
            return;
        }

        Vector2 pullDir = toOwner / returnDist;
        float returnSpeed = owner.HeldItem.type != ItemType ? 38f : 32f;
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, pullDir * returnSpeed, 0.34f);
        Projectile.rotation = (-pullDir).ToRotation();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(TidebreakerHarpoon.GlowAssetPath).Value;

        if (_state == HarpoonState.RipBlastVisual)
        {
            float p = MathHelper.Clamp(_blastAge / 20f, 0f, 1f);
            float fade = 1f - p * p;

            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _blastWorld, p, in RipOutWave, opacity: 1.15f);
            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                _blastWorld - Main.screenPosition,
                diameterPx: MathHelper.Lerp(95f, 290f, p),
                rotation: Main.GlobalTimeWrappedHourly * 2.4f,
                outerColor: AbyssInk,
                innerColor: SeaAzure,
                coreColor: FoamWhite,
                intensity: 1.05f * fade,
                rayDensity: 1.55f,
                coreRadius: 0.16f
            );
            return false;
        }

        Vector2 dir = Projectile.rotation.ToRotationVector2();
        Vector2 pommelWorld = Projectile.Center - dir * 28f;
        float dist = Vector2.Distance(owner.MountedCenter, pommelWorld);
        float tension = Math.Clamp(dist / MaxChainBreakDistPx, 0f, 1f);
        float sag = _state == HarpoonState.Lodged ? MathHelper.Lerp(14f, 1f, tension) : 3f;

        EffectDrawing.DrawNauticalChainTether(
            Main.spriteBatch,
            owner.MountedCenter,
            pommelWorld,
            sagPx: sag,
            pulse01: Math.Max(_pulse01, _state == HarpoonState.Lodged ? 0.45f + 0.55f * tension : 0.65f),
            opacity: 0.96f,
            scale: 0.36f
        );

        if (_state == HarpoonState.Flying && _trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: Projectile.Center,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: 22f,
                darkOutlineColor: AbyssInk,
                primaryGlowColor: SeaAzure,
                coreGlowColor: FoamWhite,
                opacity: 0.85f,
                darkAlpha: 0.55f
            );
        }

        if (_state == HarpoonState.Lodged)
        {
            float ringPulse = 0.78f + 0.22f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.SoftShockwaveRing,
                Projectile.Center,
                radiusPx: (24f + 12f * _pulse01) * ringPulse,
                spinZ: Main.GlobalTimeWrappedHourly * 4.2f,
                pitchX: 0f,
                yawY: 1.10f,
                rollAfterZ: Projectile.rotation,
                tint: BiolumTurq * (0.72f + 0.25f * _pulse01),
                additive: true
            );
        }

        bool flip = MathF.Cos(Projectile.rotation) < 0f;
        const float tipAngle = -0.7727f;
        float drawRot = Projectile.rotation + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, SpriteScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(SeaAzure, 1.55f + 0.75f * _pulse01), drawRot, origin, SpriteScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(FoamWhite, 0.45f + 0.65f * _pulse01), drawRot, origin, SpriteScale, fx);

        return false;
    }
}
