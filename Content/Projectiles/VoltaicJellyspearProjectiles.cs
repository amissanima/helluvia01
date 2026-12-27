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
/// Неоново-розовая молния с небес Voltaic Jellyspear:
/// Стремительно идёт вниз от верхнего края экрана, пока НЕ ударит врага (entity),
/// НЕ упрётся в сплошной тайл, либо НЕ уйдёт за нижний край экрана!
/// </summary>
public sealed class VoltaicPinkSkyBolt : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int PostStopFadeTicks = 15;
    private const float DescentSpeedPxPerTick = 128f;
    private const float BlastRadiusPx = 68f;

    private static readonly Color AbyssIndigo = new(18, 8, 34);
    private static readonly Color DeepMagenta = new(176, 22, 128);
    private static readonly Color NeonPink = new(255, 62, 168);
    private static readonly Color ArcWhite = new(255, 242, 250);

    private int DelayTicks => Math.Max(0, (int)Projectile.ai[0]);
    private float PowerScale => Projectile.ai[1] > 0.1f ? Projectile.ai[1] : 1.0f;

    private int _waitTicks;
    private int _age;
    private int _stopAge = -1;
    private bool _stopped;
    private bool _hitSolidOrEntity;
    private float _seed;
    private Vector2 _skyOrigin;
    private Vector2 _tipWorld;
    private Vector2 _prevTipWorld;
    private Vector2 _descentDir = Vector2.UnitY;
    private float _minTileCheckY;
    private float _screenBottomLimitY;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 60;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (_waitTicks < DelayTicks || _age <= 0)
            return false;

        if (!_stopped)
            return null;

        return (_age - _stopAge) <= 3 ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_waitTicks < DelayTicks || _age <= 0)
            return false;

        float contact = 0f;
        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _skyOrigin, _tipWorld, 38f * PowerScale, ref contact))
            return true;

        if (_hitSolidOrEntity)
        {
            float r = BlastRadiusPx * PowerScale;
            Vector2 nearest = Vector2.Clamp(_tipWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearest, _tipWorld) <= r * r;
        }

        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<VoltaicJellyspear>());

        if (!_stopped)
        {
            _tipWorld = Vector2.Clamp(_tipWorld, target.Hitbox.TopLeft(), target.Hitbox.BottomRight());
            TerminateBolt(hitTargetOrTile: true);
        }
    }

    private void TerminateBolt(bool hitTargetOrTile)
    {
        if (_stopped)
            return;

        _stopped = true;
        _hitSolidOrEntity = hitTargetOrTile;
        _stopAge = _age;
        Projectile.Center = _tipWorld;
        Projectile.timeLeft = PostStopFadeTicks;

        if (hitTargetOrTile && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f + Main.rand.NextFloat(-0.08f, 0.12f), Volume = 0.56f }, _tipWorld);
            EffectDrawing.SpawnParallaxNeedleWave(_tipWorld, 14, 8f, 28f, NeonPink, ArcWhite, 0.89f, 7, 15, 1.08f * PowerScale);
            ParticleSystem.SpawnBurst(EffectDrawing.VoltaicPinkStarParticle, _tipWorld, 9, 3f, 13f, 0.65f, 1.28f);
        }
    }

    private bool TryFindFirstEntityAlongSegment(Vector2 a, Vector2 b, out Vector2 hitWorld)
    {
        hitWorld = b;
        float bestT = float.MaxValue;
        Vector2 ab = b - a;
        float abLenSq = ab.LengthSquared();
        if (abLenSq < 1f)
            return false;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.CanBeChasedBy() && npc.type != NPCID.TargetDummy)
                continue;

            float contact = 0f;
            if (!Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), a, b, 24f * PowerScale, ref contact))
                continue;

            float t = Math.Clamp(Vector2.Dot(npc.Center - a, ab) / abLenSq, 0f, 1f);
            if (t < bestT)
            {
                bestT = t;
                hitWorld = a + ab * t;
            }
        }

        return bestT < float.MaxValue;
    }

    private bool TryFindFirstSolidTileAlongSegment(Vector2 a, Vector2 b, out Vector2 hitWorld)
    {
        hitWorld = b;
        float dist = Vector2.Distance(a, b);
        int steps = Math.Max(1, (int)MathF.Ceiling(dist / 8f));

        for (int s = 1; s <= steps; s++)
        {
            Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
            if (p.Y < _minTileCheckY)
                continue;

            int tx = Math.Clamp((int)(p.X / 16f), 1, Main.maxTilesX - 2);
            int ty = Math.Clamp((int)(p.Y / 16f), 1, Main.maxTilesY - 2);
            Tile tile = Framing.GetTileSafely(tx, ty);
            if (tile.HasUnactuatedTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType])
            {
                hitWorld = p;
                return true;
            }
        }

        return false;
    }

    public override void AI()
    {
        if (_waitTicks < DelayTicks)
        {
            _waitTicks++;
            Projectile.timeLeft = 45;
            return;
        }

        Player owner = Main.player[Projectile.owner];

        if (_age == 0)
        {
            _seed = Projectile.identity * 11.7f + 2.3f;
            float topY = !Main.dedServ && Projectile.owner == Main.myPlayer
                ? Main.screenPosition.Y - 40f
                : owner.Center.Y - 560f;
            _screenBottomLimitY = !Main.dedServ && Projectile.owner == Main.myPlayer
                ? Main.screenPosition.Y + Main.screenHeight + 48f
                : owner.Center.Y + 620f;

            _minTileCheckY = MathF.Min(Projectile.Center.Y, owner.Top.Y) - 64f;

            float slantX = Main.rand.NextFloat(-44f, 44f);
            _skyOrigin = new Vector2(Projectile.Center.X + slantX, topY);
            _descentDir = (new Vector2(Projectile.Center.X, Projectile.Center.Y + 260f) - _skyOrigin).SafeNormalize(Vector2.UnitY);
            _tipWorld = _skyOrigin;
            _prevTipWorld = _skyOrigin;
            Projectile.timeLeft = 45;

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.42f, Volume = 0.36f }, Projectile.Center);
        }

        _age++;

        if (!_stopped)
        {
            _prevTipWorld = _tipWorld;
            Vector2 nextTip = _tipWorld + _descentDir * DescentSpeedPxPerTick;

            bool hitEntity = TryFindFirstEntityAlongSegment(_prevTipWorld, nextTip, out Vector2 entityPt);
            bool hitTile = TryFindFirstSolidTileAlongSegment(_prevTipWorld, nextTip, out Vector2 tilePt);

            if (hitEntity && (!hitTile || entityPt.Y <= tilePt.Y))
            {
                _tipWorld = entityPt;
                TerminateBolt(hitTargetOrTile: true);
            }
            else if (hitTile)
            {
                _tipWorld = tilePt;
                TerminateBolt(hitTargetOrTile: true);
            }
            else if (nextTip.Y >= _screenBottomLimitY)
            {
                _tipWorld = new Vector2(nextTip.X, _screenBottomLimitY);
                TerminateBolt(hitTargetOrTile: false);
            }
            else
            {
                _tipWorld = nextTip;
                Projectile.Center = _tipWorld;
                Projectile.timeLeft = PostStopFadeTicks + 12;
            }
        }

        if (!Main.dedServ)
        {
            float fade = _stopped ? Math.Clamp(Projectile.timeLeft / (float)PostStopFadeTicks, 0f, 1f) : 1f;
            Lighting.AddLight(_tipWorld, new Vector3(1.10f, 0.26f, 0.78f) * fade);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _waitTicks < DelayTicks || _age == 0)
            return false;

        float fade = _stopped
            ? MathF.Pow(MathHelper.Clamp(Projectile.timeLeft / (float)PostStopFadeTicks, 0f, 1f), 1.25f)
            : 1f;
        float postT = _stopped
            ? MathHelper.Clamp((_age - _stopAge) / (float)PostStopFadeTicks, 0f, 1f)
            : 0f;
        float ease = 1f - MathF.Pow(1f - postT, 2.4f);
        float time = Main.GlobalTimeWrappedHourly;
        float snap = MathF.Floor(time * 28f) + _age / 2;

        Vector2 skyScreen = _skyOrigin - Main.screenPosition;
        Vector2 dstScreen = _tipWorld - Main.screenPosition;

        if (Vector2.DistanceSquared(_skyOrigin, _tipWorld) > 16f)
        {
            EffectDrawing.DrawVoltaicBeamArc(
                Main.spriteBatch,
                _skyOrigin,
                _tipWorld,
                widthPx: 48f * PowerScale * (0.45f + 0.55f * fade),
                opacity: 0.78f * fade,
                seed: _seed,
                darkColor: AbyssIndigo,
                arcColor: NeonPink,
                coreColor: ArcWhite,
                jaggedness: 0.44f,
                boltFreq: 8.5f,
                snapRate: 24f
            );

            EffectDrawing.DrawPureWhiteStormLightning(
                Main.spriteBatch,
                skyScreen,
                dstScreen,
                segments: 12,
                jagAmplitude: 28f,
                thickness: 4.8f * PowerScale * fade,
                outerGlowColor: NeonPink,
                seed: snap * 6.7f + _seed,
                withFork: true,
                opacity: 0.98f * fade
            );

            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch,
                skyScreen + new Vector2(10f, 0f),
                dstScreen,
                seed: snap * 5.3f + _seed + 37f,
                thicknessPx: 2.8f * PowerScale * fade,
                maxDisplacementPx: 24f,
                opacity: 0.86f * fade,
                darkShadowColor: AbyssIndigo,
                primaryGlowColor: DeepMagenta,
                coreColor: ArcWhite,
                spawnBranches: false
            );
        }

        if (_hitSolidOrEntity)
        {
            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                dstScreen,
                diameterPx: MathHelper.Lerp(64f, 175f * PowerScale, ease),
                rotation: time * 2.4f + _seed,
                outerColor: DeepMagenta,
                innerColor: NeonPink,
                coreColor: ArcWhite,
                intensity: 0.92f * fade,
                rayDensity: 1.45f,
                coreRadius: 0.16f
            );

            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.SoftShockwaveRing,
                _tipWorld,
                radiusPx: MathHelper.Lerp(24f, 78f * PowerScale, ease),
                spinZ: time * 4.0f + _seed,
                pitchX: 1.18f,
                yawY: 0f,
                rollAfterZ: 0f,
                tint: NeonPink * (0.85f * fade),
                additive: true
            );
        }

        return false;
    }
}

