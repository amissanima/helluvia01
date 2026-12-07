#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class StDraxzesScreenSlash : ModProjectile
{
    public override string Texture => StDraxzesDoubleChainsaw.AssetPath;

    private const string SparkTexturePath = "helluvia01/Content/Assets/Absolute/Particles/Star";

    private const int TotalLifetime = 11;
    private const float HalfSpan = 1200f;

    private struct SlashSpark
    {
        public Vector2 WorldPos;
        public Vector2 Velocity;
        public float Rotation;
        public float Spin;
        public float Scale;
        public int Age;
        public int MaxAge;
        public bool IsGold;
    }

    private readonly List<SlashSpark> _sparks = new(96);

    private int SlashMode => (int)Projectile.ai[0]; // 0 = горизонтальный, 1 = вертикальный, 2 = серафимский крест
    private bool IsRapidTickSlash => Projectile.ai[1] > 0.5f;

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1; // Каждый разрез бьёт врага 1 раз без локального КД
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLifetime;
    }

    public override bool? CanDamage()
    {
        int maxLife = IsRapidTickSlash ? 8 : TotalLifetime;
        return Projectile.timeLeft >= maxLife - 4 ? null : false;
    }

   public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        // 1. Большой центральный круговой хитбокс (по размеру рунического круга / эпицентра)
        float centerRadius = SlashMode == 2 ? 120f : 65f;
        Vector2 closestPoint = targetHitbox.ClosestPointInRect(Projectile.Center);
        if (Vector2.DistanceSquared(Projectile.Center, closestPoint) <= centerRadius * centerRadius)
            return true;

        // 2. Линейные хитбоксы лучей (влево-вправо и вверх-вниз)
        float lineWidth = SlashMode == 2 ? 96f : 74f;

        if (SlashMode is 0 or 2)
        {
            float contact = 0f;
            if (Collision.CheckAABBvLineCollision(
                targetHitbox.TopLeft(), targetHitbox.Size(),
                Projectile.Center - new Vector2(HalfSpan, 0f),
                Projectile.Center + new Vector2(HalfSpan, 0f),
                lineWidth, ref contact))
                return true;
        }

        if (SlashMode is 1 or 2)
        {
            float contact = 0f;
            if (Collision.CheckAABBvLineCollision(
                targetHitbox.TopLeft(), targetHitbox.Size(),
                Projectile.Center - new Vector2(0f, HalfSpan),
                Projectile.Center + new Vector2(0f, HalfSpan),
                lineWidth, ref contact))
                return true;
        }

        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsRapidTickSlash)
            target.immune[Projectile.owner] = 0;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (IsRapidTickSlash)
            target.immune[Projectile.owner] = 0;

        if (SlashMode is 1 or 2 && !Main.dedServ)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 vel = new(Main.rand.NextFloat(-2.5f, 2.5f), Main.rand.NextFloat(3f, 9f));
                Dust d = Dust.NewDustPerfect(target.Top, DustID.GoldFlame, vel, Alpha: 20, Scale: 1.25f);
                d.noGravity = true;
            }
        }
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            if (IsRapidTickSlash)
                Projectile.timeLeft = 8;

            if (!Main.dedServ)
                SpawnSlashSparks();
        }

        if (!Main.dedServ)
            UpdateSlashSparks();
    }

    private void SpawnSlashSparks()
    {
        bool doHoriz = SlashMode is 0 or 2;
        bool doVert = SlashMode is 1 or 2;

        float maxRange = Math.Max(Main.screenWidth, Main.screenHeight) * 0.65f;
        int maxLife = IsRapidTickSlash ? 8 : TotalLifetime;
        int countPerLine = IsRapidTickSlash
            ? (SlashMode == 2 ? 12 : 16)
            : (SlashMode == 2 ? 44 : 56);

        int minSparkAge = Math.Max(4, maxLife - 3);
        int maxSparkAge = Math.Max(minSparkAge + 1, maxLife + 1);

        for (int i = 0; i < countPerLine; i++)
        {
            float t = Main.rand.NextFloat(-1f, 1f);
            float dist = t * maxRange;
            float centerWeight = 1f - MathF.Abs(t) * 0.45f;

            if (doHoriz)
            {
                float chainSide = Main.rand.NextBool() ? -14f : 14f;
                Vector2 pos = Projectile.Center + new Vector2(dist, chainSide + Main.rand.NextFloat(-6f, 6f));
                Vector2 vel = new(
                    Main.rand.NextFloat(-1.8f, 1.8f),
                    Main.rand.NextFloat(-1.5f, 3.8f)
                );

                _sparks.Add(new SlashSpark
                {
                    WorldPos = pos,
                    Velocity = vel,
                    Rotation = Main.rand.NextFloat(MathHelper.TwoPi),
                    Spin = Main.rand.NextFloat(-0.14f, 0.14f),
                    Scale = Main.rand.NextFloat(0.55f, 1.15f) * centerWeight,
                    Age = 0,
                    MaxAge = Main.rand.Next(minSparkAge, maxSparkAge),
                    IsGold = i % 2 == 0
                });
            }

            if (doVert)
            {
                float chainSide = Main.rand.NextBool() ? -14f : 14f;
                Vector2 pos = Projectile.Center + new Vector2(chainSide + Main.rand.NextFloat(-6f, 6f), dist);
                Vector2 vel = new(
                    Main.rand.NextFloat(-3.2f, 3.2f),
                    Main.rand.NextFloat(-0.6f, 2.8f)
                );

                _sparks.Add(new SlashSpark
                {
                    WorldPos = pos,
                    Velocity = vel,
                    Rotation = Main.rand.NextFloat(MathHelper.TwoPi),
                    Spin = Main.rand.NextFloat(-0.14f, 0.14f),
                    Scale = Main.rand.NextFloat(0.55f, 1.15f) * centerWeight,
                    Age = 0,
                    MaxAge = Main.rand.Next(minSparkAge, maxSparkAge),
                    IsGold = i % 2 != 0
                });
            }
        }
    }

    private void UpdateSlashSparks()
    {
        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            SlashSpark s = _sparks[i];
            s.Age++;
            if (s.Age >= s.MaxAge)
            {
                _sparks.RemoveAt(i);
                continue;
            }

            s.Velocity.X *= 0.94f;
            s.Velocity.Y = s.Velocity.Y * 0.95f + 0.11f;
            s.WorldPos += s.Velocity;
            s.Rotation += s.Spin;
            _sparks[i] = s;
        }
    }

    private void DrawSlashSparks(Color holyGold, Color celestialBlue, Color pureCore)
    {
        if (_sparks.Count == 0)
            return;

        bool hasCustomPng = ModContent.HasAsset(SparkTexturePath);
        Texture2D tex = hasCustomPng
            ? ModContent.Request<Texture2D>(SparkTexturePath, AssetRequestMode.ImmediateLoad).Value
            : EffectDrawing.SoftSharpDiamond;

        Vector2 origin = tex.Size() * 0.5f;
        Vector2 baseScale = hasCustomPng
            ? Vector2.One
            : new Vector2(18f / tex.Width, 6f / tex.Height);

        for (int i = 0; i < _sparks.Count; i++)
        {
            SlashSpark s = _sparks[i];
            float lifeT = s.Age / (float)s.MaxAge;
            float alpha = MathF.Sin(lifeT * MathHelper.Pi);
            if (alpha <= 0.02f)
                continue;

            Vector2 screenPos = s.WorldPos - Main.screenPosition;
            Color mainTint = s.IsGold ? holyGold : celestialBlue;
            Vector2 drawScale = baseScale * s.Scale * (1f - lifeT * 0.35f);

            Main.EntitySpriteDraw(
                tex, screenPos, null,
                EffectDrawing.Emission(mainTint, 0.9f * alpha),
                s.Rotation, origin, drawScale * 1.25f, SpriteEffects.None, 0f
            );

            Main.EntitySpriteDraw(
                tex, screenPos, null,
                EffectDrawing.Emission(pureCore, 0.95f * alpha),
                s.Rotation, origin, drawScale * 0.65f, SpriteEffects.None, 0f
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        int maxLife = IsRapidTickSlash ? 8 : TotalLifetime;
        int age = maxLife - Projectile.timeLeft;
        float progress = Math.Clamp(age / (float)maxLife, 0f, 1f);
        float expandEase = 1f - MathF.Pow(1f - progress, 3f);
        float fade = MathF.Pow(1f - progress, 1.25f);
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;

        Color darkCont = new(26, 20, 44);
        Color holyGold = new(255, 220, 110);
        Color celestialBlue = new(175, 230, 255);
        Color pureCore = new(255, 253, 240);

        bool isGrandCross = SlashMode == 2;
        float maxScreenSpan = Math.Max(Main.screenWidth, Main.screenHeight) * 0.95f;

        // 1. Расходящиеся от центра на весь экран лучи + широкий круг с ангельскими рунами
        EffectDrawing.DrawSeraphicStarburstAndRunes(
            screenCenter: screenCenter,
            progress: progress,
            maxRayLengthPx: maxScreenSpan,
            darkColor: darkCont,
            primaryColor: holyGold,
            secondaryColor: celestialBlue,
            coreColor: pureCore,
            intensity: isGrandCross ? 1.45f : 1.25f,
            grandFinale: isGrandCross
        );

        // 2. Вращающийся ангельский нимб в точке пересечения (оставляем как есть)
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        float haloDiam = MathHelper.Lerp(32f, isGrandCross ? 230f : 160f, expandEase);
        Main.EntitySpriteDraw(
            ring, screenCenter, null,
            EffectDrawing.Emission(holyGold, 0.85f * fade),
            progress * 1.4f, ring.Size() * 0.5f, haloDiam / ring.Width,
            SpriteEffects.None, 0f
        );

        // 3. Центральная звезда (оставляем как есть)
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: screenCenter,
            forwardRotation: 0f,
            progress: progress,
            maxLengthPx: isGrandCross ? 460f : 360f,
            maxThicknessPx: isGrandCross ? 88f : 66f,
            darkColor: darkCont,
            glowColor: holyGold,
            coreColor: pureCore,
            opacity: 0.95f,
            crossRatio: isGrandCross ? 1.0f : 0.25f
        );

        if (isGrandCross)
        {
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: screenCenter,
                forwardRotation: MathHelper.PiOver4,
                progress: progress,
                maxLengthPx: 320f,
                maxThicknessPx: 48f,
                darkColor: darkCont,
                glowColor: celestialBlue,
                coreColor: pureCore,
                opacity: 0.9f,
                crossRatio: 1.0f
            );
        }

        // 4. Осыпающиеся PNG-партиклы по всей длине лучей
        DrawSlashSparks(holyGold, celestialBlue, pureCore);

        return false;
    }
}