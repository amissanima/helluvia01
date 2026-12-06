using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class BladeCrescent : ModProjectile
{
    public override string Name => "SakuraCrescent";

    private MeleeWeaponProfile Profile => MeleeWeaponProfile.For((int)Projectile.ai[2]);
    private CrescentProfile Shot => Profile?.Crescent;
    private int Lifetime => Math.Max(1, Shot?.Lifetime ?? 84);
    private bool started;
    private const int TrailSamples = 24;

    private bool bloomed;

    public override string Texture => "helluvia01/Content/Assets/Sakura/SlashMain";

    public override void SetStaticDefaults()
    {
    ProjectileID.Sets.TrailCacheLength[Type] = TrailSamples;
    ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
    Projectile.width = Projectile.height = 20;
    Projectile.friendly = true;
    Projectile.DamageType = DamageClass.Melee;
    Projectile.penetrate = 1;
    Projectile.usesLocalNPCImmunity = true;
    Projectile.localNPCHitCooldown = -1;
    Projectile.ignoreWater = true;
    Projectile.tileCollide = true;
    Projectile.timeLeft = 84;
    }

    private float CurrentScaleFactor()
    {
        int age = Lifetime - Projectile.timeLeft;
        float expandT = Shot?.ExpandTicks is > 0
            ? MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(age / (float)Shot.ExpandTicks.Value, 0f, 1f))
            : 1f;
        float grow = MathHelper.Lerp(Shot?.StartScale ?? 1f, 1f, expandT);

        float shrink = Shot?.FadeOutTicks is > 0
            ? MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(Projectile.timeLeft / (float)Shot.FadeOutTicks.Value, 0f, 1f))
            : 1f;

        return grow * shrink;
    }

    private float CurrentOpacity()
    {
        int age = Lifetime - Projectile.timeLeft;
        float fadeIn = Shot?.FadeInTicks is > 0
            ? MathHelper.Clamp(age / (float)Shot.FadeInTicks.Value, 0f, 1f)
            : 1f;
        float fadeOut = Shot?.FadeOutTicks is > 0
            ? MathHelper.Clamp(Projectile.timeLeft / (float)Shot.FadeOutTicks.Value, 0f, 1f)
            : 1f;

        return fadeIn * fadeOut;
    }

    public override void AI()
    {
        if (Shot == null) { Projectile.Kill(); return; }
        Texture2D crescentTex = Shot.Texture is string path ? EffectDrawing.Texture(path).Value : TextureAssets.Projectile[Type].Value;
        var geom = GetGeometry(crescentTex, Shot.Texture ?? Name);
        if (!started)
        {
            Projectile.timeLeft = Lifetime;
            Projectile.tileCollide = Shot.TileCollision ?? true;
            Projectile.penetrate = Shot.Penetrate ?? 1;
            Projectile.localNPCHitCooldown = Shot.HitCooldown ?? -1;
            started = true;
        }
        int baseTileSize = Shot.Hitbox?.TileHitboxSize ?? 20;
        int targetSize = Math.Max(8, (int)MathF.Round(baseTileSize * CurrentScaleFactor()));
        if (Projectile.width != targetSize)
            Projectile.Resize(targetSize, targetSize);

        if (Shot.ForwardAcceleration is float accel && accel != 0f && Projectile.velocity.LengthSquared() > 0.001f)
            Projectile.velocity += Vector2.Normalize(Projectile.velocity) * accel;

        Projectile.velocity += Shot.Acceleration ?? Vector2.Zero;
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Main.dedServ)
            return;

        if (Shot.Light is Vector3 light)
            Lighting.AddLight(Projectile.Center, light * CurrentOpacity());

       using var style = BladeParticles.Use(Profile.Particles);
        if (Profile.Particles != null)
            BladeParticles.Flight(Projectile.Center, Projectile.velocity);

        if (Shot.FlightDust is CrescentDustProfile dust)
            SpawnFlightDust(dust, geom);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float lifeScale = CurrentScaleFactor();
        if (lifeScale <= 0.15f)
            return false;

        CrescentHitbox hb = Shot?.Hitbox ?? new CrescentHitbox();
        float mult = lifeScale * (hb.ScaleWithArc ? Math.Max(0f, Shot?.ArcScale ?? 1f) : 1f);
        if (mult <= 0.05f)
            return false;

        Vector2 direction = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 tangent = new(-direction.Y, direction.X);

        Vector2 nose = Projectile.Center + (hb.NoseOffset * mult) * direction;
        Vector2 tailCenter = Projectile.Center + (hb.TailOffset * mult) * direction;
        Vector2 wingOffset = tangent * (hb.HalfWidth * mult);
        float thickness = hb.Thickness * mult;

        Vector2 box = targetHitbox.TopLeft();
        Vector2 size = targetHitbox.Size();
        float contact = 0f;

        return Collision.CheckAABBvLineCollision(box, size, tailCenter - wingOffset, nose, thickness, ref contact)
            || Collision.CheckAABBvLineCollision(box, size, nose, tailCenter + wingOffset, thickness, ref contact);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
{
    int itemType = (int)Projectile.ai[2];
    MeleeHitEffects.OnHit(Projectile, target, hit, itemType);
    Vector2 contact = Vector2.Clamp(Projectile.Center, target.Hitbox.TopLeft(), target.Hitbox.BottomRight());

    if (Shot?.BloomOnHit == true)
        SpawnBloom(contact, target.whoAmI + 1);

    if (Shot?.ImpactSlash is { } slash && Projectile.owner == Main.myPlayer)
    {
        float targetSpan = Math.Max(target.width, target.height) * 0.65f;
        float finalLength = slash.Length + targetSpan;
        float angle = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation()
            + Main.rand.NextFloat(-slash.AngleJitter, slash.AngleJitter);

        int slashIdx = Projectile.NewProjectile(
            Projectile.GetSource_OnHit(target),
            target.Center,
            Vector2.Zero,
            ModContent.ProjectileType<CrescentImpactSlash>(),
            0, 0f, Projectile.owner,
            ai0: itemType,
            ai1: target.whoAmI,
            ai2: finalLength
        );

        if (slashIdx >= 0 && slashIdx < Main.maxProjectiles)
            Main.projectile[slashIdx].rotation = angle;
    }
}
    

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
    if (!bloomed && Shot?.BloomOnTile == true)
        {
            bloomed = true;
            SpawnBloom(Projectile.Center + oldVelocity, 0);
        }
    return true;
    }

    private void SpawnBloom(Vector2 center, int struckNpc)
    {
    if (Projectile.owner != Main.myPlayer)
        return;

    Projectile.NewProjectile(Projectile.GetSource_FromThis(), center, Vector2.Zero,
        ModContent.ProjectileType<BladeBloom>(), (int)(Projectile.damage * (Shot.BloomDamage ?? 1f)),
        Projectile.knockBack, Projectile.owner, struckNpc, Projectile.rotation, Projectile.ai[2]);
    }


    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || timeLeft > 0)
            return;
            if (Projectile.owner == Main.myPlayer && Profile?.Crescent?.DeathFlash is { } deathFlash)
{
            float rot = deathFlash.InheritProjectileAngle ? Projectile.rotation : 0f;
            int idx = Projectile.NewProjectile(
                Projectile.GetSource_Death(),
                Projectile.Center,
                Vector2.Zero,
                ModContent.ProjectileType<CrescentEndFlash>(),
                0,
                0f,
                Projectile.owner,
                ai0: (int)Projectile.ai[2]
            );
            if (idx >= 0 && idx < Main.maxProjectiles)
                Main.projectile[idx].rotation = rot;
        }

        int count = Math.Max(0, Shot?.EndParticleCount ?? 5);
        if (count == 0)
            return;

        if (Shot?.EndParticle is string endTex)
        {
            using var style = BladeParticles.Use(new ParticleStyle(
                Texture: endTex,
                Tint: Shot.Tint ?? Color.White,
                Scale: 1.15f,
                Lifetime: Shot?.EndParticleLifetime ?? 18f));
            BladeParticles.Burst(Projectile.Center, count);
        }
        else if (Profile?.Particles != null)
        {
            using var style = BladeParticles.Use(Profile.Particles);
            BladeParticles.Burst(Projectile.Center, Shot?.EndParticleCount ?? 8);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Shot == null)
            return false;

        Texture2D crescent = Shot.Texture is string path ? EffectDrawing.Texture(path).Value : TextureAssets.Projectile[Type].Value;
        var geom = GetGeometry(crescent, Shot.Texture ?? Name);
        Texture2D ribbon = Shot.Ribbon is string ribbonPath ? EffectDrawing.Texture(ribbonPath).Value : null;
        Vector2 direction = Projectile.rotation.ToRotationVector2();
        Vector2 normal = new(-direction.Y, direction.X);
        Vector2 head = Projectile.Center - Main.screenPosition;
        Vector2 origin = new(crescent.Width * .85f, crescent.Height * .5f);

        float arcScale = Math.Max(0f, Shot?.ArcScale ?? 1f) * CurrentScaleFactor();
        float opacity = CurrentOpacity();
        if (arcScale <= 0.005f || opacity <= 0.005f)
            return false;

        Vector2 scale = new Vector2(46f / crescent.Width, 49f / crescent.Height) * arcScale;
        int age = Lifetime - Projectile.timeLeft;
        float phase = age * .27f + Projectile.identity;

        // Кастомный красно-чёрный (или любой двухцветный) прозрачный шлейф за снарядом
        if (Shot?.EdgeTrailColor is Color edgeColor)
            DrawEdgeTrails(edgeColor, arcScale, opacity, age, geom);

        // Кастомный красно-чёрный (или любой двухцветный) прозрачный шлейф за снарядом
        if (Shot?.TrailStartColor is Color trailStart)
        {
            Color trailEnd = Shot.TrailEndColor ?? Color.Transparent;
            int maxTrail = Math.Min(TrailSamples, 7);
            for (int i = maxTrail - 1; i >= 1; i--)
            {
                if (age <= i || Projectile.oldPos[i] == Vector2.Zero)
                    continue;

                float t = i / (float)maxTrail;
                float trailAlpha = (1f - t) * (1f - t) * 0.62f * opacity;
                Color trailColor = Color.Lerp(trailStart, trailEnd, t);
                Vector2 echo = Projectile.oldPos[i] + Projectile.Size * .5f - Main.screenPosition;

                Main.EntitySpriteDraw(crescent, echo, null, EffectDrawing.Surface(trailColor, trailAlpha),
                    Projectile.rotation, origin, scale * (1f - 0.45f * t), SpriteEffects.None);
            }
        }
        else
        {
            // Стандартный волновой эхо-след для SakuraKatana
            for (int i = 6; i >= 2; i -= 2)
            {
                if (age <= i || Projectile.oldPos[i] == Vector2.Zero)
                    continue;

                float strength = 1f - i / 8f;
                Vector2 echo = Projectile.oldPos[i] + Projectile.Size * .5f - Main.screenPosition;
                echo += normal * (3.5f * MathF.Sin(phase - i * .5f));
                Main.EntitySpriteDraw(crescent, echo, null, EffectDrawing.Emission(Profile?.SheenColor ?? new Color(199, 139, 238), .25f * strength),
                    Projectile.rotation, origin, scale * (.52f + .4f * strength), SpriteEffects.None);
            }
        }

        Color mainTint = Shot?.Tint ?? new Color(232, 186, 242);
        Texture2D? glowTex = Shot?.GlowTexture is string glowPath
            ? EffectDrawing.Texture(glowPath).Value
            : crescent;

        var crescentStyle = Shot?.GlowStyle ?? new EffectDrawing.GlowStyleProfile(
            PrimaryColor: Shot?.GlowTint ?? new Color(243, 144, 215),
            SecondaryColor: Shot?.EdgeTrailColor ?? default,
            Intensity: Shot?.GlowIntensity ?? (Shot?.GlowTexture != null ? 1.0f : 0.42f),
            Spread: 0.35f,
            BloomOpacity: 0.25f,
            WorldLight: Shot?.Light
        );

        EffectDrawing.DrawWithGlow(
            crescent,
            glowTex,
            head,
            origin,
            Projectile.rotation,
            scale,
            mainTint,
            crescentStyle,
            opacity * (Shot?.Opacity ?? 1f),
            SpriteEffects.None,
            Projectile.Center
        );
        
        if (ribbon != null)
        {
            float length = 38f + 81f * MathHelper.Clamp(age / 6f, 0f, 1f);
            Main.EntitySpriteDraw(ribbon, head + direction * 3f, null, Color.White * opacity,
                Projectile.rotation, ribbon.Size() * new Vector2(.91f, .50f), new Vector2(length / ribbon.Width, 35f / ribbon.Height),
                SpriteEffects.None);
        }
        if (Shot?.Shockwave is { Color: Color waveColor } wave)
            DrawShockwave(wave, waveColor, crescent, head, origin, scale, direction, arcScale, opacity, age);
        if (Shot?.EdgeSparkTexture is string && Shot.EdgeSparkColor is Color sparkColor)
            DrawEdgeSparks(sparkColor, arcScale, opacity, age);

        return false;
    }
    private static readonly Vector2[] _wingPointsBuffer = new Vector2[TrailSamples];

    private void DrawEdgeTrails(Color edgeColor, float arcScale, float opacity, int age, CrescentGeometry geom)
    {
        int maxSamples = Math.Clamp(Shot?.EdgeTrailLength ?? 18, 3, TrailSamples);
        float baseWidth = (Shot?.EdgeTrailWidth ?? 6f) * MathF.Min(arcScale * 0.25f, 1.35f);
        Color endColor = Shot?.TrailEndColor ?? (edgeColor * 0.15f);

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 baseTip = Shot?.EdgeTrailOffset is Vector2 customOffset
                ? new Vector2(customOffset.X, customOffset.Y * side) * arcScale
                : (side < 0 ? geom.TopWingTip : geom.BottomWingTip) * arcScale;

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

                float t = i / (float)(maxSamples - 1);
                float decay = 1f - t;
                float scaleRatio = 0.65f + 0.35f * decay;
                _wingPointsBuffer[count++] = center + (baseTip * scaleRatio).RotatedBy(rot);
            }

            if (count >= 2)
            {
                var slice = new ArraySegment<Vector2>(_wingPointsBuffer, 0, count);
                PrimitiveTrailRenderer.DrawGradientTrail(slice, baseWidth, edgeColor, endColor, opacity, headTaper: true);
            }
        }
    }
    private void DrawEdgeSparks(Color sparkColor, float arcScale, float opacity, int age)
    {
        float fadeInTicks = Shot?.EdgeSparkFadeInTicks ?? 15f;
        float ramp = fadeInTicks > 0f
            ? MathHelper.Clamp(age / fadeInTicks, 0f, 1f)
            : 1f;

        float intensity = MathHelper.SmoothStep(0f, 1f, ramp) * opacity;
        if (intensity <= 0.01f)
            return;

        if (string.IsNullOrEmpty(Shot?.EdgeSparkTexture))
            return;

        Texture2D starTex = EffectDrawing.Texture(Shot.EdgeSparkTexture).Value;
        Vector2 origin = starTex.Size() * 0.5f;

        Color coreColor = Shot?.EdgeSparkCoreColor ?? new Color(255, 235, 240);
        float baseScale = (Shot?.EdgeSparkScale ?? 1f) * MathF.Min(arcScale * 0.35f, 1.6f);

        // 5 узлов вдоль дуги полумесяца: концы крыльев (-1, 1), плечи (-0.52, 0.52) и центральное острие (0)
        ReadOnlySpan<float> arcNodes = [-1f, -0.52f, 0f, 0.52f, 1f];
        ReadOnlySpan<float> nodeWeights = [0.62f, 0.82f, 1.18f, 0.82f, 0.62f];

        // Посадка звёзд точно по контуру светлой режущей кромки
        float noseX = 0.5f * arcScale;
        float tailX = -14.5f * arcScale;
        float halfSpanY = 19.5f * arcScale;

        for (int i = 0; i < arcNodes.Length; i++)
        {
            float u = arcNodes[i]; // от -1 до +1 вдоль высоты полумесяца
            float weight = nodeWeights[i];

            // Параболическая дуга режущей кромки в локальных координатах снаряда
            float localX = MathHelper.Lerp(noseX, tailX, u * u);
            float localY = u * halfSpanY;
            Vector2 worldPos = Projectile.Center + new Vector2(localX, localY).RotatedBy(Projectile.rotation);
            Vector2 screenPos = worldPos - Main.screenPosition;

            // Касательная к дуге в данной точке + лёгкая пульсация
            float tangentAngle = Projectile.rotation + u * 0.55f;
            float pulse = 0.9f + 0.14f * MathF.Sin(age * 0.45f + i * 1.3f);
            float s = baseScale * weight * intensity * pulse;

            // 1. Внешний тёмно-красный ореол (вытянутый крест)
            Main.EntitySpriteDraw(
                starTex,
                screenPos,
                null,
                EffectDrawing.Emission(sparkColor, 0.85f * intensity),
                tangentAngle,
                origin,
                new Vector2(s * 1.45f, s * 0.95f),
                SpriteEffects.None,
                0f
            );

            // 2. Диагональный отблеск (как у Terra Blade на скриншоте)
            Main.EntitySpriteDraw(
                starTex,
                screenPos,
                null,
                EffectDrawing.Emission(sparkColor, 0.45f * intensity),
                tangentAngle + MathHelper.PiOver4,
                origin,
                s * 0.72f,
                SpriteEffects.None,
                0f
            );

            // 3. Яркое ало-белое ядро в центре звезды
            Main.EntitySpriteDraw(
                starTex,
                screenPos,
                null,
                EffectDrawing.Emission(coreColor, 0.95f * intensity),
                tangentAngle,
                origin,
                s * 0.52f,
                SpriteEffects.None,
                0f
            );
        }
    }
    private void DrawShockwave(ShockwaveProfile wave, Color waveColor, Texture2D defaultTex,
    Vector2 head, Vector2 defaultOrigin, Vector2 baseScale, Vector2 direction,
    float arcScale, float opacity, int age)
    
    {
    Texture2D tex = wave.Texture is string path ? EffectDrawing.Texture(path).Value : defaultTex;
    Vector2 origin = wave.Texture != null ? new Vector2(tex.Width * 0.85f, tex.Height * 0.5f) : defaultOrigin;

    // Лёгкая вибрация фронта в полёте
    float speedFactor = MathHelper.Clamp(Projectile.velocity.Length() / 16f, 0.4f, 1.5f);
    float pulse = 0.92f + 0.08f * MathF.Sin(age * 0.65f);

    float offset = wave.ForwardOffset * arcScale * pulse;
    Vector2 wavePos = head + direction * offset;

    Vector2 deform = wave.Scale ?? new Vector2(0.55f, 1.12f);
    Vector2 waveScale = baseScale * deform;

    float alpha = wave.Opacity * opacity * speedFactor;
    Color drawColor = wave.Emission
        ? EffectDrawing.Emission(waveColor, alpha)
        : EffectDrawing.Surface(waveColor, alpha);

    Main.EntitySpriteDraw(tex, wavePos, null, drawColor,
        Projectile.rotation, origin, waveScale, SpriteEffects.None);
    }

    private readonly record struct CrescentGeometry(
        Vector2 TopWingTip,        // Реальный кончик верхнего крыла при ArcScale = 1
        Vector2 BottomWingTip,     // Реальный кончик нижнего крыла при ArcScale = 1
        Vector2[] EdgeSamples,     // Точки вдоль передней кромки (u от -1 до 1) при ArcScale = 1
        float Depth,               // Глубина изгиба дуги (NoseX - TailX)
        float HalfSpanY            // Полуразмах по высоте
    );

    private static readonly System.Collections.Generic.Dictionary<string, CrescentGeometry> GeometryCache = new();

   private static CrescentGeometry GetGeometry(Texture2D tex, string cacheKey)
    {
        if (GeometryCache.TryGetValue(cacheKey, out var cached))
            return cached;

        int w = tex.Width;
        int h = tex.Height;
        Color[] pixels = new Color[w * h];
        tex.GetData(pixels);

        int minX = w, maxX = 0, minY = h, maxY = 0;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (pixels[y * w + x].A > 35)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX <= minX || maxY <= minY)
        {
            var fallback = new CrescentGeometry(new Vector2(-18f, -18f), new Vector2(-18f, 18f), new[] { Vector2.Zero }, 14f, 18f);
            GeometryCache[cacheKey] = fallback;
            return fallback;
        }

        float originX = w * 0.85f;
        float originY = h * 0.5f;
        float normX = 46f / w;
        float normY = 49f / h;

        // Точный поиск кончика верхнего (minY) и нижнего (maxY) рога по самым крайним непрозрачным пикселям
        int band = Math.Max(1, (maxY - minY) / 28);
        int topX = maxX, botX = maxX;
        for (int y = minY; y <= Math.Min(maxY, minY + band); y++)
            for (int x = minX; x <= maxX; x++)
                if (pixels[y * w + x].A > 50 && x < topX) topX = x;

        for (int y = Math.Max(minY, maxY - band); y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
                if (pixels[y * w + x].A > 50 && x < botX) botX = x;

        // Если крайний пиксель ушёл в оторванную искру, берём самый правый пиксель в верхней/нижней строке дуги
        int topRightX = minX, botRightX = minX;
        for (int y = minY; y <= Math.Min(maxY, minY + band); y++)
            for (int x = minX; x <= maxX; x++)
                if (pixels[y * w + x].A > 80 && x > topRightX) topRightX = x;

        for (int y = Math.Max(minY, maxY - band); y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
                if (pixels[y * w + x].A > 80 && x > botRightX) botRightX = x;

        Vector2 topWing = new((topRightX - originX) * normX, (minY - originY) * normY);
        Vector2 botWing = new((botRightX - originX) * normX, (maxY - originY) * normY);

        // Собираем 21 точку строго по передней (правой) режущей кромке
        const int sampleCount = 21;
        Vector2[] edgeSamples = new Vector2[sampleCount];
        float noseX = -999f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)(sampleCount - 1);
            int y = (int)MathHelper.Lerp(minY + 1, maxY - 1, t);
            int frontX = maxX;
            for (int x = maxX; x >= minX; x--)
            {
                if (pixels[y * w + x].A > 65)
                {
                    frontX = x;
                    break;
                }
            }
            float lx = (frontX - originX) * normX;
            float ly = (y - originY) * normY;
            if (lx > noseX) noseX = lx;
            edgeSamples[i] = new Vector2(lx, ly);
        }

        float avgTailX = (topWing.X + botWing.X) * 0.5f;
        float depth = Math.Max(6f, noseX - avgTailX);
        float halfSpanY = ((maxY - minY) * 0.5f) * normY;

        var result = new CrescentGeometry(topWing, botWing, edgeSamples, depth, halfSpanY);
        GeometryCache[cacheKey] = result;
        return result;
    }

  private void SpawnFlightDust(CrescentDustProfile cfg, CrescentGeometry geom)
    {
        float arcScale = Math.Max(0f, Shot?.ArcScale ?? 1f) * CurrentScaleFactor();
        if (arcScale <= 0.1f || geom.EdgeSamples.Length == 0)
            return;

        float depth = geom.Depth * arcScale;
        float halfSpanY = geom.HalfSpanY * arcScale;
        float projSpeed = Projectile.velocity.Length();

        for (int i = 0; i < cfg.CountPerTick; i++)
        {
            // Концентрируем спавн ближе к центру и плечам дуги
            float raw = Main.rand.NextFloat(-1f, 1f);
            float u = MathF.Sign(raw) * MathF.Pow(MathF.Abs(raw), 0.78f);

            float samplePosF = (u * 0.5f + 0.5f) * (geom.EdgeSamples.Length - 1);
            int idx0 = Math.Clamp((int)samplePosF, 0, geom.EdgeSamples.Length - 1);
            int idx1 = Math.Clamp(idx0 + 1, 0, geom.EdgeSamples.Length - 1);
            Vector2 localSample = Vector2.Lerp(geom.EdgeSamples[idx0], geom.EdgeSamples[idx1], samplePosF - idx0) * arcScale;

            Vector2 spawnPos = Projectile.Center + localSample.RotatedBy(Projectile.rotation);

            // 1. Касательная к контуру лезвия, направленная НАЗАД к кончикам рогов (обтекание дуги)
            // Для параболы x = -depth * u^2, y = halfSpanY * u касательная назад: (-2 * depth * |u|, halfSpanY * sign(u))
            float signU = u >= 0f ? 1f : -1f;
            Vector2 tangentBack = new(-2f * depth * MathF.Abs(u), halfSpanY * signU);
            if (tangentBack.LengthSquared() < 0.001f)
                tangentBack = new Vector2(-0.2f, signU);
            tangentBack.Normalize();

            // 2. Внешний отжим от кромки в стороны (чтобы шлейф мягко расширялся, а не схлопывался)
            Vector2 outward = new Vector2(0.15f, u * 1.15f).SafeNormalize(Vector2.UnitY * signU);

            // Смешиваем касательное обтекание (72%) и мягкий разлет в стороны (28%)
            Vector2 localFlow = Vector2.Normalize(tangentBack * 0.72f + outward * 0.28f);
            Vector2 worldFlow = localFlow.RotatedBy(Projectile.rotation);

            // Скорость обтекания частично зависит от скорости полета, чтобы на разгоне клинок сильнее "резал" пыль
            float slipSpeed = Main.rand.NextFloat(cfg.SpreadSpeed * 0.65f, cfg.SpreadSpeed * 1.2f) + projSpeed * 0.14f;
            Vector2 dustVel = Projectile.velocity * cfg.VelocityInherit
                + worldFlow * slipSpeed
                + Main.rand.NextVector2Circular(0.25f, 0.25f);

            Dust d = Dust.NewDustPerfect(
                spawnPos,
                cfg.DustType,
                dustVel,
                Alpha: 85,
                Scale: cfg.Scale * Main.rand.NextFloat(0.85f, 1.2f)
            );
            d.noGravity = cfg.NoGravity;
            d.fadeIn = 0.75f;
        }
    }
    /// Рисует чёткую Glow-маску с процедурным мягким ореолом 
  
}