/// <summary>
/// Мощная пробивающая розовая молния вперёд после ПКМ-блинка и выпада Voltaic Jellyspear (дальность 680px).
/// </summary>
public sealed class VoltaicJellyspearForwardBolt : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int DurationTicks = 20;
    private const float BoltLengthPx = 680f;

    private static readonly Color AbyssIndigo = new(18, 8, 34);
    private static readonly Color DeepMagenta = new(176, 22, 128);
    private static readonly Color NeonPink = new(255, 62, 168);
    private static readonly Color ArcWhite = new(255, 242, 250);

    private int _age;
    private float _aimAngle;
    private Vector2 _startWorld;
    private Vector2 _endWorld;
    private float _seed;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = DurationTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => _age <= 5 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _startWorld, _endWorld, 66f, ref contact);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 14;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<VoltaicJellyspear>());
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 16, 10f, 34f, NeonPink, ArcWhite, 0.89f, 8, 16, 1.25f, coneAngle: _aimAngle, coneSpread: 1.0f);
            ParticleSystem.SpawnBurst(EffectDrawing.VoltaicPinkStarParticle, target.Center, 10, 3.5f, 14f, 0.75f, 1.40f);
        }
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _seed = Projectile.identity * 17.3f + 4.1f;
            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();
            _startWorld = Projectile.Center;
            _endWorld = _startWorld + _aimAngle.ToRotationVector2() * BoltLengthPx;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.05f, Volume = 0.95f }, _startWorld);
                SoundEngine.PlaySound(SoundID.Item93 with { Pitch = 0.15f, Volume = 0.78f }, _startWorld);

                Vector2 dir = _aimAngle.ToRotationVector2();
                for (int k = 1; k <= 5; k++)
                {
                    Vector2 p = _startWorld + dir * (BoltLengthPx * (k / 5.5f));
                    ParticleSystem.SpawnBurst(EffectDrawing.VoltaicPinkNeedleParticle, p, 5, 5f, 16f, 0.70f, 1.30f);
                }

                EffectDrawing.SpawnParallaxNeedleWave(_startWorld, 24, 12f, 40f, NeonPink, ArcWhite, 0.89f, 9, 18, 1.38f, coneAngle: _aimAngle, coneSpread: 0.85f);

                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        _startWorld, dir, 6.0f, 9f, 10, 950f
                    ));
                }
            }
        }

        _age++;
        if (!Main.dedServ)
            Lighting.AddLight(Vector2.Lerp(_startWorld, _endWorld, 0.45f), new Vector3(1.20f, 0.28f, 0.85f) * (1f - _age / (float)DurationTicks));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float fade = MathF.Pow(1f - t, 1.25f);
        float time = Main.GlobalTimeWrappedHourly;
        float snap = MathF.Floor(time * 28f) + _age / 2;

        Vector2 sScreen = _startWorld - Main.screenPosition;
        Vector2 eScreen = _endWorld - Main.screenPosition;

        // 1. Основной широкий шейдерный ствол VoltaicChainArc.fx
        EffectDrawing.DrawVoltaicBeamArc(
            Main.spriteBatch,
            _startWorld,
            _endWorld,
            widthPx: 86f * (0.45f + 0.55f * fade),
            opacity: 0.90f * fade,
            seed: _seed,
            darkColor: AbyssIndigo,
            arcColor: NeonPink,
            coreColor: ArcWhite,
            jaggedness: 0.46f,
            boltFreq: 9.5f,
            snapRate: 26f
        );

        // 2. Тройная ветвистая молния по всей длине 680px
        for (int k = 0; k < 3; k++)
        {
            Vector2 perp = new(-MathF.Sin(_aimAngle), MathF.Cos(_aimAngle));
            Vector2 off = perp * ((k - 1) * 14f);
            EffectDrawing.DrawPureWhiteStormLightning(
                Main.spriteBatch,
                sScreen + off * 0.4f,
                eScreen + off,
                segments: 12,
                jagAmplitude: k == 1 ? 22f : 36f,
                thickness: (k == 1 ? 6.4f : 3.2f) * fade,
                outerGlowColor: k == 1 ? NeonPink : DeepMagenta,
                seed: snap * 7.1f + _seed + k * 29.3f,
                withFork: k == 1,
                opacity: (k == 1 ? 1.0f : 0.84f) * fade
            );
        }

        // 3. Кольцо выстрела и перекрестие у острия копья
        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            EffectDrawing.CelestialOccultSeal,
            _startWorld + _aimAngle.ToRotationVector2() * 28f,
            radiusPx: 54f + 56f * t,
            spinZ: time * 5.2f,
            pitchX: 0f,
            yawY: 1.18f,
            rollAfterZ: _aimAngle,
            tint: NeonPink * (0.90f * fade),
            additive: true
        );

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: sScreen,
            forwardRotation: _aimAngle,
            progress: t,
            maxLengthPx: 260f,
            maxThicknessPx: 22f,
            darkColor: AbyssIndigo,
            glowColor: NeonPink,
            coreColor: ArcWhite,
            opacity: fade,
            crossRatio: 0.65f
        );

        return false;
    }
}

