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

/// <summary>
/// 6-шаговое комбо ЛКМ Ossuary Scythe:
/// 0, 1: 2 медленных тяжёлых горизонтальных удара (26 тиков);
/// 2, 3: 2 очень быстрых удара под углом, образующих светящийся крест (10 тиков);
/// 4:    средний двойной вертикальный прокрут на 360° (24 тика);
/// 5:    разворот и бросок хоминг-косы OssuaryScytheThrownFinisher!
/// </summary>
public sealed class OssuaryScytheComboHoldout : ModProjectile
{
    public override string Texture => OssuaryScythe.AssetPath;

    private static readonly Color AbyssInk = new(10, 3, 14);
    private static readonly Color HellCrimson = new(226, 22, 74);
    private static readonly Color CursedMagenta = new(196, 36, 148);
    private static readonly Color BonePale = new(255, 232, 220);

    private static readonly EffectDrawing.SwingTrailProfile HeavyHorizTrail = new(
        OuterColor: AbyssInk,
        MidColor: HellCrimson,
        CoreColor: BonePale,
        InnerRadiusRatio: 0.28f,
        OuterRadiusRatio: 1.24f,
        ArcLengthRadians: 4.35f,
        Opacity: 0.96f
    );

    private static readonly EffectDrawing.SwingTrailProfile FastCrossTrail = new(
        OuterColor: AbyssInk,
        MidColor: CursedMagenta,
        CoreColor: BonePale,
        InnerRadiusRatio: 0.34f,
        OuterRadiusRatio: 1.16f,
        ArcLengthRadians: 3.15f,
        Opacity: 0.96f
    );

    private static readonly EffectDrawing.SwingTrailProfile DoubleVertical360Trail = new(
        OuterColor: AbyssInk,
        MidColor: HellCrimson,
        CoreColor: BonePale,
        InnerRadiusRatio: 0.24f,
        OuterRadiusRatio: 1.30f,
        ArcLengthRadians: 6.12f,
        Opacity: 0.98f
    );

    private static readonly EffectDrawing.SilkSteelTrailProfile OssuarySilkTrail = new(
        OuterInkColor: AbyssInk,
        MidSteelColor: HellCrimson,
        CoreEdgeColor: BonePale,
        InnerRadiusRatio: 0.54f,
        OuterRadiusRatio: 1.20f,
        ArcLengthRadians: 3.10f,
        FlowSpeed: 2.6f,
        InkTurbulence: 0.88f,
        SilkThreadDensity: 26f,
        EdgeSharpness: 6.4f,
        Opacity: 0.86f
    );

