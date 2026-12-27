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
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// 6-шаговый ЛКМ-танец Mycelium Crescent:
/// На каждом шаге одновременно бьют ОБА серпа по двум разным осям, превращая игрока в 3D kill-aura мясорезку!
/// Сами серпы компактные (Scale = 0.24f), но их сияющие грибные шлейфы и фактический радиус поражения (162–192px)
/// намеренно шире оружия для комфортного ближнего боя!
/// </summary>
public sealed class MyceliumCrescentDanceHoldout : ModProjectile
{
    public override string Texture => MyceliumCrescent.AssetPath;

    private static readonly Color DeepMycelium = new(10, 18, 44);
    private static readonly Color IndigoGlow = new(68, 92, 255);
    private static readonly Color ElectricBlue = new(36, 168, 255);
    private static readonly Color BiolumCyan = new(62, 238, 255);
    private static readonly Color SporeWhite = new(226, 252, 255);

    private static readonly EffectDrawing.SwingTrailProfile PrimaryBlueTrail = new(
        OuterColor: DeepMycelium,
        MidColor: ElectricBlue,
        CoreColor: SporeWhite,
        InnerRadiusRatio: 0.34f,
        OuterRadiusRatio: 1.06f,
        ArcLengthRadians: 3.45f,
        Opacity: 0.94f
    );

    private static readonly EffectDrawing.SwingTrailProfile SecondaryCyanTrail = new(
        OuterColor: DeepMycelium,
        MidColor: BiolumCyan,
        CoreColor: SporeWhite,
        InnerRadiusRatio: 0.40f,
        OuterRadiusRatio: 1.04f,
        ArcLengthRadians: 3.25f,
        Opacity: 0.90f
    );

    private static readonly EffectDrawing.SwingTrailProfile Finale360Trail = new(
        OuterColor: DeepMycelium,
        MidColor: IndigoGlow,
        CoreColor: SporeWhite,
        InnerRadiusRatio: 0.36f,
        OuterRadiusRatio: 1.08f,
        ArcLengthRadians: 5.95f,
        Opacity: 0.96f
    );

    private static readonly EffectDrawing.SilkSteelTrailProfile SporeSilkTrail = new(
        OuterInkColor: DeepMycelium,
        MidSteelColor: BiolumCyan,
        CoreEdgeColor: SporeWhite,
        InnerRadiusRatio: 0.58f,
        OuterRadiusRatio: 1.04f,
        ArcLengthRadians: 2.90f,
        FlowSpeed: 2.8f,
        InkTurbulence: 0.78f,
        SilkThreadDensity: 26f,
        EdgeSharpness: 6.4f,
        Opacity: 0.82f
    );

    private int ComboStep => (int)Projectile.ai[0]; // 0..5
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(9, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;

    // Одновременные углы и плоскости двух серпов
    private float _angleA;
    private float _angleB;
    private int _dirA = 1;
    private int _dirB = -1;
    private float _tiltA;
    private float _tiltB;
    private float _scaleYA = 1f;
    private float _scaleYB = 1f;
    private float _planeRotA;
    private float _planeRotB;

    private const float SickleSpriteScale = 0.24f; // Компактные парные серпы!
    private float AuraRadiusPx => ComboStep == 5 ? 207f : 178f; // +10% радиуса ударов и шлейфов без изменения размера моделей (0.24f)!

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 700;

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
        Projectile.localNPCHitCooldown = 7; // В 6-м шаге (360° мясорезка) успевает пробить дважды!
        Projectile.timeLeft = 24;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.10f && t <= 0.88f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        // Комфортная 3D kill-aura область поражения вокруг игрока + лёгкое смещение в сторону прицела
        Vector2 auraCenter = owner.MountedCenter + _aimAngle.ToRotationVector2() * (ComboStep == 5 ? 8f : 26f);
        float radius = AuraRadiusPx;
        Vector2 nearest = Vector2.Clamp(auraCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(nearest, auraCenter) <= radius * radius;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            5 => 0.92f, // 2 хита за 360° финишер => 1.84x суммарно!
            3 or 4 => 1.12f,
            _ => 1.00f
        };
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, hit.Crit ? 12 : 7, 7f, 22f, BiolumCyan, SporeWhite, 0.89f, 6, 13, 0.95f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.MyceliumSporeStarParticle, target.Center, 5, 2.5f, 10f, 0.55f, 1.05f);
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
            Projectile.localNPCHitCooldown = ComboStep == 5 ? 7 : -1;

