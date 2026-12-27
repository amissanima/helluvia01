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
/// Призматический полумесяц ЛКМ Prism Odachi (PrismaticCrescent.fx uMode = 0):
/// - Обычный режим: летит вперёд с бритвенно-заостряющимися рогами и блёстками;
/// - В Awakening (ai[0] > 0.5f): летит быстрее и ровно на 60% пути рикошетит от призматического пространства
///   (вспышка зеркала + партиклы + ускорение в 2 раза прямо в ближайшую цель)!
/// </summary>
public sealed class PrismOdachiCrescent : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TotalLifeTicks = 44;
    private const int AwakenedRicochetTick = 26; // Ровно ~60% пути (26 / 44 = 59.1%)!
    private const int TrailCap = 12;

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int _age;
    private float _seed;
    private float _hueShift;
    private bool _ricocheted;
    private Vector2 _ricochetMirrorWorld;
    private float _ricochetMirrorAngle;
    private int _ricochetFlashAge = -1;

    private bool IsAwakened => Projectile.ai[0] > 0.5f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 850;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 4;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
        Projectile.timeLeft = TotalLifeTicks * 2; // extraUpdates = 1
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float halfSpan = IsAwakened ? 78f : 62f;
        Vector2 perp = (Projectile.rotation + MathHelper.PiOver2).ToRotationVector2();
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

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (_ricocheted)
        {
            modifiers.SourceDamage *= 1.35f;
            modifiers.ArmorPenetration += 12;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<PrismOdachiPlayer>().RegisterOdachiHit();

        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<PrismOdachi>());

        if (!Main.dedServ)
        {
            Color col = EffectDrawing.SamplePrismColor(Main.GlobalTimeWrappedHourly + _hueShift);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 10, 8f, 26f, col, Color.White, 0.89f, 6, 13, 1.05f);
            ParticleSystem.SpawnBurst(EffectDrawing.PrismSparkleStarParticle, target.Center, 5, 3f, 11f, 0.60f, 1.15f);
        }
    }

    private NPC? FindNearestEnemy(float maxRangePx)
    {
        NPC? best = null;
        float bestDistSq = maxRangePx * maxRangePx;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || !npc.CanBeChasedBy(Projectile))
                continue;

            float dSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = npc;
            }
        }
        return best;
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _seed = Projectile.identity * 7.7f + 1.9f;
            _hueShift = (Projectile.identity * 0.17f) % 1.0f;
            // Нормализуем под extraUpdates = 1
            Projectile.velocity *= 0.5f;
        }

        _age++;
        if (_ricochetFlashAge >= 0)
            _ricochetFlashAge++;

        // В AWAKENING на 60% пути рикошетит от призматического пространства, вспыхивает и ускоряется в 2 РАЗА в ближайшую цель!
        if (IsAwakened && !_ricocheted && _age >= AwakenedRicochetTick * 2)
        {
            _ricocheted = true;
            _ricochetMirrorWorld = Projectile.Center;
            _ricochetFlashAge = 0;

            float curSpeed = MathF.Max(8f, Projectile.velocity.Length());
            NPC? nearest = FindNearestEnemy(1100f);
            Vector2 newDir = nearest != null
                ? (nearest.Center - Projectile.Center).SafeNormalize(Projectile.velocity / curSpeed)
                : (-Projectile.velocity).SafeNormalize(Vector2.UnitX);

            _ricochetMirrorAngle = (newDir - (Projectile.velocity / curSpeed)).SafeNormalize(new Vector2(-newDir.Y, newDir.X)).ToRotation() + MathHelper.PiOver2;
            Projectile.velocity = newDir * MathF.Min(32f, curSpeed * 2.0f); // Ускоряется ровно в 2 раза!
            Projectile.timeLeft = 48; // Хватает пробить цель после ускорения 2x!
            Projectile.ResetLocalNPCHitImmunity();

            if (!Main.dedServ)
            {
                Color col = EffectDrawing.SamplePrismColor(Main.GlobalTimeWrappedHourly + _hueShift);
                SoundEngine.PlaySound(SoundID.Item27 with { Pitch = 0.65f, Volume = 0.72f }, _ricochetMirrorWorld);
                EffectDrawing.SpawnParallaxNeedleWave(_ricochetMirrorWorld, 18, 10f, 36f, col, Color.White, 0.89f, 7, 15, 1.28f, coneAngle: newDir.ToRotation(), coneSpread: 1.15f);
                ParticleSystem.SpawnBurst(EffectDrawing.PrismSparkleStarParticle, _ricochetMirrorWorld, 12, 4f, 15f, 0.70f, 1.35f);
                ParticleSystem.SpawnBurst(EffectDrawing.PrismRoseFlakeParticle, _ricochetMirrorWorld, 10, 3.5f, 13f, 0.65f, 1.25f);
            }
        }

        if (Projectile.velocity.LengthSquared() > 0.25f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Color col = EffectDrawing.SamplePrismColor(Main.GlobalTimeWrappedHourly + _hueShift);
            Lighting.AddLight(Projectile.Center, col.ToVector3() * (_ricocheted ? 1.35f : 0.95f));

            // Плотный разлёт блёсток + выброс parallaxNeedle строго НАЗАД вдоль всей высоты полумесяца!
            if (_age % 2 == 0)
            {
                float diam = (IsAwakened ? 248f : 206f) * (_ricocheted ? 1.14f : 1.0f);
                Vector2 fwd = Projectile.rotation.ToRotationVector2();
                Vector2 arcOrigin = Projectile.Center - fwd * (diam * 0.07f);
                float arcRad = diam * 0.43f;
                float backAngle = Projectile.rotation + MathHelper.Pi;

                // Выброс parallaxNeedle назад из 3 равномерных точек вдоль всей дуги полумесяца!
                int needlePoints = IsAwakened ? 4 : 3;
                for (int p = 0; p < needlePoints; p++)
                {
                    float frac = needlePoints <= 1 ? 0f : (p / (float)(needlePoints - 1)) * 2f - 1f;
                    float arcAng = Projectile.rotation + frac * 1.28f + Main.rand.NextFloat(-0.18f, 0.18f);
                    Vector2 wakeOrigin = arcOrigin + arcAng.ToRotationVector2() * (arcRad * Main.rand.NextFloat(0.82f, 0.98f));
                    Color pCol = EffectDrawing.SamplePrismColor(Main.GlobalTimeWrappedHourly * 1.1f + _hueShift + frac * 0.22f);

                    EffectDrawing.SpawnParallaxNeedleWave(
                        wakeOrigin,
                        count: 1,
                        minSpeed: IsAwakened ? 11f : 8.5f,
                        maxSpeed: IsAwakened ? 24f : 18.5f,
                        glowColor: pCol,
                        coreColor: Color.White,
                        drag: 0.91f,
                        minLife: 7,
                        maxLife: 13,
                        lengthScale: IsAwakened ? 1.12f : 0.92f,
                        coneAngle: backAngle,
                        coneSpread: 0.16f
                    );
                }

                // Лёгкие звёздные блёстки с рогов и кромки
                for (int k = 0; k < 2; k++)
                {
                    float angOff = k == 0 ? Main.rand.NextFloat(1.15f, 1.62f) : Main.rand.NextFloat(-1.62f, -1.15f);
                    Vector2 edgePos = arcOrigin + (Projectile.rotation + angOff).ToRotationVector2() * arcRad;
                    ParticleSystem.Spawn(
                        k == 0 ? EffectDrawing.PrismSparkleStarParticle : EffectDrawing.PrismRoseFlakeParticle,
                        edgePos + Main.rand.NextVector2Circular(5f, 5f),
                        -Projectile.velocity * Main.rand.NextFloat(0.20f, 0.38f),
                        scaleMult: Main.rand.NextFloat(0.65f, 1.18f),
                        lifetimeOverride: 15
                    );
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fadeIn = MathHelper.Clamp(_age / 6f, 0f, 1f);
        float fadeOut = MathHelper.Clamp(Projectile.timeLeft / 16f, 0f, 1f);
        float alpha = fadeIn * fadeOut;
        float time = Main.GlobalTimeWrappedHourly;
        Color prismCol = EffectDrawing.SamplePrismColor(time * 0.9f + _hueShift);
        float diam = (IsAwakened ? 248f : 206f) * (_ricocheted ? 1.14f : 1.0f);

        // Вспышка призматического зеркала-разлома в точке рикошета!
        if (_ricochetFlashAge >= 0 && _ricochetFlashAge < 24)
        {
            float mf = 1f - (_ricochetFlashAge / 24f);
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                _ricochetMirrorWorld,
                radiusPx: MathHelper.Lerp(32f, 92f, 1f - mf),
                spinZ: time * 5.2f,
                pitchX: 0f,
                yawY: 1.18f,
                rollAfterZ: _ricochetMirrorAngle,
                tint: prismCol * (0.92f * mf),
                additive: true
            );
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: _ricochetMirrorWorld - Main.screenPosition,
                forwardRotation: _ricochetMirrorAngle,
                progress: 1f - mf,
                maxLengthPx: 230f,
                maxThicknessPx: 18f,
                darkColor: new Color(18, 12, 48),
                glowColor: prismCol,
                coreColor: Color.White,
                opacity: mf,
                crossRatio: 0.92f
            );
        }

        if (_trailCount >= 2 && _ricocheted)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: Projectile.Center,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: 28f,
                darkOutlineColor: new Color(18, 12, 48),
                primaryGlowColor: prismCol,
                coreGlowColor: Color.White,
                opacity: 0.86f * alpha,
                darkAlpha: 0.45f
            );
        }

        // Мягкое объёмное призматическое свечение позади полумесяца
        Vector2 fwd = Projectile.rotation.ToRotationVector2();
        Vector2 nose = Projectile.Center + fwd * (diam * 0.34f);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 bOrig = bloom.Size() * 0.5f;
        Main.spriteBatch.Draw(bloom, (Projectile.Center + fwd * (diam * 0.20f)) - Main.screenPosition, null,
            EffectDrawing.Emission(prismCol, (IsAwakened ? 0.58f : 0.40f) * alpha),
            Projectile.rotation, bOrig, new Vector2((diam * 0.62f) / bloom.Width, (diam * 0.92f) / bloom.Height), SpriteEffects.None, 0f);

        // Изящный призматический полумесяц с мощно заостряющимися краями (PrismaticCrescentBlade.png + PrismaticCrescentBlade.fx!)
        EffectDrawing.DrawPrismaticCrescent(
            Main.spriteBatch,
            worldCenter: Projectile.Center,
            rotation: Projectile.rotation,
            diameterPx: diam,
            opacity: alpha,
            seed: _seed,
            awakened01: IsAwakened ? 1.0f : 0.25f,
            hueShift: _hueShift + (_ricocheted ? 0.25f : 0f)
        );

        // Вторичный лёгкий аддитивный ореол-усилитель для яркости в бою
        if (IsAwakened || _ricocheted)
        {
            EffectDrawing.DrawPrismaticCrescent(
                Main.spriteBatch,
                worldCenter: Projectile.Center + fwd * 4f,
                rotation: Projectile.rotation,
                diameterPx: diam * 1.04f,
                opacity: 0.48f * alpha,
                seed: _seed + 5.7f,
                awakened01: 1.0f,
                hueShift: _hueShift + 0.18f
            );
        }

        // Увеличенный яркий CrossFlare точно в центре/на острие полумесяца!
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: nose - Main.screenPosition,
            forwardRotation: Projectile.rotation,
            progress: 0.16f,
            maxLengthPx: (IsAwakened ? 218f : 172f) * alpha,
            maxThicknessPx: IsAwakened ? 16.5f : 13.5f,
            darkColor: new Color(18, 12, 48),
            glowColor: prismCol,
            coreColor: Color.White,
            opacity: 0.98f * alpha,
            crossRatio: 0.86f
        );

        // По 1 небольшой CrossFlare звезде на каждом из двух краёв (рогов) полумесяца!
        Vector2 hornOrigin = Projectile.Center - fwd * (diam * 0.07f);
        float hornRad = diam * 0.43f;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 hornTip = hornOrigin + (Projectile.rotation + s * 1.38f).ToRotationVector2() * hornRad;
            Color hornTint = EffectDrawing.SamplePrismColor(time * 0.9f + _hueShift + s * 0.25f);
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: hornTip - Main.screenPosition,
                forwardRotation: Projectile.rotation + s * 0.45f,
                progress: 0.20f,
                maxLengthPx: (IsAwakened ? 88f : 68f) * alpha,
                maxThicknessPx: 7.5f,
                darkColor: new Color(18, 12, 48),
                glowColor: hornTint,
                coreColor: Color.White,
                opacity: 0.92f * alpha,
                crossRatio: 0.90f
            );
        }

        return false;
    }
}

