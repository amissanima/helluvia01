#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// Скоростная изумрудная шип-игла Bramblethorn Whipblade (+30% скорости полёта, extraUpdates = 1).
/// Накладывает 1 стак TOXYN при попадании.
/// </summary>
public sealed class BramblethornSporeNeedle : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private static readonly Color IronwoodDark = new(20, 14, 12);
    private static readonly Color EmeraldGlow = new(42, 224, 114);
    private static readonly Color ToxicLime = new(186, 255, 112);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 500;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 2;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.extraUpdates = 1; // Двойная точность коллизии для +30% скорости полёта
        Projectile.timeLeft = 60;    // 30 игровых тиков
    }

    public override void AI()
    {
        Projectile.velocity *= 0.986f; // ~0.972 за игровой тик
        if (Projectile.velocity.LengthSquared() > 0.16f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ && Projectile.timeLeft % 5 == 0)
        {
            ParticleSystem.Spawn(
                EffectDrawing.BramblethornSporeNeedleParticle,
                Projectile.Center,
                -Projectile.velocity * 0.22f + Main.rand.NextVector2Circular(1.5f, 1.5f),
                scaleMult: 0.65f,
                lifetimeOverride: 10
            );
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        ToxynSystem.ApplyToxyn(target, owner, stacks: 1, durationTicks: 5 * 60, weaponPotency: 0.95f, sourceClass: DamageClass.Melee);
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<BramblethornWhipblade>());
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
            ParticleSystem.SpawnBurst(EffectDrawing.BramblethornLeafShardParticle, Projectile.Center, 4, 2f, 7f, 0.55f, 0.95f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = MathHelper.Clamp(Projectile.timeLeft / 14f, 0f, 1f);

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: Projectile.Center,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: 14f,
                darkOutlineColor: IronwoodDark,
                primaryGlowColor: EmeraldGlow,
                coreGlowColor: ToxicLime,
                opacity: 0.88f * fade,
                darkAlpha: 0.65f
            );
        }

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Vector2 orig = diamond.Size() * 0.5f;

        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Surface(IronwoodDark, 0.95f * fade),
            Projectile.rotation, orig, new Vector2(36f / diamond.Width, 9.5f / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(EmeraldGlow, 0.96f * fade),
            Projectile.rotation, orig, new Vector2(32f / diamond.Width, 6.2f / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(ToxicLime, 0.98f * fade),
            Projectile.rotation, orig, new Vector2(24f / diamond.Width, 2.6f / diamond.Height), SpriteEffects.None, 0f);

        return false;
    }
}

/// <summary>
/// 4-й удар ЛКМ Bramblethorn Whipblade (длительность 29 тиков под -25% скорости атаки, иглы +30% быстрее).
/// </summary>
public sealed class BramblethornWhipSnapHoldout : ModProjectile
{
    public override string Texture => BramblethornWhipblade.AssetPath;

    private const int DurationTicks = 29;
    private const float MaxWhipReachPx = 290f;
    private const int CurvePoints = 14;

    private static readonly Color IronwoodDark = new(20, 14, 12);
    private static readonly Color EmeraldGlow = new(42, 224, 114);
    private static readonly Color ToxicLime = new(186, 255, 112);

    private readonly Vector2[] _curve = new Vector2[CurvePoints];
    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private bool _snapped;