    private int ComboStep => (int)Projectile.ai[0]; // 0..5
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(8, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _startBladeAngle;
    private float _prevBladeAngle;
    private float _bladeAngle;
    private int _actualSwingDir = 1;
    private bool _finisherThrown;

    private const float ScytheScale = 0.54f;
    private float ScytheLength => 215f * ScytheScale;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 750;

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
        Projectile.timeLeft = 28;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (ComboStep == 5)
            return false; // Шаг 5 — разворот и бросок самой косы!

        float t = _age / (float)DurationTicks;
        return (t >= 0.10f && t <= 0.86f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (ComboStep == 5)
            return false;

        Player owner = Main.player[Projectile.owner];
        // +30% к дальности всех атак косы!
        if (ComboStep == 4)
        {
            float r = ScytheLength * 1.72f;
            Vector2 nearest = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearest, owner.MountedCenter) <= r * r;
        }

        if (ComboStep <= 1)
        {
            // 2.5D-горизонтальная дуга (+30% ренджа = 1.90 * ScytheLength)
            Vector2 nearest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            Vector2 d = nearest - Projectile.Center;
            float rx = ScytheLength * 1.90f;
            float ry = ScytheLength * 0.78f;
            return (d.X * d.X) / (rx * rx) + (d.Y * d.Y) / (ry * ry) <= 1f;
        }

        Vector2 dir = _bladeAngle.ToRotationVector2();
        float reach = ScytheLength * 1.66f;
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            owner.MountedCenter - dir * 16f,
            owner.MountedCenter + dir * reach,
            68f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 or 1 => 1.24f, // Медленные тяжёлые горизонтальные
            2 or 3 => 0.86f, // Очень быстрый крест
            4 => 0.92f,      // Двойной вертикальный 360° бьёт дважды -> 1.84x!
            _ => 1.0f
        };
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 12, 8f, 26f, HellCrimson, BonePale, 0.89f, 7, 14, 1.08f);
            ParticleSystem.SpawnBurst(EffectDrawing.OssuaryBoneSparkParticle, target.Center, 6, 3f, 11f, 0.65f, 1.20f);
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
            Projectile.localNPCHitCooldown = ComboStep == 4 ? 10 : -1;

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 or 1 => -0.32f, 2 or 3 => 0.48f, 4 => -0.05f, _ => 0.15f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.88f }, owner.MountedCenter);
            }
        }

        if (_age > 0)
            _prevBladeAngle = _bladeAngle;

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float ease = MathHelper.SmoothStep(0f, 1f, t);

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float baseForward = _facing > 0 ? 0f : MathHelper.Pi;

        switch (ComboStep)
        {
            case 0:
                // Медленный тяжёлый горизонтальный удар #1
                _bladeAngle = _aimAngle + MathHelper.Lerp(-2.45f, 2.35f, MathF.Pow(ease, 1.15f)) * _facing;
                Projectile.Center = owner.MountedCenter + new Vector2(_facing * 12f, 0f);
                break;

            case 1:
                // Медленный тяжёлый горизонтальный удар #2 (обратный)
                _bladeAngle = _aimAngle + MathHelper.Lerp(2.45f, -2.35f, MathF.Pow(ease, 1.15f)) * _facing;
                Projectile.Center = owner.MountedCenter + new Vector2(_facing * 12f, 0f);
                break;

            case 2:
                // Очень быстрый удар под углом #1 (\)
                _bladeAngle = _aimAngle + MathHelper.Lerp(-1.85f, 1.85f, ease) * _facing;
                Projectile.Center = owner.MountedCenter + _aimAngle.ToRotationVector2() * 18f;
                break;

            case 3:
                // Очень быстрый удар под углом #2 (/) — складывается в яркий крест!
                _bladeAngle = _aimAngle + MathHelper.Lerp(1.85f, -1.85f, ease) * _facing;
                Projectile.Center = owner.MountedCenter + _aimAngle.ToRotationVector2() * 18f;
                break;

            case 4:
                // Средний двойной вертикальный прокрут на 360° (720°!)
                _bladeAngle = baseForward + (-1.95f + MathHelper.TwoPi * 2f * t) * _facing;
                Projectile.Center = owner.MountedCenter + new Vector2(_facing * 14f, -4f);
                if (_age == DurationTicks / 2 && !Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.08f, Volume = 0.88f }, owner.MountedCenter);
                break;

            default:
                // Шаг 5: разворот персонажа и бросок хоминг-косы!
                _bladeAngle = _aimAngle + (-2.4f + MathHelper.TwoPi * 0.72f * ease) * _facing;
                Projectile.Center = owner.MountedCenter;
                if (!_finisherThrown && _age == 8)
                {
                    _finisherThrown = true;
                    if (Projectile.owner == Main.myPlayer)
                    {
                        Vector2 throwDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(new Vector2(_facing, 0f));
                        Projectile.NewProjectile(
                            Projectile.GetSource_FromThis(),
                            owner.MountedCenter + throwDir * 24f,
                            throwDir * 24f,
                            ModContent.ProjectileType<OssuaryScytheThrownFinisher>(),
                            Projectile.damage,
                            Projectile.knockBack,
                            Projectile.owner,
                            ai0: ItemType,
                            ai1: _facing
                        );
                    }
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.35f, Volume = 0.95f }, owner.MountedCenter);
                }
                break;
        }

        if (_age == 1)
        {
            _startBladeAngle = _bladeAngle;
            _prevBladeAngle = _bladeAngle;
            _actualSwingDir = (ComboStep == 1 || ComboStep == 3) ? -_facing : _facing;
        }
        else
        {
            float deltaAng = _bladeAngle - _prevBladeAngle;
            if (MathF.Abs(deltaAng) > 0.001f)
                _actualSwingDir = deltaAng > 0f ? 1 : -1;
        }

        Projectile.rotation = _bladeAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.16f * _facing);

        if (!Main.dedServ && !_finisherThrown && _age % 2 == 0)
        {
            Vector2 tip = Projectile.Center + _bladeAngle.ToRotationVector2() * ScytheLength;
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.OssuaryHellfireWispParticle : EffectDrawing.OssuaryBoneSparkParticle,
                tip,
                Main.rand.NextVector2Circular(3.5f, 3.5f),
                scaleMult: Main.rand.NextFloat(0.65f, 1.15f),
                lifetimeOverride: 14
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0 || _finisherThrown)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(OssuaryScythe.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float swept = MathF.Abs(_bladeAngle - _startBladeAngle);
        int swingDir = _actualSwingDir;

        Vector2 pivot = Projectile.Center;
        float activePlaneRot = 0f;
        float activeScaleY = 1.0f;

        if (ComboStep <= 1)
        {
            // Горизонтальный 2.5D-удар: И шлейф, И сама коса лежат в ОДНОЙ 2.5D-плоскости (scaleY = 0.42)!
            activePlaneRot = 0f;
            activeScaleY = 0.42f;
            float radius = ScytheLength * 1.48f;
            float arcLen = Math.Clamp(swept, 0.25f, 3.80f);

            if (swept > 0.08f)
            {
                EffectDrawing.DrawCrimsonShadowSweep(
                    Main.spriteBatch,
                    pivotWorld: pivot,
                    radiusPx: radius,
                    currentAngle: _bladeAngle,
                    swingDirection: swingDir,
                    arcLengthRadians: arcLen,
                    ellipseRotation: activePlaneRot,
                    scaleY: activeScaleY,
                    opacity: env,
                    innerStrength: 0.44f,
                    seed: Projectile.identity * 3.7f + ComboStep * 9.1f,
                    voidColor: AbyssInk,
                    crimsonColor: HellCrimson,
                    coreColor: BonePale
                );
            }
        }
        else if (ComboStep <= 3)
        {
            // Быстрый диагональный крест: коса и шлейф лежат в ОДНОЙ наклонной 2.5D-плоскости (scaleY = 0.54)!
            float tiltAng = (ComboStep == 2 ? 0.68f : -0.68f) * _facing;
            activePlaneRot = _aimAngle + tiltAng;
            activeScaleY = 0.54f;
            pivot = owner.MountedCenter;
            float radius = ScytheLength * 1.44f;
            float arcLen = Math.Clamp(swept, 0.25f, 3.05f);

            if (swept > 0.06f)
            {
                EffectDrawing.DrawCrimsonShadowSweep(
                    Main.spriteBatch,
                    pivotWorld: pivot,
                    radiusPx: radius,
                    currentAngle: _bladeAngle,
                    swingDirection: swingDir,
                    arcLengthRadians: arcLen,
                    ellipseRotation: activePlaneRot,
                    scaleY: activeScaleY,
                    opacity: env,
                    innerStrength: 0.30f,
                    seed: Projectile.identity * 5.3f + ComboStep * 7.7f,
                    voidColor: AbyssInk,
                    crimsonColor: CursedMagenta,
                    coreColor: BonePale
                );
            }

            if (ComboStep == 3)
            {
                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: (owner.MountedCenter + _aimAngle.ToRotationVector2() * (ScytheLength * 1.12f)) - Main.screenPosition,
                    forwardRotation: _aimAngle + 0.68f,
                    progress: t,
                    maxLengthPx: 280f,
                    maxThicknessPx: 18f,
                    darkColor: AbyssInk,
                    glowColor: HellCrimson,
                    coreColor: BonePale,
                    opacity: env,
                    crossRatio: 0.94f
                );
            }
        }
        else if (ComboStep == 4)
        {
            // Двойной вертикальный 360° прокрут (чистая вертикальная плоскость scaleY = 1.0)
            activePlaneRot = 0f;
            activeScaleY = 1.0f;
            float radius = ScytheLength * 1.48f;
            float arcLen = Math.Clamp(swept, 0.30f, 5.90f);

            if (swept > 0.08f)
            {
                EffectDrawing.DrawCrimsonShadowSweep(
                    Main.spriteBatch,
                    pivotWorld: pivot,
                    radiusPx: radius,
                    currentAngle: _bladeAngle,
                    swingDirection: swingDir,
                    arcLengthRadians: arcLen,
                    ellipseRotation: 0f,
                    scaleY: 1.0f,
                    opacity: env,
                    innerStrength: 0.45f,
                    seed: Projectile.identity * 6.9f,
                    voidColor: AbyssInk,
                    crimsonColor: HellCrimson,
                    coreColor: BonePale
                );
            }
        }

        // МАТЕМАТИЧЕСКИ ТОЧНАЯ 2.5D-ПРОЕКЦИЯ КОСЫ В ТУ ЖЕ ПЛОСКОСТЬ, ЧТО И ШЛЕЙФ!
        // Изогнутое лезвие лежит строго в 2.5D-эллипсе и никогда не торчит вертикально вверх.
        bool flip = swingDir < 0;
        const float tipAngle = -0.876f;
        float leadAdjustedAngle = _bladeAngle - swingDir * 0.26f;

        EffectDrawing.DrawWeaponIn25DPlane(
            Main.spriteBatch,
            tex: tex,
            glowTex: glowTex,
            pivotWorld: pivot,
            bladeAngleInPlane: leadAdjustedAngle,
            tipAngle: tipAngle,
            gripOrigin: new Vector2(56f, 173f),
            uniformScale: ScytheScale * 1.08f,
            flipVertically: flip,
            planeRotation: activePlaneRot,
            scaleY: activeScaleY,
            lightColor: lightColor,
            glowPrimaryColor: HellCrimson,
            glowPrimaryIntensity: 1.75f,
            glowCoreColor: BonePale,
            glowCoreIntensity: 0.78f * env
        );

        return false;
    }
}

