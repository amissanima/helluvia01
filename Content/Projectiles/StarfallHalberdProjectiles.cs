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
/// Оставляет быстро мелькающий разнонаправленный звёздный шлейф вдоль маршрута ПКМ-рывка Starfall Halberd.
/// </summary>
public sealed class StarfallDashSlashBurst : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int DurationTicks = 13;
    private static readonly Color AstralDark = new(14, 12, 38);
    private static readonly Color StarCyan = new(64, 212, 255);
    private static readonly Color CosmicViolet = new(168, 84, 255);
    private static readonly Color StarGold = new(255, 238, 168);

    private float PlaneRot => Projectile.ai[0];
    private float ScaleY => Math.Clamp(Projectile.ai[1], 0.28f, 1.0f);
    private int SpinDir => Projectile.ai[2] >= 0f ? 1 : -1;

    private int _age;
    private float _startAng;
    private float _seed;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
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
        float r = 185f * Projectile.scale;
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= r * r;
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _startAng = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();
            _seed = Projectile.identity * 7.3f + 2.1f;
        }
        _age++;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float fade = MathF.Sin(t * MathHelper.Pi);
        float curAng = _startAng + SpinDir * MathHelper.Lerp(0.4f, 3.6f, t);
        float r = 185f * Projectile.scale;

        // Два встречных звёздных шлейфа (оба лезвия алебарды в стремительном рывке!)
        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, Projectile.Center, r, curAng, SpinDir, 2.85f,
            PlaneRot, ScaleY, fade, 0.35f, _seed, AstralDark, StarCyan, StarGold
        );
        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, Projectile.Center, r * 0.94f, curAng + MathHelper.Pi, SpinDir, 2.65f,
            PlaneRot, ScaleY, fade * 0.90f, 0.25f, _seed + 11.7f, AstralDark, CosmicViolet, StarGold
        );
        return false;
    }
}

/// <summary>
/// ЛКМ Starfall Halberd:
/// Всячески вращает двустороннюю алебарду вокруг игрока в 3 сменяющихся плоскостях,
/// рисуя ДВА ОДНОВРЕМЕННЫХ ПРОТИВОПОЛОЖНЫХ ШЛЕЙФА (с обоих лезвий!), атакуя куда дальше спрайта!
/// </summary>
public sealed class StarfallHalberdSpinHoldout : ModProjectile
{
    public override string Texture => StarfallHalberd.AssetPath;

    private static readonly Color AstralDark = new(14, 12, 38);
    private static readonly Color StarCyan = new(64, 212, 255);
    private static readonly Color CosmicViolet = new(168, 84, 255);
    private static readonly Color StarGold = new(255, 238, 168);

