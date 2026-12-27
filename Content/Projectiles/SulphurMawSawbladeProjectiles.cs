#nullable enable
using System;
using helluvia01.Content.Buffs;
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
/// Кипящий сгусток / капля серной кислоты, разбрасываемая при ЛКМ-ударах Sulphur Maw Sawblade
/// (рендерится отдельным шейдером ToxicAcidGlob.fx uMode = 0, вешает TOXYN + Venom!).
/// ai[0]: 0f = тяжёлый сгусток кислоты с гравитацией; 1f = быстрая брызга-капля; 2f = крупный сгусток (360°).
/// </summary>
public sealed class SulphurMawAcidShard : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 10;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private static readonly Color AcidDark = new(14, 24, 8);
    private static readonly Color AcidLime = new(148, 248, 42);
    private static readonly Color VenomCore = new(244, 255, 206);

    private int Kind => (int)Projectile.ai[0];
    private float _seed;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 520;

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 2;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.timeLeft = 56;
    }

    public override void AI()
    {
        if (_seed == 0f)
            _seed = Projectile.identity * 7.3f + Kind * 3.1f;

        if (Kind == 0)
            Projectile.velocity.Y = MathF.Min(18f, Projectile.velocity.Y + 0.34f);
        else if (Kind == 1)
            Projectile.velocity.Y = MathF.Min(16f, Projectile.velocity.Y + 0.24f);
        else
            Projectile.velocity *= 0.985f;

        if (Projectile.velocity.LengthSquared() > 0.20f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ && Projectile.timeLeft % 3 == 0)
        {
            ParticleSystem.Spawn(
                Kind == 1 ? EffectDrawing.SulphurSawSparkParticle : EffectDrawing.SulphurAcidOrbParticle,
                Projectile.Center,
                -Projectile.velocity * 0.22f + Main.rand.NextVector2Circular(2.0f, 2.0f),
                scaleMult: Kind == 2 ? 0.82f : 0.65f,
                lifetimeOverride: 13
            );
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        ToxynSystem.ApplyToxyn(target, owner, stacks: 1, durationTicks: 6 * 60, weaponPotency: 1.35f, sourceClass: DamageClass.Melee);
        target.AddBuff(BuffID.Venom, 4 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<SulphurMawSawblade>());
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item85 with { Pitch = 0.35f, Volume = 0.28f }, Projectile.Center);
            ParticleSystem.SpawnBurst(EffectDrawing.SulphurAcidOrbParticle, Projectile.Center, 6, 2.5f, 10f, 0.60f, 1.15f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = MathHelper.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        float speed = Projectile.velocity.Length();
        float stretch = Math.Clamp(1.0f + speed * 0.045f, 1.0f, 1.85f);
        float baseSize = Kind == 2 ? 38f : (Kind == 0 ? 32f : 24f);

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: Projectile.Center,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: baseSize * 0.48f,
                darkOutlineColor: AcidDark,
                primaryGlowColor: AcidLime,
                coreGlowColor: VenomCore,
                opacity: 0.85f * fade,
                darkAlpha: 0.64f
            );
        }

        // Кипящий сгусток кислоты через выделенный шейдер ToxicAcidGlob.fx!
        EffectDrawing.DrawToxicAcidGlob(
            Main.spriteBatch,
            worldCenter: Projectile.Center,
            rotation: Projectile.rotation,
            lengthPx: baseSize * stretch,
            widthPx: baseSize * (0.84f / MathF.Sqrt(stretch)),
            opacity: fade,
            seed: _seed,
            darkColor: AcidDark,
            acidColor: AcidLime,
            coreColor: VenomCore,
            intensity: 0.95f
        );

        return false;
    }
}

