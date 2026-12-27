#nullable enable
using System;
using helluvia01.Content.DamageClasses;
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
/// Система плавного кросс-фейд блендинга шлейфов Acheron Spire:
/// При завершении каждого удара комбо (или переходе между 1-м и 2-м диагональным крестом)
/// передаёт текущий шлейф в плавно затухающий и продолжающий инерцию после-шлейф (13 тиков),
/// благодаря чему все удары сливаются в один мощный непрерывный багрово-теневой поток без обрывов!
/// </summary>
public sealed class AcheronTrailAfterglowSystem : ModSystem
{
    private struct AfterglowEntry
    {
        public bool Active;
        public int OwnerWhoAmI;
        public Vector2 FallbackPivot;
        public float RadiusPx;
        public float Angle;
        public float AngularDrift;
        public int SwingDir;
        public float ArcLength;
        public float EllipseRot;
        public float ScaleY;
        public float StartOpacity;
        public float InnerStrength;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int Capacity = 24;
    private static readonly AfterglowEntry[] _entries = new AfterglowEntry[Capacity];
    private static int _cursor;

    private static readonly Color AbyssVoid = new(6, 2, 8);
    private static readonly Color BloodCrimson = new(232, 20, 48);
    private static readonly Color PaleRose = new(255, 224, 232);

    public static void Emit(
        int ownerWhoAmI,
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        float angularDrift,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float startOpacity,
        float innerStrength,
        float seed,
        int maxAge = 13)
    {
        if (Main.dedServ || startOpacity <= 0.03f)
            return;

        _entries[_cursor] = new AfterglowEntry
        {
            Active = true,
            OwnerWhoAmI = ownerWhoAmI,
            FallbackPivot = pivotWorld,
            RadiusPx = radiusPx,
            Angle = angle,
            AngularDrift = angularDrift,
            SwingDir = swingDir,
            ArcLength = arcLength,
            EllipseRot = ellipseRot,
            ScaleY = scaleY,
            StartOpacity = Math.Clamp(startOpacity, 0f, 1f),
            InnerStrength = innerStrength,
            Seed = seed,
            Age = 0,
            MaxAge = Math.Max(4, maxAge)
        };
        _cursor = (_cursor + 1) % Capacity;
    }

    public override void OnWorldUnload() => Array.Clear(_entries, 0, _entries.Length);

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < Capacity; i++)
        {
            if (!_entries[i].Active)
                continue;

            _entries[i].Age++;
            _entries[i].Angle += _entries[i].AngularDrift;
            _entries[i].AngularDrift *= 0.88f;

            if (_entries[i].Age >= _entries[i].MaxAge)
                _entries[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < Capacity; i++)
        {
            if (_entries[i].Active)
            {
                any = true;
                break;
            }
        }
        if (!any)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        for (int i = 0; i < Capacity; i++)
        {
            ref readonly AfterglowEntry e = ref _entries[i];
            if (!e.Active)
                continue;

            float p = Math.Clamp(e.Age / (float)e.MaxAge, 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.55f) * e.StartOpacity;
            if (fade <= 0.01f)
                continue;

            Vector2 pivot = e.FallbackPivot;
            if (e.OwnerWhoAmI >= 0 && e.OwnerWhoAmI < Main.maxPlayers && Main.player[e.OwnerWhoAmI].active)
                pivot = Main.player[e.OwnerWhoAmI].MountedCenter;

            EffectDrawing.DrawCrimsonShadowSweep(
                sb,
                pivotWorld: pivot,
                radiusPx: e.RadiusPx * (1f + 0.04f * p),
                currentAngle: e.Angle,
                swingDirection: e.SwingDir,
                arcLengthRadians: e.ArcLength,
                ellipseRotation: e.EllipseRot,
                scaleY: e.ScaleY,
                opacity: fade,
                innerStrength: e.InnerStrength * (1f - 0.35f * p),
                seed: e.Seed,
                voidColor: AbyssVoid,
                crimsonColor: BloodCrimson,
                coreColor: PaleRose
            );
        }

        sb.End();
    }
}

