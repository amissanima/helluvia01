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
/// 4-шаговое ЛКМ комбо Gelatinous Twinfangs (единые гладкие шейдерные шлейфы DrawCrimsonShadowSweep!):
/// 0: Ebonian фиолетовый срез (-8 защиты на 4с);
/// 1: Crimulan алый встречный срез (+55% взрыв очищенного геля по Ebonian Gel);
/// 2: Одновременный перекрёстный X-разрез обоими клыками (~225px, 2 хита);
/// 3: 360° разворот, выпускающий 2 сходящихся к курсору гелевых клыка (фиолетовый и алый)!
/// </summary>
public sealed class GelatinousTwinfangsComboHoldout : ModProjectile
{
    public override string Texture => GelatinousTwinfangs.AssetPath;

    private static readonly Color GelDark = new(18, 6, 30);
    private static readonly Color EbonianViolet = new(168, 52, 255);
    private static readonly Color CrimulanRed = new(242, 34, 68);
    private static readonly Color PurifiedCyan = new(168, 248, 255);

    private int ComboStep => (int)Projectile.ai[0]; // 0..3
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(9, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _angleA;
    private float _angleB;
    private bool _fangsLaunched;

    private const float FangScale = 0.34f;
    private const float SlashReachPx = 225f;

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
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 18;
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
        if (ComboStep == 3)
        {
            float r = SlashReachPx * 0.96f;
            Vector2 nearest = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearest, owner.MountedCenter) <= r * r;
        }

