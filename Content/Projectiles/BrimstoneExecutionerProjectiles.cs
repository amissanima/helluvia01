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
/// ЛКМ прожектайл Brimstone Executioner:
/// КРУПНЫЙ ДВОЙНОЙ ПОЛУМЕСЯЦ — один вертикальный полумесяц + второй горизонтальный полумесяц (2.5D перспектива)
/// ещё крупнее, оба тёмно-багровые и полыхающие бордово-оранжевым первородным пламенем!
/// </summary>
public sealed class BrimstoneCrossProjectile : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 18;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private static readonly Color PitchBlack = new(6, 2, 4);
    private static readonly Color DarkBurgundy = new(168, 16, 30);
    private static readonly Color MoltenOrange = new(255, 128, 24);
    private static readonly Color FurnaceGold = new(255, 238, 182);

    private int _age;
    private float _seed;
    private bool IsBigCross => Projectile.ai[0] > 0.5f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 950;

    public override void SetDefaults()
    {
        Projectile.width = 76;
        Projectile.height = 76;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 5;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 11;
        Projectile.timeLeft = 50;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = IsBigCross ? 112f : 88f;
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= r * r;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        PrimordialFlameSystem.ApplyPrimordialFlame(
            target, owner,
            stacks: IsBigCross ? 2 : 1,
            durationTicks: 6 * 60,
            weaponPotency: 1.25f,
            sourceClass: ModContent.GetInstance<OccultDamageClass>()
        );
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<BrimstoneExecutioner>());

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 14, 9f, 30f, MoltenOrange, FurnaceGold, 0.89f, 7, 14, 1.15f);
            ParticleSystem.SpawnBurst(EffectDrawing.PrimordialAshFlameParticle, target.Center, 7, 3.5f, 12f, 0.75f, 1.35f);
        }
    }

    public override void AI()
    {
        if (_age == 0)
            _seed = Projectile.identity * 9.3f + 2.7f;

        _age++;
        if (Projectile.velocity.LengthSquared() > 0.25f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            float vertSize = IsBigCross ? 296f : 244f;
            float horizSize = IsBigCross ? 268f : 224f;
            Vector2 fwd = Projectile.rotation.ToRotationVector2();
            Vector2 perp = new(-fwd.Y, fwd.X);
            Vector2 arcOrigin = Projectile.Center - fwd * (vertSize * 0.07f);
            float arcRad = vertSize * 0.43f;

            Lighting.AddLight(Projectile.Center + fwd * (vertSize * 0.25f), new Vector3(1.55f, 0.52f, 0.14f));

            // Плотный разлёт огненных партиклов прямо по горящей кромке и с обоих острых рогов полумесяца!
            int edgeParticles = IsBigCross ? 9 : 7;
            for (int k = 0; k < edgeParticles; k++)
            {
                Vector2 spawnPos;
                Vector2 radialDir;
                if (k == 0 || k == 1)
                {
                    // Верхний и нижний рога вертикального полумесяца (густой шлейф искр с кончиков!)
                    float hornAng = Projectile.rotation + (k == 0 ? 1f : -1f) * Main.rand.NextFloat(1.18f, 1.68f);
                    radialDir = hornAng.ToRotationVector2();
                    spawnPos = arcOrigin + radialDir * arcRad;
                }
                else if (k == 2 || k == 3)
                {
                    // Боковые грани горизонтального полумесяца (2.5D-крылья)
                    float sideAng = Projectile.rotation + (k == 2 ? 1f : -1f) * Main.rand.NextFloat(0.75f, 1.55f);
                    Vector2 raw = sideAng.ToRotationVector2();
                    Vector2 local = new(Vector2.Dot(raw, fwd), Vector2.Dot(raw, perp) * 0.30f);
                    radialDir = (fwd * local.X + perp * local.Y).SafeNormalize(-fwd);
                    spawnPos = (Projectile.Center - fwd * 6f) + radialDir * (horizSize * 0.41f);
                }
                else
                {
                    // Вся горящая ведущая дуга полумесяца
                    float rimAng = Projectile.rotation + Main.rand.NextFloat(-1.45f, 1.45f);
                    radialDir = rimAng.ToRotationVector2();
                    spawnPos = arcOrigin + radialDir * (arcRad * Main.rand.NextFloat(0.84f, 1.04f));
                }

                Vector2 vel = -Projectile.velocity * Main.rand.NextFloat(0.22f, 0.52f)
                    + radialDir * Main.rand.NextFloat(2.0f, 6.2f)
                    + Main.rand.NextVector2Circular(2.2f, 2.2f);

                ParticleSystemStyle style = (k % 3) switch
                {
                    0 => EffectDrawing.BrimstoneFlameNeedleParticle,
                    1 => EffectDrawing.PrimordialEmberSparkParticle,
                    _ => EffectDrawing.PrimordialAshFlameParticle
                };

                ParticleSystem.Spawn(
                    style,
                    spawnPos + Main.rand.NextVector2Circular(7f, 7f),
                    vel,
                    scaleMult: Main.rand.NextFloat(0.78f, 1.48f),
                    lifetimeOverride: Main.rand.Next(13, 21)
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

        // Вертикальный полумесяц доминирует, а горизонтальный гармонично вложен и НЕ выпирает вперёд!
        float vertSize = IsBigCross ? 296f : 244f;
        float horizSize = IsBigCross ? 268f : 224f;
        Vector2 fwd = Projectile.rotation.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);
        Vector2 noseWorld = Projectile.Center + fwd * (vertSize * 0.34f);

        // 1. Объёмное огненно-чёрное свечение-подложка вокруг снаряда (создаёт плотность и жар!)
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 bOrig = bloom.Size() * 0.5f;
        Vector2 glowCenter = Projectile.Center + fwd * (vertSize * 0.18f);
        Main.spriteBatch.Draw(bloom, glowCenter - Main.screenPosition, null,
            EffectDrawing.Surface(PitchBlack, 0.56f * alpha),
            Projectile.rotation, bOrig, new Vector2((vertSize * 0.72f) / bloom.Width, (vertSize * 1.12f) / bloom.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(bloom, glowCenter - Main.screenPosition, null,
            EffectDrawing.Emission(DarkBurgundy, 0.68f * alpha),
            Projectile.rotation, bOrig, new Vector2((vertSize * 0.66f) / bloom.Width, (vertSize * 1.05f) / bloom.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(bloom, noseWorld - Main.screenPosition, null,
            EffectDrawing.Emission(MoltenOrange, 0.72f * alpha),
            Projectile.rotation, bOrig, new Vector2((vertSize * 0.42f) / bloom.Width, (vertSize * 0.78f) / bloom.Height), SpriteEffects.None, 0f);

        // 2. Крупный, мощный багрово-красный центральный трейл позади снаряда!
        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: noseWorld,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: IsBigCross ? 114f : 90f,
                darkOutlineColor: PitchBlack,
                primaryGlowColor: DarkBurgundy,
                coreGlowColor: new Color(238, 42, 46),
                opacity: 0.94f * alpha,
                darkAlpha: 0.72f
            );
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: noseWorld,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: IsBigCross ? 52f : 40f,
                darkOutlineColor: DarkBurgundy,
                primaryGlowColor: MoltenOrange,
                coreGlowColor: FurnaceGold,
                opacity: 0.78f * alpha,
                darkAlpha: 0.35f
            );
        }

        // 4. ВЕРТИКАЛЬНЫЙ ПОЛУМЕСЯЦ АДСКОГО ОГНЯ (512x512 PNG + HellfireCrescent.fx!)
        EffectDrawing.DrawHellfireCrescent(
            Main.spriteBatch,
            worldCenter: Projectile.Center,
            rotation: Projectile.rotation,
            sizePx: vertSize,
            opacity: alpha,
            seed: _seed,
            heat: IsBigCross ? 0.95f : 0.78f,
            heightRatio: 1.0f
        );

        // 5. ГОРИЗОНТАЛЬНЫЙ ПОЛУМЕСЯЦ (вложен ровно по носу вертикального, НЕ выпирает вперёд!)
        EffectDrawing.DrawHellfireCrescent(
            Main.spriteBatch,
            worldCenter: Projectile.Center - fwd * 6f,
            rotation: Projectile.rotation,
            sizePx: horizSize,
            opacity: alpha * 0.95f,
            seed: _seed + 11.7f,
            heat: IsBigCross ? 1.00f : 0.84f,
            heightRatio: 0.30f
        );

        // 6. Огненные разряды вдоль рогов на усиленном 3-м кресте
        if (IsBigCross)
        {
            float time = Main.GlobalTimeWrappedHourly;
            Vector2 topHorn = Projectile.Center - fwd * (vertSize * 0.06f) + perp * (vertSize * 0.38f);
            Vector2 botHorn = Projectile.Center - fwd * (vertSize * 0.06f) - perp * (vertSize * 0.38f);
            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch, topHorn - Main.screenPosition, noseWorld - Main.screenPosition,
                seed: MathF.Floor(time * 24f) * 5.7f + _seed,
                thicknessPx: 2.6f * alpha, maxDisplacementPx: 14f, opacity: 0.78f * alpha,
                darkShadowColor: PitchBlack, primaryGlowColor: MoltenOrange, coreColor: FurnaceGold, spawnBranches: false
            );
            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch, noseWorld - Main.screenPosition, botHorn - Main.screenPosition,
                seed: MathF.Floor(time * 24f) * 5.7f + _seed + 23f,
                thicknessPx: 2.6f * alpha, maxDisplacementPx: 14f, opacity: 0.78f * alpha,
                darkShadowColor: PitchBlack, primaryGlowColor: MoltenOrange, coreColor: FurnaceGold, spawnBranches: false
            );
        }

        // 7. Яркая раскалённая звезда-перекрестие на носу + небольшие CrossFlare звёзды по краям кромки!
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: noseWorld - Main.screenPosition,
            forwardRotation: Projectile.rotation,
            progress: 0.20f,
            maxLengthPx: IsBigCross ? 228f : 178f,
            maxThicknessPx: IsBigCross ? 18f : 14f,
            darkColor: PitchBlack,
            glowColor: MoltenOrange,
            coreColor: FurnaceGold,
            opacity: 0.96f * alpha,
            crossRatio: 0.84f
        );

        Vector2 rimOrigin = Projectile.Center - fwd * (vertSize * 0.07f);
        float rimRad = vertSize * 0.43f;
        for (int s = -1; s <= 1; s += 2)
        {
            // Небольшая звезда на верхнем и нижнем краю кромки полумесяца
            Vector2 hornEdgePos = rimOrigin + (Projectile.rotation + s * 1.32f).ToRotationVector2() * rimRad;
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: hornEdgePos - Main.screenPosition,
                forwardRotation: Projectile.rotation + s * 0.55f,
                progress: 0.22f,
                maxLengthPx: IsBigCross ? 92f : 72f,
                maxThicknessPx: 8.5f,
                darkColor: PitchBlack,
                glowColor: MoltenOrange,
                coreColor: FurnaceGold,
                opacity: 0.90f * alpha,
                crossRatio: 0.88f
            );

            // Дополнительный небольшой огонёк-звезда на середине кромки
            Vector2 midRimPos = rimOrigin + (Projectile.rotation + s * 0.72f).ToRotationVector2() * rimRad;
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: midRimPos - Main.screenPosition,
                forwardRotation: Projectile.rotation + MathHelper.PiOver4,
                progress: 0.25f,
                maxLengthPx: IsBigCross ? 68f : 54f,
                maxThicknessPx: 7.0f,
                darkColor: PitchBlack,
                glowColor: DarkBurgundy,
                coreColor: FurnaceGold,
                opacity: 0.82f * alpha,
                crossRatio: 0.85f
            );
        }

        return false;
    }
}