/// <summary>
/// Мощная V-образная багрово-теневая волна, расходящаяся по бокам от медленного выпада '&lt;' Acheron Spire.
/// Пробивает врагов насквозь, оставляя живой шейдерный след LiquidFlameArc.fx и россыпь партиклов.
/// </summary>
public sealed class AcheronSpireChevronWave : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int MaxLifeTicks = 22;
    private const int TrailCap = 12;

    private static readonly Color AbyssVoid = new(6, 2, 8);
    private static readonly Color BloodCrimson = new(232, 20, 48);
    private static readonly Color PaleRose = new(255, 224, 232);

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private float _seed;

    private float WingSide => Projectile.ai[0] >= 0f ? 1f : -1f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
        Projectile.timeLeft = MaxLifeTicks;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 dir = Projectile.rotation.ToRotationVector2();
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            Projectile.Center - dir * 72f,
            Projectile.Center + dir * 64f,
            56f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 12;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<AcheronSpire>());
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 10, 8f, 26f, BloodCrimson, PaleRose, 0.89f, 7, 14, 1.05f, coneAngle: Projectile.rotation, coneSpread: 1.0f);
            ParticleSystem.SpawnBurst(EffectDrawing.AcheronShadowSmokeParticle, target.Center, 5, 2.5f, 9f, 0.70f, 1.25f);
        }
    }

    public override void AI()
    {
        if (_age == 0)
            _seed = Projectile.identity * 11.3f + WingSide * 5.7f;

        _age++;
        Projectile.velocity *= 0.965f;
        if (Projectile.velocity.LengthSquared() > 0.25f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.90f, 0.10f, 0.22f));
            for (int k = 0; k < 2; k++)
            {
                ParticleSystem.Spawn(
                    k == 0 ? EffectDrawing.AcheronCrimsonNeedleParticle : EffectDrawing.AcheronShadowSmokeParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(22f, 22f),
                    -Projectile.velocity * 0.22f + Main.rand.NextVector2Circular(3.2f, 3.2f),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                    lifetimeOverride: 15
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fadeIn = MathHelper.Clamp(_age / 3f, 0f, 1f);
        float fadeOut = MathHelper.Clamp(Projectile.timeLeft / 8f, 0f, 1f);
        float alpha = fadeIn * fadeOut;

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: Projectile.Center,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: 46f * alpha,
                darkOutlineColor: AbyssVoid,
                primaryGlowColor: BloodCrimson,
                coreGlowColor: PaleRose,
                opacity: 0.90f * alpha,
                darkAlpha: 0.68f
            );
        }

        EffectDrawing.DrawLiquidElementArc(
            Main.spriteBatch,
            worldCenter: Projectile.Center,
            rotation: Projectile.rotation,
            lengthPx: 165f,
            widthPx: 54f * alpha,
            opacity: 0.94f * alpha,
            seed: _seed,
            darkColor: AbyssVoid,
            midColor: BloodCrimson,
            coreColor: PaleRose,
            flowSpeed: 10.2f,
            turbulence: 1.25f,
            heat: 0.65f
        );

        return false;
    }
}

/// <summary>
/// Новое 4-шаговое ЛКМ комбо Acheron Spire (~520px охват):
/// 0: Горизонтальный 360° прокрут;
/// 1: Резкий сверхбыстрый вертикальный 360° с тем же ренджом (~520px);
/// 2: Медленный мощный выпад вперёд в виде '&lt;' с расходящимися V-образными дамажащими волнами и партиклами;
/// 3: Финишер — 2 сверхбыстрых диагональных удара подряд, образующих гигантский багрово-теневой крест X!
/// </summary>
public sealed class AcheronSpireSpinHoldout : ModProjectile
{
    public override string Texture => AcheronSpire.AssetPath;

    private static readonly Color AbyssVoid = new(6, 2, 8);
    private static readonly Color DarkShadowRed = new(104, 10, 26);
    private static readonly Color BloodCrimson = new(232, 20, 48);
    private static readonly Color PaleRose = new(255, 224, 232);