        Vector2 dir = _aimAngle.ToRotationVector2();
        Vector2 areaCenter = owner.MountedCenter + dir * (SlashReachPx * 0.44f);
        float rad = SlashReachPx * (ComboStep == 2 ? 0.72f : 0.64f);
        Vector2 near = Vector2.Clamp(areaCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, areaCenter) <= rad * rad;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 or 1 => 1.00f,
            2 => 0.72f, // Бьёт дважды за X-разрез => 1.44x!
            _ => 1.15f
        };
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];

        if (target.TryGetGlobalNPC(out GelatinousGelMarkGlobalNPC g))
        {
            if (ComboStep == 0 || ComboStep == 2)
            {
                g.ApplyEbonianGel(4 * 60);
            }
            else if (ComboStep == 1 && g.TryConsumeEbonianForPurifiedBurst())
            {
                // Детонация Ebonian Gel очищенным гелем (+55% доп. урона)!
                if (Projectile.owner == Main.myPlayer)
                {
                    int burstDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.55f));
                    int critChance = (int)owner.GetTotalCritChance(DamageClass.Melee);
                    bool crit = Main.rand.Next(100) < critChance + 15;
                    owner.ApplyDamageToNPC(target, burstDmg, 1.5f, _facing, crit, DamageClass.Melee);
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item85 with { Pitch = 0.45f, Volume = 0.65f }, target.Center);
                    EffectDrawing.SpawnParallaxNeedleWave(target.Center, 14, 9f, 28f, PurifiedCyan, Color.White, 0.89f, 7, 15, 1.15f);
                    ParticleSystem.SpawnBurst(EffectDrawing.GelatinousPurifiedNeedleParticle, target.Center, 8, 4f, 13f, 0.70f, 1.25f);
                }
            }
        }

        if (!Main.dedServ)
        {
            Color col = ComboStep == 0 ? EbonianViolet : (ComboStep == 1 ? CrimulanRed : PurifiedCyan);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 10, 7f, 22f, col, Color.White, 0.89f, 6, 13, 0.98f);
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
            Projectile.localNPCHitCooldown = ComboStep == 2 ? 5 : -1;

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.32f, 1 => 0.46f, 2 => 0.18f, _ => 0.52f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.80f }, owner.MountedCenter);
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

        if (ComboStep == 0)
        {
            _angleA = _aimAngle + MathHelper.Lerp(-1.68f, 1.58f, ease) * _facing;
            _angleB = _aimAngle + 2.35f * _facing;
        }
        else if (ComboStep == 1)
        {
            _angleA = _aimAngle + MathHelper.Lerp(1.68f, -1.58f, ease) * _facing;
            _angleB = _aimAngle - 2.35f * _facing;
        }
        else if (ComboStep == 2)
        {
            // Одновременный перекрёстный X-разрез обоими клыками!
            _angleA = _aimAngle + MathHelper.Lerp(-1.75f, 1.75f, ease) * _facing;
            _angleB = _aimAngle + MathHelper.Lerp(1.75f, -1.75f, ease) * _facing;
        }
        else
        {
            // Финишер 360°: выпускает 2 сходящиеся гелевые капли-клыка к курсору!
            _angleA = _aimAngle + (-1.2f + MathHelper.TwoPi * ease) * _facing;
            _angleB = _angleA + MathHelper.Pi;

            if (!_fangsLaunched && _age == 5)
            {
                _fangsLaunched = true;
                if (Projectile.owner == Main.myPlayer)
                {
                    int fangDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.42f));
                    Vector2 targetWorld = Main.MouseWorld;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector2 launchDir = (_aimAngle + s * 0.56f).ToRotationVector2();
                        Projectile.NewProjectile(
                            Projectile.GetSource_FromThis(),
                            owner.MountedCenter + launchDir * 24f,
                            launchDir * 19.5f,
                            ModContent.ProjectileType<GelatinousConvergingFang>(),
                            fangDmg,
                            2.5f,
                            Projectile.owner,
                            ai0: s,
                            ai1: targetWorld.X,
                            ai2: targetWorld.Y
                        );
                    }
                }
            }
        }

        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _angleA - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, _angleB - MathHelper.PiOver2);

        if (!Main.dedServ && _age % 2 == 0)
        {
            Vector2 ptA = owner.MountedCenter + _angleA.ToRotationVector2() * (SlashReachPx * 0.85f);
            ParticleSystem.Spawn(
                ComboStep == 1 ? EffectDrawing.GelatinousCrimulanOrbParticle : EffectDrawing.GelatinousEbonianOrbParticle,
                ptA,
                Main.rand.NextVector2Circular(3.5f, 3.5f),
                scaleMult: Main.rand.NextFloat(0.60f, 1.05f),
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
        Texture2D glowTex = EffectDrawing.Texture(GelatinousTwinfangs.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        Vector2 pivot = owner.MountedCenter;

        if (ComboStep == 0)
        {
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot, SlashReachPx * 0.92f, _angleA, _facing, 2.85f,
                _aimAngle + 0.42f * _facing, 0.56f, env, 0.25f, Projectile.identity * 3.1f,
                GelDark, EbonianViolet, PurifiedCyan
            );
            DrawHandFang(tex, glowTex, pivot, _angleA, _facing, lightColor, EbonianViolet, env);
        }
        else if (ComboStep == 1)
        {
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot, SlashReachPx * 0.92f, _angleA, -_facing, 2.85f,
                _aimAngle - 0.42f * _facing, 0.56f, env, 0.25f, Projectile.identity * 4.7f,
                GelDark, CrimulanRed, PurifiedCyan
            );
            DrawHandFang(tex, glowTex, pivot, _angleA, -_facing, lightColor, CrimulanRed, env);
        }
        else if (ComboStep == 2)
        {
            // Двойной перекрёстный X-разрез: Ebonian + Crimulan одновременно!
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot, SlashReachPx, _angleA, _facing, 2.95f,
                _aimAngle + 0.62f * _facing, 0.52f, env, 0.30f, Projectile.identity * 5.3f,
                GelDark, EbonianViolet, PurifiedCyan
            );
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot, SlashReachPx * 0.96f, _angleB, -_facing, 2.95f,
                _aimAngle - 0.62f * _facing, 0.52f, env, 0.30f, Projectile.identity * 7.9f,
                GelDark, CrimulanRed, PurifiedCyan
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: (pivot + _aimAngle.ToRotationVector2() * (SlashReachPx * 0.64f)) - Main.screenPosition,
                forwardRotation: _aimAngle + 0.62f,
                progress: t,
                maxLengthPx: 230f,
                maxThicknessPx: 16f,
                darkColor: GelDark,
                glowColor: PurifiedCyan,
                coreColor: Color.White,
                opacity: env,
                crossRatio: 0.92f
            );

            DrawHandFang(tex, glowTex, pivot, _angleA, _facing, lightColor, EbonianViolet, env);
            DrawHandFang(tex, glowTex, pivot, _angleB, -_facing, lightColor, CrimulanRed, env);
        }
        else
        {
            // 360° двухцветный разворот!
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot, SlashReachPx * 0.96f, _angleA, _facing, 4.90f,
                0f, 0.42f, env, 0.35f, Projectile.identity * 6.7f,
                GelDark, EbonianViolet, PurifiedCyan
            );
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot, SlashReachPx * 0.92f, _angleB, _facing, 4.50f,
                0f, 0.42f, env * 0.92f, 0.30f, Projectile.identity * 9.3f,
                GelDark, CrimulanRed, PurifiedCyan
            );

            DrawHandFang(tex, glowTex, pivot, _angleA, _facing, lightColor, EbonianViolet, env);
            DrawHandFang(tex, glowTex, pivot, _angleB, _facing, lightColor, CrimulanRed, env);
        }

        return false;
    }

    private static void DrawHandFang(
        Texture2D tex,
        Texture2D glowTex,
        Vector2 pivotWorld,
        float angle,
        int swingDir,
        Color lightColor,
        Color glowTint,
        float env)
    {
        bool flip = swingDir < 0;
        Vector2 origin = new(71f, flip ? (tex.Height - 185f) : 185f);
        const float tipAngle = -0.7841f;
        float drawRot = angle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = pivotWorld + angle.ToRotationVector2() * 14f - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, FangScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(glowTint, 1.55f), drawRot, origin, FangScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(PurifiedCyan, 0.65f * env), drawRot, origin, FangScale, fx);
    }
}