/// <summary>
/// 3-ударное ЛКМ комбо Voltaic Jellyspear:
/// Шаг 0: Колющий выпад вперёд (+3 розовых небесных молнии по линии выпада);
/// Шаг 1: Горизонтальный 360° с разворота (+розовые небесные молнии И ВЛЕВО, И ВПРАВО);
/// Шаг 2: Мощный обратный горизонтальный 360° (+4 усиленных розовых молнии по флангам).
/// </summary>
public sealed class VoltaicJellyspearComboHoldout : ModProjectile
{
    public override string Texture => VoltaicJellyspear.AssetPath;

    private static readonly Color AbyssIndigo = new(18, 8, 34);
    private static readonly Color NeonPink = new(255, 62, 168);
    private static readonly Color ElectricMagenta = new(255, 114, 212);
    private static readonly Color ArcWhite = new(255, 242, 250);

    private static readonly EffectDrawing.SwingTrailProfile Pink360Trail = new(
        OuterColor: AbyssIndigo,
        MidColor: NeonPink,
        CoreColor: ArcWhite,
        InnerRadiusRatio: 0.30f,
        OuterRadiusRatio: 1.24f,
        ArcLengthRadians: 5.95f,
        Opacity: 0.96f
    );

    private static readonly EffectDrawing.SwingTrailProfile HeavyReverseTrail = Pink360Trail with
    {
        MidColor = ElectricMagenta,
        OuterRadiusRatio = 1.32f,
        ArcLengthRadians = 6.18f
    };

