#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Buffs.Righteous;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.NPCs.Righteous;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Righteous;

/// <summary>Святой ответный снаряд Azure Bulwark за каждый 5-й поглощённый выстрел игрока.</summary>
public sealed class AzureRetaliationBoltProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.HallowStar}";
    private float CorruptionRatio => Math.Clamp(Projectile.ai[0], 0f, 1f);

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 150;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Lighting.AddLight(Projectile.Center, 0.35f, 0.78f, 1.0f);

        if (Projectile.ai[1]++ < 40f)
        {
            Player target = Main.player[Player.FindClosest(Projectile.position, Projectile.width, Projectile.height)];
            if (target.active && !target.dead)
            {
                float speed = Projectile.velocity.Length();
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * speed;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.045f);
            }
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        AzurePunisherNpcBase.ApplyRighteousDebuffs(target, CorruptionRatio, baseBrandTicks: 180);

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawAzureSpear(Main.spriteBatch, Projectile.Center, Projectile.rotation, 0.90f);
        return false;
    }
}

/// <summary>
/// Святой полумесяц Azure Bulwark (по стилю и профилю CrescentProfile, размером с самого Bulwark).
/// При контакте с игроком или тайлами взрывается компактным круговым взрывом святой лазурной энергии.
/// </summary>
public sealed class AzureBulwarkCrescentProjectile : ModProjectile
{
    private const int TotalLifetime = 76;
    private const int TrailSamples = 16;

    // Параметры полумесяца в единой модели CrescentProfile
    public static readonly CrescentProfile Profile = new(
        Speed: 14.5f,
        ForwardAcceleration: 0.24f,
        Lifetime: TotalLifetime,
        TileCollision: true,
        Texture: "helluvia01/Content/Assets/Sakura/SlashMain",
        Opacity: 0.98f,
        ArcScale: 2.35f, // ~115 px высота дуги — ровно в рост Azure Bulwark
        StartScale: 0.72f,
        ExpandTicks: 8,
        FadeInTicks: 5,
        FadeOutTicks: 14,
        Light: new Vector3(0.45f, 0.85f, 1.25f),
        Tint: new Color(165, 238, 255),
        GlowTint: new Color(72, 198, 255),
        GlowIntensity: 0.95f,
        TrailStartColor: new Color(85, 212, 255),
        TrailEndColor: new Color(18, 64, 156),
        EdgeTrailColor: new Color(135, 232, 255),
        EdgeTrailOffset: new Vector2(-21f, 20.5f),
        EdgeTrailWidth: 7.5f,
        EdgeTrailLength: 14,
        VibrationStrength: 0.85f
    );

    public override string Texture => "helluvia01/Content/Assets/Sakura/SlashMain";

    private float CorruptionRatio => Math.Clamp(Projectile.ai[0], 0f, 1f);
    private float SizeScale => Projectile.ai[1] > 0.05f ? Projectile.ai[1] : 1.0f;