    private int ComboStep => (int)Projectile.ai[0]; // 0 = horiz360, 1 = tilted X-spin, 2 = vertical 360
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(8, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _startAngle;
    private float _currentAngle;
    private int _spinDir = 1;

    private const float HalberdScale = 0.56f;
    private const float BaseAttackRadiusPx = 285f; // Намного шире физического спрайта (~96px половина)!

    private float ResolveCurrentRadius(Player owner)
    {
        float mult = owner.GetModPlayer<StarfallHalberdPlayer>().RadiusMultiplier;
        // Визуальный и боевой радиус растёт на +20% за каждый стак без капа (с разумным предохранителем от переполнения текстуры GPU)
        return MathF.Min(BaseAttackRadiusPx * mult, 1450f);
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 8; // Оба конца алебарды успевают ударить за полный прокрут!
        Projectile.timeLeft = 18;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.08f && t <= 0.90f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        float r = ResolveCurrentRadius(owner);
        Vector2 pivot = owner.MountedCenter;
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;

        if (ComboStep == 0)
        {
            float ry = r * 0.48f;
            return (d.X * d.X) / (r * r) + (d.Y * d.Y) / (ry * ry) <= 1f;
        }

        return d.LengthSquared() <= r * r;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // Два лезвия могут ударить дважды за оборот -> балансируем на сочный ДПС Тира 3!
        modifiers.SourceDamage *= ComboStep == 2 ? 0.94f : 0.84f;
        modifiers.ArmorPenetration += 8;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 10, 8f, 26f, StarCyan, StarGold, 0.89f, 7, 14, 1.08f);
            ParticleSystem.SpawnBurst(EffectDrawing.StarfallAstralStarParticle, target.Center, 6, 3f, 11f, 0.65f, 1.25f);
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
            _spinDir = ComboStep == 1 ? -_facing : _facing;
            _startAngle = _aimAngle - _spinDir * 0.65f;
            Projectile.timeLeft = DurationTicks;
            Projectile.localNPCHitCooldown = Math.Max(5, DurationTicks / 2);

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.05f, 1 => 0.22f, _ => -0.08f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.84f }, owner.MountedCenter);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float ease = MathHelper.SmoothStep(0f, 1f, t);

        _currentAngle = _startAngle + _spinDir * MathHelper.TwoPi * 1.15f * ease;
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        Projectile.Center = owner.MountedCenter;
        Projectile.rotation = _currentAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _currentAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, (_currentAngle + MathHelper.Pi) - MathHelper.PiOver2);

        if (!Main.dedServ && _age % 2 == 0)
        {
            float r = ResolveCurrentRadius(owner);
            float sy = ComboStep == 0 ? 0.42f : (ComboStep == 1 ? 0.56f : 1.0f);
            float plane = ComboStep == 1 ? (_aimAngle + 0.58f * _facing) : 0f;

            for (int end = 0; end < 2; end++)
            {
                float a = _currentAngle + end * MathHelper.Pi;
                float la = a - plane;
                Vector2 pt = owner.MountedCenter + new Vector2(MathF.Cos(la) * r * 0.92f, MathF.Sin(la) * r * 0.92f * sy).RotatedBy(plane);
                ParticleSystem.Spawn(
                    end == 0 ? EffectDrawing.StarfallAstralStarParticle : EffectDrawing.StarfallNebulaNeedleParticle,
                    pt,
                    Main.rand.NextVector2Circular(5f, 5f),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.20f),
                    lifetimeOverride: 14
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
        Texture2D glowTex = EffectDrawing.Texture(StarfallHalberd.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float swept = Math.Clamp(MathF.Abs(_currentAngle - _startAngle), 0.35f, 3.60f);
        float r = ResolveCurrentRadius(owner);
        Vector2 pivot = owner.MountedCenter;

        float scaleY = ComboStep == 0 ? 0.40f : (ComboStep == 1 ? 0.54f : 1.0f);
        float planeRot = ComboStep == 1 ? (_aimAngle + 0.58f * _facing) : 0f;

        // ШЛЕЙФ #1 (Звёздный циан -> золото, ведущее лезвие)
        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, pivot, r, _currentAngle, _spinDir, swept,
            planeRot, scaleY, env, 0.44f, Projectile.identity * 3.1f + ComboStep * 5.7f,
            AstralDark, StarCyan, StarGold
        );

        // ШЛЕЙФ #2 (Космический фиолет -> золото, противоположное лезвие +π ОДНОВРЕМЕННО!)
        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, pivot, r * 0.95f, _currentAngle + MathHelper.Pi, _spinDir, swept * 0.96f,
            planeRot, scaleY, env * 0.94f, 0.36f, Projectile.identity * 7.9f + ComboStep * 11.3f,
            AstralDark, CosmicViolet, StarGold
        );

        // На диагональном шаге 1 добавляем ортогональное 3D-кольцо созвездия
        if (ComboStep == 1)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.CelestialOccultSeal,
                pivot,
                radiusPx: r * 0.72f,
                spinZ: _currentAngle,
                pitchX: 1.08f,
                yawY: 0.35f,
                rollAfterZ: planeRot,
                tint: StarCyan * (0.64f * env),
                additive: true
            );
        }

        // Сама двусторонняя алебарда (центр вращения ровно на (128, 128)!)
        float localAng = _currentAngle - planeRot;
        float visualAngle = MathF.Atan2(MathF.Sin(localAng) * scaleY, MathF.Cos(localAng)) + planeRot;
        const float tipAngle = -0.6767f;
        float drawRot = visualAngle - tipAngle;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = pivot - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, HalberdScale, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(StarCyan, 1.75f), drawRot, origin, HalberdScale, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(StarGold, 0.78f * env), drawRot, origin, HalberdScale, SpriteEffects.None);

        return false;
    }
}