/// <summary>
/// Призматический разрез пространства вдоль пути ПКМ-рывка Prism Odachi (PrismaticCrescent.fx uMode = 1)!
/// </summary>
public sealed class PrismOdachiSpaceRift : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int LifeTicks = 30;
    private Vector2 StartWorld => new(Projectile.ai[0], Projectile.ai[1]);
    private Vector2 EndWorld => Projectile.Center;
    private bool IsAwakened => Projectile.ai[2] > 0.5f;

    private int _age;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 16;
        Projectile.timeLeft = LifeTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 2 && _age <= 14) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            StartWorld,
            EndWorld,
            IsAwakened ? 86f : 64f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= IsAwakened ? 1.15f : 0.80f;
        modifiers.ArmorPenetration += 14;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<PrismOdachiPlayer>().RegisterOdachiHit();

        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<PrismOdachi>());
    }

    public override void AI()
    {
        _age++;
        if (!Main.dedServ && _age <= 18 && _age % 2 == 0)
        {
            Vector2 pt = Vector2.Lerp(StartWorld, EndWorld, Main.rand.NextFloat());
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.PrismSparkleStarParticle : EffectDrawing.PrismRoseFlakeParticle,
                pt + Main.rand.NextVector2Circular(18f, 18f),
                Main.rand.NextVector2Circular(5f, 5f),
                scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                lifetimeOverride: 15
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float t = MathHelper.Clamp(_age / (float)LifeTicks, 0f, 1f);
        float open = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(t / 0.14f, 0f, 1f));
        float fade = 1f - MathF.Pow(MathHelper.Clamp((t - 0.30f) / 0.70f, 0f, 1f), 1.6f);
        float env = open * fade;
        if (env <= 0.01f)
            return false;

        float rot = (EndWorld - StartWorld).ToRotation();
        float time = Main.GlobalTimeWrappedHourly;
        Color col = EffectDrawing.SamplePrismColor(time * 0.9f + Projectile.identity * 0.13f);

        EffectDrawing.DrawPrismaticSpaceRift(
            Main.spriteBatch,
            StartWorld,
            EndWorld,
            widthPx: (IsAwakened ? 108f : 74f) * open,
            opacity: env,
            seed: Projectile.identity * 4.3f,
            awakened01: IsAwakened ? 1.0f : 0.25f,
            hueShift: Projectile.identity * 0.19f
        );

        // В Awakening добавляем алхимическую печать пространства на конце разреза и яркие CrossFlare!
        if (IsAwakened)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                EndWorld,
                radiusPx: 48f + 34f * t,
                spinZ: time * 4.5f,
                pitchX: 0f,
                yawY: 1.18f,
                rollAfterZ: rot,
                tint: col * (0.85f * env),
                additive: true
            );
        }

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: EndWorld - Main.screenPosition,
            forwardRotation: rot,
            progress: t,
            maxLengthPx: IsAwakened ? 260f : 180f,
            maxThicknessPx: IsAwakened ? 22f : 15f,
            darkColor: new Color(18, 12, 48),
            glowColor: col,
            coreColor: Color.White,
            opacity: env,
            crossRatio: 0.82f
        );

        return false;
    }
}