    private Vector2 _spawnPos;
    private bool _started;
    private bool _detonated;
    private static readonly Vector2[] _wingTrailBuffer = new Vector2[TrailSamples];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = TrailSamples;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLifetime;
    }

    private float CurrentScaleFactor()
    {
        int age = TotalLifetime - Projectile.timeLeft;
        float expand = MathHelper.SmoothStep(0f, 1f, Math.Clamp(age / (float)(Profile.ExpandTicks ?? 8), 0f, 1f));
        float grow = MathHelper.Lerp(Profile.StartScale ?? 0.72f, 1f, expand);
        float shrink = MathHelper.SmoothStep(0f, 1f, Math.Clamp(Projectile.timeLeft / (float)(Profile.FadeOutTicks ?? 14), 0f, 1f));
        return grow * shrink;
    }

    private float CurrentOpacity()
    {
        int age = TotalLifetime - Projectile.timeLeft;
        float fadeIn = Math.Clamp(age / (float)(Profile.FadeInTicks ?? 5), 0f, 1f);
        float fadeOut = Math.Clamp(Projectile.timeLeft / (float)(Profile.FadeOutTicks ?? 14), 0f, 1f);
        return fadeIn * fadeOut;
    }

    public override void AI()
    {
        if (!_started)
        {
            _started = true;
            _spawnPos = Projectile.Center;
            Projectile.timeLeft = TotalLifetime;
        }

        if (Projectile.velocity.LengthSquared() > 0.001f)
            Projectile.velocity += Vector2.Normalize(Projectile.velocity) * (Profile.ForwardAcceleration ?? 0.24f);

        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, (Profile.Light ?? new Vector3(0.45f, 0.85f, 1.25f)) * CurrentOpacity());

            if (Main.rand.NextBool(2))
            {
                Vector2 perp = new(-MathF.Sin(Projectile.rotation), MathF.Cos(Projectile.rotation));
                Vector2 pos = Projectile.Center + perp * Main.rand.NextFloat(-46f, 46f) * SizeScale;
                Dust d = Dust.NewDustPerfect(pos, DustID.DungeonSpirit, -Projectile.velocity * 0.2f, Alpha: 90, Scale: Main.rand.NextFloat(0.9f, 1.35f));
                d.noGravity = true;
            }
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float lifeScale = CurrentScaleFactor();
        if (lifeScale <= 0.15f)
            return false;

        float arcScale = (Profile.ArcScale ?? 2.35f) * SizeScale * lifeScale;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 tangent = new(-dir.Y, dir.X);

        Vector2 nose = Projectile.Center + dir * (6f * arcScale);
        Vector2 tailCenter = Projectile.Center + dir * (-13f * arcScale);
        Vector2 wingOffset = tangent * (21f * arcScale);
        float thickness = 11f * arcScale;

        Vector2 box = targetHitbox.TopLeft();
        Vector2 size = targetHitbox.Size();
        float contact = 0f;

        return Collision.CheckAABBvLineCollision(box, size, tailCenter - wingOffset, nose, thickness, ref contact)
            || Collision.CheckAABBvLineCollision(box, size, nose, tailCenter + wingOffset, thickness, ref contact);
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        AzurePunisherNpcBase.ApplyRighteousDebuffs(target, CorruptionRatio, baseBrandTicks: 180, baseShackleTicks: 150);
        DetonateHolyBurst(Projectile.Center);
        Projectile.Kill();
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        DetonateHolyBurst(Projectile.Center + oldVelocity * 0.35f);
        return true;
    }

    private void DetonateHolyBurst(Vector2 impactWorld)
    {
        if (_detonated)
            return;
        _detonated = true;

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_Death(),
                impactWorld,
                Vector2.Zero,
                ModContent.ProjectileType<AzureBulwarkHolyBurstProjectile>(),
                Math.Max(14, (int)(Projectile.damage * 0.85f)),
                5f,
                Main.myPlayer,
                ai0: CorruptionRatio,
                ai1: 0.68f * SizeScale // Компактный взрыв святой лазурной энергии при контакте полумесяца
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Texture2D crescent = TextureAssets.Projectile[Type].Value;
        float arcScale = (Profile.ArcScale ?? 2.35f) * SizeScale * CurrentScaleFactor();
        float opacity = CurrentOpacity() * (Profile.Opacity ?? 1f);
        int age = TotalLifetime - Projectile.timeLeft;

        // Вспышка при запуске полумесяца
        const int launchFlareTicks = 14;
        if (age < launchFlareTicks && _spawnPos != Vector2.Zero)
        {
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: _spawnPos - Main.screenPosition,
                forwardRotation: Projectile.rotation,
                progress: age / (float)launchFlareTicks,
                maxLengthPx: 74f * (Profile.ArcScale ?? 2.35f) * SizeScale,
                maxThicknessPx: 14f * SizeScale,
                darkColor: new Color(6, 16, 36),
                glowColor: new Color(115, 226, 255),
                coreColor: new Color(246, 252, 255),
                opacity: 0.90f,
                crossRatio: 0.55f
            );
        }

        if (arcScale <= 0.01f || opacity <= 0.01f)
            return false;

        Vector2 direction = Projectile.rotation.ToRotationVector2();
        Vector2 normal = new(-direction.Y, direction.X);
        Vector2 origin = new(crescent.Width * 0.85f, crescent.Height * 0.5f);

        float vib = MathF.Sin(age * 1.65f + Projectile.identity) * 0.025f * Profile.VibrationStrength;
        Vector2 scale = new Vector2(46f / crescent.Width, 49f / crescent.Height) * arcScale * new Vector2(1f + vib, 1f - vib);
        Vector2 drawHead = Projectile.Center - Main.screenPosition + normal * (MathF.Cos(age * 2.5f) * 1.1f);

        // 1. Крыльевые шлейфы через PrimitiveTrailRenderer (как у BladeCrescent)
        Vector2 edgeOffset = Profile.EdgeTrailOffset ?? new Vector2(-21f, 20.5f);
        Color edgeCol = Profile.EdgeTrailColor ?? new Color(135, 232, 255);
        Color tailCol = Profile.TrailEndColor ?? new Color(18, 64, 156);
        int maxSamples = Math.Min(TrailSamples, Profile.EdgeTrailLength ?? 14);
        float baseWidth = (Profile.EdgeTrailWidth ?? 7.5f) * SizeScale;

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 tipLocal = new Vector2(edgeOffset.X, edgeOffset.Y * side) * arcScale;
            int count = 0;
            for (int i = 0; i < maxSamples; i++)
            {
                Vector2 center;
                float rot;
                if (i == 0)
                {
                    center = Projectile.Center;
                    rot = Projectile.rotation;
                }
                else
                {
                    if (age <= i || Projectile.oldPos[i] == Vector2.Zero)
                        break;
                    center = Projectile.oldPos[i] + Projectile.Size * 0.5f;
                    rot = Projectile.oldRot[i];
                }

                float decay = 1f - i / (float)(maxSamples - 1);
                _wingTrailBuffer[count++] = center + (tipLocal * (0.68f + 0.32f * decay)).RotatedBy(rot);
            }

            if (count >= 2)
            {
                var slice = new ArraySegment<Vector2>(_wingTrailBuffer, 0, count);
                PrimitiveTrailRenderer.DrawGradientTrail(slice, baseWidth, edgeCol, tailCol, opacity, headTaper: true);
            }
        }

        // 2. Эхо-копии дуги
        Color trailStart = Profile.TrailStartColor ?? new Color(85, 212, 255);
        for (int i = 6; i >= 1; i--)
        {
            if (age <= i || Projectile.oldPos[i] == Vector2.Zero)
                continue;

            float t = i / 6f;
            float alpha = (1f - t) * (1f - t) * 0.56f * opacity;
            Color col = Color.Lerp(trailStart, tailCol, t);
            Vector2 echo = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
            Main.EntitySpriteDraw(crescent, echo, null, EffectDrawing.Emission(col, alpha),
                Projectile.rotation, origin, scale * (1f - 0.38f * t), SpriteEffects.None, 0f);
        }

        // 3. Основной сияющий святой полумесяц + внутреннее белое ребро
        EffectDrawing.DrawTextureGlow(
            baseTex: crescent,
            glowTex: crescent,
            screenPos: drawHead,
            origin: origin,
            rotation: Projectile.rotation,
            baseScale: scale,
            baseTint: Profile.Tint ?? new Color(165, 238, 255),
            glowTint: Profile.GlowTint ?? new Color(72, 198, 255),
            glowIntensity: (Profile.GlowIntensity ?? 0.95f) * (0.94f + 0.08f * MathF.Sin(age * 0.9f)),
            glowScale: 1.06f,
            opacity: opacity,
            effects: SpriteEffects.None,
            worldPosForLight: Projectile.Center,
            worldLight: Profile.Light
        );

        Main.EntitySpriteDraw(crescent, drawHead + direction * 1.5f, null,
            EffectDrawing.Emission(new Color(246, 252, 255), 0.72f * opacity),
            Projectile.rotation, origin, scale * new Vector2(0.92f, 0.88f), SpriteEffects.None, 0f);

        return false;
    }
}