            if (!Main.dedServ)
            {
                float pitch = 0.24f + ComboStep * 0.08f;
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.78f }, owner.MountedCenter);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float ease = MathHelper.SmoothStep(0f, 1f, t);

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        Projectile.Center = owner.MountedCenter;

        // Вычисляем ДВЕ пересекающиеся оси вращения на каждый из 6 шагов танца!
        switch (ComboStep)
        {
            case 0:
                // Горизонтальный 2.5D-срез + Вертикальный сверху-вниз одновременно
                _dirA = _facing;
                _angleA = _aimAngle + MathHelper.Lerp(-2.25f, 2.15f, ease) * _facing;
                _tiltA = 0.78f; _scaleYA = 0.36f; _planeRotA = _aimAngle;

                _dirB = _facing;
                _angleB = _aimAngle + MathHelper.Lerp(-2.05f, 1.85f, ease) * _facing;
                _tiltB = 0.08f; _scaleYB = 0.94f; _planeRotB = 0f;
                break;

            case 1:
                // Одновременный диагональный крест X (+42° и -42°)
                _dirA = _facing;
                _angleA = _aimAngle + MathHelper.Lerp(-2.15f, 2.25f, ease) * _facing;
                _tiltA = 0.64f; _scaleYA = 0.44f; _planeRotA = _aimAngle + 0.74f * _facing;

                _dirB = -_facing;
                _angleB = _aimAngle + MathHelper.Lerp(2.15f, -2.25f, ease) * _facing;
                _tiltB = 0.64f; _scaleYB = 0.44f; _planeRotB = _aimAngle - 0.74f * _facing;
                break;

            case 2:
                // Обратный горизонтальный 2.5D + восходящий вертикальный апперкот
                _dirA = -_facing;
                _angleA = _aimAngle + MathHelper.Lerp(2.35f, -2.15f, ease) * _facing;
                _tiltA = 0.78f; _scaleYA = 0.36f; _planeRotA = _aimAngle;

                _dirB = -_facing;
                _angleB = _aimAngle + MathHelper.Lerp(1.95f, -2.15f, ease) * _facing;
                _tiltB = 0.12f; _scaleYB = 0.90f; _planeRotB = 0f;
                break;

            case 3:
                // Контр-вращающиеся 3D-гироскопы (+35° и -35° наклонные орбиты)
                _dirA = _facing;
                _angleA = _aimAngle + (-2.5f + MathHelper.TwoPi * ease) * _facing;
                _tiltA = 0.74f; _scaleYA = 0.40f; _planeRotA = _aimAngle + 0.58f;

                _dirB = -_facing;
                _angleB = _aimAngle + (2.5f - MathHelper.TwoPi * ease) * _facing;
                _tiltB = 0.74f; _scaleYB = 0.40f; _planeRotB = _aimAngle - 0.58f;
                break;

            case 4:
                // Двойной вертикально-диагональный вихрь спереди и сзади
                _dirA = _facing;
                _angleA = _aimAngle + (-2.2f + MathHelper.TwoPi * ease) * _facing;
                _tiltA = 0.26f; _scaleYA = 0.80f; _planeRotA = 0.42f;

                _dirB = _facing;
                _angleB = _aimAngle + MathHelper.Pi + (-2.2f + MathHelper.TwoPi * ease) * _facing;
                _tiltB = 0.72f; _scaleYB = 0.40f; _planeRotB = -0.42f;
                break;

            default:
                // Шаг 5 (Финишер): 360° ТРЁХПЛОСКОСТНАЯ KILL-AURA МЯСОРЕЗКА!
                _dirA = _facing;
                _angleA = _aimAngle + MathHelper.TwoPi * 1.45f * t * _facing;
                _tiltA = 0.80f; _scaleYA = 0.36f; _planeRotA = _aimAngle;

                _dirB = -_facing;
                _angleB = _aimAngle - MathHelper.TwoPi * 1.45f * t * _facing;
                _tiltB = 0.18f; _scaleYB = 0.86f; _planeRotB = 0.65f * _facing;

                if (_age == DurationTicks / 2 && !Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.58f, Volume = 0.85f }, owner.MountedCenter);
                break;
        }

        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _angleA - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, _angleB - MathHelper.PiOver2);

        if (!Main.dedServ)
        {
            Lighting.AddLight(owner.MountedCenter, new Vector3(0.24f, 0.82f, 1.18f));
            if (_age % 2 == 0)
            {
                Vector2 ptA = owner.MountedCenter + EvalEllipsePoint(_angleA, AuraRadiusPx * 0.92f, _scaleYA, _planeRotA);
                Vector2 ptB = owner.MountedCenter + EvalEllipsePoint(_angleB, AuraRadiusPx * 0.88f, _scaleYB, _planeRotB);
                ParticleSystem.Spawn(EffectDrawing.MyceliumArcNeedleParticle, ptA, Main.rand.NextVector2Circular(4f, 4f), scaleMult: Main.rand.NextFloat(0.60f, 1.10f), lifetimeOverride: 13);
                ParticleSystem.Spawn(EffectDrawing.MyceliumSporeStarParticle, ptB, Main.rand.NextVector2Circular(3.5f, 3.5f), scaleMult: Main.rand.NextFloat(0.60f, 1.10f), lifetimeOverride: 15);
            }
        }
    }

    private static Vector2 EvalEllipsePoint(float worldAngle, float radius, float scaleY, float planeRot)
    {
        float localAng = worldAngle - planeRot;
        Vector2 local = new(MathF.Cos(localAng) * radius, MathF.Sin(localAng) * radius * scaleY);
        return local.RotatedBy(planeRot);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(MyceliumCrescent.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float trailR = AuraRadiusPx;
        Vector2 pivot = owner.MountedCenter;
        bool isSpin = ComboStep >= 3;

        // 1. В 360°-шагах добавляем 3D-гироскоп биолюминесцентного вихря вокруг игрока!
        if (isSpin)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.SoftVortexSwirl,
                pivot,
                radiusPx: trailR * 1.04f,
                spinZ: _angleA,
                pitchX: 1.18f,
                yawY: 0.20f,
                rollAfterZ: _planeRotA * 0.35f,
                tint: ElectricBlue * (0.58f * env),
                additive: true
            );
            if (ComboStep == 5)
            {
                EffectDrawing.Draw3DGyroscopeQuad(
                    Main.spriteBatch,
                    EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                    pivot,
                    radiusPx: trailR * 0.96f,
                    spinZ: _angleB,
                    pitchX: 0.35f,
                    yawY: 0.95f,
                    rollAfterZ: _planeRotB * 0.5f,
                    tint: BiolumCyan * (0.64f * env),
                    additive: true
                );
            }
        }

        // 2. ПЛОСКОСТЬ A: Широкий шлейф первого серпа (значительно шире компактного спрайта!)
        EffectDrawing.DrawSwingTrail(
            pivotWorldPos: pivot,
            currentAngle: _angleA,
            swingDirection: _dirA,
            bladeLength: trailR,
            perspectiveTilt: _tiltA,
            profile: ComboStep == 5 ? Finale360Trail : PrimaryBlueTrail,
            fadeMultiplier: env,
            ellipseRotation: _planeRotA,
            customTiltScaleY: _scaleYA
        );
        EffectDrawing.DrawSilkSteelTrail(
            pivotWorldPos: pivot,
            currentAngle: _angleA,
            swingDirection: _dirA,
            bladeLength: trailR * 0.98f,
            perspectiveTilt: _tiltA,
            profile: SporeSilkTrail,
            fadeMultiplier: env
        );

        // 3. ПЛОСКОСТЬ B: Одновременный перекрещивающийся шлейф второго серпа!
        EffectDrawing.DrawSwingTrail(
            pivotWorldPos: pivot,
            currentAngle: _angleB,
            swingDirection: _dirB,
            bladeLength: trailR * 0.94f,
            perspectiveTilt: _tiltB,
            profile: ComboStep == 5 ? Finale360Trail : SecondaryCyanTrail,
            fadeMultiplier: env,
            ellipseRotation: _planeRotB,
            customTiltScaleY: _scaleYB
        );

        // 4. Финишер шаг 5: третья диагональная дуга для истинной 3D-сферы лезвий!
        if (ComboStep == 5)
        {
            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: pivot,
                currentAngle: _angleA + MathHelper.PiOver2,
                swingDirection: _facing,
                bladeLength: trailR * 0.90f,
                perspectiveTilt: 0.65f,
                profile: SecondaryCyanTrail,
                fadeMultiplier: env,
                ellipseRotation: _aimAngle - 0.72f,
                customTiltScaleY: 0.44f
            );
        }

        // 5. Оба компактных серпа (Scale = 0.24f) в руках, скользящие по своим орбитам!
        DrawCompactSickle(tex, glowTex, pivot, _angleA, _dirA, _scaleYA, _planeRotA, lightColor, env);
        DrawCompactSickle(tex, glowTex, pivot, _angleB, _dirB, _scaleYB, _planeRotB, lightColor, env);

        return false;
    }

    private static void DrawCompactSickle(
        Texture2D tex,
        Texture2D glowTex,
        Vector2 pivotWorld,
        float angle,
        int dir,
        float scaleY,
        float planeRot,
        Color lightColor,
        float env)
    {
        bool flip = dir < 0;
        const float tipAngle = -0.785f;
        Vector2 origin = new(62f, flip ? (tex.Height - 196f) : 196f);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 orbitOff = EvalEllipsePoint(angle, 24f, scaleY, planeRot);
        Vector2 screenPos = pivotWorld + orbitOff - Main.screenPosition;
        float drawRot = angle + (flip ? tipAngle : -tipAngle);

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, SickleSpriteScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(BiolumCyan, 1.55f), drawRot, origin, SickleSpriteScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(SporeWhite, 0.70f * env), drawRot, origin, SickleSpriteScale, fx);
    }
}