/// <summary>
/// ПКМ-снаряд Sulphur Maw Sawblade:
/// Качественный зубчатый серповидный полумесяц кипящей серной кислоты (ToxicAcidGlob.fx uMode = 1 + CrimsonShadowRibbon.fx),
/// пробивающий врагов, разбрызгивающий капли кислоты и детонирующий цели под TOXYN!
/// </summary>
public sealed class SulphurMawDetonationWave : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int LifeTicks = 34;
    private static readonly Color AcidDark = new(14, 24, 8);
    private static readonly Color AcidLime = new(148, 248, 42);
    private static readonly Color VenomCore = new(244, 255, 206);

    private int _age;
    private float _seed;
    private float ChargeRatio => Math.Clamp(Projectile.ai[0], 0.25f, 1.0f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 950;

    public override void SetDefaults()
    {
        Projectile.width = 84;
        Projectile.height = 84;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
        Projectile.timeLeft = LifeTicks;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 perp = (Projectile.rotation + MathHelper.PiOver2).ToRotationVector2();
        float halfSpan = MathHelper.Lerp(88f, 152f, ChargeRatio);
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            Projectile.Center - perp * halfSpan,
            Projectile.Center + perp * halfSpan,
            64f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float chargeBoost = MathHelper.Lerp(1.30f, 2.65f, ChargeRatio);
        bool hasToxyn = target.HasBuff(ModContent.BuffType<ToxynDebuff>());
        modifiers.SourceDamage *= chargeBoost * (hasToxyn ? 1.65f : 1.0f);
        modifiers.ArmorPenetration += 16;
        if (hasToxyn)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        ToxynSystem.ApplyToxyn(target, owner, stacks: 3, durationTicks: 7 * 60, weaponPotency: 1.65f, sourceClass: DamageClass.Melee);
        target.AddBuff(BuffID.Venom, 6 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<SulphurMawSawblade>());

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 16, 10f, 34f, AcidLime, VenomCore, 0.89f, 8, 16, 1.28f);
            ParticleSystem.SpawnBurst(EffectDrawing.SulphurAcidOrbParticle, target.Center, 10, 4f, 14f, 0.75f, 1.40f);
        }
    }

    public override void AI()
    {
        if (_age == 0)
            _seed = Projectile.identity * 9.7f + 1.3f;

        _age++;
        Projectile.velocity *= 0.972f;
        if (Projectile.velocity.LengthSquared() > 0.25f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.58f, 1.22f, 0.24f));
            Vector2 perp = (Projectile.rotation + MathHelper.PiOver2).ToRotationVector2();
            float halfSpan = MathHelper.Lerp(74f, 134f, ChargeRatio);
            for (int k = 0; k < 2; k++)
            {
                ParticleSystem.Spawn(
                    k == 0 ? EffectDrawing.SulphurAcidOrbParticle : EffectDrawing.SulphurSawSparkParticle,
                    Projectile.Center + perp * Main.rand.NextFloat(-halfSpan, halfSpan),
                    -Projectile.velocity * 0.24f + Main.rand.NextVector2Circular(3.2f, 3.2f),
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
        float fadeOut = MathHelper.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        float alpha = fadeIn * fadeOut;
        float diam = MathHelper.Lerp(210f, 330f, ChargeRatio);
        Vector2 fwd = Projectile.rotation.ToRotationVector2();
        Vector2 arcPivot = Projectile.Center - fwd * (diam * 0.34f);

        // 1. Внешний острый серповидный контур CrimsonShadowRibbon.fx
        for (int s = -1; s <= 1; s += 2)
        {
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch,
                pivotWorld: arcPivot,
                radiusPx: diam * 0.54f,
                currentAngle: Projectile.rotation,
                swingDirection: s,
                arcLengthRadians: 1.18f,
                ellipseRotation: 0f,
                scaleY: 1.0f,
                opacity: 0.90f * alpha,
                innerStrength: 0.34f,
                seed: _seed + s * 4.3f,
                voidColor: AcidDark,
                crimsonColor: AcidLime,
                coreColor: VenomCore
            );
        }

        // 2. Зубчатый кипящий кислотный полумесяц ToxicAcidGlob.fx (uMode = 1)!
        EffectDrawing.DrawToxicAcidCrescent(
            Main.spriteBatch,
            worldCenter: Projectile.Center,
            rotation: Projectile.rotation,
            diameterPx: diam,
            opacity: alpha,
            seed: _seed,
            darkColor: AcidDark,
            acidColor: AcidLime,
            coreColor: VenomCore,
            intensity: 1.05f
        );

        // 3. Острый кислотный блик на ведущей вершине полумесяца
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: (Projectile.Center + fwd * (diam * 0.22f)) - Main.screenPosition,
            forwardRotation: Projectile.rotation,
            progress: 0.20f + 0.12f * (1f - alpha),
            maxLengthPx: diam * 0.62f,
            maxThicknessPx: 14f,
            darkColor: AcidDark,
            glowColor: AcidLime,
            coreColor: VenomCore,
            opacity: 0.90f * alpha,
            crossRatio: 0.55f
        );

        return false;
    }
}

/// <summary>
/// ЛКМ Sulphur Maw Sawblade — чистая 2D-плоскость (2.5D-сплющивание убрано!):
/// 0: Мощный 2-хит пропил + залп сгустков кислоты;
/// 1: Восходящий серный апперкот + сноп кипящих капель;
/// 2: Полный 360° прокрут пилы + круговой разброс сгустков кислоты!
/// </summary>
public sealed class SulphurMawComboHoldout : ModProjectile
{
    public override string Texture => SulphurMawSawblade.AssetPath;