    private int ItemType => (int)Projectile.ai[0];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 800;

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
        Projectile.timeLeft = DurationTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.15f && t <= 0.78f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        for (int i = 1; i < CurvePoints; i++)
        {
            float contact = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _curve[i - 1], _curve[i], 36f, ref contact))
                return true;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.45f;
        modifiers.Knockback *= 1.3f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        ToxynSystem.ApplyToxyn(target, owner, stacks: 2, durationTicks: 6 * 60, weaponPotency: 1.15f, sourceClass: DamageClass.Melee);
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

        if (_age == 0)
        {
            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
            _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item152 with { Pitch = 0.05f, Volume = 0.90f }, owner.MountedCenter);
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float lashEnv = MathF.Sin(MathF.Pow(t, 0.78f) * MathHelper.Pi);
        float curLen = MaxWhipReachPx * lashEnv;

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);

        Vector2 fwd = _aimAngle.ToRotationVector2();
        Vector2 perp = new Vector2(-fwd.Y, fwd.X) * _facing;
        Vector2 root = owner.MountedCenter + fwd * 12f;

        for (int i = 0; i < CurvePoints; i++)
        {
            float u = i / (float)(CurvePoints - 1);
            float wave = MathF.Sin(u * MathHelper.TwoPi - t * 11.5f) * 34f * MathF.Sin(u * MathHelper.Pi) * (1f - t * 0.45f);
            _curve[i] = root + fwd * (curLen * u) + perp * wave;
        }

        Projectile.Center = _curve[CurvePoints - 1];
        Projectile.rotation = _aimAngle;

        if (!_snapped && _age == 12)
        {
            _snapped = true;
            Vector2 tipWorld = _curve[CurvePoints - 1];

            if (Projectile.owner == Main.myPlayer)
            {
                int needleDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.58f));
                for (int k = -2; k <= 2; k++)
                {
                    float ang = _aimAngle + k * 0.145f;
                    // extraUpdates = 1 => 10.8f * 2 = 21.6 px/tick (+30% скорости относительно старых 16.5!)
                    float halfStepSpeed = 10.8f - MathF.Abs(k) * 0.45f;
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        tipWorld,
                        ang.ToRotationVector2() * halfStepSpeed,
                        ModContent.ProjectileType<BramblethornSporeNeedle>(),
                        needleDmg,
                        2.5f,
                        Projectile.owner
                    );
                }
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item153 with { Pitch = 0.25f, Volume = 0.88f }, tipWorld);
                EffectDrawing.SpawnParallaxNeedleWave(tipWorld, 18, 9f, 32f, EmeraldGlow, ToxicLime, 0.89f, 8, 16, 1.22f,
                    coneAngle: _aimAngle, coneSpread: 1.15f);
                ParticleSystem.SpawnBurst(EffectDrawing.BramblethornLeafShardParticle, tipWorld, 12, 3.5f, 13f, 0.70f, 1.35f);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);

        EffectDrawing.DrawBrambleVineWhipCurve(
            Main.spriteBatch,
            _curve,
            maxWidthPx: 20f * (0.45f + 0.55f * env),
            time: Main.GlobalTimeWrappedHourly,
            opacity: Math.Max(0.25f, env)
        );

        if (_snapped)
        {
            float snapT = MathHelper.Clamp((_age - 12) / (float)(DurationTicks - 12), 0f, 1f);
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: _curve[CurvePoints - 1] - Main.screenPosition,
                forwardRotation: _aimAngle,
                progress: snapT,
                maxLengthPx: 195f,
                maxThicknessPx: 16f,
                darkColor: IronwoodDark,
                glowColor: EmeraldGlow,
                coreColor: ToxicLime,
                opacity: 1f - snapT * snapT,
                crossRatio: 0.58f
            );
        }

        return false;
    }
}

/// <summary>
/// ПКМ Bramblethorn Whipblade (КД 3 сек):
/// Превращает меч в длинный сегментированный хлыст и хлещет строго по направлению курсора
/// на дистанцию до 600px, выпуская скоростные (+30%) шипы-иглы и настакивая TOXYN!
/// </summary>
public sealed class BramblethornLongWhipHoldout : ModProjectile
{
    public override string Texture => BramblethornWhipblade.AssetPath;

    private const int DurationTicks = 28;
    private const int MidSprayTick = 8;
    private const int CrackTick = 12;
    private const int CurvePoints = 24;

    private static readonly Color IronwoodDark = new(20, 14, 12);
    private static readonly Color EmeraldGlow = new(42, 224, 114);
    private static readonly Color ToxicLime = new(186, 255, 112);
    private static readonly Color SporeCore = new(242, 255, 214);

    private readonly Vector2[] _curve = new Vector2[CurvePoints];
    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _maxReachPx = 600f;
    private bool _midSprayed;
    private bool _cracked;