/// <summary>
/// ПКМ Mycelium Crescent:
/// Бросает сначала 1-й серп, через 7 тиков — 2-й серп в сторону курсора.
/// Пока оба серпа не вернутся в руки, игрок остаётся безоружен!
/// </summary>
public sealed class MyceliumCrescentThrowerHoldout : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int SecondThrowTick = 7;
    private const int TotalTicks = 11;

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private bool _firstThrown;
    private bool _secondThrown;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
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
        Projectile.Center = owner.MountedCenter;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (!_firstThrown && _age == 1)
        {
            _firstThrown = true;
            ThrowOneSickle(owner, spinSign: 1f, lateralOffset: -6f);
        }

        if (!_secondThrown && _age == SecondThrowTick)
        {
            _secondThrown = true;
            ThrowOneSickle(owner, spinSign: -1f, lateralOffset: 6f);
        }

        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    private void ThrowOneSickle(Player owner, float spinSign, float lateralOffset)
    {
        Vector2 aim = Projectile.owner == Main.myPlayer
            ? (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction)
            : Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);

        owner.ChangeDir(aim.X >= 0f ? 1 : -1);
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, aim.ToRotation() - MathHelper.PiOver2);

        if (Projectile.owner == Main.myPlayer)
        {
            Vector2 perp = new(-aim.Y, aim.X);
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter + aim * 16f + perp * lateralOffset,
                aim * 22.5f,
                ModContent.ProjectileType<MyceliumCrescentThrownSickle>(),
                (int)MathF.Round(Projectile.damage * 1.18f),
                Projectile.knockBack * 1.15f,
                Projectile.owner,
                ai0: ItemType,
                ai1: spinSign
            );
        }

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = spinSign > 0f ? 0.35f : 0.52f, Volume = 0.85f }, owner.MountedCenter);
    }

    public override bool PreDraw(ref Color lightColor) => false;
}

