#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

public sealed class AbyssalNadirDepthLance : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 30;
    private readonly Vector2[] _trailWorld = new Vector2[TrailCap];
    private readonly float[] _trailZ = new float[TrailCap];
    private int _trailCount;

    private bool _initialized;
    private bool _impacted;
    private int _age;
    private int _flightTicks = 60;
    private float _seed;

    private Vector2 _targetWorld;
    private Vector2 _startWorld;
    private Vector2 _controlWorld;
    private Vector2 _spawnCameraCenter;
    private float _parallaxStrength = 0.46f;
    private float _startZ = 8.4f;
    private float _controlZ = 3.8f;

    private Vector2 _curWorld;
    private float _curZ = 8.4f;
    private float _screenAngle;
    private int _lockedNpcType;

    private static uint _lastHeavyFeedbackTick;

    private int LockedNpcIndex => (int)Projectile.ai[0] - 1;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    private static float LocalHash01(float s)
    {
        float v = MathF.Sin(s * 12.9898f + 78.233f) * 43758.5453f;
        return v - MathF.Floor(v);
    }

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 96;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    private bool TryGetLockedNpc(out NPC? npc)
    {
        npc = null;
        int idx = LockedNpcIndex;
        if ((uint)idx >= Main.maxNPCs)
            return false;

        NPC cand = Main.npc[idx];
        if (!cand.active || cand.friendly || cand.dontTakeDamage || cand.life <= 0)
            return false;

        if (_lockedNpcType > 0 && cand.type != _lockedNpcType)
            return false;

        npc = cand;
        return true;
    }

    private void InitializeTrajectory()
    {
        _initialized = true;
        _lockedNpcType = (int)Projectile.ai[1];
        _seed = Projectile.identity * 31.73f + Main.GameUpdateCount * 0.137f;

        DepthVolleyProfile cfg = Profile?.DepthVolley ?? new DepthVolleyProfile();
        _parallaxStrength = cfg.ParallaxStrength;
        _targetWorld = Projectile.Center;

        if (TryGetLockedNpc(out NPC? locked) && locked != null)
            _targetWorld = locked.Center;

        Player owner = Main.player[Projectile.owner];
        Vector2 playerAnchor = owner.active
            ? CustomBowWeapon.GetPlayerVisualAnchor(owner)
            : _targetWorld - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 420f;

        _spawnCameraCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);

        // Вектор ОТ игрока к цели -> вектор ЗА спиной игрока!
        Vector2 forwardDir = Projectile.velocity.LengthSquared() > 0.001f
            ? Vector2.Normalize(Projectile.velocity)
            : (_targetWorld - playerAnchor).SafeNormalize(new Vector2(owner.active ? owner.direction : 1, 0f));
        Vector2 backDir = -forwardDir;
        Vector2 perp = new(-forwardDir.Y, forwardDir.X);

        float h1 = LocalHash01(_seed + 4.3f);
        float h2 = LocalHash01(_seed + 11.9f);
        float h3 = LocalHash01(_seed + 23.1f);
        float h4 = LocalHash01(_seed + 37.7f);
        float h5 = LocalHash01(_seed + 53.3f);

        _flightTicks = (int)MathF.Round(MathHelper.Lerp(cfg.FlightTicksMin, cfg.FlightTicksMax, h1));
        Projectile.timeLeft = _flightTicks + 4;

        _startZ = MathHelper.Lerp(cfg.StartDepthZMin, cfg.StartDepthZMax, h2);
        _controlZ = MathHelper.Lerp(2.8f, 5.1f, h3);

        // СПАВН ЗА ПЕРСОНАЖЕМ в широком вертикально-угловом веере (как на схеме пользователя!)
        float backDist = MathHelper.Lerp(cfg.BehindPlayerDistMinPx, cfg.BehindPlayerDistMaxPx, h3);
        float verticalSign = (h4 * 2f - 1f); // -1..+1 (от высокого неба сзади до низа сзади)
        // Смещаем чуть сильнее к краям, чтобы дуги всегда были эффектными (над или под игроком)
        float shapedSide = MathF.Sign(verticalSign) * MathHelper.Lerp(0.32f, 1.0f, MathF.Abs(verticalSign));
        float lateralOff = shapedSide * cfg.BehindVerticalSpanPx;

        _startWorld = playerAnchor + backDir * backDist + perp * lateralOff;

        // Сумасшедшая параболическая дуга: сильно выгибаем контрольную точку наружу по той же стороне (над/под игроком)
        // и вперёд-вверх, чтобы стрела выписывала огромную баллистическую траекторию от спины к цели!
        float bulge = MathHelper.Lerp(cfg.ArcBulgeMinPx, cfg.ArcBulgeMaxPx, h5);
        float archSide = MathF.Sign(shapedSide);
        if (archSide == 0f) archSide = h2 >= 0.5f ? 1f : -1f;

        Vector2 midAnchor = Vector2.Lerp(_startWorld, _targetWorld, MathHelper.Lerp(0.30f, 0.48f, h2));
        _controlWorld = midAnchor
            + perp * (archSide * bulge)
            + backDir * MathHelper.Lerp(40f, 180f, h1);

        _curWorld = _startWorld;
        _curZ = _startZ;
        _trailWorld[0] = _curWorld;
        _trailZ[0] = _curZ;
        _trailCount = 1;

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.40f + h1 * 0.22f, Volume = 0.38f }, playerAnchor);
    }

    private void EvaluateAt(float t, out Vector2 worldPos, out float depthZ)
    {
        float s = Math.Clamp(t, 0f, 1f);
        float u = 1f - s;

        worldPos = (u * u) * _startWorld + (2f * u * s) * _controlWorld + (s * s) * _targetWorld;
        float zCurve = MathF.Pow(s, 1.52f);
        float uz = 1f - zCurve;
        depthZ = (uz * uz) * _startZ + (2f * uz * zCurve) * _controlZ + (zCurve * zCurve) * 1.0f;
    }

    public override void AI()
    {
        if (!_initialized)
            InitializeTrajectory();

        if (_impacted)
        {
            Projectile.Kill();
            return;
        }

        _age++;

        if (TryGetLockedNpc(out NPC? locked) && locked != null)
            _targetWorld = Vector2.Lerp(_targetWorld, locked.Center, 0.44f);

        float tPrev = Math.Clamp((_age - 1) / (float)_flightTicks, 0f, 1f);
        float tNow = Math.Clamp(_age / (float)_flightTicks, 0f, 1f);
        float easedNow = MathF.Pow(tNow, 1.46f);
        float easedPrev = MathF.Pow(tPrev, 1.46f);

        EvaluateAt(easedPrev, out Vector2 prevWorld, out float prevZ);
        EvaluateAt(easedNow, out _curWorld, out _curZ);

        Vector2 prevScreen = EffectDrawing.ProjectAbyssDepthPoint(prevWorld, prevZ, _spawnCameraCenter, _parallaxStrength);
        Vector2 curScreen = EffectDrawing.ProjectAbyssDepthPoint(_curWorld, _curZ, _spawnCameraCenter, _parallaxStrength);
        Vector2 screenDelta = curScreen - prevScreen;
        if (screenDelta.LengthSquared() > 0.04f)
            _screenAngle = screenDelta.ToRotation();
        else
            _screenAngle = (_targetWorld - _controlWorld).ToRotation();

        Projectile.Center = _curWorld;
        Projectile.rotation = _screenAngle;

        PushTrail(_curWorld, _curZ);

        if (!Main.dedServ)
        {
            float nearness = Math.Clamp(1f - (_curZ - 1f) / MathF.Max(0.5f, _startZ - 1f), 0f, 1f);
            Lighting.AddLight(_targetWorld, new Vector3(0.65f, 0.06f, 0.14f) * nearness);

            if (_curZ < 2.8f && _age % 2 == 0)
            {
                Vector2 worldPosAtPlane = curScreen + Main.screenPosition;
                Vector2 backDir = -_screenAngle.ToRotationVector2();
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? ParticlePresets.CrimsonNeedle : ParticlePresets.AbyssAsh,
                    worldPosAtPlane + Main.rand.NextVector2Circular(7f, 7f),
                    backDir * Main.rand.NextFloat(3.5f, 10.5f) + Main.rand.NextVector2Circular(1.8f, 1.8f),
                    scaleMult: MathHelper.Lerp(0.60f, 1.40f, nearness),
                    lifetimeOverride: Main.rand.Next(10, 18)
                );
            }
        }

        if (_age >= _flightTicks)
        {
            TriggerImpact();
            _impacted = true;
            Projectile.Kill();
        }
    }

    private void PushTrail(Vector2 pos, float z)
    {
        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
        {
            _trailWorld[i] = _trailWorld[i - 1];
            _trailZ[i] = _trailZ[i - 1];
        }

        _trailWorld[0] = pos;
        _trailZ[0] = z;
        _trailCount = keep + 1;
    }

    private void TriggerImpact()
    {
        BowWeaponProfile? profile = Profile;
        DepthVolleyProfile cfg = profile?.DepthVolley ?? new DepthVolleyProfile();
        Player owner = Main.player[Projectile.owner];
        Vector2 impactWorld = _targetWorld;
        float impactAngle = _screenAngle;
        float backAngle = impactAngle + MathHelper.Pi;
        float weaponScreenScale = profile?.ScreenEffectScale ?? 1.0f;

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            DamageClass occult = ModContent.GetInstance<OccultDamageClass>();
            int critChance = (int)owner.GetTotalCritChance(occult);
            float splashSq = cfg.ImpactSplashRadiusPx * cfg.ImpactSplashRadiusPx;
            int directIdx = TryGetLockedNpc(out NPC? directNpc) && directNpc != null ? directNpc.whoAmI : -1;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                bool isDirect = i == directIdx;
                if (!isDirect)
                {
                    Vector2 closest = Vector2.Clamp(impactWorld, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                    if (Vector2.DistanceSquared(impactWorld, closest) > splashSq)
                        continue;
                }

                int hitDmg = isDirect ? Projectile.damage : Math.Max(1, (int)MathF.Round(Projectile.damage * 0.72f));
                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = MathF.Cos(impactAngle) >= 0f ? 1 : -1;
                owner.ApplyDamageToNPC(npc, hitDmg, Projectile.knockBack, hitDir, crit, occult);
            }
        }

        if (Main.dedServ)
            return;

        EffectDrawing.SpawnAbyssalNadirImpact(impactWorld, impactAngle, cfg.ImpactSplashRadiusPx);

        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.26f, Volume = 0.70f }, impactWorld);
        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.36f, Volume = 0.85f }, impactWorld);

        // 1. Круговой 360° выброс ЧЁРНЫХ ParallaxNeedle во все стороны
        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: impactWorld,
            count: 36,
            minSpeed: 12f,
            maxSpeed: 40f,
            glowColor: new Color(14, 1, 7),
            coreColor: new Color(228, 16, 46),
            drag: 0.90f,
            minLife: 12,
            maxLife: 24,
            lengthScale: 1.58f
        );

        // 2. Обратный веер частиц и ало-чёрных игл строго в сторону траектории прилёта
        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: impactWorld,
            count: 18,
            minSpeed: 16f,
            maxSpeed: 46f,
            glowColor: new Color(228, 16, 46),
            coreColor: new Color(255, 206, 218),
            drag: 0.91f,
            minLife: 9,
            maxLife: 19,
            lengthScale: 1.48f,
            coneAngle: backAngle,
            coneSpread: 0.86f
        );

        for (int i = 0; i < 20; i++)
        {
            float spread = Main.rand.NextFloat(-0.72f, 0.72f);
            Vector2 pDir = (backAngle + spread).ToRotationVector2();
            float speed = Main.rand.NextFloat(6.0f, 20.0f);
            ParticleSystemStyle style = (i % 4) switch
            {
                0 or 2 => ParticlePresets.AbyssAsh,
                1 => ParticlePresets.CrimsonStar,
                _ => ParticlePresets.CrimsonNeedle
            };

            ParticleSystem.Spawn(
                style,
                impactWorld + Main.rand.NextVector2Circular(8f, 8f),
                pDir * speed,
                scaleMult: Main.rand.NextFloat(1.0f, 1.85f),
                lifetimeOverride: Main.rand.Next(14, 26)
            );
        }

        if (Projectile.owner == Main.myPlayer && Main.GameUpdateCount - _lastHeavyFeedbackTick >= 8)
        {
            _lastHeavyFeedbackTick = Main.GameUpdateCount;
            WeaponScreenEffectSystem.TriggerFisheye(owner, impactWorld, strength: -0.24f, radius: 0.54f, decay: 0.18f, item: owner.HeldItem, weaponBaseScale: weaponScreenScale);
            WeaponScreenEffectSystem.TriggerPixelSort(owner, impactWorld, strength: 0.38f, angle: backAngle, threshold: 0.14f, streakLength: 0.16f, decay: 0.22f, item: owner.HeldItem, weaponBaseScale: weaponScreenScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, impactWorld, impactAngle.ToRotationVector2(), strength: 4.8f, vibrationCycles: 11f, frames: 9, distanceFalloff: 1100f, uniqueId: "AbyssalNadirImpact", item: owner.HeldItem, weaponBaseScale: weaponScreenScale);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!_initialized || _impacted || _trailCount < 1)
            return false;

        BowWeaponProfile? cfg = Profile;
        float lifeP = Math.Clamp(_age / (float)_flightTicks, 0f, 1f);

        EffectDrawing.DrawAbyssalNadirDepthLance(
            sb: Main.spriteBatch,
            trailWorld: _trailWorld.AsSpan(0, _trailCount),
            trailZ: _trailZ.AsSpan(0, _trailCount),
            startWorld: _startWorld,
            startZ: _startZ,
            targetWorld: _targetWorld,
            parallaxAnchorWorld: _spawnCameraCenter,
            parallaxStrength: _parallaxStrength,
            flightProgress: lifeP,
            headScreenAngle: _screenAngle,
            seed: _seed,
            ageTicks: _age,
            darkColor: cfg?.DarkColor ?? new Color(4, 0, 7),
            primaryColor: cfg?.PrimaryColor ?? new Color(228, 16, 46),
            accentColor: cfg?.AccentColor ?? new Color(155, 14, 42),
            coreColor: cfg?.CoreColor ?? new Color(255, 206, 218),
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        return false;
    }
}