/// <summary>
/// 6-й удар комбо Ossuary Scythe:
/// Брошенная с разворота коса с ИДЕАЛЬНЫМ хомингом:
/// 1) Мгновенно находит ближайшего врага и на полной скорости влетает в него;
/// 2) Наносит 5 стремительных круговых ударов по цели (каждые 4 тика);
/// 3) Взрывается адским тёмным огнём (BurningShockwave + SapphireRays + LiquidFlameArc + партиклы);
/// 4) Красиво материализуется обратно в руке игрока через OssuaryScythePlayer!
/// </summary>
public sealed class OssuaryScytheThrownFinisher : ModProjectile
{
    public override string Texture => OssuaryScythe.AssetPath;

    private const int RapidHitCount = 5;
    private const int TicksPerRapidHit = 4;
    private const int BlastDurationTicks = 20;
    private const float BlastRadiusPx = 250f;
    private const int TrailCap = 12;

    private static readonly Color AbyssInk = new(10, 3, 14);
    private static readonly Color HellCrimson = new(226, 22, 74);
    private static readonly Color CursedMagenta = new(196, 36, 148);
    private static readonly Color BonePale = new(255, 232, 220);

    private static readonly EffectDrawing.BurningShockwaveProfile DarkHellfireWave =
        EffectDrawing.BurningShockwaveProfile.RubyConstellation with
        {
            CoreColor = BonePale,
            MidColor = HellCrimson,
            TrailColor = AbyssInk,
            StartRadiusPx = 18f,
            MaxRadiusPx = 245f,
            EdgeThicknessPx = 26f,
            TrailLengthPx = 115f,
            EdgeJaggednessPx = 22f,
            NoiseFrequency = 9.0f,
            TrailTurbulence = 0.80f,
            FlowSpeed = 5.4f,
            ExpandEasePower = 2.25f
        };

    private enum ThrowState
    {
        Seeking = 0,
        RapidShred5 = 1,
        DarkHellfireBlast = 2
    }

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private ThrowState _state = ThrowState.Seeking;
    private int _lockedNpc = -1;
    private int _age;
    private int _shredHitsDone;
    private int _shredTimer;
    private int _blastAge;
    private Vector2 _blastWorld;