    private static readonly Color AcidDark = new(14, 24, 8);
    private static readonly Color AcidLime = new(148, 248, 42);
    private static readonly Color VenomCore = new(244, 255, 206);

    private int ComboStep => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(12, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _startAngle;
    private float _bladeAngle;
    private int _swingDir = 1;

    private const float SawScale = 0.64f;
    private float SawLength => 245f * SawScale;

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
        Projectile.localNPCHitCooldown = 8;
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
        float reach = SawLength * 1.44f;

        if (ComboStep == 2)
        {
            Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, owner.MountedCenter) <= reach * reach;
        }

        Vector2 dir = _bladeAngle.ToRotationVector2();
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            owner.MountedCenter - dir * 14f,
            owner.MountedCenter + dir * reach,
            72f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 0.82f,
            1 => 1.24f,
            _ => 0.92f
        };
        modifiers.ArmorPenetration += 10;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        ToxynSystem.ApplyToxyn(target, owner, stacks: 1, durationTicks: 6 * 60, weaponPotency: 1.45f, sourceClass: DamageClass.Melee);
        target.AddBuff(BuffID.Venom, 5 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item22 with { Pitch = 0.25f, Volume = 0.42f }, target.Center);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 10, 8f, 26f, AcidLime, VenomCore, 0.89f, 6, 13, 1.05f);
            ParticleSystem.SpawnBurst(EffectDrawing.SulphurSawSparkParticle, target.Center, 6, 4f, 13f, 0.65f, 1.20f);
        }
    }

    private void SpawnAcidSpray(Player owner, int count, float spreadRad, float minSpd, float maxSpd, float kind)
    {
        if (Projectile.owner != Main.myPlayer)
            return;

        int shardType = ModContent.ProjectileType<SulphurMawAcidShard>();
        int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.46f));
        Vector2 bladeDir = _bladeAngle.ToRotationVector2();
        Vector2 origin = owner.MountedCenter + bladeDir * (SawLength * 0.86f);

        for (int i = 0; i < count; i++)
        {
            float ang = _bladeAngle + Main.rand.NextFloat(-spreadRad, spreadRad);
            float spd = Main.rand.NextFloat(minSpd, maxSpd);
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                origin + Main.rand.NextVector2Circular(14f, 14f),
                ang.ToRotationVector2() * spd + new Vector2(0f, -1.8f),
                shardType,
                dmg,
                2.0f,
                Projectile.owner,
                ai0: kind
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
            Projectile.localNPCHitCooldown = ComboStep == 1 ? -1 : Math.Max(6, DurationTicks / 2);

            if (ComboStep == 0)
            {
                _swingDir = _facing;
                _startAngle = _aimAngle - 2.25f * _facing;
            }
            else if (ComboStep == 1)
            {
                _swingDir = -_facing;
                _startAngle = _aimAngle + 2.15f * _facing;
            }
            else
            {
                _swingDir = _facing;
                _startAngle = _aimAngle - 1.20f * _facing;
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item23 with { Pitch = -0.15f + ComboStep * 0.14f, Volume = 0.84f }, owner.MountedCenter);
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float ease = MathHelper.SmoothStep(0f, 1f, t);

        float span = ComboStep switch
        {
            0 => 4.50f,
            1 => 4.20f,
            _ => MathHelper.TwoPi * 1.15f
        };
        _bladeAngle = _startAngle + _swingDir * span * ease;

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        Projectile.Center = owner.MountedCenter;
        Projectile.rotation = _bladeAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.16f * _facing);

        // При КАЖДОМ ЛКМ-ударе пила разбрасывает кипящие сгустки и капли кислоты вдоль дуги!
        if (_age == 5 || _age == 10 || (ComboStep == 2 && _age == 15))
        {
            float kind = ComboStep == 2 ? 2f : (_age == 5 ? 0f : 1f);
            SpawnAcidSpray(owner, ComboStep == 2 ? 2 : 2, spreadRad: 0.36f, minSpd: 11.5f, maxSpd: 19.5f, kind: kind);
        }

        if (!Main.dedServ && _age % 2 == 0)
        {
            Vector2 tip = owner.MountedCenter + _bladeAngle.ToRotationVector2() * (SawLength * 1.20f);
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.SulphurAcidOrbParticle : EffectDrawing.SulphurSawSparkParticle,
                tip,
                Main.rand.NextVector2Circular(5f, 5f),
                scaleMult: Main.rand.NextFloat(0.68f, 1.24f),
                lifetimeOverride: 14
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(SulphurMawSawblade.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float swept = Math.Clamp(MathF.Abs(_bladeAngle - _startAngle), 0.35f, ComboStep == 2 ? 5.65f : 3.90f);
        Vector2 pivot = owner.MountedCenter;
        float radius = SawLength * 1.38f;

        // Чистая 2D-плоскость (scaleY = 1.0f — никакого 2.5D-сплющивания!)
        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch,
            pivotWorld: pivot,
            radiusPx: radius,
            currentAngle: _bladeAngle,
            swingDirection: _swingDir,
            arcLengthRadians: swept,
            ellipseRotation: 0f,
            scaleY: 1.0f,
            opacity: env,
            innerStrength: 0.42f,
            seed: Projectile.identity * 4.1f + ComboStep * 7.3f,
            voidColor: AcidDark,
            crimsonColor: AcidLime,
            coreColor: VenomCore
        );

        bool flip = _swingDir < 0;
        Vector2 origin = new(66f, flip ? (tex.Height - 190f) : 190f);
        const float tipAngle = -0.7875f;
        float drawRot = _bladeAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 sawJitter = Main.rand.NextVector2Circular(2.0f, 2.0f);
        Vector2 screenPos = pivot + sawJitter - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, SawScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(AcidLime, 1.75f), drawRot, origin, SawScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(VenomCore, 0.78f * env), drawRot, origin, SawScale, fx);

        return false;
    }
}