/// <summary>
/// Брошенный серп Mycelium Crescent:
/// Рикошетит по 3 целям (с поиском ближайшего нового врага, приоритет живым) и возвращается в руки к игроку!
/// </summary>
public sealed class MyceliumCrescentThrownSickle : ModProjectile
{
    public override string Texture => MyceliumCrescent.AssetPath;

    private const int MaxRicochetTargets = 3;
    private const int OutboundMaxTicks = 28;
    private const float RicochetSearchRangePx = 560f;
    private const int TrailCap = 12;

    private static readonly Color DeepMycelium = new(10, 18, 44);
    private static readonly Color ElectricBlue = new(36, 168, 255);
    private static readonly Color BiolumCyan = new(62, 238, 255);
    private static readonly Color SporeWhite = new(226, 252, 255);

    private static readonly EffectDrawing.SwingTrailProfile SpinDiscTrail = new(
        OuterColor: DeepMycelium,
        MidColor: BiolumCyan,
        CoreColor: SporeWhite,
        InnerRadiusRatio: 0.44f,
        OuterRadiusRatio: 1.06f,
        ArcLengthRadians: 4.90f,
        Opacity: 0.90f
    );

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int _age;
    private int _ricochetHits;
    private bool _returning;
    private int _lastHitNpc = -1;
    private int _homingTargetNpc = -1;