    private int ComboStep => (int)Projectile.ai[0]; // 0 = horiz360, 1 = fastVert360, 2 = slow '<' lunge, 3 = double fast X cross
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(10, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _currentAngle;
    private float _thrustExtendPx;
    private bool _chevronReleased;
    private bool _secondCrossTriggered;
    private float _firstCrossFinalAngle;

    private const float SpearScale = 0.78f;
    private const float SweepRadiusPx = 520f;
    private const float HorizScaleY = 0.34f;
    private const float LungeReachPx = 560f;
    private const float CrossTiltRad = 0.70f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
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
        if (ComboStep == 2)
        {
            // Медленный выпад '<': замах в первых 32%, затем мощный пронзающий импульс!
            float t = _age / (float)DurationTicks;
            return (t >= 0.30f && t <= 0.85f) ? null : false;
        }

        float p = _age / (float)DurationTicks;
        return (p >= 0.06f && p <= 0.90f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 pivot = owner.MountedCenter;

        if (ComboStep == 0)
        {
            // Горизонтальный 360° (~520px)
            Vector2 nearest = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            Vector2 d = nearest - pivot;
            float rx = SweepRadiusPx * 1.02f;
            float ry = SweepRadiusPx * (HorizScaleY + 0.06f);
            return (d.X * d.X) / (rx * rx) + (d.Y * d.Y) / (ry * ry) <= 1f;
        }

        if (ComboStep == 1)
        {
            // Сверхбыстрый вертикальный 360° с тем же ренджом (~520px)!
            Vector2 nearest = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearest, pivot) <= SweepRadiusPx * SweepRadiusPx;
        }

        if (ComboStep == 2)
        {
            // Центральный выпад вперёд + оба боковых V-луча '<'!
            Vector2 fwd = _aimAngle.ToRotationVector2();
            float c0 = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), pivot, pivot + fwd * LungeReachPx, 72f, ref c0))
                return true;

            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 wingDir = (_aimAngle + s * 0.44f).ToRotationVector2();
                if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), pivot + fwd * 36f, pivot + wingDir * 490f, 64f, ref c0))
                    return true;
            }
            return false;
        }

        // Шаг 3: 2 сверхбыстрых диагональных удара крест-накрест с огромным ренджом (~520px)!
        float slashAng = _secondCrossTriggered ? (_aimAngle - CrossTiltRad * _facing) : (_aimAngle + CrossTiltRad * _facing);
        Vector2 sDir = slashAng.ToRotationVector2();
        float c = 0f;
        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), pivot - sDir * 140f, pivot + sDir * SweepRadiusPx, 96f, ref c))
            return true;

        Vector2 nearX = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 rel = nearX - pivot;
        return Vector2.Dot(rel, _aimAngle.ToRotationVector2()) > -80f && rel.LengthSquared() <= SweepRadiusPx * SweepRadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 1.00f,
            1 => 1.10f,
            2 => 1.55f, // Медленный тяжёлый выпад '<'
            _ => 0.92f  // Двойной диагональный крест (бьёт 2 раза => 1.84x!)
        };
        modifiers.ArmorPenetration += ComboStep >= 2 ? 14 : 10;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 12, 8f, 28f, BloodCrimson, PaleRose, 0.89f, 7, 14, 1.12f);
            ParticleSystem.SpawnBurst(EffectDrawing.AcheronShadowSmokeParticle, target.Center, 5, 2.5f, 9f, 0.70f, 1.25f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 3 || ComboStep == 2)
            return;

        Player owner = Main.player[Projectile.owner];
        Vector2 pivot = owner.active ? owner.MountedCenter : Projectile.Center;

        if (ComboStep == 0)
        {
            AcheronTrailAfterglowSystem.Emit(
                Projectile.owner, pivot, SweepRadiusPx, _currentAngle, _facing * 0.12f, _facing,
                5.95f, 0f, HorizScaleY, 0.78f, 0.90f, Projectile.identity * 3.7f, maxAge: 14
            );
        }
        else if (ComboStep == 1)
        {
            AcheronTrailAfterglowSystem.Emit(
                Projectile.owner, pivot, SweepRadiusPx, _currentAngle, _facing * 0.16f, _facing,
                6.05f, 0f, 0.96f, 0.78f, 0.86f, Projectile.identity * 6.1f + 13.7f, maxAge: 14
            );
        }
        else if (ComboStep == 3)
        {
            float planeB = _aimAngle - CrossTiltRad * _facing;
            AcheronTrailAfterglowSystem.Emit(
                Projectile.owner, pivot, SweepRadiusPx, _currentAngle, -_facing * 0.14f, -_facing,
                3.85f, planeB, 0.44f, 0.76f, 0.78f, Projectile.identity * 8.9f + 17.3f, maxAge: 14
            );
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
            Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = aim.ToRotation();
            _facing = aim.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => -0.18f, 1 => 0.25f, 2 => -0.35f, _ => 0.42f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.90f }, owner.MountedCenter);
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
            // 1. Горизонтальный 360° (~520px)
            float ease = MathHelper.SmoothStep(0f, 1f, t);
            _currentAngle = _aimAngle - _facing * 0.45f + _facing * MathHelper.TwoPi * ease;
            Projectile.Center = owner.MountedCenter;
        }
        else if (ComboStep == 1)
        {
            // 2. Резкий сверхбыстрый вертикальный 360° с тем же ренджом (~520px)!
            float ease = 1f - MathF.Pow(1f - t, 2.15f);
            _currentAngle = _aimAngle + (-2.30f + MathHelper.TwoPi * ease) * _facing;
            Projectile.Center = owner.MountedCenter;
        }
        else if (ComboStep == 2)
        {
            // 3. Медленный выпад вперёд в виде '<' + V-образные дамажащие волны по бокам!
            _currentAngle = _aimAngle;
            if (t < 0.34f)
            {
                // Тяжёлая оттяжка копья назад
                float w = MathHelper.SmoothStep(0f, 1f, t / 0.34f);
                _thrustExtendPx = -36f * w;
            }
            else
            {
                float lt = (t - 0.34f) / 0.66f;
                float lungeCurve = lt < 0.36f
                    ? 1f - MathF.Pow(1f - (lt / 0.36f), 3.0f)
                    : 1f - MathF.Pow((lt - 0.36f) / 0.64f, 1.5f);
                _thrustExtendPx = MathHelper.Lerp(-32f, 96f, lungeCurve);

                if (!_chevronReleased && _age >= (int)(DurationTicks * 0.36f))
                {
                    _chevronReleased = true;
                    Vector2 fwd = _aimAngle.ToRotationVector2();
                    Vector2 launchOrigin = owner.MountedCenter + fwd * 44f;

                    if (Projectile.owner == Main.myPlayer)
                    {
                        int waveDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.05f));
                        // Две мощные V-образные волны расходятся по бокам, формируя '<'!
                        for (int s = -1; s <= 1; s += 2)
                        {
                            float wingAng = _aimAngle + s * 0.44f;
                            Projectile.NewProjectile(
                                Projectile.GetSource_FromThis(),
                                launchOrigin,
                                wingAng.ToRotationVector2() * 27f,
                                ModContent.ProjectileType<AcheronSpireChevronWave>(),
                                waveDmg,
                                Projectile.knockBack * 0.85f,
                                Projectile.owner,
                                ai0: s
                            );
                        }
                    }

                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.32f, Volume = 1.0f }, launchOrigin);
                        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 0.68f }, launchOrigin);

                        // Мощный V-веер партиклов по обеим сторонам '<'!
                        for (int s = -1; s <= 1; s += 2)
                        {
                            float wingAng = _aimAngle + s * 0.44f;
                            EffectDrawing.SpawnParallaxNeedleWave(
                                launchOrigin, 18, 12f, 44f, BloodCrimson, PaleRose, 0.89f, 9, 18, 1.38f,
                                coneAngle: wingAng, coneSpread: 0.42f
                            );
                        }
                        ParticleSystem.SpawnBurst(EffectDrawing.AcheronShadowSmokeParticle, launchOrigin, 16, 4f, 15f, 0.85f, 1.55f);

                        if (Projectile.owner == Main.myPlayer)
                        {
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                                launchOrigin, fwd, 5.6f, 9f, 10, 950f
                            ));
                        }
                    }
                }
            }
            Projectile.Center = owner.MountedCenter + _aimAngle.ToRotationVector2() * _thrustExtendPx;
        }
        else
        {
            // 4. Финишер: 2 СВЕРХБЫСТРЫХ диагональных удара, образующих гигантский крест X (~520px)!
            int half = DurationTicks / 2;
            if (_age <= half)
            {
                float subT = MathHelper.Clamp(_age / (float)Math.Max(1, half), 0f, 1f);
                float ease = 1f - MathF.Pow(1f - subT, 2.2f);
                _currentAngle = _aimAngle + MathHelper.Lerp(-1.85f, 1.75f, ease) * _facing;
                _firstCrossFinalAngle = _currentAngle;
            }
            else
            {
                if (!_secondCrossTriggered)
                {
                    _secondCrossTriggered = true;
                    Projectile.ResetLocalNPCHitImmunity(); // Второй диагональный разрез креста тоже бьёт всех врагов!
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.56f, Volume = 0.94f }, owner.MountedCenter);
                }

                float subT = MathHelper.Clamp((_age - half) / (float)Math.Max(1, DurationTicks - half), 0f, 1f);
                float ease = 1f - MathF.Pow(1f - subT, 2.2f);
                _currentAngle = _aimAngle + MathHelper.Lerp(1.85f, -1.75f, ease) * _facing;
            }

            Projectile.Center = owner.MountedCenter + _aimAngle.ToRotationVector2() * 14f;
        }

        Projectile.rotation = _currentAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _currentAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _currentAngle - MathHelper.PiOver2 - 0.20f * _facing);

        if (!Main.dedServ)
        {
            Lighting.AddLight(owner.MountedCenter, new Vector3(0.92f, 0.10f, 0.22f));
            if (ComboStep != 2 || _chevronReleased)
            {
                for (int k = 0; k < 2; k++)
                {
                    float rFrac = k == 0 ? Main.rand.NextFloat(0.78f, 1.02f) : Main.rand.NextFloat(0.24f, 0.68f);
                    float sy = ComboStep == 0 ? HorizScaleY : (ComboStep == 1 ? 0.94f : 0.48f);
                    float ang = _currentAngle + Main.rand.NextFloat(-0.6f, 0.6f);
                    Vector2 pt = owner.MountedCenter + new Vector2(MathF.Cos(ang) * SweepRadiusPx * rFrac, MathF.Sin(ang) * SweepRadiusPx * rFrac * sy);
                    ParticleSystem.Spawn(
                        k == 0 ? EffectDrawing.AcheronCrimsonNeedleParticle : EffectDrawing.AcheronShadowSmokeParticle,
                        pt,
                        Main.rand.NextVector2Circular(7f, 7f),
                        scaleMult: Main.rand.NextFloat(0.75f, 1.30f),
                        lifetimeOverride: 14
                    );
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(AcheronSpire.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(t / 0.18f, 0f, 1f)) * MathHelper.Lerp(1f, 0.78f, MathHelper.Clamp((t - 0.75f) / 0.25f, 0f, 1f));
        Vector2 pivot = owner.MountedCenter;

        float visualAngle = _currentAngle;
        Vector2 drawScale = new(SpearScale, SpearScale);

        if (ComboStep == 0)
        {
            // 1. Горизонтальный 360° (~520px, единый чистый шейдер CrimsonShadowRibbon.fx!)
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch,
                pivotWorld: pivot,
                radiusPx: SweepRadiusPx,
                currentAngle: _currentAngle,
                swingDirection: _facing,
                arcLengthRadians: 5.85f,
                ellipseRotation: 0f,
                scaleY: HorizScaleY,
                opacity: env,
                innerStrength: 0.94f,
                seed: Projectile.identity * 3.7f,
                voidColor: AbyssVoid,
                crimsonColor: BloodCrimson,
                coreColor: PaleRose
            );

            float cos = MathF.Cos(_currentAngle);
            float sin = MathF.Sin(_currentAngle);
            visualAngle = MathF.Atan2(sin * HorizScaleY, cos);
            float foreshorten = MathHelper.Lerp(0.64f, 1.12f, MathF.Abs(cos));
            drawScale = new Vector2(SpearScale * foreshorten, SpearScale * 0.68f);
        }
        else if (ComboStep == 1)
        {
            // 2. Резкий сверхбыстрый вертикальный 360° (~520px, чистый CrimsonShadowRibbon.fx!)
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch,
                pivotWorld: pivot,
                radiusPx: SweepRadiusPx,
                currentAngle: _currentAngle,
                swingDirection: _facing,
                arcLengthRadians: 6.05f,
                ellipseRotation: 0f,
                scaleY: 0.96f,
                opacity: env,
                innerStrength: 0.90f,
                seed: Projectile.identity * 6.1f + 13.7f,
                voidColor: AbyssVoid,
                crimsonColor: BloodCrimson,
                coreColor: PaleRose
            );
        }
        else if (ComboStep == 2)
        {
            // 3. Медленный мощный выпад вперёд в виде '<' с V-образными крыльями!
            Vector2 fwd = _aimAngle.ToRotationVector2();
            if (!_chevronReleased)
            {
                float charge01 = MathHelper.Clamp(t / 0.36f, 0f, 1f);
                EffectDrawing.DrawAccretionVortex(
                    worldCenter: Projectile.Center + fwd * 86f,
                    diameterPx: 62f + 68f * charge01,
                    intensity: 0.85f * charge01,
                    suctionSpeed: 2.2f + 2.0f * charge01,
                    darkColor: AbyssVoid,
                    primaryColor: DarkShadowRed,
                    coreColor: BloodCrimson
                );
            }
            else
            {
                float lt = MathHelper.Clamp((t - 0.34f) / 0.66f, 0f, 1f);
                float lungeFade = 1f - lt * lt;

                // Центральный пробивающий ствол выпада
                EffectDrawing.DrawLiquidElementArc(
                    Main.spriteBatch,
                    worldCenter: pivot + fwd * (LungeReachPx * 0.52f),
                    rotation: _aimAngle,
                    lengthPx: LungeReachPx * 1.06f,
                    widthPx: 68f * lungeFade,
                    opacity: 0.94f * lungeFade,
                    seed: Projectile.identity * 4.7f,
                    darkColor: AbyssVoid,
                    midColor: BloodCrimson,
                    coreColor: PaleRose,
                    flowSpeed: 10.5f,
                    turbulence: 1.20f,
                    heat: 0.72f
                );

                // ДВА МОЩНЫХ V-КРЫЛА '<', расходящихся по бокам от удара!
                for (int s = -1; s <= 1; s += 2)
                {
                    float wingAng = _aimAngle + s * 0.44f;
                    Vector2 wingDir = wingAng.ToRotationVector2();
                    float wingLen = MathHelper.Lerp(180f, 520f, MathF.Min(1f, lt * 1.6f));

                    EffectDrawing.DrawLiquidElementArc(
                        Main.spriteBatch,
                        worldCenter: pivot + fwd * 36f + wingDir * (wingLen * 0.50f),
                        rotation: wingAng,
                        lengthPx: wingLen,
                        widthPx: 72f * lungeFade,
                        opacity: 0.92f * lungeFade,
                        seed: Projectile.identity * 7.3f + s * 11.1f,
                        darkColor: AbyssVoid,
                        midColor: BloodCrimson,
                        coreColor: PaleRose,
                        flowSpeed: 11.0f,
                        turbulence: 1.30f,
                        heat: 0.68f
                    );
                }

                EffectDrawing.Draw3DGyroscopeQuad(
                    Main.spriteBatch,
                    EffectDrawing.CelestialOccultSeal,
                    pivot + fwd * 68f,
                    radiusPx: 62f + 78f * lt,
                    spinZ: Main.GlobalTimeWrappedHourly * 5.2f,
                    pitchX: 0f,
                    yawY: 1.18f,
                    rollAfterZ: _aimAngle,
                    tint: BloodCrimson * (0.88f * lungeFade),
                    additive: true
                );
            }
        }
        else
        {
            // 4. ДВА СВЕРХБЫСТРЫХ ДИАГОНАЛЬНЫХ УДАРА, ОБРАЗУЮЩИХ ГИГАНТСКИЙ КРЕСТ X (~520px)!
            int half = DurationTicks / 2;
            float planeA = _aimAngle + CrossTiltRad * _facing;
            float planeB = _aimAngle - CrossTiltRad * _facing;
            const float crossScaleY = 0.44f;

            // Первый диагональный удар (\) — остаётся гореть, пока пролетает второй, чтобы читался мощный крест X!
            float fadeA = _age <= half
                ? MathF.Sin(MathHelper.Clamp(_age / (float)Math.Max(1, half), 0f, 1f) * MathHelper.Pi)
                : Math.Max(0f, 1f - ((_age - half) / (float)Math.Max(1, DurationTicks - half)));

            if (fadeA > 0.02f)
            {
                EffectDrawing.DrawCrimsonShadowSweep(
                    Main.spriteBatch,
                    pivotWorld: pivot,
                    radiusPx: SweepRadiusPx,
                    currentAngle: _age <= half ? _currentAngle : _firstCrossFinalAngle,
                    swingDirection: _facing,
                    arcLengthRadians: 3.95f,
                    ellipseRotation: planeA,
                    scaleY: crossScaleY,
                    opacity: fadeA,
                    innerStrength: 0.80f,
                    seed: Projectile.identity * 5.1f,
                    voidColor: AbyssVoid,
                    crimsonColor: BloodCrimson,
                    coreColor: PaleRose
                );
            }

            // Второй встречный диагональный удар (/)
            if (_age > half)
            {
                float subT = MathHelper.Clamp((_age - half) / (float)Math.Max(1, DurationTicks - half), 0f, 1f);
                float fadeB = MathF.Sin(subT * MathHelper.Pi);

                EffectDrawing.DrawCrimsonShadowSweep(
                    Main.spriteBatch,
                    pivotWorld: pivot,
                    radiusPx: SweepRadiusPx,
                    currentAngle: _currentAngle,
                    swingDirection: -_facing,
                    arcLengthRadians: 3.95f,
                    ellipseRotation: planeB,
                    scaleY: crossScaleY,
                    opacity: fadeB,
                    innerStrength: 0.80f,
                    seed: Projectile.identity * 8.9f + 17.3f,
                    voidColor: AbyssVoid,
                    crimsonColor: BloodCrimson,
                    coreColor: PaleRose
                );

                // Огромная крестовая вспышка X в зоне пересечения
                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: (pivot + _aimAngle.ToRotationVector2() * (SweepRadiusPx * 0.56f)) - Main.screenPosition,
                    forwardRotation: _aimAngle + CrossTiltRad,
                    progress: subT,
                    maxLengthPx: 420f,
                    maxThicknessPx: 26f,
                    darkColor: AbyssVoid,
                    glowColor: BloodCrimson,
                    coreColor: PaleRose,
                    opacity: 1f - subT * subT,
                    crossRatio: 0.94f
                );
            }

            float activePlane = _age <= half ? planeA : planeB;
            float localAng = _currentAngle - activePlane;
            visualAngle = MathF.Atan2(MathF.Sin(localAng) * crossScaleY, MathF.Cos(localAng)) + activePlane;
        }

        // Сам спрайт длинного оккультного копья + glow-маска
        bool flip = _facing < 0;
        Vector2 origin = new(91f, flip ? (tex.Height - 164f) : 164f);
        const float tipAngle = -0.7853f;
        float drawRot = visualAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, drawScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(BloodCrimson, 1.75f), drawRot, origin, drawScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(PaleRose, 0.78f * Math.Max(0.35f, env)), drawRot, origin, drawScale, fx);

        return false;
    }
}