/// <summary>
/// ПКМ Sulphur Maw Sawblade (удержание до 2.6с, дальность 296px, КД 6с):
/// Форсаж цепи — непрерывно перемалывает врагов перед собой, брызжет кислотой
/// и при отпускании запускает качественный зубчатый кислотный полумесяц SulphurMawDetonationWave!
/// </summary>
public sealed class SulphurMawOverdriveHoldout : ModProjectile
{
    public override string Texture => SulphurMawSawblade.AssetPath;

    private const int MaxHoldTicks = 156; // 2.6 секунды (чуть длиннее!)
    private const float GrindReachPx = 296f; // Чуть длиннее зона пропила!

    private static readonly Color AcidDark = new(14, 24, 8);
    private static readonly Color AcidLime = new(148, 248, 42);
    private static readonly Color VenomCore = new(244, 255, 206);

    private int ItemType => (int)Projectile.ai[0];
    private int _holdTicks;
    private int _facing = 1;
    private float _aimAngle;
    private bool _waveFired;

    private const float SawScale = 0.68f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 950;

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
        Projectile.localNPCHitCooldown = 5;
        Projectile.timeLeft = 10;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 dir = _aimAngle.ToRotationVector2();
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            owner.MountedCenter,
            owner.MountedCenter + dir * GrindReachPx,
            76f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 0.64f;
        modifiers.ArmorPenetration += 12;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        ToxynSystem.ApplyToxyn(target, owner, stacks: 1, durationTicks: 7 * 60, weaponPotency: 1.50f, sourceClass: DamageClass.Melee);
        target.AddBuff(BuffID.Venom, 5 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            ParticleSystem.SpawnBurst(EffectDrawing.SulphurSawSparkParticle, target.Center, 5, 4f, 15f, 0.65f, 1.25f);
            ParticleSystem.SpawnBurst(EffectDrawing.SulphurAcidOrbParticle, target.Center, 3, 2.5f, 9f, 0.60f, 1.10f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        FireOverdriveWave();
    }

    private void FireOverdriveWave()
    {
        if (_waveFired || _holdTicks < 8)
            return;

        _waveFired = true;
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
            return;

        float ratio = Math.Clamp(_holdTicks / (float)MaxHoldTicks, 0.25f, 1f);
        Vector2 dir = _aimAngle.ToRotationVector2();

        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter + dir * 72f,
                dir * 23.5f,
                ModContent.ProjectileType<SulphurMawDetonationWave>(),
                Projectile.damage,
                Projectile.knockBack * 1.4f,
                Projectile.owner,
                ai0: ratio
            );
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.25f, Volume = 0.80f }, owner.MountedCenter + dir * 60f);
            EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + dir * 60f, 22, 11f, 40f, AcidLime, VenomCore, 0.89f, 8, 16, 1.36f, coneAngle: _aimAngle, coneSpread: 1.1f);
            if (Projectile.owner == Main.myPlayer)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    owner.MountedCenter, dir, 4.5f, 8f, 9, 850f
                ));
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

        bool holdingRmb = Projectile.owner == Main.myPlayer
            ? Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface
            : owner.channel;

        if ((!holdingRmb && _holdTicks >= 12) || _holdTicks >= MaxHoldTicks)
        {
            Projectile.Kill();
            return;
        }

        if (Projectile.owner == Main.myPlayer)
        {
            Vector2 toCursor = Main.MouseWorld - owner.MountedCenter;
            _aimAngle = toCursor.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
        }
        else if (_holdTicks == 0)
        {
            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
        }

        _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
        _holdTicks++;
        Projectile.timeLeft = 6;
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        Vector2 dir = _aimAngle.ToRotationVector2();
        Projectile.Center = owner.MountedCenter + dir * 24f;
        Projectile.rotation = _aimAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _aimAngle - MathHelper.PiOver2 - 0.14f * _facing);

        // Каждые 14 тиков из работающей пилы вылетает капля кислоты вперёд
        if (_holdTicks % 14 == 0 && Projectile.owner == Main.myPlayer)
        {
            float ang = _aimAngle + Main.rand.NextFloat(-0.22f, 0.22f);
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter + dir * 135f,
                ang.ToRotationVector2() * 17f,
                ModContent.ProjectileType<SulphurMawAcidShard>(),
                Math.Max(1, (int)MathF.Round(Projectile.damage * 0.42f)),
                1.5f,
                Projectile.owner,
                ai0: 1f
            );
        }

        if (!Main.dedServ)
        {
            float ratio = _holdTicks / (float)MaxHoldTicks;
            Lighting.AddLight(Projectile.Center + dir * 112f, new Vector3(0.58f, 1.20f, 0.24f));
            if (_holdTicks == 1 || _holdTicks % 10 == 0)
                SoundEngine.PlaySound(SoundID.Item22 with { Pitch = -0.10f + 0.55f * ratio, Volume = 0.62f }, Projectile.Center);

            Vector2 tip = owner.MountedCenter + dir * Main.rand.NextFloat(86f, GrindReachPx);
            ParticleSystem.Spawn(
                _holdTicks % 2 == 0 ? EffectDrawing.SulphurSawSparkParticle : EffectDrawing.SulphurAcidOrbParticle,
                tip + Main.rand.NextVector2Circular(18f, 18f),
                (-dir).RotatedByRandom(0.55f) * Main.rand.NextFloat(6f, 15f),
                scaleMult: Main.rand.NextFloat(0.70f, 1.30f),
                lifetimeOverride: 13
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _holdTicks == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(SulphurMawSawblade.GlowAssetPath).Value;

        float ratio = Math.Clamp(_holdTicks / (float)MaxHoldTicks, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 dir = _aimAngle.ToRotationVector2();

        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
            owner.MountedCenter + dir * 48f,
            radiusPx: 36f + 24f * ratio,
            spinZ: time * (5.0f + 5.0f * ratio),
            pitchX: 0f,
            yawY: 1.18f,
            rollAfterZ: _aimAngle,
            tint: AcidLime * (0.80f + 0.20f * ratio),
            additive: true
        );

        EffectDrawing.DrawLiquidElementArc(
            Main.spriteBatch,
            worldCenter: owner.MountedCenter + dir * (GrindReachPx * 0.56f),
            rotation: _aimAngle,
            lengthPx: GrindReachPx * 0.96f,
            widthPx: 58f + 28f * ratio,
            opacity: 0.90f,
            seed: Projectile.identity * 4.7f,
            darkColor: AcidDark,
            midColor: AcidLime,
            coreColor: VenomCore,
            flowSpeed: 13.5f + 4f * ratio,
            turbulence: 1.35f,
            heat: 0.58f + 0.34f * ratio
        );

        bool flip = _facing < 0;
        Vector2 origin = new(66f, flip ? (tex.Height - 190f) : 190f);
        const float tipAngle = -0.7875f;
        float drawRot = _aimAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 jitter = Main.rand.NextVector2Circular(2.6f + 2.2f * ratio, 2.6f + 2.2f * ratio);
        Vector2 screenPos = Projectile.Center - Main.screenPosition + jitter;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, SawScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(AcidLime, 1.75f + 0.85f * ratio), drawRot, origin, SawScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(VenomCore, 0.60f + 0.65f * ratio), drawRot, origin, SawScale, fx);

        if (Projectile.owner == Main.myPlayer)
        {
            EffectDrawing.DrawMeleeChargeBar(
                Main.spriteBatch,
                owner.Bottom + new Vector2(0f, 18f),
                ratio,
                widthPx: 60f,
                darkColor: AcidDark,
                fillColor: AcidLime,
                coreColor: VenomCore
            );
        }

        return false;
    }
}