/// <summary>
/// ПКМ Starfall Halberd (КД 40с, длительность баффа 10с):
/// Мощный рывок почти на весь экран (~920px) сквозь врагов, оставляя шквал разнонаправленных звёздных шлейфов!
/// В рывке игрок получает -70% урона от всех задетых прожектайлов, а КАЖДЫЙ задетый прожектайл (БЕЗ КАПА!)
/// даёт +10% урона, +20% радиуса, +5% скорости атаки, +15% бега, +12 брони на 10 сек!
/// </summary>
public sealed class StarfallHalberdDashHoldout : ModProjectile
{
    public override string Texture => StarfallHalberd.AssetPath;

    private const int DashTicks = 18;
    private const float DashTotalDistancePx = 920f; // Почти на весь экран!
    private const int TrailCap = 16;

    private static readonly Color AstralDark = new(14, 12, 38);
    private static readonly Color StarCyan = new(64, 212, 255);
    private static readonly Color CosmicViolet = new(168, 84, 255);
    private static readonly Color StarGold = new(255, 238, 168);

    private static readonly EffectDrawing.MinaBossPalette StarfallPortalPalette = new(
        ObsidianVoid: AstralDark,
        DeepViolet: new Color(46, 24, 112),
        ArcaneViolet: StarCyan,
        AmuletRuby: CosmicViolet,
        AmuletGold: StarGold,
        EyeAmber: StarGold,
        HotCore: Color.White
    );

    private readonly Vector2[] _dashTrail = new Vector2[TrailCap];
    private int _dashTrailCount;

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _facing = 1;
    private Vector2 _dashDir = Vector2.UnitX;
    private float _dashAngle;
    private Vector2 _startWorld;
    private float _spinAngle;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;

    public override void SetDefaults()
    {
        Projectile.width = 72;
        Projectile.height = 72;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 8;
        Projectile.timeLeft = DashTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        float r = 132f;
        Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, owner.MountedCenter) <= r * r;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.55f;
        modifiers.ArmorPenetration += 14;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<StarfallHalberdPlayer>().EndStarfallDash();
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var sp = owner.GetModPlayer<StarfallHalberdPlayer>();