    private int ItemType => (int)Projectile.ai[0];
    private float SpinSign => Projectile.ai[1] >= 0f ? 1f : -1f;
    private const float ScytheScale = 0.56f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1100;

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
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 90;
    }

    // Урон всех 5 быстрых ударов и взрыва адским огнём считаем точно и гарантированно вручную!
    public override bool? CanDamage() => false;

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active && !owner.dead)
        {
            owner.GetModPlayer<OssuaryScythePlayer>().TriggerHandMaterialize();
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.25f, Volume = 0.65f }, owner.MountedCenter);
                ParticleSystem.SpawnBurst(EffectDrawing.OssuaryHellfireWispParticle, owner.MountedCenter, 10, 2.5f, 9f, 0.70f, 1.30f);
                ParticleSystem.SpawnBurst(EffectDrawing.OssuaryBoneSparkParticle, owner.MountedCenter, 8, 3f, 11f, 0.65f, 1.20f);
            }
        }
    }

    private static int FindBestHomingTarget(Vector2 fromWorld, float maxRangePx)
    {
        int bestIdx = -1;
        float bestScore = maxRangePx * maxRangePx;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.CanBeChasedBy() && npc.type != NPCID.TargetDummy)
                continue;

            float dSq = Vector2.DistanceSquared(fromWorld, npc.Center);
            if (dSq > maxRangePx * maxRangePx)
                continue;

            float score = npc.boss ? dSq * 0.5f : dSq;
            if (score < bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }

        return bestIdx;
    }

    private void TriggerDarkHellfireDetonation(Player owner, Vector2 epicenter)
    {
        _state = ThrowState.DarkHellfireBlast;
        _blastAge = 0;
        _blastWorld = epicenter;
        Projectile.velocity = Vector2.Zero;
        Projectile.Center = epicenter;
        Projectile.timeLeft = BlastDurationTicks;

        if (Projectile.owner == Main.myPlayer)
        {
            int blastDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.95f));
            int critChance = (int)owner.GetTotalCritChance(DamageClass.Melee);
            float rSq = BlastRadiusPx * BlastRadiusPx;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                if (!npc.CanBeChasedBy() && npc.type != NPCID.TargetDummy)
                    continue;

                Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epicenter, closest) > rSq)
                    continue;

                bool crit = Main.rand.Next(100) < critChance + 20;
                int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, blastDmg, Projectile.knockBack * 1.3f, hitDir, crit, DamageClass.Melee);
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.22f, Volume = 0.90f }, epicenter);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.15f, Volume = 0.85f }, epicenter);

            EffectDrawing.SpawnParallaxNeedleWave(epicenter, 26, 11f, 42f, HellCrimson, BonePale, 0.89f, 9, 19, 1.42f);
            EffectDrawing.SpawnParallaxNeedleWave(epicenter, 16, 8f, 30f, AbyssInk, CursedMagenta, 0.89f, 8, 17, 1.25f);
            ParticleSystem.SpawnBurst(EffectDrawing.OssuaryHellfireWispParticle, epicenter, 20, 4f, 15f, 0.85f, 1.65f);
            ParticleSystem.SpawnBurst(EffectDrawing.OssuaryBoneSparkParticle, epicenter, 16, 4.5f, 17f, 0.75f, 1.50f);

            if (Projectile.owner == Main.myPlayer)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    epicenter, Vector2.UnitY, 5.5f, 9f, 10, 900f
                ));
            }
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

        _age++;

        if (_state == ThrowState.DarkHellfireBlast)
        {
            _blastAge++;
            if (_blastAge >= BlastDurationTicks)
                Projectile.Kill();
            return;
        }

        Projectile.rotation += 0.56f * SpinSign;

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.95f, 0.14f, 0.36f));
            if (_age % 2 == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.OssuaryHellfireWispParticle : EffectDrawing.OssuaryBoneSparkParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(14f, 14f),
                    -Projectile.velocity * 0.15f + Main.rand.NextVector2Circular(2.5f, 2.5f),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.20f),
                    lifetimeOverride: 14
                );
            }
        }

        // =====================================================================
        // ФАЗА 1: ИДЕАЛЬНЫЙ ХОМИНГ К ЦЕЛИ
        // =====================================================================
        if (_state == ThrowState.Seeking)
        {
            Projectile.timeLeft = 60;

            if (_lockedNpc < 0 || _lockedNpc >= Main.maxNPCs || !Main.npc[_lockedNpc].active || Main.npc[_lockedNpc].life <= 0)
                _lockedNpc = FindBestHomingTarget(Projectile.Center, 1150f);

            if (_lockedNpc >= 0)
            {
                NPC target = Main.npc[_lockedNpc];
                Vector2 toTarget = target.Center - Projectile.Center;
                float dist = toTarget.Length();
                // Идеальный хоминг — мгновенно берёт точный курс на цель без пролётов мимо!
                Projectile.velocity = toTarget.SafeNormalize(Vector2.UnitX) * MathF.Min(30f, MathF.Max(22f, dist * 0.55f));

                if (dist <= MathF.Max(42f, MathF.Max(target.width, target.height) * 0.45f))
                {
                    _state = ThrowState.RapidShred5;
                    _shredHitsDone = 0;
                    _shredTimer = TicksPerRapidHit; // Первый удар сразу!
                    Projectile.velocity = Vector2.Zero;
                }
            }
            else if (_age >= 24)
            {
                // Если рядом нет врагов — взрывается тёмным огнём в точке прилёта и возвращается в руку!
                TriggerDarkHellfireDetonation(owner, Projectile.Center);
            }
            return;
        }

        // =====================================================================
        // ФАЗА 2: 5 БЫСТРЫХ УДАРОВ ПО ЦЕЛИ -> ВЗРЫВ АДСКИМ ТЁМНЫМ ОГНЁМ!
        // =====================================================================
        Projectile.timeLeft = 60;
        if (_lockedNpc < 0 || _lockedNpc >= Main.maxNPCs || !Main.npc[_lockedNpc].active || Main.npc[_lockedNpc].life <= 0)
        {
            TriggerDarkHellfireDetonation(owner, Projectile.Center);
            return;
        }

        NPC locked = Main.npc[_lockedNpc];
        float orbitAng = _age * 0.65f * SpinSign;
        Projectile.Center = locked.Center + orbitAng.ToRotationVector2() * 28f;

        _shredTimer++;
        if (_shredTimer >= TicksPerRapidHit)
        {
            _shredTimer = 0;
            _shredHitsDone++;

            if (Projectile.owner == Main.myPlayer)
            {
                int hitDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.56f));
                int critChance = (int)owner.GetTotalCritChance(DamageClass.Melee);
                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = locked.Center.X >= owner.Center.X ? 1 : -1;
                owner.ApplyDamageToNPC(locked, hitDmg, 1.5f, hitDir, crit, DamageClass.Melee);
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.28f + _shredHitsDone * 0.08f, Volume = 0.72f }, locked.Center);
                EffectDrawing.SpawnParallaxNeedleWave(locked.Center, 10, 8f, 26f, HellCrimson, BonePale, 0.89f, 6, 13, 1.0f);
                ParticleSystem.SpawnBurst(EffectDrawing.OssuaryBoneSparkParticle, locked.Center, 6, 3f, 12f, 0.65f, 1.20f);
            }

            if (_shredHitsDone >= RapidHitCount || locked.life <= 0 || !locked.active)
                TriggerDarkHellfireDetonation(owner, locked.Center);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        if (_state == ThrowState.DarkHellfireBlast)
        {
            float p = MathHelper.Clamp(_blastAge / (float)BlastDurationTicks, 0f, 1f);
            float fade = 1f - p * p;

            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _blastWorld, p, in DarkHellfireWave, opacity: 1.20f);
            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                _blastWorld - Main.screenPosition,
                diameterPx: MathHelper.Lerp(110f, 320f, p),
                rotation: Main.GlobalTimeWrappedHourly * 2.4f,
                outerColor: AbyssInk,
                innerColor: HellCrimson,
                coreColor: BonePale,
                intensity: 1.10f * fade,
                rayDensity: 1.50f,
                coreRadius: 0.16f
            );
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: _blastWorld - Main.screenPosition,
                forwardRotation: Projectile.rotation,
                progress: p,
                maxLengthPx: 280f,
                maxThicknessPx: 22f,
                darkColor: AbyssInk,
                glowColor: HellCrimson,
                coreColor: BonePale,
                opacity: fade,
                crossRatio: 0.72f
            );
            return false;
        }

        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(OssuaryScythe.GlowAssetPath).Value;

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: Projectile.Center,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: 34f,
                darkOutlineColor: AbyssInk,
                primaryGlowColor: HellCrimson,
                coreGlowColor: BonePale,
                opacity: 0.88f,
                darkAlpha: 0.60f
            );
        }

        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Vector2 origin = tex.Size() * 0.5f;
        SpriteEffects fx = SpinSign < 0f ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, Projectile.rotation, origin, ScytheScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(HellCrimson, 1.90f), Projectile.rotation, origin, ScytheScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(BonePale, 0.80f), Projectile.rotation, origin, ScytheScale, fx);

        return false;
    }
}