/// <summary>
/// ПКМ Acheron Spire (удержание до 12 сек, ПОЛНАЯ МОЩЬ НА 4-Й СЕКУНДЕ, КД 42с при 12с):
/// Персонаж раскручивает копьё по всем осям, создавая 3D-свинги багрово-чёрной тени на весь экран!
/// </summary>
public sealed class AcheronSpireStormHoldout : ModProjectile
{
    public override string Texture => AcheronSpire.AssetPath;

    private const int FullRadiusTicks = 4 * 60;  // Полная мощь и радиус на весь экран уже на 4-й секунде!
    private const int MaxHoldTicks = 12 * 60;    // Максимальное удержание = 12 секунд
    private const int MaxCooldownTicks = 42 * 60;// КД при максимальном удержании = 42 секунды
    private const int MinCooldownTicks = 6 * 60;
    private const float StartRadiusPx = 185f;
    private const float MaxFullScreenRadiusPx = 820f;

    private static readonly Color AbyssVoid = new(6, 2, 8);
    private static readonly Color DarkShadowRed = new(112, 10, 28);
    private static readonly Color BloodCrimson = new(232, 20, 48);
    private static readonly Color PaleRose = new(255, 224, 232);

    private int ItemType => (int)Projectile.ai[0];
    private int _holdTicks;
    private float _spinA;
    private float _spinB;
    private float _spinC;
    private bool _cooldownApplied;
    private bool _maxRadiusAnnounced;