        if (_age == 0)
        {
            _dashDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _dashAngle = _dashDir.ToRotation();
            _facing = _dashDir.X >= 0f ? 1 : -1;
            _startWorld = owner.MountedCenter;
            sp.BeginStarfallDash();

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.25f, Volume = 0.96f }, _startWorld);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.35f, Volume = 0.72f }, _startWorld);
                EffectDrawing.SpawnParallaxNeedleWave(_startWorld, 24, 12f, 40f, StarCyan, StarGold, 0.89f, 9, 18, 1.35f, coneAngle: _dashAngle + MathHelper.Pi, coneSpread: 1.0f);
                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        _startWorld, _dashDir, 5.5f, 9f, 10, 950f
                    ));
                }
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, DashTicks - _age + 1);
        sp.KeepStarfallDashActive();

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // Мощный рывок на ~920px через жёсткую анти-клип систему MeleeMotionHelper (микрошаги 3.5px + скан снарядов на каждом!)
        float stepTotal = DashTotalDistancePx / DashTicks;
        var dashRes = MeleeMotionHelper.SafeStepMove(
            owner,
            _dashDir * stepTotal,
            fallThroughPlatforms: true,
            stopOnFirstCollision: false,
            zeroBlockedVelocity: true,
            onSubstep: _ => sp.KeepStarfallDashActive()
        );
        owner.velocity = new Vector2(dashRes.HitWallX ? 0f : _dashDir.X * 8.5f, dashRes.HitWallY ? 0f : _dashDir.Y * 8.5f);

        _spinAngle += 0.75f * _facing;
        Projectile.Center = owner.MountedCenter;
        Projectile.rotation = _spinAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _spinAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, (_spinAngle + MathHelper.Pi) - MathHelper.PiOver2);

        int keep = Math.Min(_dashTrailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _dashTrail[i] = _dashTrail[i - 1];
        _dashTrail[0] = owner.MountedCenter;
        _dashTrailCount = keep + 1;

        // Каждые 2 тика оставляем стремительный разнонаправленный звёздный шлейф-атаку прямо вдоль рывка!
        if (_age % 2 == 0 && Projectile.owner == Main.myPlayer)
        {
            float planeRot = Main.rand.NextFloat(-1.2f, 1.2f);
            float scaleY = Main.rand.NextFloat(0.36f, 0.88f);
            float dirSign = (_age % 4 == 0) ? 1f : -1f;
            int idx = Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter,
                Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2(),
                ModContent.ProjectileType<StarfallDashSlashBurst>(),
                (int)MathF.Round(Projectile.damage * 0.92f),
                Projectile.knockBack * 0.7f,
                Projectile.owner,
                ai0: planeRot,
                ai1: scaleY,
                ai2: dirSign
            );
            if (idx >= 0 && idx < Main.maxProjectiles)
                Main.projectile[idx].scale = MathF.Min(1.0f + 0.12f * sp.BuffStacks, 2.4f);
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(owner.MountedCenter, new Vector3(0.36f, 0.85f, 1.25f));
            if (_age % 3 == 0)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.35f + Main.rand.NextFloat(-0.1f, 0.15f), Volume = 0.55f }, owner.MountedCenter);

            for (int k = 0; k < 2; k++)
            {
                ParticleSystem.Spawn(
                    k == 0 ? EffectDrawing.StarfallAstralStarParticle : EffectDrawing.StarfallNebulaNeedleParticle,
                    owner.MountedCenter + Main.rand.NextVector2Circular(32f, 32f),
                    -_dashDir * Main.rand.NextFloat(6f, 14f) + Main.rand.NextVector2Circular(4f, 4f),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                    lifetimeOverride: 15
                );
            }
        }

        if (_age >= DashTicks)
        {
            owner.velocity *= 0.45f;
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(StarfallHalberd.GlowAssetPath).Value;

        if (_age < 18)
        {
            EffectDrawing.DrawMinaDashLaunchPortal(
                Main.spriteBatch,
                worldOrigin: _startWorld,
                dashAngle: _dashAngle,
                progress: _age / 18f,
                seed: Projectile.identity * 4.3f,
                isSuddenStrike: true,
                palette: StarfallPortalPalette
            );
        }

        if (_dashTrailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: _dashTrail[0],
                trailWorld: _dashTrail.AsSpan(0, _dashTrailCount),
                maxWidthPx: 54f,
                darkOutlineColor: AstralDark,
                primaryGlowColor: StarCyan,
                coreGlowColor: StarGold,
                opacity: 0.92f,
                darkAlpha: 0.62f
            );
        }

        // Быстро крутящаяся алебарда прямо на игроке во время рывка
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Vector2 origin = tex.Size() * 0.5f;
        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, _spinAngle, origin, 0.58f, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(StarCyan, 2.0f), _spinAngle, origin, 0.58f, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(StarGold, 0.95f), _spinAngle, origin, 0.58f, SpriteEffects.None);

        return false;
    }
}
