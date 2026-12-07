#nullable enable
using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class BladeBloom : ModProjectile
{
    public override string Name => "SakuraBloom";

    private BloomProfile? Style => MeleeWeaponProfile.For((int)Projectile.ai[2])?.Crescent?.Bloom;
    private int Radius => Math.Clamp((int)(Style?.Radius ?? 55), 1, 2048);
    private int Duration => Math.Max(1, Style?.Lifetime ?? 39);
    private int ImplosionTicks => Math.Clamp(Style?.ImplosionTicks ?? 0, 0, Duration - 1);
    private bool started;
    private int Age => Duration - Projectile.timeLeft;

    private struct BloomSpike
    {
        public float AngleOffset;
        public float LengthMult;
        public float WidthMult;
        public int DelayTicks;
    }

    private struct SolarRay
    {
        public float Angle;
        public float LengthMult;
        public float WidthMult;
    }

    private BloomSpike[]? _spikes;
    private SolarRay[]? _rays;

    public override string Texture => "helluvia01/Content/Assets/Sakura/Bloom";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 39;
    }

    // При наличии ImplosionTicks урон срабатывает ровно в момент вспышки
    public override bool? CanDamage() => Age == ImplosionTicks ? null : false;
    public override bool? CanCutTiles() => false;

    public override bool? CanHitNPC(NPC target) => target.whoAmI + 1 == (int)Projectile.ai[0] ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 nearest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(nearest, Projectile.Center) <= Radius * Radius;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        => MeleeHitEffects.OnHit(Projectile, target, hit, (int)Projectile.ai[2]);

    public override void AI()
    {
        if (!started)
        {
            Projectile.Resize(2 * Radius, 2 * Radius);
            Projectile.timeLeft = Duration;
            InitSpikes();
            InitSolarRays();
            started = true;
        }
        if (Main.dedServ)
            return;

        var particles = MeleeWeaponProfile.For((int)Projectile.ai[2])?.Particles;
        using var style = BladeParticles.Use(particles);

        // Режим 1: Коллапс солнечной короны (Implosion -> Flash)
        if (ImplosionTicks > 0)
        {
            if (Age < ImplosionTicks)
            {
                // Фаза сжатия: затягиваем золотые искры снаружи в центр
                for (int i = 0; i < 4; i++)
                {
                    float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                    float dist = Main.rand.NextFloat(42f, 88f);
                    Vector2 spawnPos = Projectile.Center + ang.ToRotationVector2() * dist;
                    Vector2 pullVel = (Projectile.Center - spawnPos) / Math.Max(1f, ImplosionTicks - Age + 1);

                    Dust d = Dust.NewDustPerfect(spawnPos, DustID.GoldFlame, pullVel, Alpha: 40, Scale: Main.rand.NextFloat(1.1f, 1.55f));
                    d.noGravity = true;
                }
            }
            else if (Age == ImplosionTicks)
            {
                // Момент детонации!
                if (Style?.Sound is { } sound)
                    SoundEngine.PlaySound(sound, Projectile.Center);

                if (particles != null)
                    BladeParticles.Burst(Projectile.Center, 14);

                for (int i = 0; i < 28; i++)
                {
                    float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                    float spd = Main.rand.NextFloat(3.5f, 12.5f);
                    int dustType = Main.rand.NextBool(3) ? DustID.SolarFlare : DustID.GoldFlame;
                    Dust d = Dust.NewDustPerfect(Projectile.Center, dustType, ang.ToRotationVector2() * spd, Alpha: 20, Scale: Main.rand.NextFloat(1.25f, 1.85f));
                    d.noGravity = true;
                }
            }
            else if (Age > ImplosionTicks && Age <= ImplosionTicks + 10 && Age % 2 == 0)
            {
                // Медленно оседающие угли после взрыва
                Vector2 offset = Main.rand.NextVector2Circular(Radius * 0.75f, Radius * 0.75f);
                Dust d = Dust.NewDustPerfect(Projectile.Center + offset, DustID.GoldFlame, new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-1.6f, -0.3f)), Alpha: 80, Scale: 1.05f);
                d.noGravity = true;
            }
        }
        else
        {
            // Режим 2: Стандартный взрыв / вырастающие колья
            bool hasSpikes = Style?.SpikeCount > 0;
            switch (Age)
            {
                case 0:
                    if (Style?.Sound is { } sound)
                        SoundEngine.PlaySound(sound, Projectile.Center);
                    if (particles != null)
                        BladeParticles.Burst(Projectile.Center, hasSpikes ? 6 : 12);
                    SpawnSpikeImpactDust();
                    break;
                case 3:
                    if (particles != null && !hasSpikes)
                        BladeParticles.Burst(Projectile.Center, 66);
                    break;
                case 8:
                    if (particles != null && !hasSpikes)
                        BladeParticles.Burst(Projectile.Center, 18);
                    break;
            }
        }

        float light = Projectile.timeLeft / (float)Duration;
        if (Style?.Light is Vector3 color)
            Lighting.AddLight(Projectile.Center, color * light);
    }

    private void InitSpikes()
    {
        int count = Style?.SpikeCount ?? 0;
        if (count <= 0)
            return;

        _spikes = new BloomSpike[count];
        for (int i = 0; i < count; i++)
        {
            float baseT = count == 1 ? 0f : (i / (float)(count - 1)) * 2f - 1f;
            float jitter = Main.rand.NextFloat(-0.14f, 0.14f);

            _spikes[i] = new BloomSpike
            {
                AngleOffset = baseT * (Style!.SpikeSpread * 0.5f) + jitter,
                LengthMult = MathHelper.Lerp(1.22f, 0.72f, MathF.Abs(baseT)) * Main.rand.NextFloat(0.90f, 1.15f),
                WidthMult = Main.rand.NextFloat(0.85f, 1.15f),
                DelayTicks = Main.rand.Next(0, 4)
            };
        }
    }

    private void InitSolarRays()
    {
        int count = Style?.RayCount ?? 0;
        if (count <= 0)
            return;

        _rays = new SolarRay[count];
        for (int i = 0; i < count; i++)
        {
            float baseAngle = (i / (float)count) * MathHelper.TwoPi + Main.rand.NextFloat(-0.22f, 0.22f);
            _rays[i] = new SolarRay
            {
                Angle = baseAngle,
                LengthMult = Main.rand.NextFloat(0.75f, 1.35f),
                WidthMult = Main.rand.NextFloat(0.75f, 1.25f)
            };
        }
    }

    private void SpawnSpikeImpactDust()
    {
        if (_spikes == null || Style == null)
            return;

        float baseRot = Projectile.ai[1] + (Style.SpikesOutward ? MathHelper.Pi : 0f);
        for (int i = 0; i < 20; i++)
        {
            float ang = baseRot + Main.rand.NextFloat(-Style.SpikeSpread * 0.65f, Style.SpikeSpread * 0.65f);
            Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(3.5f, 10.5f);
            int dustType = Main.rand.NextBool(3) ? DustID.Blood : DustID.CrimsonTorch;

            Dust d = Dust.NewDustPerfect(Projectile.Center, dustType, vel, Alpha: 40, Scale: Main.rand.NextFloat(1.15f, 1.65f));
            d.noGravity = dustType == DustID.CrimsonTorch;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 center = Projectile.Center - Main.screenPosition;

        if (ImplosionTicks > 0)
        {
            DrawSolarCoronaCollapse(center);
            return false;
        }

        Texture2D bloom = Style?.Texture is string path
            ? EffectDrawing.Texture(path).Value
            : TextureAssets.Projectile[Type].Value;

        Vector2 origin = new(bloom.Width * .51f, bloom.Height * .51f);
        float opening = MathHelper.Clamp((Age + 1) / 9f, 0f, 1f);
        float unfurl = 1f - (1f - opening) * (1f - opening);
        float decay = MathHelper.Clamp((Age - 8f) / Math.Max(1f, Duration - 8f), 0f, 1f);
        float opacity = (1f - decay * decay) * MathHelper.Lerp(.28f, .92f, unfurl);
        float sizeMult = Style?.Scale ?? 1f;
        float scale = ((24f + 83f * unfurl + 22f * decay) / bloom.Width) * sizeMult;
        float twist = MathHelper.Lerp(-.27f, .03f, unfurl) + .14f * decay + Projectile.ai[1] * .12f;

        Color glowColor = Style?.GlowTint is Color gt ? gt with { A = 0 } : new Color(255, 142, 205, 0);
        Color mainColor = Style?.Tint ?? Color.White;

        Main.EntitySpriteDraw(bloom, center, null, glowColor * (.28f * opacity),
            twist - .08f, origin, scale * 1.08f, SpriteEffects.None);
        Main.EntitySpriteDraw(bloom, center, null, mainColor * opacity, twist, origin,
            scale, SpriteEffects.None);

        DrawGrowingSpikes(center);

        float flash = MathHelper.Clamp(1f - Age / 10f, 0f, 1f);
        if (flash > 0f && Style?.Spark is string sparkPath)
        {
            Texture2D glint = EffectDrawing.Texture(sparkPath).Value;
            Color sparkColor = Style?.GlowTint is Color st ? st with { A = 0 } : new Color(255, 229, 196, 0);
            Main.EntitySpriteDraw(glint, center, null, sparkColor * flash,
                twist + .1f, glint.Size() * .5f, ((18f + 36f * flash) / glint.Width) * sizeMult, SpriteEffects.None);
        }

        return false;
    }

    private void DrawSolarCoronaCollapse(Vector2 center)
    {
        if (Style == null)
            return;

        Texture2D softBloom = EffectDrawing.SoftBloomCircle;
        Texture2D ringTex = EffectDrawing.SoftShockwaveRing;
        Texture2D rayTex = EffectDrawing.SoftDiamondShard;

        Color darkColor = Style.DarkColor ?? new Color(38, 15, 4);
        Color primaryGold = Style.GlowTint ?? new Color(255, 185, 45);
        Color deepAmber = new(255, 95, 14);
        Color hotCore = new(255, 250, 210);
        float sizeMult = Style.Scale;

        // ==========================================
        // ФАЗА 1: СЖАТИЕ В РАСКАЛЁННУЮ ТОЧКУ (Implosion)
        // ==========================================
        if (Age < ImplosionTicks)
        {
            float t = Age / (float)ImplosionTicks; // 0 -> 1
            float collapse = 1f - MathF.Pow(t, 1.6f); // 1 -> 0 (резкое схлопывание в конце)

            // 1. Стягивающийся внешний янтарный ореол
            float haloDiameter = MathHelper.Lerp(24f, 185f, collapse) * sizeMult;
            Main.EntitySpriteDraw(
                softBloom, center, null,
                EffectDrawing.Emission(deepAmber, 0.55f * (0.35f + 0.65f * t)),
                0f, softBloom.Size() * 0.5f, haloDiameter / softBloom.Width, SpriteEffects.None, 0f);

            // 2. Сжимающееся кольцо ударного фронта
            float ringDiameter = MathHelper.Lerp(14f, 175f, collapse) * sizeMult;
            Main.EntitySpriteDraw(
                ringTex, center, null,
                EffectDrawing.Emission(primaryGold, 0.85f * t),
                0f, ringTex.Size() * 0.5f, ringDiameter / ringTex.Width, SpriteEffects.None, 0f);

            // 3. Обугленный тёмно-бронзовый ободок вокруг ядра
            float darkDiameter = MathHelper.Lerp(18f, 64f, collapse) * sizeMult;
            Main.EntitySpriteDraw(
                softBloom, center, null,
                EffectDrawing.Surface(darkColor, 0.82f * t),
                0f, softBloom.Size() * 0.5f, darkDiameter / softBloom.Width, SpriteEffects.None, 0f);

            // 4. Стягивающиеся лучи к центру
            if (_rays != null)
            {
                Vector2 rayOrigin = new(rayTex.Width * 0.85f, rayTex.Height * 0.5f);
                for (int i = 0; i < _rays.Length; i++)
                {
                    ref readonly SolarRay r = ref _rays[i];
                    float dist = MathHelper.Lerp(8f, 68f, collapse) * r.LengthMult * sizeMult;
                    Vector2 pos = center + r.Angle.ToRotationVector2() * dist;
                    Vector2 sc = new((32f * collapse * sizeMult) / rayTex.Width, (6f * sizeMult) / rayTex.Height);

                    Main.EntitySpriteDraw(
                        rayTex, pos, null,
                        EffectDrawing.Emission(primaryGold, 0.75f * t),
                        r.Angle + MathHelper.Pi, rayOrigin, sc, SpriteEffects.None, 0f);
                }
            }

            // 5. Накаляющаяся добела сингулярность в центре
            float coreDiameter = MathHelper.Lerp(14f, 34f, t) * sizeMult;
            Main.EntitySpriteDraw(
                softBloom, center, null,
                EffectDrawing.Emission(Color.White, 0.95f * t),
                0f, softBloom.Size() * 0.5f, coreDiameter / softBloom.Width, SpriteEffects.None, 0f);

            return;
        }

        // ==========================================
        // ФАЗА 2: СВЕРХНОВАЯ И РАЗЛОМЫ (Flash)
        // ==========================================
        int postAge = Age - ImplosionTicks;
        int postDuration = Math.Max(1, Duration - ImplosionTicks);
        float flashT = Math.Clamp(postAge / (float)postDuration, 0f, 1f);
        float expandEase = 1f - MathF.Pow(1f - flashT, 3.2f); // Быстрый взрывной выброс
        float fadeOut = 1f - MathHelper.SmoothStep(0f, 1f, Math.Clamp((flashT - 0.15f) / 0.85f, 0f, 1f));

        // 1. Тёмная обугленная дымка в основании взрыва (контраст для золота)
        float smokeDiam = (95f + 115f * expandEase) * sizeMult;
        Main.EntitySpriteDraw(
            softBloom, center, null,
            EffectDrawing.Surface(darkColor, 0.65f * fadeOut),
            0f, softBloom.Size() * 0.5f, smokeDiam / softBloom.Width, SpriteEffects.None, 0f);

        // 2. Перекрещённые солнечные трещины / разломы (SolarRiftSlash)
        if (!string.IsNullOrEmpty(Style.RiftTexture))
        {
            Texture2D riftTex = EffectDrawing.Texture(Style.RiftTexture).Value;
            Vector2 riftOrigin = riftTex.Size() * 0.5f;
            float riftBaseRot = Projectile.ai[1];
            float riftScale = (0.65f + 0.35f * expandEase) * sizeMult;
            float riftAlpha = 1f - MathHelper.SmoothStep(0f, 1f, Math.Clamp((flashT - 0.25f) / 0.75f, 0f, 1f));

            for (int r = 0; r < 2; r++)
            {
                float angle = riftBaseRot + (r == 0 ? 0.42f : -0.68f);
                // Обугленная основа разлома
                Main.EntitySpriteDraw(
                    riftTex, center, null,
                    EffectDrawing.Surface(darkColor, 0.85f * riftAlpha),
                    angle, riftOrigin, riftScale * 1.06f, SpriteEffects.None, 0f);

                // Раскалённая золотая трещина внутри
                Main.EntitySpriteDraw(
                    riftTex, center, null,
                    EffectDrawing.Emission(primaryGold, 0.95f * riftAlpha),
                    angle, riftOrigin, riftScale, SpriteEffects.None, 0f);
            }
        }

        // 3. Расширяющееся ударное кольцо (двойной контур: янтарный внешний + белый внутренний)
        float ringMaxDiam = 240f * sizeMult * Style.ShockwaveScale;
        float ringDiam = MathHelper.Lerp(24f, ringMaxDiam, expandEase);
        float ringAlpha = MathF.Pow(1f - flashT, 1.35f);

        Main.EntitySpriteDraw(
            ringTex, center, null,
            EffectDrawing.Emission(deepAmber, 0.85f * ringAlpha),
            0f, ringTex.Size() * 0.5f, (ringDiam * 1.06f) / ringTex.Width, SpriteEffects.None, 0f);

        Main.EntitySpriteDraw(
            ringTex, center, null,
            EffectDrawing.Emission(hotCore, 0.95f * ringAlpha),
            0f, ringTex.Size() * 0.5f, ringDiam / ringTex.Width, SpriteEffects.None, 0f);

        // 4. Вылетающие лучи солнечной короны (SoftDiamondShard)
        if (_rays != null)
        {
            Vector2 rayOrigin = new(rayTex.Width * 0.15f, rayTex.Height * 0.5f);
            float rayAlpha = MathF.Pow(1f - flashT, 1.5f);

            for (int i = 0; i < _rays.Length; i++)
            {
                ref readonly SolarRay r = ref _rays[i];
                float travel = (12f + 78f * expandEase * r.LengthMult) * sizeMult;
                Vector2 pos = center + r.Angle.ToRotationVector2() * travel;

                float lenPx = (52f * r.LengthMult * (1f - 0.35f * flashT)) * sizeMult;
                float thickPx = (11f * r.WidthMult * (1f - 0.5f * flashT)) * sizeMult;
                Vector2 rayScale = new(lenPx / rayTex.Width, thickPx / rayTex.Height);

                Main.EntitySpriteDraw(
                    rayTex, pos, null,
                    EffectDrawing.Emission(primaryGold, 0.85f * rayAlpha),
                    r.Angle, rayOrigin, rayScale * new Vector2(1.15f, 1.35f), SpriteEffects.None, 0f);

                Main.EntitySpriteDraw(
                    rayTex, pos, null,
                    EffectDrawing.Emission(Color.White, 0.95f * rayAlpha),
                    r.Angle, rayOrigin, rayScale * 0.65f, SpriteEffects.None, 0f);
            }
        }

        // 5. Ослепительный крестообразный блик и звезда в центре вспышки
        float sharpFlash = MathF.Pow(1f - Math.Clamp(postAge / 11f, 0f, 1f), 1.4f);
        if (sharpFlash > 0.01f)
        {
            float rot = Projectile.ai[1] + postAge * 0.03f;

            // Мягкое белое ядро
            Main.EntitySpriteDraw(
                softBloom, center, null,
                EffectDrawing.Emission(hotCore, 0.95f * sharpFlash),
                0f, softBloom.Size() * 0.5f, ((115f + 45f * expandEase) * sizeMult) / softBloom.Width, SpriteEffects.None, 0f);

            // Острый крест SolarisLaunch
            if (!string.IsNullOrEmpty(Style.FlashTexture))
            {
                Texture2D flashTex = EffectDrawing.Texture(Style.FlashTexture).Value;
                float fScale = ((95f + 85f * expandEase) / flashTex.Width) * sizeMult;

                Main.EntitySpriteDraw(
                    flashTex, center, null,
                    EffectDrawing.Emission(primaryGold, 0.90f * sharpFlash),
                    rot, flashTex.Size() * 0.5f, fScale * 1.15f, SpriteEffects.None, 0f);

                Main.EntitySpriteDraw(
                    flashTex, center, null,
                    EffectDrawing.Emission(Color.White, 1.0f * sharpFlash),
                    rot, flashTex.Size() * 0.5f, fScale * 0.78f, SpriteEffects.None, 0f);
            }

            // Звезда SolarisStarGlow поверх центра
            if (!string.IsNullOrEmpty(Style.Spark))
            {
                Texture2D sparkTex = EffectDrawing.Texture(Style.Spark).Value;
                float sScale = ((68f + 54f * expandEase) / sparkTex.Width) * sizeMult;

                Main.EntitySpriteDraw(
                    sparkTex, center, null,
                    EffectDrawing.Emission(hotCore, 0.95f * sharpFlash),
                    -rot * 0.7f, sparkTex.Size() * 0.5f, sScale, SpriteEffects.None, 0f);
            }
        }
    }

    private void DrawGrowingSpikes(Vector2 screenCenter)
    {
        if (_spikes == null || Style == null || string.IsNullOrEmpty(Style.SpikeTexture))
            return;

        Texture2D spikeTex = EffectDrawing.Texture(Style.SpikeTexture).Value;
        Texture2D? spikeGlow = !string.IsNullOrEmpty(Style.SpikeGlowTexture)
            ? EffectDrawing.Texture(Style.SpikeGlowTexture).Value
            : spikeTex;

        Texture2D softBloom = EffectDrawing.SoftBloomCircle;
        Vector2 bloomOrigin = softBloom.Size() * 0.5f;

        Vector2 spikeOrigin = new(3f, spikeTex.Height * 0.5f);
        float baseRotation = Projectile.ai[1] + (Style.SpikesOutward ? MathHelper.Pi : 0f);
        Color glowTint = Style.GlowTint ?? new Color(235, 25, 50);
        Color deepCrimson = new(155, 10, 28);

        for (int i = 0; i < _spikes.Length; i++)
        {
            ref readonly BloomSpike sp = ref _spikes[i];
            int localAge = Age - sp.DelayTicks;
            if (localAge <= 0)
                continue;

            int lifeSpan = Math.Max(1, Duration - sp.DelayTicks);
            float lifeT = Math.Clamp(localAge / (float)lifeSpan, 0f, 1f);

            float extendT = Math.Clamp(lifeT / 0.22f, 0f, 1f);
            float extend = 1f - MathF.Pow(1f - extendT, 3f);

            float fadeOut = lifeT < 0.65f
                ? 1f
                : 1f - MathHelper.SmoothStep(0f, 1f, (lifeT - 0.65f) / 0.35f);

            if (fadeOut <= 0.01f)
                continue;

            float rot = baseRotation + sp.AngleOffset;
            Vector2 dir = rot.ToRotationVector2();
            Vector2 spikeScale = new(
                Style.SpikeScale * sp.LengthMult * extend,
                Style.SpikeScale * sp.WidthMult * (0.45f + 0.55f * extend)
            );

            float worldLen = spikeTex.Width * spikeScale.X;
            float worldThick = spikeTex.Height * spikeScale.Y;
            Vector2 bloomPos = screenCenter + dir * (worldLen * 0.48f);
            Vector2 bloomScale = new(
                (worldLen * 1.35f) / softBloom.Width,
                (worldThick * 1.45f) / softBloom.Height
            );

            Main.EntitySpriteDraw(
                softBloom, bloomPos, null,
                EffectDrawing.Emission(deepCrimson, 0.55f * fadeOut),
                rot, bloomOrigin, bloomScale, SpriteEffects.None, 0f);

            Main.EntitySpriteDraw(
                spikeTex, screenCenter, null,
                EffectDrawing.Surface(Color.White, fadeOut),
                rot, spikeOrigin, spikeScale, SpriteEffects.None, 0f);

            if (spikeGlow != null)
            {
                Vector2 sizeRatio = new(
                    spikeTex.Width / (float)spikeGlow.Width,
                    spikeTex.Height / (float)spikeGlow.Height
                );
                Vector2 glowOrigin = new(spikeOrigin.X / sizeRatio.X, spikeOrigin.Y / sizeRatio.Y);
                Vector2 baseGlowScale = spikeScale * sizeRatio;

                Main.EntitySpriteDraw(
                    spikeGlow, screenCenter, null,
                    EffectDrawing.Emission(glowTint, 0.55f * fadeOut),
                    rot, glowOrigin, baseGlowScale * new Vector2(1.08f, 1.24f), SpriteEffects.None, 0f);

                Main.EntitySpriteDraw(
                    spikeGlow, screenCenter, null,
                    EffectDrawing.Emission(Color.Lerp(glowTint, Color.White, 0.35f), 0.75f * fadeOut),
                    rot, glowOrigin, baseGlowScale * new Vector2(1.03f, 1.10f), SpriteEffects.None, 0f);
            }
        }
    }
}