/// <summary>
/// Круговой взрыв святой лазурной энергии Azure Bulwark (в упор или при взрыве полумесяца):
/// рассеянный свет, выброс ParallaxNeedles и разлетающиеся быстро тающие маленькие CrossFlare.
/// </summary>
public sealed class AzureBulwarkHolyBurstProjectile : ModProjectile
{
    private const int DurationTicks = 28;
    private const int DamageActiveTicks = 7;
    public const float BaseBurstRadiusPx = 152f;

    private struct FlyingCrossFlare
    {
        public Vector2 WorldPos;
        public Vector2 Velocity;
        public float Rotation;
        public float MaxLength;
        public float MaxThickness;
        public int Age;
        public int MaxAge;
        public bool IsGold;
    }

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.RainbowCrystalExplosion}";

    private float CorruptionRatio => Math.Clamp(Projectile.ai[0], 0f, 1f);
    private float BurstScale => Projectile.ai[1] > 0.05f ? Projectile.ai[1] : 1.0f;
    private float EffectiveRadius => BaseBurstRadiusPx * BurstScale;
    private int Age => DurationTicks - Projectile.timeLeft;

    private FlyingCrossFlare[]? _flares;
    private bool _initialized;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = DurationTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool CanHitPlayer(Player target) =>
        Age <= DamageActiveTicks && Vector2.DistanceSquared(Projectile.Center, target.Center) <= EffectiveRadius * EffectiveRadius;

    public override void AI()
    {
        if (!_initialized)
        {
            _initialized = true;
            if (!Main.dedServ)
                InitClientBurst();
        }

        if (!Main.dedServ)
        {
            float fade = 1f - Math.Clamp(Age / (float)DurationTicks, 0f, 1f);
            Lighting.AddLight(Projectile.Center, new Vector3(0.55f, 0.95f, 1.35f) * fade);

            if (_flares != null)
            {
                for (int i = 0; i < _flares.Length; i++)
                {
                    ref FlyingCrossFlare f = ref _flares[i];
                    if (f.Age >= f.MaxAge)
                        continue;

                    f.Age++;
                    f.WorldPos += f.Velocity;
                    f.Velocity *= 0.89f;
                    f.Rotation += 0.04f;
                }
            }
        }
    }

    private void InitClientBurst()
    {
        var pal = EffectDrawing.AzureAmbushPalette.Default;
        float s = BurstScale;

        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = Math.Clamp(0.85f * s, 0.55f, 1.0f) }, Projectile.Center);
        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 0.65f }, Projectile.Center);

        // Выброс ParallaxNeedles в 360°
        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: Projectile.Center,
            count: (int)MathF.Round(34 * s),
            minSpeed: 9f * s,
            maxSpeed: 28f * s,
            glowColor: pal.SeraphAzure,
            coreColor: pal.PureWhite,
            drag: 0.88f,
            minLife: 12,
            maxLife: 24,
            lengthScale: 0.92f * Math.Clamp(s, 0.75f, 1.15f)
        );

        // Разлетающиеся маленькие быстро рассеивающиеся CrossFlare
        int count = Math.Clamp((int)MathF.Round(18 * s), 10, 22);
        _flares = new FlyingCrossFlare[count];
        for (int i = 0; i < count; i++)
        {
            float angle = (MathHelper.TwoPi * i / count) + Main.rand.NextFloat(-0.22f, 0.22f);
            float speed = Main.rand.NextFloat(5.5f, 15.5f) * s;
            _flares[i] = new FlyingCrossFlare
            {
                WorldPos = Projectile.Center + angle.ToRotationVector2() * Main.rand.NextFloat(6f, 22f * s),
                Velocity = angle.ToRotationVector2() * speed,
                Rotation = angle,
                MaxLength = Main.rand.NextFloat(26f, 52f) * Math.Clamp(s, 0.7f, 1.1f),
                MaxThickness = Main.rand.NextFloat(4.2f, 7.6f),
                Age = 0,
                MaxAge = Main.rand.Next(11, 20),
                IsGold = (i % 4) == 0
            };
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        AzurePunisherNpcBase.ApplyRighteousDebuffs(target, CorruptionRatio, baseBrandTicks: 180, baseShackleTicks: 150);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float progress = Math.Clamp(Age / (float)DurationTicks, 0f, 1f);
        EffectDrawing.DrawAzureHolyRadialBurst(Main.spriteBatch, Projectile.Center, EffectiveRadius, progress);

        // Маленькие улетающие и быстро рассеивающиеся CrossFlare
        if (_flares != null)
        {
            var pal = EffectDrawing.AzureAmbushPalette.Default;
            for (int i = 0; i < _flares.Length; i++)
            {
                ref readonly FlyingCrossFlare f = ref _flares[i];
                if (f.Age >= f.MaxAge)
                    continue;

                float t = f.Age / (float)f.MaxAge;
                float fade = MathF.Pow(1f - t, 1.55f);
                Color glow = f.IsGold ? pal.IvoryGold : pal.SeraphAzure;

                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: f.WorldPos - Main.screenPosition,
                    forwardRotation: f.Rotation,
                    progress: t,
                    maxLengthPx: f.MaxLength,
                    maxThicknessPx: f.MaxThickness,
                    darkColor: pal.DeepAbyss,
                    glowColor: glow,
                    coreColor: pal.PureWhite,
                    opacity: 0.92f * fade,
                    crossRatio: 0.78f
                );
            }
        }

        return false;
    }
}

