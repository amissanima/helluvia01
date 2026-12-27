#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// Пространственный X-рифт NadirBlade:
/// 1) Раскрывается и зависает в дуге над врагом на 1 секунду в виде скрещённого X-разлома;
/// 2) Наводится на цель с натягиванием молнии и на сверхскорости врезается сквозь врага;
/// 3) Оставляет резкий сквозной разрез и звезду попадания (без вспышек экрана).
/// ai[0] = targetNpcIndex (-1 если без цели), ai[1] = масштаб, ai[2] = hoverGameTicks (по умолчанию 60 = 1 сек).
/// </summary>
public sealed class NadirSpatialRift : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int DefaultHoverGameTicks = 60; // 1.0 сек зависания над врагом
    private const int PlungeMaxUpdates = 28;      // Макс. шагов пролёта при extraUpdates = 1
    private const int AfterSlashUpdates = 28;     // ~14 игровых тиков затухания после удара
    private const float PlungeSpeed = 42f;        // При extraUpdates=1 -> 84 px за игровой тик!

    private static readonly Color VoidColor = new(6, 4, 18);
    private static readonly Color EdgeColor = new(46, 216, 255);
    private static readonly Color IndigoAccent = new(82, 64, 255);
    private static readonly Color CoreColor = new(242, 252, 255);

    private enum RiftPhase
    {
        Hover = 0,
        Plunging = 1,
        AfterSlash = 2
    }

    private RiftPhase _phase = RiftPhase.Hover;
    private int _phaseUpdates;
    private int _hoverTotalUpdates;
    private float _seed;
    private bool _init;

    private Vector2 _skyOffset;
    private Vector2 _originWorld;
    private Vector2 _prevCenter;
    private Vector2 _targetFallbackWorld;
    private Vector2 _impactPoint;
    private float _diveAngle;
    private float _xBaseRotation;
    private bool _hasStruckTarget;

    private int TargetNpcIndex => (int)Projectile.ai[0];
    private float RiftScale => Math.Clamp(Projectile.ai[1] > 0.1f ? Projectile.ai[1] : 1f, 0.7f, 1.8f);
    private int HoverGameTicks => Projectile.ai[2] > 1f ? (int)Projectile.ai[2] : DefaultHoverGameTicks;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 260;
    }

    private bool TryGetLiveTarget(out NPC npc)
    {
        int idx = TargetNpcIndex;
        if (idx >= 0 && idx < Main.maxNPCs)
        {
            NPC candidate = Main.npc[idx];
            if (candidate.active && !candidate.friendly && !candidate.dontTakeDamage && candidate.life > 0
                && (candidate.CanBeChasedBy() || candidate.type == NPCID.TargetDummy))
            {
                npc = candidate;
                return true;
            }
        }

        // Если цель погибла во время ожидания/залпа — перенацеливаемся на ближайшего врага
        float bestDistSq = 720f * 720f;
        NPC? best = null;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0)
                continue;
            if (!n.CanBeChasedBy() && n.type != NPCID.TargetDummy)
                continue;

            float dSq = Vector2.DistanceSquared(Projectile.Center, n.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = n;
            }
        }

        if (best != null)
        {
            Projectile.ai[0] = best.whoAmI;
            npc = best;
            return true;
        }

        npc = null!;
        return false;
    }

    public override bool? CanDamage() => _phase == RiftPhase.Plunging ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_phase != RiftPhase.Plunging)
            return false;

        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            _prevCenter,
            Projectile.Center,
            56f * RiftScale,
            ref contact
        );
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<NadirBlade>());

        if (!_hasStruckTarget)
        {
            _hasStruckTarget = true;
            _impactPoint = target.Center;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.35f, PitchVariance = 0.2f, Volume = 0.62f }, target.Center);

                Vector2 diveDir = _diveAngle.ToRotationVector2();
                for (int i = 0; i < 14; i++)
                {
                    Vector2 vel = diveDir.RotatedByRandom(0.75f) * Main.rand.NextFloat(5f, 15.5f);
                    Dust d = Dust.NewDustPerfect(
                        target.Center + Main.rand.NextVector2Circular(12f, 12f),
                        i % 3 == 0 ? DustID.ShadowbeamStaff : DustID.DungeonSpirit,
                        vel,
                        Alpha: 20,
                        Scale: Main.rand.NextFloat(1.05f, 1.65f)
                    );
                    d.noGravity = true;
                }

                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        target.Center, diveDir, 2.5f, 8f, 6, 700f
                    ));
                }
            }
        }
    }

    public override void AI()
    {
        if (!_init)
        {
            _init = true;
            _hoverTotalUpdates = Math.Max(20, HoverGameTicks * (Projectile.extraUpdates + 1));
            Projectile.timeLeft = _hoverTotalUpdates + PlungeMaxUpdates + AfterSlashUpdates + 24;

            _originWorld = Projectile.Center;
            _prevCenter = Projectile.Center;
            _seed = Projectile.identity * 17.3f + 2.7f;
            _diveAngle = Projectile.velocity.SafeNormalize(Vector2.UnitY).ToRotation();
            _xBaseRotation = MathHelper.PiOver4 + (((Projectile.identity % 5) - 2) * 0.08f);

            if (TryGetLiveTarget(out NPC initialTarget))
            {
                _skyOffset = Projectile.Center - initialTarget.Center;
                _targetFallbackWorld = initialTarget.Center;
            }
            else
            {
                _skyOffset = new Vector2(0f, -210f);
                _targetFallbackWorld = _originWorld + _diveAngle.ToRotationVector2() * 260f;
            }

            Projectile.velocity = Vector2.Zero;
        }

        _phaseUpdates++;

        // =====================================================================
        // ФАЗА 1: ЗАВИСАНИЕ X-РИФТА НАД ВРАГОМ (1.0 СЕК)
        // =====================================================================
        if (_phase == RiftPhase.Hover)
        {
            Projectile.velocity = Vector2.Zero;

            if (TryGetLiveTarget(out NPC liveTarget))
            {
                _targetFallbackWorld = liveTarget.Center;
                float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 4.2f + _seed) * 6f;
                Vector2 desiredPos = liveTarget.Center + _skyOffset + new Vector2(0f, bob);
                Projectile.Center = Vector2.Lerp(Projectile.Center, desiredPos, 0.14f);
                _originWorld = Projectile.Center;
                _diveAngle = (liveTarget.Center - Projectile.Center).SafeNormalize(Vector2.UnitY).ToRotation();
            }
            else
            {
                _originWorld = Projectile.Center;
            }

            Projectile.rotation = _diveAngle;

            if (!Main.dedServ)
            {
                Lighting.AddLight(Projectile.Center, new Vector3(0.28f, 0.80f, 1.15f));

                if (_phaseUpdates == 1)
                    SoundEngine.PlaySound(SoundID.Item105 with { Pitch = 0.42f, PitchVariance = 0.22f, Volume = 0.44f }, Projectile.Center);

                // Лёгкие искры бездны, срывающиеся с висящего X-разлома
                if (_phaseUpdates % 8 == 0)
                {
                    Vector2 sparkPos = Projectile.Center + Main.rand.NextVector2Circular(36f * RiftScale, 36f * RiftScale);
                    Dust d = Dust.NewDustPerfect(
                        sparkPos,
                        Main.rand.NextBool(3) ? DustID.ShadowbeamStaff : DustID.DungeonSpirit,
                        new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-2.2f, -0.4f)),
                        Alpha: 40,
                        Scale: Main.rand.NextFloat(0.85f, 1.3f)
                    );
                    d.noGravity = true;
                }
            }

            if (_phaseUpdates >= _hoverTotalUpdates)
            {
                _phase = RiftPhase.Plunging;
                _phaseUpdates = 0;
                _originWorld = Projectile.Center;
                _prevCenter = Projectile.Center;
                Projectile.velocity = _diveAngle.ToRotationVector2() * PlungeSpeed;

                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.55f, PitchVariance = 0.2f, Volume = 0.50f }, Projectile.Center);
            }
            return;
        }

        // =====================================================================
        // ФАЗА 2: СВЕРХБЫСТРОЕ ПИКИРОВАНИЕ СКВОЗЬ ВРАГА
        // =====================================================================
        if (_phase == RiftPhase.Plunging)
        {
            _prevCenter = Projectile.Center;

            if (!Main.dedServ)
            {
                Lighting.AddLight(Projectile.Center, new Vector3(0.36f, 0.90f, 1.28f));
                if (_phaseUpdates % 2 == 0)
                {
                    Dust d = Dust.NewDustPerfect(
                        Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
                        Main.rand.NextBool(3) ? DustID.ShadowbeamStaff : DustID.DungeonSpirit,
                        -Projectile.velocity * 0.12f + Main.rand.NextVector2Circular(2.2f, 2.2f),
                        Alpha: 25,
                        Scale: Main.rand.NextFloat(0.95f, 1.45f)
                    );
                    d.noGravity = true;
                }
            }

            float distToTargetPlane = Vector2.Dot(_targetFallbackWorld - Projectile.Center, _diveAngle.ToRotationVector2());
            bool passedTarget = distToTargetPlane < -115f;

            if (passedTarget || _phaseUpdates >= PlungeMaxUpdates)
            {
                if (!_hasStruckTarget)
                    _impactPoint = _targetFallbackWorld;

                _phase = RiftPhase.AfterSlash;
                _phaseUpdates = 0;
                Projectile.velocity = Vector2.Zero;
            }
            return;
        }

        // =====================================================================
        // ФАЗА 3: ОСТАТОЧНЫЙ СКВОЗНОЙ РАЗРЕЗ И ЗАТУХАНИЕ
        // =====================================================================
        if (_phaseUpdates >= AfterSlashUpdates)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        // =====================================================================
        // 1. ФАЗА ЗАВИСАНИЯ: ЧЁТКИЙ СКРЕЩЁННЫЙ X-РАЗЛОМ В НЕБЕ НАД ВРАГОМ
        // =====================================================================
        if (_phase == RiftPhase.Hover)
        {
            float progress = MathHelper.Clamp(_phaseUpdates / (float)Math.Max(1, _hoverTotalUpdates), 0f, 1f);
            float open = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(progress / 0.18f, 0f, 1f));
            // Последние ~22% ожидания (перед рывком) — разлом перегревается и натягивает прицельную молнию
            float chargeT = MathHelper.Clamp((progress - 0.76f) / 0.24f, 0f, 1f);
            float breath = 1f + 0.05f * MathF.Sin(Main.GlobalTimeWrappedHourly * 7.5f + _seed);

            float lenA = 162f * RiftScale * (0.45f + 0.55f * open) * breath * (1f + 0.14f * chargeT);
            float lenB = 136f * RiftScale * (0.45f + 0.55f * open) * breath * (1f - 0.10f * chargeT);
            float wid = 44f * RiftScale * (1f + 0.28f * chargeT);

            // В конце зависания главный луч X доворачивается точно на линию удара во врага
            float snapBlend = MathHelper.SmoothStep(0f, 1f, chargeT);
            float angleA = MathHelper.Lerp(_xBaseRotation, _diveAngle, snapBlend * 0.65f);
            float angleB = angleA + MathHelper.PiOver2 + MathF.Sin(_seed) * 0.14f;

            // Луч 1 (циан)
            EffectDrawing.DrawDimensionalRift(
                Main.spriteBatch,
                worldCenter: Projectile.Center,
                rotation: angleA,
                lengthPx: lenA,
                widthPx: wid,
                openProgress: open,
                collapseProgress: chargeT * 0.85f,
                opacity: open,
                seed: _seed,
                voidColor: VoidColor,
                edgeColor: EdgeColor,
                coreColor: CoreColor
            );

            // Луч 2 (индиго, образует чёткий X)
            EffectDrawing.DrawDimensionalRift(
                Main.spriteBatch,
                worldCenter: Projectile.Center,
                rotation: angleB,
                lengthPx: lenB,
                widthPx: wid * 0.88f,
                openProgress: open,
                collapseProgress: chargeT * 0.70f,
                opacity: open * 0.94f,
                seed: _seed + 9.4f,
                voidColor: VoidColor,
                edgeColor: IndigoAccent,
                coreColor: CoreColor
            );

            // Искрящаяся молния между концами висящего X-разлома
            if (open > 0.6f)
            {
                Vector2 dirA = angleA.ToRotationVector2();
                int snapTick = (int)(Main.GameUpdateCount / 3);
                EffectDrawing.DrawJaggedLightning(
                    Main.spriteBatch,
                    Projectile.Center - dirA * (lenA * 0.42f),
                    Projectile.Center + dirA * (lenA * 0.42f),
                    segments: 5,
                    jaggednessPx: 9f + 6f * chargeT,
                    thicknessPx: 3.4f + 2.0f * chargeT,
                    opacity: 0.65f + 0.30f * chargeT,
                    seed: snapTick * 4.1f + _seed,
                    darkInk: VoidColor,
                    glowColor: EdgeColor,
                    coreColor: CoreColor
                );
            }

            // Прицельный разряд вниз к врагу в последние мгновения перед ударом
            if (chargeT > 0.05f)
            {
                EffectDrawing.DrawJaggedLightning(
                    Main.spriteBatch,
                    Projectile.Center,
                    Vector2.Lerp(Projectile.Center, _targetFallbackWorld, chargeT),
                    segments: 7,
                    jaggednessPx: 12f * (1f - chargeT * 0.55f),
                    thicknessPx: 3.8f * chargeT,
                    opacity: 0.78f * chargeT,
                    seed: (int)(Main.GameUpdateCount / 2) * 3.7f + _seed,
                    darkInk: VoidColor,
                    glowColor: EdgeColor,
                    coreColor: CoreColor
                );
            }

            return false;
        }

        // =====================================================================
        // 2. ФАЗА ПРОБИТИЯ И ЗАТУХАНИЯ: СКВОЗНОЙ РАЗЛОМ ОТ НЕБА ЧЕРЕЗ ЦЕЛЬ
        // =====================================================================
        float fade = _phase == RiftPhase.Plunging
            ? 1f
            : 1f - MathHelper.Clamp(_phaseUpdates / (float)AfterSlashUpdates, 0f, 1f);

        Vector2 tailStart = _originWorld;
        Vector2 headEnd = Projectile.Center;
        Vector2 span = headEnd - tailStart;
        float spanLen = Math.Max(48f, span.Length());
        Vector2 mid = (tailStart + headEnd) * 0.5f;

        // Основной сквозной шейдерный разлом-копьё
        EffectDrawing.DrawDimensionalRift(
            Main.spriteBatch,
            worldCenter: mid,
            rotation: _diveAngle,
            lengthPx: spanLen + 74f * RiftScale,
            widthPx: 54f * RiftScale * (0.45f + 0.55f * fade),
            openProgress: fade,
            collapseProgress: _phase == RiftPhase.Plunging ? 0.90f : 0.45f * fade,
            opacity: fade,
            seed: _seed + 3.1f,
            voidColor: VoidColor,
            edgeColor: EdgeColor,
            coreColor: CoreColor
        );

        // Остаточный X-крест в точке старта в небе (быстро сжимается после вылета)
        if (fade > 0.22f)
        {
            float skyFade = (fade - 0.22f) / 0.78f;
            EffectDrawing.DrawDimensionalRift(
                Main.spriteBatch,
                worldCenter: _originWorld,
                rotation: _diveAngle + MathHelper.PiOver2,
                lengthPx: 124f * RiftScale * skyFade,
                widthPx: 34f * RiftScale * skyFade,
                openProgress: skyFade,
                collapseProgress: 0.45f,
                opacity: skyFade * 0.80f,
                seed: _seed + 9.4f,
                voidColor: VoidColor,
                edgeColor: IndigoAccent,
                coreColor: CoreColor
            );
        }

        // Молния по каналу пробития
        EffectDrawing.DrawJaggedLightning(
            Main.spriteBatch,
            tailStart,
            headEnd,
            segments: 7,
            jaggednessPx: 14f * fade,
            thicknessPx: 6.2f * fade,
            opacity: 0.90f * fade,
            seed: (int)(Main.GameUpdateCount / 2) * 5.7f + _seed,
            darkInk: VoidColor,
            glowColor: EdgeColor,
            coreColor: CoreColor
        );

        // Кинематографичная звезда удара на враге (без вспышек экрана)
        if (_hasStruckTarget || _phase == RiftPhase.AfterSlash)
        {
            EffectDrawing.DrawKineticImpactStar(
                Main.spriteBatch,
                _impactPoint,
                _diveAngle,
                radiusPx: (62f + 44f * (1f - fade)) * RiftScale,
                opacity: fade,
                darkColor: VoidColor,
                glowColor: EdgeColor,
                coreColor: CoreColor
            );
        }

        return false;
    }
}