/// <summary>
/// ПКМ Ossuary Scythe — «КАЗНЬ»:
/// 1) Подготовка 3.25 сек (195 тиков с учётом MeleeChargeHelper);
/// 2) Резкий рывок в сторону курсора с заранее просчитанным детектом первого врага на пути;
/// 3) Чем меньше % HP у цели, тем больше урон — вплоть до +1000% доп. урона (11.0x) при <=25% HP!
/// 4) Если удар УБИЛ врага, рывок бесконечно перенаправляется на следующую ближайшую цель, пока цели ваншотаются!
/// </summary>
public sealed class OssuaryScytheExecutionHoldout : ModProjectile
{
    public override string Texture => OssuaryScythe.AssetPath;

    private const int BasePrepareTicks = 195;   // Ровно 3.25 секунды (3.25 * 60)
    private const int DashSegmentTicks = 8;
    private const int StrikeFollowTicks = 12;
    private const float InitialDetectRangePx = 728f;
    private const float ChainRedirectRangePx = 728f;
    private const int TrailCap = 14;

    private static readonly Color AbyssInk = new(10, 3, 14);
    private static readonly Color HellCrimson = new(226, 22, 74);
    private static readonly Color CursedMagenta = new(196, 36, 148);
    private static readonly Color BonePale = new(255, 232, 220);

    private static readonly EffectDrawing.MinaBossPalette OssuaryDashPalette = new(
        ObsidianVoid: AbyssInk,
        DeepViolet: new Color(84, 12, 48),
        ArcaneViolet: HellCrimson,
        AmuletRuby: CursedMagenta,
        AmuletGold: BonePale,
        EyeAmber: HellCrimson,
        HotCore: BonePale
    );

    private static readonly EffectDrawing.SwingTrailProfile ExecSlashTrail = new(
        OuterColor: AbyssInk,
        MidColor: HellCrimson,
        CoreColor: BonePale,
        InnerRadiusRatio: 0.18f,
        OuterRadiusRatio: 1.34f,
        ArcLengthRadians: 4.10f,
        Opacity: 1.0f
    );

    private enum ExecState
    {
        Prepare325 = 0,
        DashToTarget = 1,
        StrikeAndCheckChain = 2
    }

    private readonly Vector2[] _dashTrail = new Vector2[TrailCap];
    private int _dashTrailCount;
    private readonly HashSet<int> _executedNpcs = new();

    private ExecState _state = ExecState.Prepare325;
    private int _scaledPrepareTicks = BasePrepareTicks;
    private int _stateTicks;
    private int _facing = 1;
    private float _aimAngle;
    private float _bladeAngle;
    private int _lockedTargetNpc = -1;
    private Vector2 _dashStartWorld;
    private Vector2 _dashGoalWorld;
    private int _dashPortalAge = -1;
    private int _chainCount;
    private Vector2 _lastImpactWorld;

    private int ItemType => (int)Projectile.ai[0];
    private const float ScytheScale = 0.60f;
    private float ScytheLength => 215f * ScytheScale;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;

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
        Projectile.timeLeft = 260;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false; // Урон казни рассчитывается точно по % HP цели!