/// <summary>
/// Сверхбыстрая стрела-сгусток Инквизитора из пульсирующей лазурно-белой энергии.
/// При касании тайлов или игрока красиво взрывается компактным лазурно-белым взрывом.
/// </summary>
public sealed class AzureInquisitorBoltProjectile : ModProjectile
{
    private const int TrailSamples = 16;
    private static readonly Vector2[] _trailBuffer = new Vector2[TrailSamples];

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.SkyFracture}";
    private float CorruptionRatio => Math.Clamp(Projectile.ai[0], 0f, 1f);

    private bool _exploded;
    private int _age;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = TrailSamples;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2; // Невероятно быстрый полёт без пролёта сквозь тонкие блоки
        Projectile.timeLeft = 180;
    }

    public override void AI()
    {
        _age++;
        Projectile.rotation = Projectile.velocity.ToRotation();
        Lighting.AddLight(Projectile.Center, 0.52f, 0.90f, 1.25f);

        if (!Main.dedServ && _age % 2 == 0)
        {
            Dust d = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(4f, 4f),
                DustID.DungeonSpirit,
                -Projectile.velocity * 0.14f,
                Alpha: 70,
                Scale: Main.rand.NextFloat(0.75f, 1.15f)
            );
            d.noGravity = true;
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        AzurePunisherNpcBase.ApplyRighteousDebuffs(target, CorruptionRatio, baseBrandTicks: 330, baseShackleTicks: 240);
        SpawnImpactBurst(Projectile.Center);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        SpawnImpactBurst(Projectile.Center + oldVelocity * 0.25f);
        return true;
    }

    private void SpawnImpactBurst(Vector2 worldPos)
    {
        if (_exploded)
            return;
        _exploded = true;

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_Death(),
                worldPos,
                Vector2.Zero,
                ModContent.ProjectileType<AzureInquisitorShotVfxProjectile>(),
                0,
                0f,
                Main.myPlayer,
                ai0: 1f, // Mode 1 = взрыв стрелы при касании тайлов / цели
                ai1: Projectile.rotation
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        var pal = EffectDrawing.AzureAmbushPalette.Default;

        // Гладкий лазурно-белый энергетический шлейф за стрелой
        int count = 0;
        _trailBuffer[count++] = Projectile.Center;
        for (int i = 1; i < TrailSamples; i++)
        {
            if (Projectile.oldPos[i] == Vector2.Zero)
                break;
            _trailBuffer[count++] = Projectile.oldPos[i] + Projectile.Size * 0.5f;
        }

        if (count >= 2)
        {
            var slice = new ArraySegment<Vector2>(_trailBuffer, 0, count);
            PrimitiveTrailRenderer.DrawGradientTrail(slice, 13f, pal.SeraphAzure, pal.SanctumBlue * 0.2f, opacity: 0.78f, headTaper: false);
            PrimitiveTrailRenderer.DrawGradientTrail(slice, 4.8f, pal.PureWhite, pal.SeraphAzure, opacity: 0.92f, headTaper: false);
        }

        EffectDrawing.DrawInquisitorEnergyArrow(Main.spriteBatch, Projectile.Center, Projectile.rotation, _age, opacity: 1f);
        return false;
    }
}