/// <summary>
/// Дуговой гелевый клык с 4-го шага ЛКМ Gelatinous Twinfangs:
/// Вылетает по дуге вбок (фиолетовый Ebonian или алый Crimulan) и сходится к курсору/ближайшему врагу!
/// </summary>
public sealed class GelatinousConvergingFang : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 10;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;

    private bool IsCrimulan => Projectile.ai[0] > 0f;
    private Vector2 CursorDest => new(Projectile.ai[1], Projectile.ai[2]);

    private static readonly Color GelDark = new(18, 6, 30);
    private static readonly Color EbonianViolet = new(168, 52, 255);
    private static readonly Color CrimulanRed = new(242, 34, 68);
    private static readonly Color PurifiedCyan = new(168, 248, 255);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 500;

    public override void SetDefaults()
    {
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 2;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.timeLeft = 32;
    }

    public override void AI()
    {
        _age++;
        Vector2 goal = CursorDest;
        float bestDistSq = 420f * 420f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.CanBeChasedBy() && npc.type != NPCID.TargetDummy)
                continue;
            float dSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                goal = npc.Center;
            }
        }

        if (_age >= 4)
        {
            Vector2 desired = (goal - Projectile.Center).SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX)) * 22f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.14f);
        }

        if (Projectile.velocity.LengthSquared() > 0.25f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ && _age % 2 == 0)
        {
            ParticleSystem.Spawn(
                IsCrimulan ? EffectDrawing.GelatinousCrimulanOrbParticle : EffectDrawing.GelatinousEbonianOrbParticle,
                Projectile.Center,
                -Projectile.velocity * 0.15f + Main.rand.NextVector2Circular(1.8f, 1.8f),
                scaleMult: 0.65f,
                lifetimeOverride: 11
            );
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<GelatinousTwinfangs>());
        if (!IsCrimulan && target.TryGetGlobalNPC(out GelatinousGelMarkGlobalNPC g))
            g.ApplyEbonianGel(4 * 60);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = MathHelper.Clamp(Projectile.timeLeft / 8f, 0f, 1f);
        Color mainCol = IsCrimulan ? CrimulanRed : EbonianViolet;

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: Projectile.Center,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: 18f,
                darkOutlineColor: GelDark,
                primaryGlowColor: mainCol,
                coreGlowColor: PurifiedCyan,
                opacity: 0.90f * fade,
                darkAlpha: 0.60f
            );
        }

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Vector2 orig = diamond.Size() * 0.5f;

        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Surface(GelDark, 0.94f * fade),
            Projectile.rotation, orig, new Vector2(44f / diamond.Width, 12f / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(mainCol, 0.96f * fade),
            Projectile.rotation, orig, new Vector2(38f / diamond.Width, 8.2f / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(PurifiedCyan, 0.96f * fade),
            Projectile.rotation, orig, new Vector2(28f / diamond.Width, 3.2f / diamond.Height), SpriteEffects.None, 0f);

        return false;
    }
}