    private float Expand01 => Math.Clamp(_holdTicks / (float)FullRadiusTicks, 0f, 1f);
    private float CurrentRadiusPx => MathHelper.Lerp(StartRadiusPx, MaxFullScreenRadiusPx, MathF.Pow(Expand01, 0.86f));

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 9;
        Projectile.timeLeft = 10;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        float r = CurrentRadiusPx;
        Vector2 nearest = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(nearest, owner.MountedCenter) <= r * r;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= MathHelper.Lerp(0.90f, 1.20f, Expand01);
        modifiers.ArmorPenetration += 12;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 8, 7f, 22f, BloodCrimson, PaleRose, 0.89f, 6, 13, 0.96f);
            ParticleSystem.SpawnBurst(EffectDrawing.AcheronShadowSmokeParticle, target.Center, 4, 2.5f, 8f, 0.65f, 1.15f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        ApplyScaledCooldown();
        if (!Main.dedServ && _holdTicks >= 6)
        {
            Player owner = Main.player[Projectile.owner];
            Vector2 pivot = owner.active ? owner.MountedCenter : Projectile.Center;
            int dir = owner.active ? owner.direction : 1;
            float r = CurrentRadiusPx;
            AcheronTrailAfterglowSystem.Emit(Projectile.owner, pivot, r, _spinA, dir * 0.18f, dir, 5.85f, 0f, 0.36f, 0.85f, 0.85f, Projectile.identity * 2.9f, maxAge: 16);
            AcheronTrailAfterglowSystem.Emit(Projectile.owner, pivot, r * 0.92f, _spinB, -dir * 0.16f, -dir, 5.20f, 0.66f, 0.44f, 0.74f, 0.62f, Projectile.identity * 5.7f + 13.1f, maxAge: 16);
        }
    }

    private void ApplyScaledCooldown()
    {
        if (_cooldownApplied || Projectile.owner != Main.myPlayer)
            return;

        _cooldownApplied = true;
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        Item? spireItem = owner.HeldItem.type == ItemType ? owner.HeldItem : null;
        if (spireItem == null)
        {
            for (int i = 0; i < Main.InventorySlotsTotal; i++)
            {
                if (owner.inventory[i].type == ItemType)
                {
                    spireItem = owner.inventory[i];
                    break;
                }
            }
        }

        if (spireItem?.ModItem is AcheronSpire spire && spire.Profile.Charges is { } charges)
        {
            owner.GetModPlayer<ItemChargePlayer>().TryConsume(spireItem, charges);

            float holdFrac = Math.Clamp(_holdTicks / (float)MaxHoldTicks, 0f, 1f);
            int desiredCooldown = (int)MathF.Round(MathHelper.Lerp(MinCooldownTicks, MaxCooldownTicks, holdFrac));
            int refund = Math.Max(0, MaxCooldownTicks - desiredCooldown);
            if (refund > 0)
                ReduceChargeCooldownOnHitLayer.AdvanceChargePool(owner, spireItem, charges, refund);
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

        bool holdingRmb = Projectile.owner == Main.myPlayer
            ? Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface
            : owner.channel;

        if ((!holdingRmb && _holdTicks >= 12) || _holdTicks >= MaxHoldTicks)
        {
            Projectile.Kill();
            return;
        }

        _holdTicks++;
        Projectile.timeLeft = 6;
        Projectile.Center = owner.MountedCenter;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float speedBoost = 1f + 0.48f * Expand01;
        _spinA += 0.42f * speedBoost * owner.direction;
        _spinB -= 0.36f * speedBoost * owner.direction;
        _spinC += 0.31f * speedBoost * owner.direction;

        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _spinA - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, _spinB - MathHelper.PiOver2);

        if (!_maxRadiusAnnounced && _holdTicks >= FullRadiusTicks)
        {
            _maxRadiusAnnounced = true;
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.25f, Volume = 0.85f }, owner.MountedCenter);
                if (Projectile.owner == Main.myPlayer)
                {
                    CombatText.NewText(owner.Hitbox, BloodCrimson, "FULL MAELSTROM!", dramatic: true);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        owner.MountedCenter, Vector2.UnitY, 5.2f, 9f, 10, 950f
                    ));
                }
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(owner.MountedCenter, new Vector3(0.95f, 0.12f, 0.24f) * (0.75f + 0.45f * Expand01));
            if (_holdTicks == 1 || _holdTicks % 14 == 0)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.28f + 0.24f * Expand01, Volume = 0.65f }, owner.MountedCenter);

            float r = CurrentRadiusPx;
            for (int k = 0; k < 2; k++)
            {
                float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                float dist = r * Main.rand.NextFloat(0.28f, 1.02f);
                Vector2 pos = owner.MountedCenter + ang.ToRotationVector2() * dist;
                Vector2 tan = new Vector2(-MathF.Sin(ang), MathF.Cos(ang)) * owner.direction;
                ParticleSystem.Spawn(
                    k == 0 ? EffectDrawing.AcheronCrimsonNeedleParticle : EffectDrawing.AcheronShadowSmokeParticle,
                    pos,
                    tan * Main.rand.NextFloat(6f, 14f),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                    lifetimeOverride: 15
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _holdTicks == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(AcheronSpire.GlowAssetPath).Value;

        float fadeIn = MathHelper.Clamp(_holdTicks / 10f, 0f, 1f);
        float r = CurrentRadiusPx;
        Vector2 pivot = owner.MountedCenter;
        int dir = owner.direction;

        // 4 чистые пересекающиеся 3D-плоскости на едином CrimsonShadowRibbon.fx (никакого зернистого мусора!)
        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, pivot, r, _spinA, dir, 5.85f, 0f, 0.36f,
            0.94f * fadeIn, 0.88f, Projectile.identity * 2.9f, AbyssVoid, BloodCrimson, PaleRose
        );
        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, pivot, r * 0.92f, _spinB, -dir, 5.20f, 0.66f, 0.44f,
            0.84f * fadeIn, 0.65f, Projectile.identity * 5.7f + 13.1f, AbyssVoid, DarkShadowRed, BloodCrimson
        );
        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, pivot, r * 0.88f, _spinC, dir, 5.10f, -0.66f, 0.44f,
            0.82f * fadeIn, 0.60f, Projectile.identity * 8.3f + 29.5f, AbyssVoid, BloodCrimson, PaleRose
        );
        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, pivot, r * 0.82f, _spinA + MathHelper.PiOver2, -dir, 4.95f, 0.25f, 0.88f,
            0.70f * fadeIn, 0.50f, Projectile.identity * 11.1f + 41.9f, AbyssVoid, DarkShadowRed, BloodCrimson
        );

        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            EffectDrawing.CelestialOccultSeal,
            pivot,
            radiusPx: r * 0.48f,
            spinZ: _spinB * 0.65f,
            pitchX: 1.18f,
            yawY: 0.22f,
            rollAfterZ: 0f,
            tint: BloodCrimson * (0.58f * fadeIn),
            additive: true
        );

        const float spearScale = 0.76f;
        const float tipAngle = -0.7853f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = pivot - Main.screenPosition;
        float drawRotA = _spinA + tipAngle;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRotA, origin, spearScale, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(BloodCrimson, 1.95f), drawRotA, origin, spearScale, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(PaleRose, 0.85f), drawRotA, origin, spearScale, SpriteEffects.None);

        if (Projectile.owner == Main.myPlayer)
        {
            float remain01 = 1f - Math.Clamp(_holdTicks / (float)MaxHoldTicks, 0f, 1f);
            EffectDrawing.DrawMeleeChargeBar(
                Main.spriteBatch,
                owner.Bottom + new Vector2(0f, 18f),
                remain01,
                widthPx: 64f,
                darkColor: AbyssVoid,
                fillColor: _holdTicks >= FullRadiusTicks ? PaleRose : BloodCrimson,
                coreColor: PaleRose
            );
        }

        return false;
    }
}