/// <summary>
/// Служебный VFX-прожектайл Инквизитора:
/// ai[0] == 0 -> выстрел из арбалета (shockwave + мини-взрыв на дуле + мощный выброс партиклов назад за спину).
/// ai[0] == 1 -> красивый лазурно-белый взрыв стрелы при касании тайлов/цели.
/// </summary>
public sealed class AzureInquisitorShotVfxProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.SkyFracture}";

    private bool IsImpactMode => Projectile.ai[0] > 0.5f;
    private float AimAngle => Projectile.ai[1];
    private int MaxLife => IsImpactMode ? 18 : 16;
    private int Age => MaxLife - Projectile.timeLeft;

    private bool _started;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 18;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (!_started)
        {
            _started = true;
            Projectile.timeLeft = MaxLife;

            if (!Main.dedServ)
            {
                if (IsImpactMode)
                    EmitImpactParticles();
                else
                    EmitMuzzleAndBackRecoilParticles();
            }
        }

        if (!Main.dedServ)
        {
            float fade = 1f - Math.Clamp(Age / (float)MaxLife, 0f, 1f);
            Lighting.AddLight(Projectile.Center, new Vector3(0.45f, 0.88f, 1.30f) * fade);
        }
    }

    private void EmitMuzzleAndBackRecoilParticles()
    {
        var pal = EffectDrawing.AzureAmbushPalette.Default;
        Vector2 forward = AimAngle.ToRotationVector2();
        float backAngle = AimAngle + MathHelper.Pi;
        Vector2 backOrigin = Projectile.Center - forward * 24f; // Сразу за спиной Инквизитора

        // Мощный веер ParallaxNeedles назад за спину Инквизитора
        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: backOrigin,
            count: 26,
            minSpeed: 12f,
            maxSpeed: 32f,
            glowColor: pal.SeraphAzure,
            coreColor: pal.PureWhite,
            drag: 0.88f,
            minLife: 10,
            maxLife: 20,
            lengthScale: 1.05f,
            coneAngle: backAngle,
            coneSpread: 0.78f
        );

        // Дополнительный веер стилизованных частиц ParticleSystem назад за спину
        ParticleSystemStyle azureNeedle = new()
        {
            Shape = ParticleShape.Needle,
            DarkColor = pal.DeepAbyss,
            MainColor = pal.SeraphAzure,
            CoreColor = pal.PureWhite,
            Lifetime = 16,
            Drag = 0.90f,
            Scale = 0.95f
        };

        ParticleSystemStyle azureStar = new()
        {
            Shape = ParticleShape.StarShard,
            DarkColor = pal.DeepAbyss,
            MainColor = pal.SeraphAzure,
            CoreColor = pal.PureWhite,
            AlignToVelocity = false,
            AngularVelocity = 0.16f,
            BloomHalo = true,
            Lifetime = 15,
            Drag = 0.88f,
            Scale = 0.72f
        };

        for (int i = 0; i < 16; i++)
        {
            float a = backAngle + Main.rand.NextFloat(-0.68f, 0.68f);
            float spd = Main.rand.NextFloat(7f, 21f);
            ParticleSystem.Spawn(
                i % 3 == 0 ? azureStar : azureNeedle,
                backOrigin + Main.rand.NextVector2Circular(6f, 6f),
                a.ToRotationVector2() * spd,
                scaleMult: Main.rand.NextFloat(0.65f, 1.15f)
            );
        }

        // Пыль отдачи назад и резкая искра вперёд
        for (int i = 0; i < 14; i++)
        {
            float a = backAngle + Main.rand.NextFloat(-0.62f, 0.62f);
            Dust d = Dust.NewDustPerfect(
                backOrigin,
                i % 3 == 0 ? DustID.IceTorch : DustID.DungeonSpirit,
                a.ToRotationVector2() * Main.rand.NextFloat(6f, 17f),
                Alpha: 50,
                Scale: Main.rand.NextFloat(1.0f, 1.65f)
            );
            d.noGravity = true;
        }
    }

    private void EmitImpactParticles()
    {
        var pal = EffectDrawing.AzureAmbushPalette.Default;
        SoundEngine.PlaySound(SoundID.Item10 with { Pitch = 0.45f, Volume = 0.72f }, Projectile.Center);

        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: Projectile.Center,
            count: 16,
            minSpeed: 7f,
            maxSpeed: 20f,
            glowColor: pal.SeraphAzure,
            coreColor: pal.PureWhite,
            drag: 0.87f,
            minLife: 9,
            maxLife: 17,
            lengthScale: 0.78f
        );

        for (int i = 0; i < 12; i++)
        {
            Vector2 v = Main.rand.NextVector2Circular(7.5f, 7.5f);
            Dust d = Dust.NewDustPerfect(Projectile.Center, i % 2 == 0 ? DustID.DungeonSpirit : DustID.IceTorch, v, Alpha: 60, Scale: Main.rand.NextFloat(0.95f, 1.45f));
            d.noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float progress = Math.Clamp(Age / (float)MaxLife, 0f, 1f);
        if (IsImpactMode)
            EffectDrawing.DrawInquisitorBoltImpactBurst(Main.spriteBatch, Projectile.Center, progress);
        else
            EffectDrawing.DrawInquisitorShotMuzzleBlast(Main.spriteBatch, Projectile.Center, AimAngle, progress);

        return false;
    }
}