    private static readonly EffectDrawing.SilkSteelTrailProfile PinkSilkTrail = new(
        OuterInkColor: AbyssIndigo,
        MidSteelColor: ElectricMagenta,
        CoreEdgeColor: ArcWhite,
        InnerRadiusRatio: 0.52f,
        OuterRadiusRatio: 1.20f,
        ArcLengthRadians: 3.40f,
        FlowSpeed: 2.8f,
        InkTurbulence: 0.80f,
        SilkThreadDensity: 26f,
        EdgeSharpness: 6.4f,
        Opacity: 0.84f
    );

    private int ComboStep => (int)Projectile.ai[0]; // 0 = thrust, 1 = horiz 360, 2 = heavy reverse horiz 360
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(14, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _currentAngle;
    private float _thrustExtendPx;
    private bool _skyBoltsSpawned;

    private const float SpearScale = 0.58f;
    private float SpearLength => 238f * SpearScale;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 850;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 26;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.12f && t <= 0.86f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (ComboStep == 0)
        {
            Vector2 dir = _aimAngle.ToRotationVector2();
            float contact = 0f;
            return Collision.CheckAABBvLineCollision(
                targetHitbox.TopLeft(),
                targetHitbox.Size(),
                owner.MountedCenter - dir * 12f,
                owner.MountedCenter + dir * (SpearLength + _thrustExtendPx + 42f),
                50f,
                ref contact
            );
        }

        // 2.5D-горизонтальный 360° охват вокруг игрока
        float rx = SpearLength * (ComboStep == 2 ? 1.42f : 1.28f);
        float ry = SpearLength * 0.64f;
        Vector2 nearest = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = nearest - owner.MountedCenter;
        return (d.X * d.X) / (rx * rx) + (d.Y * d.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 1.05f,
            1 => 1.15f,
            _ => 1.40f
        };
        if (ComboStep == 2)
            modifiers.ArmorPenetration += 10;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 12, 8f, 26f, NeonPink, ArcWhite, 0.89f, 7, 14, 1.08f);
            ParticleSystem.SpawnBurst(EffectDrawing.VoltaicPinkStarParticle, target.Center, 6, 3f, 11f, 0.65f, 1.20f);
        }
    }

    private void SpawnComboSkyBolts(Player owner)
    {
        if (Projectile.owner != Main.myPlayer)
            return;

        int boltType = ModContent.ProjectileType<VoltaicPinkSkyBolt>();

        if (ComboStep == 0)
        {
            // 3 розовых молнии каскадом вперёд по направлению выпада!
            Vector2 dir = _aimAngle.ToRotationVector2();
            int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.68f));
            for (int i = 0; i < 3; i++)
            {
                Vector2 targetPos = owner.MountedCenter + dir * (115f + i * 105f);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    targetPos,
                    Vector2.Zero,
                    boltType,
                    dmg,
                    2.5f,
                    Projectile.owner,
                    ai0: i * 3,
                    ai1: 0.92f
                );
            }
        }
        else if (ComboStep == 1)
        {
            // Горизонтальный 360°: розовые молнии И ВЛЕВО, И ВПРАВО от игрока!
            int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.72f));
            ReadOnlySpan<float> offsetsX = stackalloc float[] { -145f, 145f, -265f, 265f };
            for (int i = 0; i < offsetsX.Length; i++)
            {
                Vector2 pos = owner.MountedCenter + new Vector2(offsetsX[i], 0f);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    pos,
                    Vector2.Zero,
                    boltType,
                    dmg,
                    3.0f,
                    Projectile.owner,
                    ai0: (i / 2) * 4,
                    ai1: 1.0f
                );
            }
        }
        else
        {
            // Мощный обратный горизонтальный 360°: 4 усиленных молнии с обеих сторон!
            int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.85f));
            ReadOnlySpan<float> offsetsX = stackalloc float[] { -165f, 165f, -310f, 310f };
            for (int i = 0; i < offsetsX.Length; i++)
            {
                Vector2 pos = owner.MountedCenter + new Vector2(offsetsX[i], Main.rand.NextFloat(-18f, 18f));
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    pos,
                    Vector2.Zero,
                    boltType,
                    dmg,
                    3.8f,
                    Projectile.owner,
                    ai0: (i / 2) * 3,
                    ai1: 1.18f
                );
            }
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
            Projectile.timeLeft = DurationTicks;

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.30f, 1 => 0.14f, _ => -0.08f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.85f }, owner.MountedCenter);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (ComboStep == 0)
        {
            float thrust = t < 0.44f
                ? 1f - MathF.Pow(1f - (t / 0.44f), 2.8f)
                : 1f - MathF.Pow((t - 0.44f) / 0.56f, 1.5f);
            _currentAngle = _aimAngle;
            _thrustExtendPx = thrust * 52f;
            Projectile.Center = owner.MountedCenter + _aimAngle.ToRotationVector2() * _thrustExtendPx;
        }
        else
        {
            int spinDir = ComboStep == 1 ? _facing : -_facing;
            float baseForward = _facing > 0 ? 0f : MathHelper.Pi;
            _currentAngle = baseForward + spinDir * (MathHelper.TwoPi * MathHelper.SmoothStep(0f, 1f, t));
            Projectile.Center = owner.MountedCenter + _currentAngle.ToRotationVector2() * 14f;
        }

        Projectile.rotation = _currentAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _currentAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _currentAngle - MathHelper.PiOver2 - 0.20f * _facing);

        if (!_skyBoltsSpawned && _age == 5)
        {
            _skyBoltsSpawned = true;
            SpawnComboSkyBolts(owner);
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(1.05f, 0.24f, 0.72f));
            if (_age % 2 == 0)
            {
                Vector2 tip = Projectile.Center + _currentAngle.ToRotationVector2() * SpearLength;
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.VoltaicPinkStarParticle : EffectDrawing.VoltaicPinkNeedleParticle,
                    tip,
                    Main.rand.NextVector2Circular(4f, 4f),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.15f),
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
        Texture2D glowTex = EffectDrawing.Texture(VoltaicJellyspear.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        Vector2 dir = _currentAngle.ToRotationVector2();

        if (ComboStep == 0)
        {
            // Колющий выпад: розовая дуга VoltaicChainArc вдоль копья + 3D-кольцо
            EffectDrawing.DrawVoltaicBeamArc(
                Main.spriteBatch,
                owner.MountedCenter,
                Projectile.Center + dir * (SpearLength * 1.18f),
                widthPx: 46f * env,
                opacity: 0.94f * env,
                seed: Projectile.identity * 4.3f,
                darkColor: AbyssIndigo,
                arcColor: NeonPink,
                coreColor: ArcWhite,
                jaggedness: 0.48f,
                boltFreq: 8.5f,
                snapRate: 24f
            );

            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.SoftShockwaveRing,
                owner.MountedCenter + dir * 56f,
                radiusPx: 38f + 34f * t,
                spinZ: Main.GlobalTimeWrappedHourly * 4.5f,
                pitchX: 0f,
                yawY: 1.18f,
                rollAfterZ: _aimAngle,
                tint: NeonPink * (0.85f * env),
                additive: true
            );
        }
        else
        {
            int spinDir = ComboStep == 1 ? _facing : -_facing;
            float rad = SpearLength * (ComboStep == 2 ? 1.32f : 1.18f);

            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: owner.MountedCenter,
                currentAngle: _currentAngle,
                swingDirection: spinDir,
                bladeLength: rad,
                perspectiveTilt: 0.78f,
                profile: ComboStep == 2 ? HeavyReverseTrail : Pink360Trail,
                fadeMultiplier: env,
                customTiltScaleY: 0.34f
            );
            EffectDrawing.DrawSilkSteelTrail(
                pivotWorldPos: owner.MountedCenter,
                currentAngle: _currentAngle,
                swingDirection: spinDir,
                bladeLength: rad * 0.96f,
                perspectiveTilt: 0.78f,
                profile: PinkSilkTrail,
                fadeMultiplier: env
            );

            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.CelestialOccultSeal,
                owner.MountedCenter,
                radiusPx: rad * 0.92f,
                spinZ: _currentAngle,
                pitchX: 1.22f,
                yawY: 0f,
                rollAfterZ: 0f,
                tint: ElectricMagenta * (0.72f * env),
                additive: true
            );
        }

        // Спрайт копья (на горизонтальных 360° слегка сжат по Y под 2.5D-плоскость!)
        bool flip = _facing < 0;
        Vector2 origin = new(78f, flip ? (tex.Height - 178f) : 178f);
        const float tipAngle = -0.7848f;
        float drawRot = _currentAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 drawScale = ComboStep == 0
            ? new Vector2(SpearScale, SpearScale)
            : new Vector2(SpearScale * 1.08f, SpearScale * 0.58f);

        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, drawScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(NeonPink, 1.55f), drawRot, origin, drawScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(ArcWhite, 0.72f * env), drawRot, origin, drawScale, fx);

        return false;
    }
}