/// <summary>
/// ЛКМ Prism Odachi — изящная 3-шаговая серия двуручной катаны:
/// призматический шлейф, блёстки, бегущие белые CrossFlare по лезвию,
/// выпуск заострённого призматического полумесяца PrismOdachiCrescent на каждом ударе!
/// </summary>
public sealed class PrismOdachiComboHoldout : ModProjectile
{
    public override string Texture => PrismOdachi.AssetPath;

    private int ComboStep => (int)Projectile.ai[0]; // 0, 1, 2
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(9, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _startAngle;
    private float _bladeAngle;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.72f;
    private bool _crescentFired;
    private bool _isAwakened;

    private const float OdachiScale = 0.68f;
    private float BladeLength => 268f * OdachiScale;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 850;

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
        Projectile.timeLeft = 20;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.10f && t <= 0.86f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 dir = _bladeAngle.ToRotationVector2();
        float reach = BladeLength * 1.32f;
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            owner.MountedCenter - dir * 16f,
            owner.MountedCenter + dir * reach,
            64f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep == 2 ? 1.20f : 1.00f;
        modifiers.ArmorPenetration += 10;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<PrismOdachiPlayer>().RegisterOdachiHit();

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            Color col = EffectDrawing.SamplePrismColor(Main.GlobalTimeWrappedHourly + ComboStep * 0.25f);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 12, 8f, 28f, col, Color.White, 0.89f, 6, 13, 1.08f);
            ParticleSystem.SpawnBurst(EffectDrawing.PrismSparkleStarParticle, target.Center, 6, 3.5f, 12f, 0.65f, 1.25f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 3)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        Color col = EffectDrawing.SamplePrismColor(Main.GlobalTimeWrappedHourly * 0.9f + ComboStep * 0.28f);
        float swept = Math.Clamp(MathF.Abs(_bladeAngle - _startAngle), 0.45f, 4.10f);
        DaggerTrailAfterglowSystem.Emit(
            Projectile.owner, owner.MountedCenter, Vector2.Zero,
            BladeLength * 1.28f, _bladeAngle, _swingDir * 0.14f, _swingDir, swept,
            _planeRot, _scaleY, 0.78f, 0.36f, Projectile.identity * 4.3f,
            new Color(18, 12, 48), col, Color.White, maxAge: 11
        );
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.5f * x);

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
            _isAwakened = owner.GetModPlayer<PrismOdachiPlayer>().IsAwakened;
            Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = aim.ToRotation();
            _facing = aim.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (ComboStep == 0)
            {
                _swingDir = _facing;
                _planeRot = _aimAngle + 0.42f * _facing;
                _scaleY = 0.74f;
                _startAngle = _aimAngle - 2.05f * _facing;
            }
            else if (ComboStep == 1)
            {
                _swingDir = -_facing;
                _planeRot = _aimAngle - 0.42f * _facing;
                _scaleY = 0.74f;
                _startAngle = _aimAngle + 2.05f * _facing;
            }
            else
            {
                _swingDir = _facing;
                _planeRot = _aimAngle;
                _scaleY = 0.56f;
                _startAngle = _aimAngle - 2.35f * _facing;
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.32f + ComboStep * 0.10f + (_isAwakened ? 0.12f : 0f), Volume = 0.84f }, owner.MountedCenter);
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float span = ComboStep == 2 ? 4.65f : 4.10f;
        _bladeAngle = _startAngle + _swingDir * span * EaseOutExpo(t);

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        Projectile.Center = owner.MountedCenter;
        Projectile.rotation = _bladeAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.15f * _facing);

        // Выстреливает призматический полумесяц!
        if (!_crescentFired && _age == 3)
        {
            _crescentFired = true;
            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 dir = _aimAngle.ToRotationVector2();
                float spd = _isAwakened ? 27.5f : 21.5f;
                int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * (ComboStep == 2 ? 0.88f : 0.76f)));
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    owner.MountedCenter + dir * 48f,
                    dir * spd,
                    ModContent.ProjectileType<PrismOdachiCrescent>(),
                    dmg,
                    Projectile.knockBack * 0.75f,
                    Projectile.owner,
                    ai0: _isAwakened ? 1f : 0f
                );
            }
        }

        if (!Main.dedServ)
        {
            Vector2 tip = owner.MountedCenter + _bladeAngle.ToRotationVector2() * (BladeLength * 1.15f);
            ParticleSystem.Spawn(
                _age % 2 == 0 ? EffectDrawing.PrismSparkleStarParticle : EffectDrawing.PrismRoseFlakeParticle,
                tip + Main.rand.NextVector2Circular(16f, 16f),
                _aimAngle.ToRotationVector2() * Main.rand.NextFloat(4f, 11f) + Main.rand.NextVector2Circular(3f, 3f),
                scaleMult: Main.rand.NextFloat(0.60f, 1.20f),
                lifetimeOverride: 15
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(PrismOdachi.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float swept = Math.Clamp(MathF.Abs(_bladeAngle - _startAngle), 0.45f, 4.10f);
        float time = Main.GlobalTimeWrappedHourly;

        Color prismA = EffectDrawing.SamplePrismColor(time * 0.9f + ComboStep * 0.28f);
        Color prismB = EffectDrawing.SamplePrismColor(time * 0.9f + ComboStep * 0.28f + 0.34f);
        Vector2 pivot = owner.MountedCenter;
        float radius = BladeLength * 1.30f;

        // Двойной переливающийся призматический шлейф!
        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, pivot, radius, _bladeAngle, _swingDir, swept,
            _planeRot, _scaleY, env, 0.38f, Projectile.identity * 4.3f + ComboStep * 7.1f,
            new Color(18, 12, 48), prismA, Color.White
        );
        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, pivot, radius * 1.04f, _bladeAngle, _swingDir, swept * 0.72f,
            _planeRot, _scaleY, env * 0.88f, 0.14f, Projectile.identity * 9.7f,
            prismA, prismB, Color.White
        );

        // Сам клинок в 2.5D-плоскости шлейфа
        EffectDrawing.DrawWeaponIn25DPlane(
            Main.spriteBatch,
            tex: tex,
            glowTex: glowTex,
            pivotWorld: pivot,
            bladeAngleInPlane: _bladeAngle,
            tipAngle: -0.7648f,
            gripOrigin: new Vector2(62f, 198f),
            uniformScale: OdachiScale,
            flipVertically: _swingDir < 0,
            planeRotation: _planeRot,
            scaleY: _scaleY,
            lightColor: Color.White,
            glowPrimaryColor: prismA,
            glowPrimaryIntensity: _isAwakened ? 0.92f : 0.62f,
            glowCoreColor: Color.White,
            glowCoreIntensity: 0.36f * env
        );

        // Белый CrossFlare, бегущий по лезвию во время взмаха + призматические s_rays в Awakening!
        float localAng = _bladeAngle - _planeRot;
        Vector2 projVec = new Vector2(MathF.Cos(localAng), MathF.Sin(localAng) * _scaleY).RotatedBy(_planeRot);
        Vector2 glintWorld = pivot + projVec * MathHelper.Lerp(BladeLength * 0.25f, BladeLength * 1.02f, t);

        if (_isAwakened)
        {
            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                (pivot + projVec * (BladeLength * 0.62f)) - Main.screenPosition,
                diameterPx: 145f * env,
                rotation: time * 2.6f,
                outerColor: prismA,
                innerColor: prismB,
                coreColor: Color.White,
                intensity: 0.78f * env,
                rayDensity: 1.35f,
                coreRadius: 0.14f
            );
        }
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: glintWorld - Main.screenPosition,
            forwardRotation: projVec.ToRotation() + MathHelper.PiOver4,
            progress: 0.16f,
            maxLengthPx: (_isAwakened ? 115f : 82f) * env,
            maxThicknessPx: 10f,
            darkColor: new Color(18, 12, 48),
            glowColor: prismB,
            coreColor: Color.White,
            opacity: env,
            crossRatio: 0.94f
        );

        return false;
    }
}