    private int ItemType => (int)Projectile.ai[0];
    private float SpinSign => Projectile.ai[1] >= 0f ? 1f : -1f;
    private const float SickleScale = 0.28f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.timeLeft = 240;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (!_returning)
        {
            _returning = true;
            Projectile.tileCollide = false;
            Projectile.velocity = -oldVelocity * 0.55f;
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Dig with { Pitch = 0.25f, Volume = 0.65f }, Projectile.Center);
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // Каждый последующий рикошет бьёт чуть острее (+12% за отскок!)
        modifiers.SourceDamage *= 1f + 0.12f * _ricochetHits;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 12, 8f, 24f, BiolumCyan, SporeWhite, 0.89f, 7, 14, 1.05f);
            ParticleSystem.SpawnBurst(EffectDrawing.MyceliumSporeStarParticle, target.Center, 7, 3f, 11f, 0.60f, 1.15f);
        }

        if (_returning)
            return;

        _ricochetHits++;
        _lastHitNpc = target.whoAmI;

        if (_ricochetHits >= MaxRicochetTargets)
        {
            BeginReturn();
            return;
        }

        // Ищем следующую цель для рикошета (предпочитаем другого врага; если босс один — возвращаемся к игроку)
        int nextIdx = FindNextRicochetTarget(target.Center, _lastHitNpc);
        if (nextIdx >= 0)
        {
            _homingTargetNpc = nextIdx;
            _age = 0; // Даём время долететь до следующей цели
            Vector2 toNext = (Main.npc[nextIdx].Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
            Projectile.velocity = toNext * 24f;
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.45f + _ricochetHits * 0.12f, Volume = 0.72f }, Projectile.Center);
        }
        else
        {
            BeginReturn();
        }
    }

    private void BeginReturn()
    {
        _returning = true;
        _homingTargetNpc = -1;
        Projectile.tileCollide = false;
    }

    private static int FindNextRicochetTarget(Vector2 fromWorld, int excludeNpcIdx)
    {
        int bestIdx = -1;
        float bestDistSq = RicochetSearchRangePx * RicochetSearchRangePx;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == excludeNpcIdx)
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

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        Projectile.rotation += 0.48f * SpinSign;

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.24f, 0.84f, 1.18f));
            if (_age % 2 == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.MyceliumSporeStarParticle : EffectDrawing.MyceliumArcNeedleParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(12f, 12f),
                    -Projectile.velocity * 0.16f + Main.rand.NextVector2Circular(2f, 2f),
                    scaleMult: Main.rand.NextFloat(0.55f, 1.0f),
                    lifetimeOverride: 12
                );
            }
        }

        if (!_returning)
        {
            if (_homingTargetNpc >= 0 && _homingTargetNpc < Main.maxNPCs)
            {
                NPC target = Main.npc[_homingTargetNpc];
                if (target.active && !target.friendly && !target.dontTakeDamage && target.life > 0)
                {
                    Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 24f;
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.24f);
                }
                else
                {
                    BeginReturn();
                }
            }

            if (_age >= OutboundMaxTicks)
                BeginReturn();
            return;
        }

        // Быстрый возврат к игроку
        Vector2 toOwner = owner.MountedCenter - Projectile.Center;
        float dist = toOwner.Length();
        if (dist <= 34f || _age >= 150)
        {
            Projectile.Kill();
            return;
        }

        Vector2 dir = toOwner / dist;
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, dir * 28f, 0.22f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(MyceliumCrescent.GlowAssetPath).Value;

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: Projectile.Center,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: 28f,
                darkOutlineColor: DeepMycelium,
                primaryGlowColor: ElectricBlue,
                coreGlowColor: SporeWhite,
                opacity: 0.85f,
                darkAlpha: 0.50f
            );
        }

        EffectDrawing.DrawSwingTrail(
            pivotWorldPos: Projectile.Center,
            currentAngle: Projectile.rotation,
            swingDirection: SpinSign > 0f ? 1 : -1,
            bladeLength: 48f,
            perspectiveTilt: 0.14f,
            profile: SpinDiscTrail,
            fadeMultiplier: 0.92f
        );

        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Vector2 origin = tex.Size() * 0.5f;
        SpriteEffects fx = SpinSign < 0f ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, Projectile.rotation, origin, SickleScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(BiolumCyan, 1.75f), Projectile.rotation, origin, SickleScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(SporeWhite, 0.65f), Projectile.rotation, origin, SickleScale, fx);

        return false;
    }
}