/// <summary>
/// ПКМ Brimstone Executioner:
/// ОГРОМНЫЙ ПОЛНОЭКРАННЫЙ ИЗОГНУТЫЙ ПОЛУМЕСЯЦ (~980px размах рогов), катящийся сквозь тайлы и врагов,
/// нанося частый тикающий урон (каждые 6 тиков) и навешивая Primordial Flame!
/// </summary>
public sealed class BrimstoneCataclysmWave : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int LifeTicks = 82;
    private const float CrescentRadiusPx = 560f; // Глубокий полумесяц с размахом рогов ~980px на весь экран!
    private const float CrescentThickPx = 155f;

    private static readonly Color PitchBlack = new(6, 2, 4);
    private static readonly Color DarkBurgundy = new(168, 16, 30);
    private static readonly Color MoltenOrange = new(255, 128, 24);
    private static readonly Color FurnaceGold = new(255, 240, 188);

    private int _age;
    private float _seed;
    private float _travelAngle;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

    public override void SetDefaults()
    {
        Projectile.width = 160;
        Projectile.height = 160;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 6;
        Projectile.timeLeft = LifeTicks;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        // Точная дуговая коллизия по гигантскому изогнутому полумесяцу!
        Vector2 fwd = _travelAngle.ToRotationVector2();
        Vector2 arcPivot = Projectile.Center - fwd * (CrescentRadiusPx * 0.72f);
        Vector2 near = Vector2.Clamp(arcPivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 rel = near - arcPivot;
        float dist = rel.Length();
        if (dist < CrescentRadiusPx - CrescentThickPx || dist > CrescentRadiusPx + 58f)
            return false;

        float angDiff = MathF.Abs(MathHelper.WrapAngle(rel.ToRotation() - _travelAngle));
        return angDiff <= 1.24f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 0.88f;
        modifiers.ArmorPenetration += 18;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        PrimordialFlameSystem.ApplyPrimordialFlame(
            target, owner,
            stacks: 2,
            durationTicks: 8 * 60,
            weaponPotency: 1.55f,
            sourceClass: ModContent.GetInstance<OccultDamageClass>()
        );
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<BrimstoneExecutioner>());

        if (!Main.dedServ && Main.rand.NextBool(2))
            ParticleSystem.SpawnBurst(EffectDrawing.PrimordialEmberSparkParticle, target.Center, 4, 4f, 14f, 0.70f, 1.35f);
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _seed = Projectile.identity * 13.7f + 4.1f;
            _travelAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = 1.0f }, Projectile.Center);
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.25f, Volume = 0.85f }, Projectile.Center);
                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        Projectile.Center, _travelAngle.ToRotationVector2(), 7.5f, 10f, 14, 1200f
                    ));
                }
            }
        }

        _age++;
        Projectile.rotation = _travelAngle;

        if (!Main.dedServ)
        {
            Vector2 fwd = _travelAngle.ToRotationVector2();
            Vector2 arcPivot = Projectile.Center - fwd * (CrescentRadiusPx * 0.72f);
            Lighting.AddLight(Projectile.Center, new Vector3(1.35f, 0.42f, 0.12f));

            // Плотный шторм огненных искр, углей и чёрного пламени по всей 1040px кромке и с обоих гигантских рогов!
            Vector2 rmbCenter = Projectile.Center - fwd * 120f;
            Vector2 rmbArcOrigin = rmbCenter - fwd * 74f;
            float rmbArcRad = 445f;
            for (int k = 0; k < 14; k++)
            {
                float aOff = k < 4
                    ? (k % 2 == 0 ? 1f : -1f) * Main.rand.NextFloat(1.18f, 1.68f) // Плотный выхлоп с обоих рогов!
                    : Main.rand.NextFloat(-1.48f, 1.48f);                         // Вся горящая кромка!
                Vector2 rDir = (_travelAngle + aOff).ToRotationVector2();
                Vector2 pt = rmbArcOrigin + rDir * (rmbArcRad * Main.rand.NextFloat(0.84f, 1.04f));
                ParticleSystemStyle st = (k % 3) switch
                {
                    0 => EffectDrawing.BrimstoneFlameNeedleParticle,
                    1 => EffectDrawing.PrimordialEmberSparkParticle,
                    _ => EffectDrawing.PrimordialAshFlameParticle
                };
                ParticleSystem.Spawn(
                    st,
                    pt + Main.rand.NextVector2Circular(14f, 14f),
                    -fwd * Main.rand.NextFloat(7f, 18f) + rDir * Main.rand.NextFloat(2.5f, 7.5f),
                    scaleMult: Main.rand.NextFloat(0.95f, 1.90f),
                    lifetimeOverride: Main.rand.Next(16, 24)
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fadeIn = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(_age / 6f, 0f, 1f));
        float fadeOut = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(Projectile.timeLeft / 16f, 0f, 1f));
        float alpha = fadeIn * fadeOut;

        Vector2 fwd = _travelAngle.ToRotationVector2();
        float colossalSize = 1040f; // Огромный полноэкранный полумесяц с широким нежным следом внутри!

        // 0. Огромное объёмное багрово-оранжевое свечение по всей высоте полумесяца!
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 bOrig = bloom.Size() * 0.5f;
        Main.spriteBatch.Draw(bloom, (Projectile.Center + fwd * 80f) - Main.screenPosition, null,
            EffectDrawing.Surface(PitchBlack, 0.52f * alpha),
            _travelAngle, bOrig, new Vector2(560f / bloom.Width, 1080f / bloom.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(bloom, (Projectile.Center + fwd * 120f) - Main.screenPosition, null,
            EffectDrawing.Emission(DarkBurgundy, 0.68f * alpha),
            _travelAngle, bOrig, new Vector2(520f / bloom.Width, 1020f / bloom.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(bloom, (Projectile.Center + fwd * 185f) - Main.screenPosition, null,
            EffectDrawing.Emission(MoltenOrange, 0.72f * alpha),
            _travelAngle, bOrig, new Vector2(360f / bloom.Width, 840f / bloom.Height), SpriteEffects.None, 0f);

        // 1. Основной полноэкранный чёрно-оранжевый полумесяц адского огня (PNG + HellfireCrescent.fx!)
        EffectDrawing.DrawHellfireCrescent(
            Main.spriteBatch,
            worldCenter: Projectile.Center - fwd * 120f,
            rotation: _travelAngle,
            sizePx: colossalSize,
            opacity: alpha,
            seed: _seed,
            heat: 0.95f,
            heightRatio: 1.0f
        );

        // 2. Вторичное дымно-огненное эхо чуть позади для глубины и ширины нежного следа!
        EffectDrawing.DrawHellfireCrescent(
            Main.spriteBatch,
            worldCenter: Projectile.Center - fwd * 195f,
            rotation: _travelAngle,
            sizePx: colossalSize * 0.94f,
            opacity: 0.62f * alpha,
            seed: _seed + 19.3f,
            heat: 0.55f,
            heightRatio: 1.0f
        );

        // 3. Огненная молния вдоль дуги от верхнего рога через нос к нижнему рогу
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 arcPivot = Projectile.Center - fwd * (CrescentRadiusPx * 0.72f);
        Vector2 topHorn = arcPivot + (_travelAngle - 1.12f).ToRotationVector2() * (CrescentRadiusPx * 0.92f);
        Vector2 nosePt = Projectile.Center + fwd * 220f;
        Vector2 botHorn = arcPivot + (_travelAngle + 1.12f).ToRotationVector2() * (CrescentRadiusPx * 0.92f);

        EffectDrawing.DrawUltraHDLightning(
            Main.spriteBatch, topHorn - Main.screenPosition, nosePt - Main.screenPosition,
            seed: MathF.Floor(time * 24f) * 6.1f + _seed,
            thicknessPx: 3.8f * alpha, maxDisplacementPx: 24f, opacity: 0.85f * alpha,
            darkShadowColor: PitchBlack, primaryGlowColor: MoltenOrange, coreColor: FurnaceGold, spawnBranches: false
        );
        EffectDrawing.DrawUltraHDLightning(
            Main.spriteBatch, nosePt - Main.screenPosition, botHorn - Main.screenPosition,
            seed: MathF.Floor(time * 24f) * 6.1f + _seed + 37f,
            thicknessPx: 3.8f * alpha, maxDisplacementPx: 24f, opacity: 0.85f * alpha,
            darkShadowColor: PitchBlack, primaryGlowColor: MoltenOrange, coreColor: FurnaceGold, spawnBranches: false
        );

        // 4. Пылающая звезда на острие носа полумесяца
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: nosePt - Main.screenPosition,
            forwardRotation: _travelAngle + MathHelper.PiOver4,
            progress: 0.18f + 0.12f * (1f - alpha),
            maxLengthPx: 340f,
            maxThicknessPx: 24f,
            darkColor: PitchBlack,
            glowColor: MoltenOrange,
            coreColor: FurnaceGold,
            opacity: alpha,
            crossRatio: 0.88f
        );

        return false;
    }
}

/// <summary>
/// Холдаут огромного меча Brimstone Executioner:
/// - ЛКМ (ai0 >= 0): быстрые крестообразные атаки (0: \, 1: /, 2: двойной X-разруб!),
///   выпускающие тёмно-багровые крестообразные прожектайлы BrimstoneCrossProjectile!
/// - ПКМ (ai0 < 0): 1.5с (90 тиков) зарядка с чёрно-оранжевым вихрем и печатью CelestialOccultSeal ->
///   выпуск полноэкранного тикающего прожектайла BrimstoneCataclysmWave!
/// </summary>
public sealed class BrimstoneExecutionerHoldout : ModProjectile
{
    public override string Texture => BrimstoneExecutioner.AssetPath;

    private const int BaseRmbChargeTicks = 90; // Ровно 1.5 секунды!
    private const int RmbReleaseTicks = 18;

    private static readonly Color PitchBlack = new(8, 2, 4);
    private static readonly Color DarkBurgundy = new(176, 18, 30);
    private static readonly Color MoltenOrange = new(255, 130, 24);
    private static readonly Color FurnaceGold = new(255, 240, 188);

    private bool IsRmb => Projectile.ai[0] < -0.5f;
    private int ComboStep => Math.Max(0, (int)Projectile.ai[0]); // 0, 1, 2
    private int ItemType => (int)Projectile.ai[1];
    private int LmbDuration => Math.Max(10, (int)Projectile.ai[2]);

    private int _scaledChargeTicks = BaseRmbChargeTicks;
    private int _age;
    private bool _rmbReleased;
    private int _facing = 1;
    private float _aimAngle;
    private float _startAngle;
    private float _bladeAngle;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.56f;
    private bool _crossShot;

    private const float BladeScale = 0.82f;
    private float BladeLength => 237f * BladeScale;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1050;

    public override void SetDefaults()
    {
        Projectile.width = 68;
        Projectile.height = 68;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 24;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (IsRmb)
            return (_rmbReleased && _age >= 2 && _age <= 12) ? null : false;

        float t = _age / (float)LmbDuration;
        return (t >= 0.10f && t <= 0.86f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 dir = _bladeAngle.ToRotationVector2();
        float reach = BladeLength * 1.42f;
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            owner.MountedCenter - dir * 18f,
            owner.MountedCenter + dir * reach,
            82f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= IsRmb ? 1.45f : (ComboStep == 2 ? 1.25f : 1.05f);
        modifiers.ArmorPenetration += 14;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        PrimordialFlameSystem.ApplyPrimordialFlame(
            target, owner,
            stacks: ComboStep == 2 || IsRmb ? 2 : 1,
            durationTicks: 7 * 60,
            weaponPotency: 1.40f,
            sourceClass: ModContent.GetInstance<OccultDamageClass>()
        );
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 14, 9f, 30f, MoltenOrange, FurnaceGold, 0.89f, 7, 15, 1.20f);
            ParticleSystem.SpawnBurst(EffectDrawing.PrimordialAshFlameParticle, target.Center, 8, 3.5f, 12f, 0.75f, 1.35f);
        }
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

        Projectile.timeLeft = 6;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // =====================================================================
        // РЕЖИМ ПКМ: 1.5 СЕК ЗАРЯДКА -> ПОЛНОЭКРАННЫЙ ПРОЖЕКТАЙЛ BRIMSTONE CATACLYSM!
        // =====================================================================
        if (IsRmb)
        {
            if (!_rmbReleased)
            {
                if (_age == 0)
                    _scaledChargeTicks = MeleeChargeHelper.GetScaledChargeTicks(owner, BaseRmbChargeTicks, DamageClass.Melee);

                if (Projectile.owner == Main.myPlayer)
                {
                    Vector2 toCursor = Main.MouseWorld - owner.MountedCenter;
                    _aimAngle = toCursor.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
                    _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
                }

                _age++;
                owner.ChangeDir(_facing);
                owner.velocity.X *= 0.90f;

                float charge01 = MathHelper.Clamp(_age / (float)Math.Max(1, _scaledChargeTicks), 0f, 1f);
                float fwd = _facing > 0 ? 0f : MathHelper.Pi;
                _bladeAngle = fwd + MathHelper.Lerp(-1.45f, -2.55f, MathHelper.SmoothStep(0f, 1f, charge01)) * _facing;
                Projectile.Center = owner.MountedCenter + new Vector2(-_facing * (6f + 8f * charge01), -4f);
                Projectile.rotation = _bladeAngle;
                owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
                owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.16f * _facing);

                if (!Main.dedServ)
                {
                    Vector2 mid = Projectile.Center + _bladeAngle.ToRotationVector2() * (BladeLength * 0.56f);
                    Lighting.AddLight(mid, new Vector3(1.25f, 0.42f, 0.12f) * (0.55f + 0.85f * charge01));
                    if (_age % 2 == 0)
                    {
                        Vector2 off = Main.rand.NextVector2CircularEdge(72f + 64f * charge01, 72f + 64f * charge01);
                        ParticleSystem.Spawn(
                            Main.rand.NextBool(2) ? EffectDrawing.PrimordialAshFlameParticle : EffectDrawing.PrimordialEmberSparkParticle,
                            mid + off,
                            -off * 0.10f,
                            scaleMult: Main.rand.NextFloat(0.75f, 1.40f),
                            lifetimeOverride: 16
                        );
                    }
                    if (_age == _scaledChargeTicks / 2)
                        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.25f, Volume = 0.72f }, mid);
                }

                if (_age >= _scaledChargeTicks)
                {
                    _rmbReleased = true;
                    _age = 0;
                    _startAngle = _bladeAngle;
                    _swingDir = _facing;

                    if (Projectile.owner == Main.myPlayer)
                    {
                        Vector2 fireDir = _aimAngle.ToRotationVector2();
                        Projectile.NewProjectile(
                            Projectile.GetSource_FromThis(),
                            owner.MountedCenter + fireDir * 44f,
                            fireDir * 15.5f,
                            ModContent.ProjectileType<BrimstoneCataclysmWave>(),
                            Projectile.damage,
                            Projectile.knockBack * 1.4f,
                            Projectile.owner
                        );
                    }

                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.40f, Volume = 1.0f }, owner.MountedCenter);
                }
                return;
            }

            _age++;
            float rt = MathHelper.Clamp(_age / (float)RmbReleaseTicks, 0f, 1f);
            float fwdR = _facing > 0 ? 0f : MathHelper.Pi;
            _bladeAngle = fwdR + MathHelper.Lerp(-2.55f, 1.65f, EaseOutExpo(rt)) * _facing;
            owner.ChangeDir(_facing);
            Projectile.Center = owner.MountedCenter + _aimAngle.ToRotationVector2() * (22f * MathF.Sin(rt * MathHelper.Pi));
            Projectile.rotation = _bladeAngle;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.14f * _facing);

            if (_age >= RmbReleaseTicks)
                Projectile.Kill();
            return;
        }

        // =====================================================================
        // РЕЖИМ ЛКМ: БЫСТРЫЕ КРЕСТООБРАЗНЫЕ АТАКИ + БАГРОВО-ОРАНЖЕВЫЕ КРЕСТ-ПРОЖЕКТАЙЛЫ!
        // =====================================================================
        if (_age == 0)
        {
            Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = aim.ToRotation();
            _facing = aim.X >= 0f ? 1 : -1;

            if (ComboStep == 0)
            {
                _swingDir = _facing;
                _planeRot = _aimAngle + 0.64f * _facing;
                _scaleY = 0.54f;
                _startAngle = _aimAngle - 1.95f * _facing;
            }
            else if (ComboStep == 1)
            {
                _swingDir = -_facing;
                _planeRot = _aimAngle - 0.64f * _facing;
                _scaleY = 0.54f;
                _startAngle = _aimAngle + 1.95f * _facing;
            }
            else
            {
                // 3-й шаг: мощный широкий X-финишер!
                _swingDir = _facing;
                _planeRot = _aimAngle + 0.52f * _facing;
                _scaleY = 0.60f;
                _startAngle = _aimAngle - 2.20f * _facing;
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.26f + ComboStep * 0.14f, Volume = 0.90f }, owner.MountedCenter);
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)LmbDuration, 0f, 1f);
        float span = ComboStep == 2 ? 4.40f : 3.90f;
        _bladeAngle = _startAngle + _swingDir * span * EaseOutExpo(t);

        owner.ChangeDir(_facing);
        Projectile.Center = owner.MountedCenter + _aimAngle.ToRotationVector2() * 14f;
        Projectile.rotation = _bladeAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.16f * _facing);

        if (!_crossShot && _age == 3)
        {
            _crossShot = true;
            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 dir = _aimAngle.ToRotationVector2();
                int crossDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * (ComboStep == 2 ? 0.95f : 0.78f)));
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    owner.MountedCenter + dir * 56f,
                    dir * (ComboStep == 2 ? 23f : 20.5f),
                    ModContent.ProjectileType<BrimstoneCrossProjectile>(),
                    crossDmg,
                    Projectile.knockBack * 0.75f,
                    Projectile.owner,
                    ai0: ComboStep == 2 ? 1f : 0f
                );
            }
        }

        if (!Main.dedServ)
        {
            Vector2 tip = owner.MountedCenter + _bladeAngle.ToRotationVector2() * (BladeLength * 1.15f);
            ParticleSystem.Spawn(
                _age % 2 == 0 ? EffectDrawing.PrimordialAshFlameParticle : EffectDrawing.BrimstoneFlameNeedleParticle,
                tip + Main.rand.NextVector2Circular(16f, 16f),
                _aimAngle.ToRotationVector2() * Main.rand.NextFloat(5f, 12f) + Main.rand.NextVector2Circular(3f, 3f),
                scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                lifetimeOverride: 15
            );
        }

        if (_age >= LmbDuration)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(BrimstoneExecutioner.GlowAssetPath).Value;
        float time = Main.GlobalTimeWrappedHourly;

        Vector2 bladeDir = _bladeAngle.ToRotationVector2();
        Vector2 bladeMid = Projectile.Center + bladeDir * (BladeLength * 0.56f);

        if (IsRmb)
        {
            if (!_rmbReleased)
            {
                float c01 = MathHelper.Clamp(_age / (float)Math.Max(1, _scaledChargeTicks), 0f, 1f);

                EffectDrawing.DrawAccretionVortex(
                    worldCenter: bladeMid,
                    diameterPx: MathHelper.Lerp(78f, 220f, c01),
                    intensity: 0.90f * c01,
                    suctionSpeed: 2.2f + 2.6f * c01,
                    darkColor: PitchBlack,
                    primaryColor: DarkBurgundy,
                    coreColor: MoltenOrange
                );

                EffectDrawing.Draw3DGyroscopeQuad(
                    Main.spriteBatch,
                    EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult),
                    bladeMid,
                    radiusPx: MathHelper.Lerp(42f, 118f, c01),
                    spinZ: time * (3.0f + 3.5f * c01),
                    pitchX: 1.08f,
                    yawY: 0.30f,
                    rollAfterZ: _aimAngle,
                    tint: MoltenOrange * (0.88f * c01),
                    additive: true
                );

                // Чёрно-оранжевое пламя по клинку во время зарядки
                EffectDrawing.DrawLiquidElementArc(
                    Main.spriteBatch,
                    worldCenter: bladeMid,
                    rotation: _bladeAngle,
                    lengthPx: BladeLength * 1.12f,
                    widthPx: 48f + 32f * c01,
                    opacity: 0.92f,
                    seed: Projectile.identity * 4.3f,
                    darkColor: PitchBlack,
                    midColor: DarkBurgundy,
                    coreColor: MoltenOrange,
                    flowSpeed: 10.5f,
                    turbulence: 1.35f,
                    heat: 0.65f + 0.30f * c01
                );

                bool flipC = _facing < 0;
                Vector2 origC = new(60f, flipC ? (tex.Height - 197f) : 197f);
                float rotC = _bladeAngle + (flipC ? -0.7944f : 0.7944f);
                SpriteEffects fxC = flipC ? SpriteEffects.FlipVertically : SpriteEffects.None;
                Vector2 jitter = Main.rand.NextVector2Circular(2.8f * c01, 2.8f * c01);
                Vector2 posC = Projectile.Center - Main.screenPosition + jitter;

                Main.EntitySpriteDraw(tex, posC, null, Color.White, rotC, origC, BladeScale, fxC);
                Main.EntitySpriteDraw(glowTex, posC, null, EffectDrawing.Emission(MoltenOrange, 1.65f + 1.45f * c01), rotC, origC, BladeScale, fxC);
                Main.EntitySpriteDraw(glowTex, posC, null, EffectDrawing.Emission(FurnaceGold, 0.55f + 0.85f * c01), rotC, origC, BladeScale, fxC);

                if (Projectile.owner == Main.myPlayer)
                {
                    EffectDrawing.DrawMeleeChargeBar(
                        Main.spriteBatch,
                        owner.Bottom + new Vector2(0f, 18f),
                        c01,
                        widthPx: 72f,
                        darkColor: PitchBlack,
                        fillColor: MoltenOrange,
                        coreColor: FurnaceGold
                    );
                }
                return false;
            }

            float rt = MathHelper.Clamp(_age / (float)RmbReleaseTicks, 0f, 1f);
            float rFade = 1f - rt * rt;
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, owner.MountedCenter, BladeLength * 1.45f, _bladeAngle, _facing,
                Math.Clamp(MathF.Abs(_bladeAngle - _startAngle), 0.45f, 4.20f), 0f, 1.0f, rFade, 0.52f,
                Projectile.identity * 5.7f, PitchBlack, DarkBurgundy, MoltenOrange
            );

            bool flipR = _facing < 0;
            Vector2 origR = new(60f, flipR ? (tex.Height - 197f) : 197f);
            float rotR = _bladeAngle + (flipR ? -0.7944f : 0.7944f);
            SpriteEffects fxR = flipR ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 posR = Projectile.Center - Main.screenPosition;

            Main.EntitySpriteDraw(tex, posR, null, Color.White, rotR, origR, BladeScale, fxR);
            Main.EntitySpriteDraw(glowTex, posR, null, EffectDrawing.Emission(MoltenOrange, 2.20f), rotR, origR, BladeScale, fxR);
            Main.EntitySpriteDraw(glowTex, posR, null, EffectDrawing.Emission(FurnaceGold, 1.05f * rFade), rotR, origR, BladeScale, fxR);
            return false;
        }

        // ЛКМ: Быстрые крестообразные атаки + горящий чёрно-оранжевым пламенем огромный greatsword!
        float lt = MathHelper.Clamp(_age / (float)LmbDuration, 0f, 1f);
        float env = MathF.Sin(lt * MathHelper.Pi);
        float swept = Math.Clamp(MathF.Abs(_bladeAngle - _startAngle), 0.40f, 3.85f);
        Vector2 pivot = owner.MountedCenter;
        float radius = BladeLength * 1.38f;

        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch, pivot, radius, _bladeAngle, _swingDir, swept,
            _planeRot, _scaleY, env, 0.48f, Projectile.identity * 4.3f + ComboStep * 7.1f,
            PitchBlack, DarkBurgundy, MoltenOrange
        );

        // На 3-м шаге (двойной X) добавляем встречную огненную дугу креста и яркий CrossFlare!
        if (ComboStep == 2)
        {
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot, radius * 0.94f, _aimAngle - (_bladeAngle - _aimAngle), -_swingDir, swept * 0.92f,
                _aimAngle - 0.52f * _facing, _scaleY, env * 0.92f, 0.40f, Projectile.identity * 9.1f,
                PitchBlack, MoltenOrange, FurnaceGold
            );
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: (pivot + _aimAngle.ToRotationVector2() * (BladeLength * 0.95f)) - Main.screenPosition,
                forwardRotation: _aimAngle + 0.52f,
                progress: lt,
                maxLengthPx: 320f,
                maxThicknessPx: 22f,
                darkColor: PitchBlack,
                glowColor: MoltenOrange,
                coreColor: FurnaceGold,
                opacity: env,
                crossRatio: 0.95f
            );
        }

        // Сам меч по дефолту пылает чёрно-оранжевым пламенем вдоль всего лезвия во время взмаха!
        float localAng = _bladeAngle - _planeRot;
        Vector2 projVec = new Vector2(MathF.Cos(localAng), MathF.Sin(localAng) * _scaleY).RotatedBy(_planeRot);
        float visualAngle = projVec.ToRotation();
        Vector2 vDir = visualAngle.ToRotationVector2();
        EffectDrawing.DrawLiquidElementArc(
            Main.spriteBatch,
            worldCenter: pivot + vDir * (BladeLength * 0.58f * projVec.Length()),
            rotation: visualAngle,
            lengthPx: BladeLength * 1.12f * projVec.Length(),
            widthPx: 54f * env,
            opacity: 0.92f * env,
            seed: Projectile.identity * 6.7f,
            darkColor: PitchBlack,
            midColor: DarkBurgundy,
            coreColor: MoltenOrange,
            flowSpeed: 11.5f,
            turbulence: 1.35f,
            heat: 0.72f
        );

        EffectDrawing.DrawWeaponIn25DPlane(
            Main.spriteBatch,
            tex: tex,
            glowTex: glowTex,
            pivotWorld: pivot,
            bladeAngleInPlane: _bladeAngle,
            tipAngle: -0.7944f,
            gripOrigin: new Vector2(60f, 197f),
            uniformScale: BladeScale,
            flipVertically: _swingDir < 0,
            planeRotation: _planeRot,
            scaleY: _scaleY,
            lightColor: Color.White,
            glowPrimaryColor: MoltenOrange,
            glowPrimaryIntensity: 1.95f,
            glowCoreColor: FurnaceGold,
            glowCoreIntensity: 0.92f * env
        );

        return false;
    }
}