/// <summary>
/// ПКМ Voltaic Jellyspear (КД 4.5с):
/// 1) Мгновенный WASD-блинк на ~200px (безопасная проверка тайлов + розовый портал и дуга молнии);
/// 2) Анимированный мощный выпад копьём к курсору;
/// 3) Выстрел пробивающей мощной розовой молнией вперёд (VoltaicJellyspearForwardBolt)!
/// </summary>
public sealed class VoltaicJellyspearBlinkHoldout : ModProjectile
{
    public override string Texture => VoltaicJellyspear.AssetPath;

    private const float BlinkDistancePx = 200f;
    private const int WindupAfterBlinkTicks = 5;
    private const int LungeTicks = 15;
    private const int TotalTicks = WindupAfterBlinkTicks + LungeTicks;

    private static readonly Color AbyssIndigo = new(18, 8, 34);
    private static readonly Color NeonPink = new(255, 62, 168);
    private static readonly Color ArcWhite = new(255, 242, 250);

    private static readonly EffectDrawing.MinaBossPalette PinkVoltaicPalette = new(
        ObsidianVoid: AbyssIndigo,
        DeepViolet: new Color(96, 14, 78),
        ArcaneViolet: NeonPink,
        AmuletRuby: new Color(255, 114, 212),
        AmuletGold: ArcWhite,
        EyeAmber: NeonPink,
        HotCore: ArcWhite
    );

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _thrustExtendPx;
    private Vector2 _blinkStartWorld;
    private Vector2 _blinkEndWorld;
    private float _blinkAngle;
    private bool _boltFired;