/// <summary>
/// ПКМ Prism Odachi — призматический рывок с выставленным вперёд одати:
/// - Обычный режим: 300% урона, анти-клип рывок (~420px), призматический разрез пространства по пути;
/// - В Awakening (ai[1] > 0.5f): быстрее и длиннее (~520px), игнорирует contactDamage,
///   -55% урона от прожектайлов, +50% больше урона рывка (450%!), ярче разрез и больше блёсток!
/// </summary>
public sealed class PrismOdachiDashHoldout : ModProjectile
{
    public override string Texture => PrismOdachi.AssetPath;

    private const int NormalDashTicks = 11;
    private const int AwakenedDashTicks = 8; // Ещё быстрее в Awakening!
    private const int RecoveryTicks = 5;
    private const float NormalDashDistPx = 420f;
    private const float AwakenedDashDistPx = 520f;
    private const int TrailCap = 14;

    private readonly Vector2[] _dashTrail = new Vector2[TrailCap];
    private int _dashTrailCount;

    private int ItemType => (int)Projectile.ai[0];
    private bool IsAwakened => Projectile.ai[1] > 0.5f;

    private int _age;
    private int _dashTicks;
    private int _totalTicks;
    private int _facing = 1;
    private Vector2 _dashDir = Vector2.UnitX;
    private float _dashAngle;
    private Vector2 _startWorld;
    private bool _riftSpawned;