    private int ItemType => (int)Projectile.ai[0];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1300;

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
        Projectile.timeLeft = DurationTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.14f && t <= 0.78f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        for (int i = 1; i < CurvePoints; i++)
        {
            float contact = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _curve[i - 1], _curve[i], 42f, ref contact))
                return true;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.55f;
        modifiers.Knockback *= 1.35f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        ToxynSystem.ApplyToxyn(target, owner, stacks: 2, durationTicks: 6 * 60, weaponPotency: 1.25f, sourceClass: DamageClass.Melee);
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

        if (_age == 0)
        {
            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
            _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            _maxReachPx = Math.Clamp(Projectile.ai[1] > 10f ? Projectile.ai[1] : 600f, 240f, 600f);

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item152 with { Pitch = -0.10f, Volume = 0.95f }, owner.MountedCenter);
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float lashEnv = MathF.Sin(MathF.Pow(t, 0.72f) * MathHelper.Pi);
        float curLen = _maxReachPx * lashEnv;

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);

        Vector2 fwd = _aimAngle.ToRotationVector2();
        Vector2 perp = new Vector2(-fwd.Y, fwd.X) * _facing;
        Vector2 root = owner.MountedCenter + fwd * 12f;

        for (int i = 0; i < CurvePoints; i++)
        {
            float u = i / (float)(CurvePoints - 1);
            float wave = MathF.Sin(u * MathHelper.TwoPi * 1.35f - t * 13.5f) * 44f * MathF.Sin(u * MathHelper.Pi) * (1f - t * 0.50f);
            _curve[i] = root + fwd * (curLen * u) + perp * wave;
        }

        Vector2 tipWorld = _curve[CurvePoints - 1];
        Projectile.Center = tipWorld;
        Projectile.rotation = _aimAngle;

        if (!Main.dedServ && _age % 2 == 0)
        {
            Lighting.AddLight(tipWorld, new Vector3(0.28f, 0.96f, 0.50f));
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.BramblethornSporeNeedleParticle : EffectDrawing.BramblethornLeafShardParticle,
                tipWorld,
                fwd * 4.5f + Main.rand.NextVector2Circular(3f, 3f),
                scaleMult: Main.rand.NextFloat(0.70f, 1.20f),
                lifetimeOverride: 14
            );
        }

        // Промежуточный срыв 2 игл с середины разматывающегося хлыста
        if (!_midSprayed && _age == MidSprayTick)
        {
            _midSprayed = true;
            if (Projectile.owner == Main.myPlayer)
            {
                int needleDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.62f));
                Vector2 midPt = _curve[CurvePoints / 2];
                for (int s = -1; s <= 1; s += 2)
                {
                    float ang = _aimAngle + s * 0.22f;
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        midPt,
                        ang.ToRotationVector2() * 11.2f, // 22.4 px/tick (+30% скорости!)
                        ModContent.ProjectileType<BramblethornSporeNeedle>(),
                        needleDmg,
                        2.5f,
                        Projectile.owner
                    );
                }
            }
        }

        // Главный щелчок на пике до 600px: веер из 5 скоростных шипов-игл!
        if (!_cracked && _age == CrackTick)
        {
            _cracked = true;
            if (Projectile.owner == Main.myPlayer)
            {
                int needleDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.68f));
                for (int k = -2; k <= 2; k++)
                {
                    float ang = _aimAngle + k * 0.135f;
                    float halfStepSpeed = 11.4f - MathF.Abs(k) * 0.45f; // ~22.8 px/tick
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        tipWorld,
                        ang.ToRotationVector2() * halfStepSpeed,
                        ModContent.ProjectileType<BramblethornSporeNeedle>(),
                        needleDmg,
                        3.0f,
                        Projectile.owner
                    );
                }
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item153 with { Pitch = 0.18f, Volume = 0.95f }, tipWorld);
                EffectDrawing.SpawnParallaxNeedleWave(tipWorld, 24, 10f, 38f, EmeraldGlow, ToxicLime, 0.89f, 9, 18, 1.35f,
                    coneAngle: _aimAngle, coneSpread: 1.15f);
                ParticleSystem.SpawnBurst(EffectDrawing.BramblethornLeafShardParticle, tipWorld, 16, 4f, 15f, 0.75f, 1.45f);

                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        tipWorld, fwd, 4.2f, 8f, 9, 850f
                    ));
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);

        EffectDrawing.DrawBrambleVineWhipCurve(
            Main.spriteBatch,
            _curve,
            maxWidthPx: 24f * (0.45f + 0.55f * env),
            time: Main.GlobalTimeWrappedHourly,
            opacity: Math.Max(0.25f, env)
        );

        Vector2 tipWorld = _curve[CurvePoints - 1];
        EffectDrawing.DrawLiquidElementArc(
            Main.spriteBatch,
            worldCenter: tipWorld,
            rotation: _aimAngle,
            lengthPx: 145f * env,
            widthPx: 42f * env,
            opacity: 0.88f * env,
            seed: Projectile.identity * 5.1f,
            darkColor: IronwoodDark,
            midColor: EmeraldGlow,
            coreColor: ToxicLime,
            flowSpeed: 8.5f,
            turbulence: 1.15f,
            heat: 0.50f
        );

        if (_cracked)
        {
            float crackT = MathHelper.Clamp((_age - CrackTick) / (float)(DurationTicks - CrackTick), 0f, 1f);
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: tipWorld - Main.screenPosition,
                forwardRotation: _aimAngle,
                progress: crackT,
                maxLengthPx: 255f,
                maxThicknessPx: 20f,
                darkColor: IronwoodDark,
                glowColor: EmeraldGlow,
                coreColor: SporeCore,
                opacity: 1f - crackT * crackT,
                crossRatio: 0.62f
            );
        }

        return false;
    }
}