    private const float SpearScale = 0.62f;
    private float SpearLength => 238f * SpearScale;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;

    public override void SetDefaults()
    {
        Projectile.width = 52;
        Projectile.height = 52;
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

    public override bool? CanDamage() => (_age >= WindupAfterBlinkTicks && _age <= WindupAfterBlinkTicks + 10) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_age < WindupAfterBlinkTicks)
            return false;

        Player owner = Main.player[Projectile.owner];
        Vector2 dir = _aimAngle.ToRotationVector2();
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            owner.MountedCenter - dir * 14f,
            owner.MountedCenter + dir * (SpearLength + _thrustExtendPx + 56f),
            60f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.85f;
        modifiers.ArmorPenetration += 12;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
    }

    private static MeleeMotionHelper.MotionResult PerformStrictAntiClipBlink(Player owner, Vector2 dir, float maxDistPx)
    {
        return MeleeMotionHelper.SafeBlink(owner, dir, maxDistPx, fallThroughPlatforms: true);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            Vector2 blinkDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _blinkStartWorld = owner.MountedCenter;
            _blinkAngle = blinkDir.ToRotation();

            var blinkRes = PerformStrictAntiClipBlink(owner, blinkDir, BlinkDistancePx);
            owner.velocity = new Vector2(blinkRes.HitWallX ? 0f : blinkDir.X * 4.5f, blinkRes.HitWallY ? 0f : blinkDir.Y * 4.5f);
            owner.immune = true;
            owner.immuneTime = Math.Max(owner.immuneTime, 12);

            _blinkEndWorld = owner.MountedCenter;

            if (Projectile.owner == Main.myPlayer)
                _aimAngle = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(blinkDir).ToRotation();
            else
                _aimAngle = _blinkAngle;

            _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.45f, Volume = 0.85f }, _blinkEndWorld);
                EffectDrawing.SpawnParallaxNeedleWave(_blinkStartWorld, 16, 9f, 30f, NeonPink, ArcWhite, 0.89f, 8, 15, 1.15f, coneAngle: _blinkAngle, coneSpread: 1.0f);
                EffectDrawing.SpawnParallaxNeedleWave(_blinkEndWorld, 20, 10f, 34f, NeonPink, ArcWhite, 0.89f, 8, 16, 1.25f);
                ParticleSystem.SpawnBurst(EffectDrawing.VoltaicPinkStarParticle, _blinkEndWorld, 12, 3.5f, 14f, 0.70f, 1.35f);
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (_age <= WindupAfterBlinkTicks)
        {
            // Короткий выразительный замах-оттяжка копья назад перед мощным выпадом!
            if (Projectile.owner == Main.myPlayer)
            {
                _aimAngle = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(new Vector2(_facing, 0f)).ToRotation();
                _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            }
            float w = _age / (float)WindupAfterBlinkTicks;
            _thrustExtendPx = -26f * MathHelper.SmoothStep(0f, 1f, w);
            owner.velocity *= 0.85f;
        }
        else
        {
            // Мощный анимированный выпад вперёд + разряд розовой молнии!
            float lt = MathHelper.Clamp((_age - WindupAfterBlinkTicks) / (float)LungeTicks, 0f, 1f);
            float thrustCurve = lt < 0.36f
                ? 1f - MathF.Pow(1f - (lt / 0.36f), 3.0f)
                : 1f - MathF.Pow((lt - 0.36f) / 0.64f, 1.5f);

            _thrustExtendPx = MathHelper.Lerp(-24f, 76f, thrustCurve);

            if (!_boltFired && _age == WindupAfterBlinkTicks + 2)
            {
                _boltFired = true;
                Vector2 dir = _aimAngle.ToRotationVector2();
                owner.velocity = dir * 6.5f;

                if (Projectile.owner == Main.myPlayer)
                {
                    Vector2 muzzle = owner.MountedCenter + dir * (SpearLength * 0.95f);
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        muzzle,
                        dir,
                        ModContent.ProjectileType<VoltaicJellyspearForwardBolt>(),
                        (int)MathF.Round(Projectile.damage * 2.25f),
                        Projectile.knockBack * 1.4f,
                        Projectile.owner
                    );
                }

                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.15f, Volume = 0.95f }, owner.MountedCenter);
            }
        }

        owner.ChangeDir(_facing);
        Projectile.rotation = _aimAngle;
        Projectile.Center = owner.MountedCenter + _aimAngle.ToRotationVector2() * _thrustExtendPx;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _aimAngle - MathHelper.PiOver2 - 0.16f * _facing);

        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(VoltaicJellyspear.GlowAssetPath).Value;
        float blinkFade = Math.Max(0f, 1f - (_age / 16f));

        // 1. Портал отрыва в точке старта блинка + розовая молния-мостик между стартом и точкой приземления!
        if (blinkFade > 0.02f)
        {
            EffectDrawing.DrawMinaDashLaunchPortal(
                Main.spriteBatch,
                worldOrigin: _blinkStartWorld,
                dashAngle: _blinkAngle,
                progress: 1f - blinkFade,
                seed: Projectile.identity * 3.7f,
                isSuddenStrike: true,
                palette: PinkVoltaicPalette
            );

            if (Vector2.DistanceSquared(_blinkStartWorld, _blinkEndWorld) > 100f)
            {
                EffectDrawing.DrawVoltaicBeamArc(
                    Main.spriteBatch,
                    _blinkStartWorld,
                    _blinkEndWorld,
                    widthPx: 38f * blinkFade,
                    opacity: 0.85f * blinkFade,
                    seed: Projectile.identity * 6.3f,
                    darkColor: AbyssIndigo,
                    arcColor: NeonPink,
                    coreColor: ArcWhite,
                    jaggedness: 0.52f,
                    boltFreq: 9.0f,
                    snapRate: 26f
                );
            }
        }

        // 2. Копьё в анимированном выпаде + яркая розовая glow-маска
        bool flip = _facing < 0;
        Vector2 origin = new(78f, flip ? (tex.Height - 178f) : 178f);
        const float tipAngle = -0.7848f;
        float drawRot = _aimAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, SpearScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(NeonPink, 1.95f), drawRot, origin, SpearScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(ArcWhite, 0.90f), drawRot, origin, SpearScale, fx);

        return false;
    }
}