/// <summary>
/// ПКМ Gelatinous Twinfangs (2 заряда, 4.5с):
/// Упругий вращающийся клык очищенного геля, рикошетящий до 5 раз (переключая полярность Ebonian <-> Crimulan
/// и усиливая урон на +18% за каждый отскок; против одиночного босса делает короткую упругую петлю обратно в него!).
/// На 5-м попадании взрывается очищенным гелем (1.65x AoE + BurningShockwave)!
/// </summary>
public sealed class GelatinousRicochetFang : ModProjectile
{
    public override string Texture => GelatinousTwinfangs.AssetPath;

    private const int MaxBounces = 5;
    private const int BlastDurationTicks = 18;
    private const float BlastRadiusPx = 175f;
    private const int TrailCap = 12;

    private static readonly Color GelDark = new(18, 6, 30);
    private static readonly Color EbonianViolet = new(168, 52, 255);
    private static readonly Color CrimulanRed = new(242, 34, 68);
    private static readonly Color PurifiedCyan = new(168, 248, 255);

    private static readonly EffectDrawing.BurningShockwaveProfile PurifiedGelWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = Color.White,
            MidColor = PurifiedCyan,
            TrailColor = EbonianViolet,
            StartRadiusPx = 18f,
            MaxRadiusPx = 225f,
            EdgeThicknessPx = 24f,
            TrailLengthPx = 105f,
            EdgeJaggednessPx = 20f,
            NoiseFrequency = 8.6f,
            TrailTurbulence = 0.78f,
            FlowSpeed = 5.2f,
            ExpandEasePower = 2.25f
        };

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int _bouncesDone;
    private bool _isCrimulan;
    private int _homingNpc = -1;
    private int _loopDelayTicks; // Короткая упругая петля при отскоке от одиночного босса
    private bool _detonating;
    private int _blastAge;
    private Vector2 _blastWorld;

    private int ItemType => (int)Projectile.ai[0];
    private float SpinSign => Projectile.ai[1] >= 0f ? 1f : -1f;
    private const float FangScale = 0.34f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 950;

    public override void SetDefaults()
    {
        Projectile.width = 34;
        Projectile.height = 34;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 9;
        Projectile.timeLeft = 140;
    }

    public override bool? CanDamage() => (!_detonating && _loopDelayTicks <= 0) ? null : false;

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_detonating)
            return false;

        // Упругий отскок от стен/пола с небольшим ускорением!
        if (MathF.Abs(Projectile.velocity.X - oldVelocity.X) > 0.01f)
            Projectile.velocity.X = -oldVelocity.X * 1.05f;
        if (MathF.Abs(Projectile.velocity.Y - oldVelocity.Y) > 0.01f)
            Projectile.velocity.Y = -oldVelocity.Y * 1.05f;

        if (Projectile.velocity.LengthSquared() > 28f * 28f)
            Projectile.velocity = Vector2.Normalize(Projectile.velocity) * 28f;

        _isCrimulan = !_isCrimulan;
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item85 with { Pitch = 0.25f, Volume = 0.55f }, Projectile.Center);
            ParticleSystem.SpawnBurst(
                _isCrimulan ? EffectDrawing.GelatinousCrimulanOrbParticle : EffectDrawing.GelatinousEbonianOrbParticle,
                Projectile.Center, 6, 3f, 9f, 0.60f, 1.05f
            );
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // +18% урона за каждый отскок (1.20 -> 1.42 -> 1.67 -> 1.97 -> 2.33!)
        float bounceScale = 1.20f * MathF.Pow(1.18f, _bouncesDone);
        modifiers.SourceDamage *= bounceScale;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (_detonating)
            return;

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (target.TryGetGlobalNPC(out GelatinousGelMarkGlobalNPC g) && !_isCrimulan)
            g.ApplyEbonianGel(4 * 60);

        _bouncesDone++;
        _isCrimulan = !_isCrimulan;
        Projectile.timeLeft = 100;

        if (!Main.dedServ)
        {
            Color col = _isCrimulan ? CrimulanRed : EbonianViolet;
            SoundEngine.PlaySound(SoundID.Item85 with { Pitch = 0.20f + _bouncesDone * 0.12f, Volume = 0.70f }, target.Center);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 12, 8f, 26f, col, PurifiedCyan, 0.89f, 7, 14, 1.05f);
            ParticleSystem.SpawnBurst(
                _isCrimulan ? EffectDrawing.GelatinousCrimulanOrbParticle : EffectDrawing.GelatinousEbonianOrbParticle,
                target.Center, 7, 3.5f, 11f, 0.65f, 1.15f
            );
        }

        if (_bouncesDone >= MaxBounces)
        {
            TriggerPurifiedDetonation(target.Center);
            return;
        }

        // Ищем другого врага; если босс один — упруго отскакиваем по дуге и возвращаемся в него же!
        int nextNpc = FindRicochetTarget(target.Center, excludeNpc: target.whoAmI);
        if (nextNpc >= 0)
        {
            _homingNpc = nextNpc;
            _loopDelayTicks = 0;
            Vector2 dir = (Main.npc[nextNpc].Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
            Projectile.velocity = dir * 24.5f;
        }
        else if (target.active && target.life > 0)
        {
            _homingNpc = target.whoAmI;
            _loopDelayTicks = 10; // Короткий 10-тиковый отскок в сторону перед возвратом в того же босса!
            float bounceAng = (Projectile.velocity.ToRotation() + MathHelper.Pi) + (_isCrimulan ? 0.65f : -0.65f);
            Projectile.velocity = bounceAng.ToRotationVector2() * 19f;
            Projectile.tileCollide = false;
        }
        else
        {
            TriggerPurifiedDetonation(target.Center);
        }
    }

    private void TriggerPurifiedDetonation(Vector2 epicenter)
    {
        _detonating = true;
        _blastAge = 0;
        _blastWorld = epicenter;
        Projectile.velocity = Vector2.Zero;
        Projectile.Center = epicenter;
        Projectile.tileCollide = false;
        Projectile.timeLeft = BlastDurationTicks;

        Player owner = Main.player[Projectile.owner];
        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int blastDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.65f));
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

                bool crit = Main.rand.Next(100) < critChance + 25;
                int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, blastDmg, Projectile.knockBack * 1.3f, hitDir, crit, DamageClass.Melee);
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.25f, Volume = 0.85f }, epicenter);
            EffectDrawing.SpawnParallaxNeedleWave(epicenter, 22, 10f, 38f, PurifiedCyan, Color.White, 0.89f, 9, 18, 1.38f);
            ParticleSystem.SpawnBurst(EffectDrawing.GelatinousEbonianOrbParticle, epicenter, 12, 4f, 15f, 0.75f, 1.45f);
            ParticleSystem.SpawnBurst(EffectDrawing.GelatinousCrimulanOrbParticle, epicenter, 12, 4f, 15f, 0.75f, 1.45f);

            if (Projectile.owner == Main.myPlayer)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    epicenter, Vector2.UnitY, 4.8f, 9f, 9, 850f
                ));
            }
        }
    }

    private static int FindRicochetTarget(Vector2 fromWorld, int excludeNpc)
    {
        int bestIdx = -1;
        float bestDistSq = 540f * 540f;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == excludeNpc)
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
        if (_detonating)
        {
            _blastAge++;
            if (_blastAge >= BlastDurationTicks)
                Projectile.Kill();
            return;
        }

        Projectile.rotation += 0.54f * SpinSign;

        if (_loopDelayTicks > 0)
            _loopDelayTicks--;

        if (_homingNpc >= 0 && _homingNpc < Main.maxNPCs && _loopDelayTicks <= 0)
        {
            NPC target = Main.npc[_homingNpc];
            if (target.active && !target.friendly && !target.dontTakeDamage && target.life > 0)
            {
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 25f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.24f);
            }
            else
            {
                _homingNpc = -1;
            }
        }

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, _isCrimulan ? new Vector3(0.95f, 0.16f, 0.28f) : new Vector3(0.68f, 0.22f, 0.98f));
            if (Main.GameUpdateCount % 2 == 0)
            {
                ParticleSystem.Spawn(
                    _isCrimulan ? EffectDrawing.GelatinousCrimulanOrbParticle : EffectDrawing.GelatinousEbonianOrbParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
                    -Projectile.velocity * 0.15f,
                    scaleMult: Main.rand.NextFloat(0.55f, 1.0f),
                    lifetimeOverride: 12
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        if (_detonating)
        {
            float p = MathHelper.Clamp(_blastAge / (float)BlastDurationTicks, 0f, 1f);
            float fade = 1f - p * p;

            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _blastWorld, p, in PurifiedGelWave, opacity: 1.15f);
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: _blastWorld - Main.screenPosition,
                forwardRotation: Projectile.rotation,
                progress: p,
                maxLengthPx: 260f,
                maxThicknessPx: 20f,
                darkColor: GelDark,
                glowColor: PurifiedCyan,
                coreColor: Color.White,
                opacity: fade,
                crossRatio: 0.78f
            );
            return false;
        }

        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(GelatinousTwinfangs.GlowAssetPath).Value;
        Color activeCol = _isCrimulan ? CrimulanRed : EbonianViolet;

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: Projectile.Center,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: 28f,
                darkOutlineColor: GelDark,
                primaryGlowColor: activeCol,
                coreGlowColor: PurifiedCyan,
                opacity: 0.88f,
                darkAlpha: 0.56f
            );
        }

        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch,
            pivotWorld: Projectile.Center,
            radiusPx: 44f,
            currentAngle: Projectile.rotation,
            swingDirection: SpinSign > 0f ? 1 : -1,
            arcLengthRadians: 4.80f,
            ellipseRotation: 0f,
            scaleY: 0.88f,
            opacity: 0.85f,
            innerStrength: 0.30f,
            seed: Projectile.identity * 4.1f + _bouncesDone * 7.3f,
            voidColor: GelDark,
            crimsonColor: activeCol,
            coreColor: PurifiedCyan
        );

        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Vector2 origin = tex.Size() * 0.5f;
        SpriteEffects fx = SpinSign < 0f ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, Projectile.rotation, origin, FangScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(activeCol, 1.85f), Projectile.rotation, origin, FangScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(PurifiedCyan, 0.75f), Projectile.rotation, origin, FangScale, fx);

        return false;
    }
}