    /// <summary>
    /// Заранее определяет первого врага строго на пути рывка в сторону aimDir (с коридором ширины 96px).
    /// </summary>
    private int DetectFirstEnemyAlongPath(Vector2 origin, Vector2 aimDir, float maxRangePx)
    {
        int bestIdx = -1;
        float bestAlong = float.MaxValue;
        Vector2 perp = new(-aimDir.Y, aimDir.X);

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == _lockedTargetNpc || _executedNpcs.Contains(i))
                continue;
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.CanBeChasedBy() && npc.type != NPCID.TargetDummy)
                continue;

            Vector2 rel = npc.Center - origin;
            float along = Vector2.Dot(rel, aimDir);
            if (along < -24f || along > maxRangePx)
                continue;

            float lateral = MathF.Abs(Vector2.Dot(rel, perp));
            float halfHit = MathF.Max(npc.width, npc.height) * 0.5f + 56f;
            if (lateral > halfHit)
                continue;

            if (along < bestAlong)
            {
                bestAlong = along;
                bestIdx = i;
            }
        }

        return bestIdx;
    }

    private int FindNextChainTarget(Vector2 fromWorld, float maxRangePx)
    {
        int bestIdx = -1;
        float bestDistSq = maxRangePx * maxRangePx;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == _lockedTargetNpc || _executedNpcs.Contains(i))
                continue;
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.CanBeChasedBy() && npc.type != NPCID.TargetDummy)
                continue;

            float dSq = Vector2.DistanceSquared(fromWorld, npc.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                bestIdx = i;
            }
        }

        return bestIdx;
    }

    private void LaunchDashToward(Player owner, Vector2 aimDir, int targetNpcIdx)
    {
        _state = ExecState.DashToTarget;
        _stateTicks = 0;
        _lockedTargetNpc = targetNpcIdx;
        _dashStartWorld = owner.MountedCenter;
        _dashPortalAge = 0;
        _dashTrailCount = 0;

        if (targetNpcIdx >= 0 && targetNpcIdx < Main.maxNPCs && Main.npc[targetNpcIdx].active)
        {
            NPC target = Main.npc[targetNpcIdx];
            Vector2 toTarget = target.Center - owner.MountedCenter;
            _aimAngle = toTarget.SafeNormalize(aimDir).ToRotation();
            // Останавливаемся чуть рядом с целью (с учётом её габаритов)
            float stopBack = MathF.Min(toTarget.Length(), MathF.Max(34f, target.width * 0.45f));
            _dashGoalWorld = target.Center - _aimAngle.ToRotationVector2() * stopBack;
        }
        else
        {
            _aimAngle = aimDir.ToRotation();
            _dashGoalWorld = owner.MountedCenter + aimDir * 360f;
        }

        _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
        owner.ChangeDir(_facing);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = Math.Clamp(-0.25f + _chainCount * 0.10f, -0.25f, 0.75f), Volume = 0.96f }, owner.MountedCenter);
            EffectDrawing.SpawnParallaxNeedleWave(
                _dashStartWorld, 20, 10f, 36f, HellCrimson, BonePale, 0.89f, 8, 16, 1.30f,
                coneAngle: _aimAngle + MathHelper.Pi, coneSpread: 1.0f
            );
        }
    }

    private static float ComputeExecutionDamageMultiplier(NPC target)
    {
        float hpRatio = Math.Clamp(target.life / (float)Math.Max(1, target.lifeMax), 0f, 1f);
        // При 100% HP -> 1.0x база; плавно растёт до +1000% доп. урона (11.0x!) при <= 25% HP!
        float executeProgress = Math.Clamp((1f - hpRatio) / 0.75f, 0f, 1f);
        return 1.0f + 10.0f * executeProgress;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (_dashPortalAge >= 0)
            _dashPortalAge++;

        // =====================================================================
        // ФАЗА 1: ПОДГОТОВКА КАЗНИ (3.25 СЕК = 195 ТИКОВ)
        // =====================================================================
        if (_state == ExecState.Prepare325)
        {
            if (_stateTicks == 0)
                _scaledPrepareTicks = MeleeChargeHelper.GetScaledChargeTicks(owner, BasePrepareTicks, DamageClass.Melee);

            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 toCursor = Main.MouseWorld - owner.MountedCenter;
                _aimAngle = toCursor.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
                _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            }

            owner.ChangeDir(_facing);
            owner.velocity.X *= 0.86f;
            _stateTicks++;

            float prep01 = MathHelper.Clamp(_stateTicks / (float)Math.Max(1, _scaledPrepareTicks), 0f, 1f);
            float forward = _facing > 0 ? 0f : MathHelper.Pi;
            _bladeAngle = forward + MathHelper.Lerp(-1.45f, -2.55f, MathHelper.SmoothStep(0f, 1f, prep01)) * _facing;
            Projectile.Center = owner.MountedCenter + new Vector2(-_facing * (6f + 8f * prep01), -4f);
            Projectile.rotation = _bladeAngle;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.16f * _facing);

            if (!Main.dedServ)
            {
                Vector2 bladeMid = Projectile.Center + _bladeAngle.ToRotationVector2() * (ScytheLength * 0.56f);
                Lighting.AddLight(bladeMid, new Vector3(0.95f, 0.14f, 0.36f) * (0.40f + 0.90f * prep01));

                int interval = prep01 > 0.65f ? 2 : 4;
                if (_stateTicks % interval == 0)
                {
                    Vector2 off = Main.rand.NextVector2CircularEdge(64f + 60f * prep01, 64f + 60f * prep01);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(2) ? EffectDrawing.OssuaryHellfireWispParticle : EffectDrawing.OssuaryBoneSparkParticle,
                        bladeMid + off,
                        -off * 0.10f,
                        scaleMult: Main.rand.NextFloat(0.65f, 1.35f),
                        lifetimeOverride: 15
                    );
                }

                if (_stateTicks == _scaledPrepareTicks / 3 || _stateTicks == (_scaledPrepareTicks * 2) / 3)
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.35f + 0.30f * prep01, Volume = 0.62f }, bladeMid);
            }

            if (_stateTicks >= _scaledPrepareTicks)
            {
                Vector2 dir = _aimAngle.ToRotationVector2();
                int firstTarget = DetectFirstEnemyAlongPath(owner.MountedCenter, dir, InitialDetectRangePx);
                LaunchDashToward(owner, dir, firstTarget);
            }
            return;
        }

        // =====================================================================
        // ФАЗА 2: РЕЗКИЙ РЫВОК К ОБНАРУЖЕННОЙ ЦЕЛИ
        // =====================================================================
        if (_state == ExecState.DashToTarget)
        {
            _stateTicks++;
            owner.immune = true;
            owner.immuneTime = Math.Max(owner.immuneTime, 6);

            // Обновляем точку цели в реальном времени, если враг движется
            if (_lockedTargetNpc >= 0 && _lockedTargetNpc < Main.maxNPCs && Main.npc[_lockedTargetNpc].active)
            {
                NPC target = Main.npc[_lockedTargetNpc];
                Vector2 toT = target.Center - owner.MountedCenter;
                if (toT.LengthSquared() > 16f)
                    _aimAngle = toT.ToRotation();
                _dashGoalWorld = target.Center - _aimAngle.ToRotationVector2() * MathF.Max(28f, target.width * 0.35f);
            }

            Vector2 toGoal = _dashGoalWorld - owner.MountedCenter;
            float dist = toGoal.Length();
            float stepPx = MathF.Max(42f, dist / Math.Max(1, DashSegmentTicks - _stateTicks + 1));
            Vector2 move = toGoal.SafeNormalize(_aimAngle.ToRotationVector2()) * MathF.Min(dist, stepPx);
            var moveRes = MeleeMotionHelper.SafeStepMove(owner, move, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            Vector2 safe = moveRes.ActualDelta;
            owner.velocity = new Vector2(moveRes.HitWallX ? 0f : move.X * 0.25f, moveRes.HitWallY ? 0f : move.Y * 0.25f);

            _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            owner.ChangeDir(_facing);
            _bladeAngle = _aimAngle + (-2.35f) * _facing;
            Projectile.Center = owner.MountedCenter;
            Projectile.rotation = _bladeAngle;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);

            int keep = Math.Min(_dashTrailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _dashTrail[i] = _dashTrail[i - 1];
            _dashTrail[0] = owner.MountedCenter;
            _dashTrailCount = keep + 1;

            if (!Main.dedServ)
            {
                ParticleSystem.Spawn(
                    _stateTicks % 2 == 0 ? EffectDrawing.OssuaryHellfireWispParticle : EffectDrawing.OssuaryBoneSparkParticle,
                    owner.MountedCenter + Main.rand.NextVector2Circular(14f, 16f),
                    -move * 0.18f,
                    scaleMult: Main.rand.NextFloat(0.80f, 1.35f),
                    lifetimeOverride: 15
                );
            }

            if (dist <= 36f || _stateTicks >= DashSegmentTicks || safe.Length() < 4f)
            {
                _state = ExecState.StrikeAndCheckChain;
                _stateTicks = 0;
                ExecuteTargetAndCheckChain(owner);
            }
            return;
        }

        // =====================================================================
        // ФАЗА 3: РАЗРУБ КАЗНИ (И ПЕРЕНАПРАВЛЕНИЕ ПРИ УБИЙСТВЕ!)
        // =====================================================================
        _stateTicks++;
        float st = MathHelper.Clamp(_stateTicks / (float)StrikeFollowTicks, 0f, 1f);
        float cutEase = 1f - MathF.Pow(1f - Math.Min(1f, st / 0.55f), 2.8f);
        float fwd = _facing > 0 ? 0f : MathHelper.Pi;
        _bladeAngle = fwd + MathHelper.Lerp(-2.35f, 1.75f, cutEase) * _facing;

        owner.ChangeDir(_facing);
        owner.velocity *= 0.85f;
        Projectile.Center = owner.MountedCenter;
        Projectile.rotation = _bladeAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);

        if (_stateTicks >= StrikeFollowTicks)
            Projectile.Kill();
    }

    private void ExecuteTargetAndCheckChain(Player owner)
    {
        _lastImpactWorld = owner.MountedCenter + _aimAngle.ToRotationVector2() * 72f;
        bool killedTarget = false;

        if (_lockedTargetNpc >= 0 && _lockedTargetNpc < Main.maxNPCs)
        {
            NPC target = Main.npc[_lockedTargetNpc];
            if (target.active && !target.friendly && !target.dontTakeDamage && target.life > 0)
            {
                _lastImpactWorld = target.Center;

                float execMult = ComputeExecutionDamageMultiplier(target);
                int execDamage = Math.Max(1, (int)MathF.Round(Projectile.damage * execMult));

                if (Projectile.owner == Main.myPlayer)
                {
                    owner.ApplyDamageToNPC(target, execDamage, Projectile.knockBack * 1.5f, _facing, crit: true, DamageClass.Melee);
                    killedTarget = !target.active || target.life <= 0;
                }

                // Мёртвых не фиксируем в HashSet навечно, чтобы при длинной бесконечной цепи переиспользованные слоты NPC не пропускались
                if (!killedTarget)
                    _executedNpcs.Add(target.whoAmI);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f, Volume = 1.0f }, target.Center);
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.08f, Volume = 0.88f }, target.Center);

                    EffectDrawing.SpawnParallaxNeedleWave(target.Center, 32, 12f, 46f, HellCrimson, BonePale, 0.89f, 10, 20, 1.50f);
                    EffectDrawing.SpawnParallaxNeedleWave(target.Center, 18, 9f, 34f, AbyssInk, CursedMagenta, 0.89f, 9, 18, 1.32f);
                    ParticleSystem.SpawnBurst(EffectDrawing.OssuaryHellfireWispParticle, target.Center, 22, 4.5f, 16f, 0.85f, 1.65f);
                    ParticleSystem.SpawnBurst(EffectDrawing.OssuaryBoneSparkParticle, target.Center, 18, 5f, 18f, 0.80f, 1.55f);

                    if (Projectile.owner == Main.myPlayer)
                    {
                        if (execMult >= 9.0f)
                            CombatText.NewText(target.Hitbox, HellCrimson, "EXECUTED!", dramatic: true);

                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            target.Center, _aimAngle.ToRotationVector2(), 7.0f, 10f, 11, 950f
                        ));
                    }
                }
            }
        }

        // Если удар УБИЛ врага — бесконечно перенаправляем рывок на следующую ближайшую цель!
        if (killedTarget)
        {
            int nextNpc = FindNextChainTarget(_lastImpactWorld, ChainRedirectRangePx);
            if (nextNpc >= 0)
            {
                _chainCount++;
                Vector2 nextDir = (Main.npc[nextNpc].Center - owner.MountedCenter).SafeNormalize(Vector2.UnitX * _facing);
                LaunchDashToward(owner, nextDir, nextNpc);
                return;
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(OssuaryScythe.GlowAssetPath).Value;
        float time = Main.GlobalTimeWrappedHourly;

        if (_dashPortalAge >= 0 && _dashPortalAge < 20)
        {
            EffectDrawing.DrawMinaDashLaunchPortal(
                Main.spriteBatch,
                worldOrigin: _dashStartWorld,
                dashAngle: _aimAngle,
                progress: _dashPortalAge / 20f,
                seed: Projectile.identity * 4.3f + _chainCount * 7.1f,
                isSuddenStrike: _chainCount > 0,
                palette: OssuaryDashPalette
            );
        }

        if (_dashTrailCount >= 2)
        {
            float trailFade = _state == ExecState.DashToTarget ? 1f : Math.Max(0f, 1f - (_stateTicks / (float)StrikeFollowTicks));
            if (trailFade > 0.02f)
            {
                EffectDrawing.DrawSeamlessTaperedTrailMesh(
                    Main.spriteBatch,
                    headWorld: _dashTrail[0],
                    trailWorld: _dashTrail.AsSpan(0, _dashTrailCount),
                    maxWidthPx: 44f * trailFade,
                    darkOutlineColor: AbyssInk,
                    primaryGlowColor: HellCrimson,
                    coreGlowColor: BonePale,
                    opacity: 0.92f * trailFade,
                    darkAlpha: 0.68f
                );
            }
        }

        if (_state == ExecState.Prepare325)
        {
            float prep01 = MathHelper.Clamp(_stateTicks / (float)Math.Max(1, _scaledPrepareTicks), 0f, 1f);
            Vector2 bladeMid = Projectile.Center + _bladeAngle.ToRotationVector2() * (ScytheLength * 0.58f);

            EffectDrawing.DrawAccretionVortex(
                worldCenter: bladeMid,
                diameterPx: MathHelper.Lerp(68f, 190f, prep01),
                intensity: 0.85f * prep01,
                suctionSpeed: 2.0f + 2.2f * prep01,
                darkColor: AbyssInk,
                primaryColor: HellCrimson,
                coreColor: BonePale
            );

            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.GetMagicSeal(MagicSealStyle.SeraphicPentagram),
                owner.Bottom + new Vector2(0f, -6f),
                radiusPx: MathHelper.Lerp(32f, 88f, prep01),
                spinZ: time * (2.5f + 3.5f * prep01),
                pitchX: 1.24f,
                yawY: 0f,
                rollAfterZ: 0f,
                tint: HellCrimson * (0.85f * prep01),
                additive: true
            );

            if (Projectile.owner == Main.myPlayer)
            {
                EffectDrawing.DrawMeleeChargeBar(
                    Main.spriteBatch,
                    owner.Bottom + new Vector2(0f, 18f),
                    prep01,
                    widthPx: 68f,
                    darkColor: AbyssInk,
                    fillColor: HellCrimson,
                    coreColor: BonePale
                );
            }
        }
        else if (_state == ExecState.StrikeAndCheckChain)
        {
            float st = MathHelper.Clamp(_stateTicks / (float)StrikeFollowTicks, 0f, 1f);
            float fade = 1f - st * st;

            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: owner.MountedCenter,
                currentAngle: _bladeAngle,
                swingDirection: _facing,
                bladeLength: ScytheLength * 1.92f,
                perspectiveTilt: 0.10f,
                profile: ExecSlashTrail,
                fadeMultiplier: fade
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: _lastImpactWorld - Main.screenPosition,
                forwardRotation: _aimAngle,
                progress: st,
                maxLengthPx: 320f,
                maxThicknessPx: 26f,
                darkColor: AbyssInk,
                glowColor: HellCrimson,
                coreColor: BonePale,
                opacity: fade,
                crossRatio: 0.75f
            );
        }

        // Сам спрайт косы
        bool flip = _facing < 0;
        Vector2 origin = new(56f, flip ? (tex.Height - 173f) : 173f);
        const float tipAngle = -0.876f;
        float drawRot = _bladeAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, ScytheScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(HellCrimson, 2.0f), drawRot, origin, ScytheScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(BonePale, 0.85f), drawRot, origin, ScytheScale, fx);

        return false;
    }
}
