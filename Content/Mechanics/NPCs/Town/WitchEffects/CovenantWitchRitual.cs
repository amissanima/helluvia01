#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Town;

public sealed class CovenantWitchRitual : ModProjectile
{
    private const int TotalLifetimeTicks = 26;
    private const int RadialClusterBranches = 10;

    private bool _initialized;
    private Vector2 _skyTopWorld;
    private Vector2 _tileImpactWorld;
    private float _boltSeed;
    private readonly Vector2[] _radialClusterEnds = new Vector2[RadialClusterBranches];

    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.ShadowBeamFriendly;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLifetimeTicks;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = TotalLifetimeTicks + 5;
    }

    public override void AI()
    {
        if (!_initialized)
        {
            _initialized = true;
            InitializeFullScreenStrike();
        }

        Projectile.velocity = Vector2.Zero;
        Projectile.Center = _tileImpactWorld;

        Lighting.AddLight(_tileImpactWorld, new Vector3(1.45f, 0.14f, 0.30f) * (Projectile.timeLeft / (float)TotalLifetimeTicks));
    }

    private void InitializeFullScreenStrike()
    {
        _boltSeed = Main.rand.NextFloat(1f, 999f);

        // 1. Определяем цель по направлению выстрела ведьмы
        Vector2 aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 approxTarget = Projectile.Center + aimDir * 240f;

        NPC? bestTarget = null;
        float bestScore = 760f * 760f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.lifeMax <= 5)
                continue;

            float dSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (dSq < bestScore)
            {
                bestScore = dSq;
                bestTarget = npc;
            }
        }

        Vector2 targetPos = bestTarget != null ? bestTarget.Center : approxTarget;
        float strikeX = targetPos.X;

        // 2. Верхняя точка гарантированно выше верхнего края экрана — молния идёт через весь экран
        float topY = Math.Min(targetPos.Y - 1150f, Main.screenPosition.Y - 200f);
        _skyTopWorld = new Vector2(strikeX, topY);

        // 3. Ищем поверхность твёрдых тайлов под целью, в которую врежется молния
        _tileImpactWorld = FindGroundTileImpact(strikeX, targetPos.Y - 24f, targetPos.Y + 1300f);
        Projectile.Center = _tileImpactWorld;

        // 4. Формируем веер точек во все стороны от тайлов для DrawUltraHDLightningCluster
        for (int i = 0; i < RadialClusterBranches; i++)
        {
            float baseAngle = (MathHelper.TwoPi * i / RadialClusterBranches) + Main.rand.NextFloat(-0.22f, 0.22f);
            float reach = Main.rand.NextFloat(185f, 360f);
            _radialClusterEnds[i] = _tileImpactWorld + baseAngle.ToRotationVector2() * reach;
        }

        // 5. Наносим урон по всей вертикальной колонне и в широкой зоне удара по тайлам
        if (Main.myPlayer == Projectile.owner)
            DealBoltAndImpactDamage();

        // 6. Звук, камера, шейдерный импульс и разлёт Needle-частиц
        if (!Main.dedServ)
            TriggerImpactEffects();
    }

    private static Vector2 FindGroundTileImpact(float worldX, float startY, float maxY)
    {
        int tileX = Math.Clamp((int)(worldX / 16f), 10, Main.maxTilesX - 10);
        int startTileY = Math.Clamp((int)(startY / 16f), 10, Main.maxTilesY - 10);
        int endTileY = Math.Clamp((int)(maxY / 16f), startTileY + 1, Main.maxTilesY - 10);

        for (int ty = startTileY; ty <= endTileY; ty++)
        {
            if (WorldGen.SolidTileAllowBottomSlope(tileX, ty))
                return new Vector2(worldX, ty * 16f);
        }

        return new Vector2(worldX, startY + 340f);
    }

    private void DealBoltAndImpactDamage()
    {
        const float columnHalfWidth = 58f;
        const float impactRadiusSq = 230f * 230f;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage)
                continue;

            bool hitByColumn = MathF.Abs(npc.Center.X - _tileImpactWorld.X) <= columnHalfWidth + npc.width * 0.5f
                && npc.Center.Y >= _skyTopWorld.Y
                && npc.Center.Y <= _tileImpactWorld.Y + 32f;

            bool hitByBlast = Vector2.DistanceSquared(npc.Center, _tileImpactWorld) <= impactRadiusSq;

            if (!hitByColumn && !hitByBlast)
                continue;

            int finalDmg = hitByBlast ? (int)(Projectile.damage * 1.35f) : Projectile.damage;
            int dir = Math.Sign(npc.Center.X - _tileImpactWorld.X);
            if (dir == 0)
                dir = 1;

            NPC.HitInfo info = npc.CalculateHitInfo(finalDmg, dir, crit: Main.rand.NextBool(4), knockBack: 7.5f, damageType: DamageClass.Magic);
            npc.StrikeNPC(info);
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendStrikeNPC(npc, info);
        }
    }

    private void TriggerImpactEffects()
    {
        Color vividCrimson = new(245, 22, 58);
        Color brightCore = new(255, 225, 232);

        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.35f, Volume = 1.0f }, _tileImpactWorld);
        SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = -0.25f, Volume = 0.85f }, _tileImpactWorld);

        // Разлёт Needle-частиц вдоль всего ствола молнии от верха экрана до тайлов
        float visibleTopY = Math.Max(_skyTopWorld.Y, Main.screenPosition.Y - 40f);
        const int columnSamples = 6;
        for (int s = 0; s < columnSamples; s++)
        {
            float t = s / (float)(columnSamples - 1);
            Vector2 samplePos = new(_tileImpactWorld.X, MathHelper.Lerp(visibleTopY, _tileImpactWorld.Y - 24f, t));

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: samplePos,
                count: 11,
                minSpeed: 8f,
                maxSpeed: 24f,
                glowColor: vividCrimson,
                coreColor: brightCore,
                drag: 0.88f,
                minLife: 22,
                maxLife: 38,
                lengthScale: 1.35f
            );

            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, samplePos, 6, 4.5f, 13f);
        }

        // Мощнейший разлёт Needle и осколков от удара по тайлам
        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: _tileImpactWorld,
            count: 46,
            minSpeed: 12f,
            maxSpeed: 32f,
            glowColor: vividCrimson,
            coreColor: Color.White,
            drag: 0.86f,
            minLife: 26,
            maxLife: 46,
            lengthScale: 1.55f
        );

        ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, _tileImpactWorld, 26, 7f, 20f);
        EffectDrawing.SpawnHoleCollapseLasers(_tileImpactWorld, count: 14, minLengthPx: 140f, maxLengthPx: 330f, minLife: 16, maxLife: 26);

        // Выбиваем пыль из тайлов в точке удара (без разрушения блоков)
        int centerTileX = (int)(_tileImpactWorld.X / 16f);
        int centerTileY = (int)(_tileImpactWorld.Y / 16f);
        for (int dx = -4; dx <= 4; dx++)
        {
            WorldGen.KillTile(centerTileX + dx, centerTileY, fail: true, effectOnly: true, noItem: true);
        }

        for (int i = 0; i < 36; i++)
        {
            float angle = Main.rand.NextFloat(-MathHelper.Pi, 0f);
            Vector2 vel = angle.ToRotationVector2() * Main.rand.NextFloat(5f, 16f);
            int dustType = i % 2 == 0 ? DustID.CrimsonTorch : DustID.Blood;
            Dust d = Dust.NewDustPerfect(_tileImpactWorld + new Vector2(Main.rand.NextFloat(-28f, 28f), -4f), dustType, vel, Scale: Main.rand.NextFloat(1.3f, 2.0f));
            d.noGravity = i % 3 == 0;
        }

        if (Main.LocalPlayer is { active: true } lp && Vector2.DistanceSquared(lp.Center, _tileImpactWorld) < 1400f * 1400f)
        {
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                _tileImpactWorld,
                Main.rand.NextVector2CircularEdge(1f, 1f),
                strength: 11f,
                vibrationCyclesPerSecond: 22f,
                frames: 18,
                distanceFalloff: 1200f,
                uniqueIdentity: "CovenantWitchLightning"
            ));

            ScreenPostProcessSystem.TriggerFisheye(_tileImpactWorld, strength: 0.45f, radius: 0.90f, decay: 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(
                vividCrimson,
                peakAlpha: 0.22f,
                fadeInTicks: 1,
                fadeOutTicks: 14,
                worldCenter: _tileImpactWorld
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!_initialized)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float progress = 1f - (Projectile.timeLeft / (float)TotalLifetimeTicks);
        float alpha = MathF.Pow(1f - progress, 0.75f);
        float time = Main.GlobalTimeWrappedHourly;

        Color abyssDark = new(12, 1, 5);
        Color vividCrimson = new(245, 22, 58);
        Color pureCore = new(255, 245, 248);

        float columnHeight = Math.Max(200f, _tileImpactWorld.Y - _skyTopWorld.Y);

        // 1. Вертикальный световой столб через весь экран
        EffectDrawing.DrawGodRayPillar(
            worldBasePos: _tileImpactWorld,
            heightPx: columnHeight,
            baseWidthPx: 110f * alpha,
            directionAngle: -MathHelper.PiOver2,
            spreadAngle: 0.08f,
            rayDensity: 18f,
            darkColor: abyssDark,
            primaryColor: vividCrimson,
            coreColor: pureCore,
            intensity: 1.55f * alpha
        );

        // 2. Двойной шейдерный разряд (CrimsonLightning.fx — багровый + инверсный чёрный)
        EffectDrawing.DrawCrimsonLightning(
            startWorldPos: _skyTopWorld,
            endWorldPos: _tileImpactWorld,
            progress: progress,
            seed: _boltSeed,
            intensity: 2.85f * alpha,
            blackMode: false
        );
        EffectDrawing.DrawCrimsonLightning(
            startWorldPos: _skyTopWorld,
            endWorldPos: _tileImpactWorld,
            progress: progress,
            seed: _boltSeed + 19.4f,
            intensity: 2.15f * alpha,
            blackMode: true
        );

        // 3. Многослойные HD-стволы молнии с ветвлением через весь экран
        Vector2 topScreen = _skyTopWorld - Main.screenPosition;
        Vector2 impactScreen = _tileImpactWorld - Main.screenPosition;
        float tickSeed = _boltSeed + MathF.Floor(time * 30f) * 4.7f;

        EffectDrawing.DrawUltraHDLightning(
            sb, topScreen, impactScreen,
            seed: tickSeed,
            thicknessPx: 16f * alpha,
            maxDisplacementPx: 68f,
            opacity: alpha,
            darkShadowColor: abyssDark,
            primaryGlowColor: vividCrimson,
            coreColor: pureCore,
            spawnBranches: true
        );

        EffectDrawing.DrawUltraHDLightning(
            sb, topScreen + new Vector2(-14f, 0f), impactScreen,
            seed: tickSeed + 31.2f,
            thicknessPx: 9.5f * alpha,
            maxDisplacementPx: 84f,
            opacity: alpha * 0.90f,
            darkShadowColor: abyssDark,
            primaryGlowColor: vividCrimson,
            coreColor: pureCore,
            spawnBranches: true
        );

        // 4. HD-кластеры молний во все стороны от точки удара по тайлам
        for (int i = 0; i < RadialClusterBranches; i++)
        {
            Vector2 branchEndScreen = _radialClusterEnds[i] - Main.screenPosition;
            EffectDrawing.DrawUltraHDLightningCluster(
                sb,
                startScreenPos: impactScreen,
                endScreenPos: branchEndScreen,
                time: time + i * 0.37f,
                opacity: alpha * 0.95f,
                darkColor: abyssDark,
                crimsonColor: vividCrimson,
                coreColor: pureCore,
                sagPx: 16f
            );
        }

        // 5. Вспышка и ударная волна на тайлах в эпицентре
        float burstEase = 1f - MathF.Pow(1f - Math.Clamp(progress / 0.25f, 0f, 1f), 3f);
        EffectDrawing.DrawSapphireRays(
            sb,
            screenPos: impactScreen,
            diameterPx: MathHelper.Lerp(120f, 440f, burstEase),
            rotation: time * 2.4f,
            outerColor: abyssDark,
            innerColor: vividCrimson,
            coreColor: pureCore,
            intensity: 1.45f * alpha,
            rayDensity: 1.5f,
            coreRadius: 0.16f
        );

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: impactScreen,
            forwardRotation: 0f,
            progress: progress,
            maxLengthPx: 420f,
            maxThicknessPx: 34f,
            darkColor: abyssDark,
            glowColor: vividCrimson,
            coreColor: pureCore,
            opacity: alpha,
            crossRatio: 0.55f
        );

        return false;
    }
}