/// <summary>Алхимическая колба Инквизитора с эффектом от уровня Корапта игрока.</summary>
public sealed class AzureAlchemicalPhialProjectile : ModProjectile
{
    public const float BlastRadiusPx = 128f;
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ToxicFlask}";
    private float FallbackCorruption => Math.Clamp(Projectile.ai[0], 0f, 1f);

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = true;
        Projectile.timeLeft = 58;
    }

    public override void AI()
    {
        Projectile.velocity.Y += 0.24f;
        Projectile.rotation += 0.18f * MathF.Sign(Projectile.velocity.X);
        Lighting.AddLight(Projectile.Center, 0.30f, 0.85f, 0.95f);
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Pitch = 0.2f, Volume = 1.0f }, Projectile.Center);
            for (int i = 0; i < 24; i++)
            {
                Vector2 v = Main.rand.NextVector2Circular(6.5f, 6.5f);
                Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.DungeonSpirit, v, Alpha: 90, Scale: 1.35f);
                d.noGravity = true;
            }
        }

        float radSq = BlastRadiusPx * BlastRadiusPx;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || Vector2.DistanceSquared(Projectile.Center, p.Center) > radSq)
                continue;

            float c = p.TryGetModPlayer(out RighteousnessPlayer rp) ? rp.CorruptionRatio : FallbackCorruption;
            ApplyCorruptionScaledPhialEffect(p, c);
        }
    }

    private static void ApplyCorruptionScaledPhialEffect(Player target, float corruptionRatio)
    {
        if (corruptionRatio >= 0.94f)
        {
            target.AddBuff(ModContent.BuffType<AzureStuporDebuff>(), 82);
            target.AddBuff(ModContent.BuffType<AzureBlindnessDebuff>(), 240);
        }
        else if (corruptionRatio >= 0.69f)
        {
            target.AddBuff(ModContent.BuffType<AzurePolymorphDebuff>(), 156);
        }
        else if (corruptionRatio >= 0.39f)
        {
            target.AddBuff(ModContent.BuffType<AzureDisarmDebuff>(), 144);
            target.AddBuff(ModContent.BuffType<AzureBlindnessDebuff>(), 120);
        }
        else
        {
            target.AddBuff(ModContent.BuffType<AzureBlindnessDebuff>(), 180);
        }
    }
}