    private const float OdachiScale = 0.72f;
    private float BladeLength => 268f * OdachiScale;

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
        Projectile.timeLeft = 20;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => _age <= _dashTicks + 1 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 start = owner.MountedCenter - _dashDir * 28f;
        Vector2 end = owner.MountedCenter + _dashDir * (BladeLength + 72f);
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            start,
            end,
            IsAwakened ? 78f : 60f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // 300% урона в базе, +50% больше в Awakening (450%!)
        modifiers.SourceDamage *= IsAwakened ? 4.50f : 3.00f;
        modifiers.ArmorPenetration += IsAwakened ? 20 : 12;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<PrismOdachiPlayer>().RegisterOdachiHit();

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            Color col = EffectDrawing.SamplePrismColor(Main.GlobalTimeWrappedHourly);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 18, 11f, 38f, col, Color.White, 0.89f, 8, 16, 1.32f, coneAngle: _dashAngle, coneSpread: 1.0f);
            ParticleSystem.SpawnBurst(EffectDrawing.PrismSparkleStarParticle, target.Center, 10, 4f, 15f, 0.70f, 1.35f);
        }
    }

    private void SpawnTrailingSpaceRift(Player owner)
    {
        if (_riftSpawned)
            return;
        _riftSpawned = true;

        if (Projectile.owner == Main.myPlayer && Vector2.DistanceSquared(_startWorld, owner.MountedCenter) > 400f)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter,
                Vector2.Zero,
                ModContent.ProjectileType<PrismOdachiSpaceRift>(),
                Projectile.damage,
                3.5f,
                Projectile.owner,
                ai0: _startWorld.X,
                ai1: _startWorld.Y,
                ai2: IsAwakened ? 1f : 0f
            );
        }
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            SpawnTrailingSpaceRift(owner);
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
            _dashTicks = IsAwakened ? AwakenedDashTicks : NormalDashTicks;
            _totalTicks = _dashTicks + RecoveryTicks;
            Projectile.timeLeft = _totalTicks;

            _dashDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _dashAngle = _dashDir.ToRotation();
            _facing = _dashDir.X >= 0f ? 1 : -1;
            _startWorld = owner.MountedCenter;

            if (!Main.dedServ)
            {
                Color col = EffectDrawing.SamplePrismColor(Main.GlobalTimeWrappedHourly);
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = IsAwakened ? 0.62f : 0.42f, Volume = 0.94f }, _startWorld);
                EffectDrawing.SpawnParallaxNeedleWave(_startWorld, IsAwakened ? 24 : 16, 10f, 36f, col, Color.White, 0.89f, 8, 16, 1.28f, coneAngle: _dashAngle + MathHelper.Pi, coneSpread: 1.0f);
                ParticleSystem.SpawnBurst(EffectDrawing.PrismSparkleStarParticle, _startWorld, IsAwakened ? 14 : 9, 4f, 14f, 0.70f, 1.35f);
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, _totalTicks - _age + 1);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // В Awakening: игнор contactDamage + -55% урона от прожектайлов на всём рывке!
        if (IsAwakened)
            owner.GetModPlayer<PrismOdachiPlayer>().KeepAwakenedDashProtection(4);

        if (_age <= _dashTicks)
        {
            float distTotal = IsAwakened ? AwakenedDashDistPx : NormalDashDistPx;
            float stepPx = distTotal / _dashTicks;
            var res = MeleeMotionHelper.SafeStepMove(owner, _dashDir * stepPx, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(res.HitWallX ? 0f : _dashDir.X * 8.5f, res.HitWallY ? 0f : _dashDir.Y * 8.5f);

            int keep = Math.Min(_dashTrailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _dashTrail[i] = _dashTrail[i - 1];
            _dashTrail[0] = owner.MountedCenter;
            _dashTrailCount = keep + 1;

            if (!Main.dedServ)
            {
                Color pCol = EffectDrawing.SamplePrismColor(Main.GlobalTimeWrappedHourly * 1.1f);
                Vector2 perp = new(-_dashDir.Y, _dashDir.X);
                Vector2 bladeTip = owner.MountedCenter + _dashDir * (BladeLength * 0.92f);

                // Мощный выброс parallaxNeedle строго НАЗАД от кончика и флангов конуса во время рывка!
                EffectDrawing.SpawnParallaxNeedleWave(
                    bladeTip - _dashDir * Main.rand.NextFloat(10f, 64f) + perp * Main.rand.NextFloat(-24f, 24f),
                    count: IsAwakened ? 5 : 3,
                    minSpeed: IsAwakened ? 13f : 10f,
                    maxSpeed: IsAwakened ? 32f : 24f,
                    glowColor: pCol,
                    coreColor: Color.White,
                    drag: 0.90f,
                    minLife: 7,
                    maxLife: 14,
                    lengthScale: IsAwakened ? 1.24f : 1.02f,
                    coneAngle: _dashAngle + MathHelper.Pi,
                    coneSpread: 0.28f
                );

                int burst = IsAwakened ? 3 : 2;
                for (int k = 0; k < burst; k++)
                {
                    ParticleSystem.Spawn(
                        k == 0 ? EffectDrawing.PrismSparkleStarParticle : EffectDrawing.PrismRoseFlakeParticle,
                        owner.MountedCenter + Main.rand.NextVector2Circular(22f, 22f),
                        -_dashDir * Main.rand.NextFloat(6f, 15f) + Main.rand.NextVector2Circular(3.5f, 3.5f),
                        scaleMult: Main.rand.NextFloat(0.70f, 1.35f),
                        lifetimeOverride: 15
                    );
                }
            }

            if (_age == _dashTicks)
                SpawnTrailingSpaceRift(owner);
        }
        else
        {
            owner.velocity *= 0.80f;
        }

        // Выставляем одати строго вперёд по направлению рывка!
        float extend = _age <= _dashTicks ? 32f : MathHelper.Lerp(32f, 8f, (_age - _dashTicks) / (float)RecoveryTicks);
        Projectile.Center = owner.MountedCenter + _dashDir * extend;
        Projectile.rotation = _dashAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _dashAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _dashAngle - MathHelper.PiOver2 - 0.14f * _facing);

        if (_age >= _totalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(PrismOdachi.GlowAssetPath).Value;
        float fade = _age <= _dashTicks ? 1f : 1f - ((_age - _dashTicks) / (float)RecoveryTicks);
        float time = Main.GlobalTimeWrappedHourly;
        Color col = EffectDrawing.SamplePrismColor(time * 1.1f);

        // 1. Сначала рисуем клинок Prism Odachi СТРОГО ПОД всеми призматическими эффектами!
        bool flip = _facing < 0;
        Vector2 origin = new(62f, flip ? (tex.Height - 198f) : 198f);
        const float tipAngle = -0.7648f;
        float drawRot = _dashAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, OdachiScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(col, IsAwakened ? 0.90f : 0.62f), drawRot, origin, OdachiScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(Color.White, 0.36f * fade), drawRot, origin, OdachiScale, fx);

        // 2. Поверх меча — заострённый призматический разрез пространства, радужный конус от кончика и полумесяц!
        if (_age <= _dashTicks)
        {
            EffectDrawing.DrawPrismaticSpaceRift(
                Main.spriteBatch,
                _startWorld,
                owner.MountedCenter + _dashDir * (BladeLength * 0.85f),
                widthPx: IsAwakened ? 78f : 54f,
                opacity: 0.94f,
                seed: Projectile.identity * 5.1f,
                awakened01: IsAwakened ? 1.0f : 0.25f,
                hueShift: time * 0.35f
            );
        }

        if (_dashTrailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: _dashTrail[0],
                trailWorld: _dashTrail.AsSpan(0, _dashTrailCount),
                maxWidthPx: (IsAwakened ? 48f : 34f) * fade,
                darkOutlineColor: new Color(18, 12, 48),
                primaryGlowColor: col,
                coreGlowColor: Color.White,
                opacity: 0.86f * fade,
                darkAlpha: 0.45f
            );
        }

        Vector2 tipAnchor = Projectile.Center + _dashDir * (BladeLength * 0.96f);
        EffectDrawing.DrawPrismaticMachCone(
            Main.spriteBatch,
            tipWorld: tipAnchor,
            forwardAngle: _dashAngle,
            lengthPx: IsAwakened ? 315f : 265f,
            widthPx: IsAwakened ? 215f : 172f,
            opacity: 0.94f * fade,
            awakened01: IsAwakened ? 1.0f : 0.30f,
            hueShift: time * 0.55f
        );

        EffectDrawing.DrawPrismaticCrescent(
            Main.spriteBatch,
            worldCenter: Projectile.Center + _dashDir * (BladeLength * 0.50f),
            rotation: _dashAngle,
            diameterPx: IsAwakened ? 245f : 196f,
            opacity: 0.88f * fade,
            seed: Projectile.identity * 7.3f,
            awakened01: IsAwakened ? 1.0f : 0.25f,
            hueShift: time * 0.45f
        );

        Vector2 tipWorld = Projectile.Center + _dashDir * (BladeLength * 0.92f);
        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            IsAwakened ? EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult) : EffectDrawing.SoftShockwaveRing,
            Projectile.Center + _dashDir * 56f,
            radiusPx: (IsAwakened ? 54f : 38f) + 22f * (1f - fade),
            spinZ: time * 6.5f,
            pitchX: 0f,
            yawY: 1.18f,
            rollAfterZ: _dashAngle,
            tint: col * (0.86f * fade),
            additive: true
        );

        if (IsAwakened)
        {
            Color colB = EffectDrawing.SamplePrismColor(time * 1.1f + 0.35f);
            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                (Projectile.Center + _dashDir * (BladeLength * 0.48f)) - Main.screenPosition,
                diameterPx: 175f * fade,
                rotation: time * 3.2f,
                outerColor: col,
                innerColor: colB,
                coreColor: Color.White,
                intensity: 0.82f * fade,
                rayDensity: 1.40f,
                coreRadius: 0.14f
            );
        }

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: tipWorld - Main.screenPosition,
            forwardRotation: _dashAngle,
            progress: MathHelper.Clamp(_age / (float)_totalTicks, 0f, 1f),
            maxLengthPx: IsAwakened ? 280f : 210f,
            maxThicknessPx: IsAwakened ? 22f : 16f,
            darkColor: new Color(18, 12, 48),
            glowColor: col,
            coreColor: Color.White,
            opacity: fade,
            crossRatio: 0.48f
        );

        return false;
    }
}
