#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

public sealed partial class MestarienMestari
{
    // Хореография интро секретной фазы (всё завязано на эти константы)
    public const int SaltFlashEndTick = 48;         // 0..48: 2x BLACK, 2x BW, 2x INVERT, 2x RED
    public const int SaltCenterHoldEndTick = 68;    // 49..68: удержание зума 1.75x на портале в центре
    public const int SaltZoomOutEndTick = 138;      // 69..138: плавный отъезд камеры до 50% (обзор всего лабиринта)
    public const int SaltOverviewHoldEndTick = 182; // 139..182: пауза, чтобы рассмотреть весь лабиринт
    public const int SaltIntroEndTick = 236;        // 183..236: плавный возврат к 80% зуму + перевод камеры на игрока

    public const float SaltGameplayZoom = 0.80f;
    public const float SaltOverviewZoom = 0.50f;
    public const float SaltCenterCloseZoom = 1.75f;

    // Тайминги атак ПОСЛЕ окончания интро-камеры (удобно подкручивать позже)
    private const int SaltNeedleWaveStartTick = SaltIntroEndTick + 36;
    private const int SaltNeedleWaveInterval = 54;
    private const int SaltEyeLaserStartTick = SaltIntroEndTick + 88;
    private const int SaltEyeLaserInterval = 185;

    private const float SaltNeedleSuppressDistance = 310f; // Дистанция до портала, на которой иглы отключаются

    private float _saltNeedleSpiralAngle;
    private int _saltPixelSortCooldown;
    private bool _saltNeedlesSuppressed;

    private bool HasSecretApotheosisOrbs => _orbProfile.OrbCount >= 12;

    public bool AreSaltNeedlesSuppressed =>
        _state == BossPhaseState.Desperate_SaltApotheosis && _saltNeedlesSuppressed;

    public bool IsSaltIntroFrozen =>
        _state == BossPhaseState.Desperate_SaltApotheosis && _stateTimer <= SaltIntroEndTick;

    /// <summary>
    /// Возвращает текст 25-кадровых вспышек в Атаке 8 при наличии 12+ Axiom Orbs.
    /// </summary>
    public bool TryGetSubliminalFlashText(out string text)
    {
        text = string.Empty;

        if (_state != BossPhaseState.Desperate_AstrolabeCollapse
            || _desperate.SubStage != AstrolabeSubStage.Attack8_NoitaGoldEscape
            || !HasSecretApotheosisOrbs)
        {
            return false;
        }

        int t = _desperate.SubTimer;

        if (t >= 48 && t < 56)
        {
            text = "GO BACK";
            return true;
        }

        if (t >= 288 && t < 298)
        {
            text = "DO NOT BE AFRAID";
            return true;
        }

        return false;
    }

    /// <summary>
    /// Полноэкранные чистые вспышки BLACK и RED во время стробо-интро секретной фазы (тики 1..48).
    /// В промежутках между ними на экране срабатывают NuclearBW и PureInvert.
    /// </summary>
    public bool TryGetSaltIntroScreenOverlay(out Color overlayColor)
    {
        overlayColor = Color.Transparent;

        if (_state != BossPhaseState.Desperate_SaltApotheosis || _stateTimer > SaltFlashEndTick)
            return false;

        int t = _stateTimer;

        // 2x BLACK
        if ((t >= 1 && t <= 6) || (t >= 25 && t <= 30))
        {
            overlayColor = Color.Black;
            return true;
        }

        // 2x RED
        if (t >= 19 && t <= 24)
        {
            overlayColor = new Color(228, 14, 42);
            return true;
        }

        if (t >= 43 && t <= 48)
        {
            float fade = Math.Clamp((49 - t) / 3f, 0f, 1f);
            overlayColor = new Color(238, 18, 48) * fade;
            return true;
        }

        return false;
    }

    private static float ComputeSaltOverviewZoom()
    {
        if (Main.dedServ)
            return SaltOverviewZoom;

        // Цель — 50%, но на 1080p при R3=1140 слегка подгоняем (~0.45), чтобы весь увеличенный круг влез без обрезки
        float fitZoom = (Main.screenHeight * 0.5f) / (SaltDeathiumLabyrinthProjectile.R3 + 80f);
        return Math.Clamp(Math.Min(SaltOverviewZoom, fitZoom), 0.42f, SaltOverviewZoom);
    }

    private bool TryGetSaltCameraLock(out Vector2 center)
    {
        if (_desperate.ArenaCenter == Vector2.Zero)
        {
            center = Vector2.Zero;
            return false;
        }

        int t = _stateTimer;

        // До окончания обзора (тики 1..182): камера жёстко в центре портала
        if (t <= SaltOverviewHoldEndTick)
        {
            center = _desperate.ArenaCenter;
            return true;
        }

        // Тики 183..236: плавный перевод камеры с центра портала прямо на игрока у входа
        if (t <= SaltIntroEndTick)
        {
            float panT = (t - SaltOverviewHoldEndTick) / (float)(SaltIntroEndTick - SaltOverviewHoldEndTick);
            float ease = panT * panT * (3f - 2f * panT);
            Vector2 targetPos = (!Main.dedServ && Main.LocalPlayer.active)
                ? Main.LocalPlayer.Center
                : SaltDeathiumLabyrinthProjectile.ComputeEntranceSpawnPos(_desperate.ArenaCenter);

            center = Vector2.Lerp(_desperate.ArenaCenter, targetPos, ease);
            return true;
        }

        // После интро: камера свободна и следует за игроком по всему 40%-увеличенному лабиринту на 80% зуме!
        center = Vector2.Zero;
        return false;
    }

    private void EnforceSaltOuterArenaBounds()
    {
        if (_desperate.ArenaCenter == Vector2.Zero)
            return;

        float maxDist = SaltDeathiumLabyrinthProjectile.R3 + 290f;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || Vector2.Distance(p.Center, _desperate.ArenaCenter) > 4800f)
                continue;

            Vector2 rel = p.Center - _desperate.ArenaCenter;
            float dist = rel.Length();
            if (dist > maxDist)
            {
                Vector2 dir = rel / dist;
                p.Center = _desperate.ArenaCenter + dir * maxDist;
                float outVel = Vector2.Dot(p.velocity, dir);
                if (outVel > 0f)
                    p.velocity -= dir * outVel;
                p.RemoveAllGrapplingHooks();
            }
        }
    }

    /// <summary>
    /// Золотой взрыв при поглощении волной с 12+ Axiom Orbs -> мгновенный старт секретной фазы.
    /// </summary>
    private void TriggerSecretGoldAbsorptionTransition(Vector2 absorptionWorldPos)
    {
        int escapeType = ModContent.ProjectileType<DesperateNoitaGoldEscapeProjectile>();
        int gridLaserType = ModContent.ProjectileType<DesperateRedGridLaserProjectile>();
        int starType = ModContent.ProjectileType<ConclaveCrimsonStarProjectile>();
        int needleType = ModContent.ProjectileType<GrandMasterArcaneNeedle>();

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && (p.type == escapeType || p.type == gridLaserType || p.type == starType || p.type == needleType))
                p.Kill();
        }

        EffectDrawing.SpawnParallaxNeedleWave(absorptionWorldPos, 64, 14f, 44f, new Color(255, 212, 62), Color.White, lengthScale: 1.65f);
        EffectDrawing.SpawnParallaxNeedleWave(absorptionWorldPos, 32, 8f, 24f, new Color(165, 58, 255), Color.White, lengthScale: 1.35f);
        PulseCamera(absorptionWorldPos, Vector2.UnitY, 28f, 16f, 32);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f, Volume = 1.25f }, absorptionWorldPos);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.45f, Volume = 1.25f }, absorptionWorldPos);
            ScreenPostProcessSystem.TriggerNuclearBw(absorptionWorldPos, strength: 1.0f, contrast: 8.0f, flashBoost: 0.45f, decay: 0.08f);
            ScreenPostProcessSystem.TriggerPixelSort(absorptionWorldPos, strength: 1.0f, angle: 0f, threshold: 0.10f, streakLength: 0.34f, decay: 0.08f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 218, 84), peakAlpha: 0.92f, fadeInTicks: 2, fadeOutTicks: 34, worldCenter: absorptionWorldPos);
        }

        BroadcastLine("BEYOND THE WORK LIES THE HOLY MOUNTAIN. ENTER THE LABYRINTH OF DEATHIUM.", new Color(196, 118, 255));
        TransitionTo(BossPhaseState.Desperate_SaltApotheosis);
    }

    // =========================================================================
    // СЕКРЕТНАЯ ФИНАЛЬНАЯ ФАЗА: DESPERATE — SALT APOTHEOSIS (12+ AXIOM ORBS)
    // =========================================================================
    private void RunDesperateSaltApotheosis(Player target)
    {
        _stance = AnimationStance.HexConclavePose;
        NPC.dontTakeDamage = true;
        NPC.damage = 0;

        int t = _stateTimer;
        float overviewZoom = ComputeSaltOverviewZoom();

        if (t == 1)
        {
            if (_desperate.ArenaCenter == Vector2.Zero)
                _desperate.ArenaCenter = target.Center;

            _saltNeedleSpiralAngle = 0f;
            _saltPixelSortCooldown = 36;
            _saltNeedlesSuppressed = false;
            _desperate.CameraZoom = SaltCenterCloseZoom;

            Vector2 entrancePos = SaltDeathiumLabyrinthProjectile.ComputeEntranceSpawnPos(_desperate.ArenaCenter);
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead || Vector2.Distance(p.Center, _desperate.ArenaCenter) > 4800f)
                    continue;

                GrandMasterAntiCheeseSystem.RelocatePlayerByBoss(p, entrancePos);
                p.velocity = Vector2.Zero;
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    _desperate.ArenaCenter,
                    Vector2.Zero,
                    ModContent.ProjectileType<SaltDeathiumLabyrinthProjectile>(),
                    0,
                    0f,
                    Main.myPlayer,
                    ai0: NPC.whoAmI,
                    ai1: target.whoAmI
                );
            }

            NPC.netUpdate = true;
        }

        // Держим NPC в центре арены и обновляем timeLeft, чтобы Terraria не деспавнила босса по дистанции
        NPC.Center = _desperate.ArenaCenter;
        NPC.velocity = Vector2.Zero;
        if (NPC.timeLeft < 600)
            NPC.timeLeft = 600;

        // ---------------------------------------------------------------------
        // 1. ХОРЕОГРАФИЯ ВСПЫШЕК И КАМЕРЫ (тики 1..236 — игрок заморожен, атак нет)
        // ---------------------------------------------------------------------
        if (t <= SaltFlashEndTick)
        {
            _desperate.CameraZoom = SaltCenterCloseZoom;

            if (!Main.dedServ)
            {
                // Ритмичные удары стробоскопа: BLACK(1) -> BW(7) -> INVERT(13) -> RED(19) -> BLACK(25) -> BW(31) -> INVERT(37) -> RED(43)
                if (t is 1 or 7 or 13 or 19 or 25 or 31 or 37 or 43)
                {
                    float pitch = MathHelper.Lerp(-0.55f, 0.35f, t / 48f);
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = pitch, Volume = 0.95f }, _desperate.ArenaCenter);
                    PulseCamera(_desperate.ArenaCenter, Vector2.UnitY, 14f, 14f, 6);
                }

                if ((t >= 7 && t <= 12) || (t >= 31 && t <= 36))
                {
                    ScreenPostProcessSystem.TriggerNuclearBw(_desperate.ArenaCenter, strength: 1.0f, contrast: 9.0f, flashBoost: 0.38f, decay: 0.90f);
                    ScreenPostProcessSystem.TriggerPixelSort(_desperate.ArenaCenter, strength: 0.95f, angle: t > 20 ? MathHelper.PiOver2 : 0f, threshold: 0.12f, streakLength: 0.28f, decay: 0.85f);
                }

                if (t == 13 || t == 37)
                    ScreenPostProcessSystem.TriggerPureInvert(6);
            }
        }
        else if (t <= SaltCenterHoldEndTick)
        {
            _desperate.CameraZoom = SaltCenterCloseZoom;
        }
        else if (t <= SaltZoomOutEndTick)
        {
            float zT = (t - SaltCenterHoldEndTick) / (float)(SaltZoomOutEndTick - SaltCenterHoldEndTick);
            float ease = zT * zT * (3f - 2f * zT);
            _desperate.CameraZoom = MathHelper.Lerp(SaltCenterCloseZoom, overviewZoom, ease);

            if (!Main.dedServ && t == SaltCenterHoldEndTick + 1)
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.50f, Volume = 1.15f }, _desperate.ArenaCenter);
        }
        else if (t <= SaltOverviewHoldEndTick)
        {
            _desperate.CameraZoom = overviewZoom;
        }
        else if (t <= SaltIntroEndTick)
        {
            float inT = (t - SaltOverviewHoldEndTick) / (float)(SaltIntroEndTick - SaltOverviewHoldEndTick);
            float ease = inT * inT * (3f - 2f * inT);
            _desperate.CameraZoom = MathHelper.Lerp(overviewZoom, SaltGameplayZoom, ease);

            if (!Main.dedServ && t == SaltOverviewHoldEndTick + 1)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.15f, Volume = 1.0f }, _desperate.ArenaCenter);
        }
        else
        {
            _desperate.CameraZoom = SaltGameplayZoom;
        }

        // Заморозка игрока строго на входе, пока идёт движ с камерой
        if (t <= SaltIntroEndTick)
        {
            Vector2 entrancePos = SaltDeathiumLabyrinthProjectile.ComputeEntranceSpawnPos(_desperate.ArenaCenter);
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead || Vector2.Distance(p.Center, _desperate.ArenaCenter) > 4800f)
                    continue;

                p.Center = entrancePos;
                p.velocity = Vector2.Zero;
                p.RemoveAllGrapplingHooks();
                p.fallStart = (int)(p.position.Y / 16f);
                Lighting.AddLight(p.Center, 1.35f, 1.35f, 1.35f);
            }

            if (t == SaltIntroEndTick && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.25f, Volume = 1.15f }, entrancePos);
                PulseCamera(entrancePos, Vector2.UnitY, 12f, 12f, 10);
            }

            return; // Пока камера движется — иглы не летят, глаза не стреляют!
        }

        // ---------------------------------------------------------------------
        // 2. АКТИВНАЯ ФАЗА ЛАБИРИНТА (t > SaltIntroEndTick)
        // ---------------------------------------------------------------------
        EnforceSaltOuterArenaBounds();

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || Vector2.Distance(p.Center, _desperate.ArenaCenter) > 4800f)
                continue;

            if (p.wingTimeMax > 0)
                p.wingTime = Math.Max(p.wingTime, Math.Min(p.wingTimeMax, 45f));
            p.fallStart = (int)(p.position.Y / 16f);
            Lighting.AddLight(p.Center, 1.35f, 1.35f, 1.35f);
        }

        float distToPortal = Vector2.Distance(target.Center, _desperate.ArenaCenter);
        float progress = Math.Clamp(
            1f - (distToPortal - SaltDeathiumLabyrinthProjectile.PortalTouchRadius)
                / (SaltDeathiumLabyrinthProjectile.R3 - SaltDeathiumLabyrinthProjectile.PortalTouchRadius),
            0f,
            1f
        );

        // Отключаем иглы, как только игрок вплотную приближается к внутреннему кольцу и порталу
        _saltNeedlesSuppressed = distToPortal <= SaltNeedleSuppressDistance;

        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.TriggerEdgeDepth(
                worldCenter: target.Center,
                strength: 0.36f + progress * 0.22f,
                radius: 1.35f,
                decay: 0.28f
            );

            // Начиная с 50% пути: периодический PixelSort + мягкое притяжение пространства к порталу
            if (progress >= 0.50f)
            {
                float halfT = (progress - 0.50f) / 0.50f; // 0..1 от середины пути до самого портала

                ScreenPostProcessSystem.RequestFocusWarp(
                    worldCenter: _desperate.ArenaCenter,
                    strength: MathHelper.Lerp(0.16f, 0.58f, halfT),
                    powerScale: MathHelper.Lerp(0.18f, 0.34f, halfT),
                    maxRadius: MathHelper.Lerp(0.28f, 0.52f, halfT),
                    chroma: MathHelper.Lerp(0.002f, 0.007f, halfT),
                    rise: 0.45f,
                    fall: 0.14f
                );

                if (--_saltPixelSortCooldown <= 0)
                {
                    _saltPixelSortCooldown = Math.Max(46, (int)MathHelper.Lerp(92f, 46f, halfT));
                    float sortAngle = Main.rand.NextBool()
                        ? (target.Center - _desperate.ArenaCenter).SafeNormalize(Vector2.UnitX).ToRotation()
                        : Main.rand.NextFloat(-0.35f, 0.35f);

                    ScreenPostProcessSystem.TriggerPixelSort(
                        worldCenter: target.Center,
                        strength: MathHelper.Lerp(0.58f, 0.84f, halfT),
                        angle: sortAngle,
                        threshold: 0.18f,
                        streakLength: MathHelper.Lerp(0.11f, 0.20f, halfT),
                        decay: 0.25f
                    );

                    SoundEngine.PlaySound(SoundID.Item105 with { Pitch = 0.25f + halfT * 0.35f, Volume = 0.42f }, target.Center);
                }
            }
        }

        // Чёрные длинные тонкие иглы из центрального фиолетового портала (отключаются рядом с порталом!)
        if (!_saltNeedlesSuppressed
            && t >= SaltNeedleWaveStartTick
            && (t - SaltNeedleWaveStartTick) % SaltNeedleWaveInterval == 0
            && Main.netMode != NetmodeID.MultiplayerClient)
        {
            SpawnSaltPortalNeedles();
        }

        // Периодические глаза-лазеры Deathium
        if (t >= SaltEyeLaserStartTick
            && (t - SaltEyeLaserStartTick) % SaltEyeLaserInterval == 0
            && Main.netMode != NetmodeID.MultiplayerClient)
        {
            SpawnSaltEyeLaser(target);
        }

        // Победа: игрок достиг фиолетового портала Holy Mountain в центре!
        if (distToPortal <= SaltDeathiumLabyrinthProjectile.PortalTouchRadius)
            CompleteSaltApotheosisVictory();
    }

    private void SpawnSaltPortalNeedles()
    {
        int needleType = ModContent.ProjectileType<SaltDeathiumNeedleProjectile>();
        const int count = 8;
        float speed = 7.4f;

        for (int i = 0; i < count; i++)
        {
            float angle = _saltNeedleSpiralAngle + i * (MathHelper.TwoPi / count);
            Vector2 dir = angle.ToRotationVector2();
            Vector2 spawnPos = _desperate.ArenaCenter + dir * 78f;

            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                spawnPos,
                dir * speed,
                needleType,
                0,
                0f,
                Main.myPlayer,
                ai0: NPC.whoAmI
            );
        }

        _saltNeedleSpiralAngle = MathHelper.WrapAngle(_saltNeedleSpiralAngle + 0.24f);

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item105 with { Pitch = 0.35f, Volume = 0.55f }, _desperate.ArenaCenter);
    }

    private void SpawnSaltEyeLaser(Player target)
    {
        float playerAng = (target.Center - _desperate.ArenaCenter).SafeNormalize(Vector2.UnitX).ToRotation();
        float eyeAng = playerAng + Main.rand.NextFloat(1.1f, MathHelper.TwoPi - 1.1f);
        Vector2 eyePos = _desperate.ArenaCenter + eyeAng.ToRotationVector2() * (SaltDeathiumLabyrinthProjectile.R3 + 165f);

        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            eyePos,
            Vector2.Zero,
            ModContent.ProjectileType<SaltDeathiumEyeLaserProjectile>(),
            0,
            0f,
            Main.myPlayer,
            ai0: target.whoAmI,
            ai1: NPC.whoAmI
        );
    }

    private void CompleteSaltApotheosisVictory()
    {
        NPC.Center = _desperate.ArenaCenter;
        NPC.velocity = Vector2.Zero;

        int labType = ModContent.ProjectileType<SaltDeathiumLabyrinthProjectile>();
        int needleType = ModContent.ProjectileType<SaltDeathiumNeedleProjectile>();
        int eyeType = ModContent.ProjectileType<SaltDeathiumEyeLaserProjectile>();

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && (p.type == labType || p.type == needleType || p.type == eyeType))
                p.Kill();
        }

        EffectDrawing.SpawnParallaxNeedleWave(_desperate.ArenaCenter, 60, 14f, 44f, new Color(172, 68, 255), Color.White, lengthScale: 1.65f);
        EffectDrawing.SpawnParallaxNeedleWave(_desperate.ArenaCenter, 36, 10f, 32f, Color.Black, new Color(210, 145, 255), lengthScale: 1.45f);
        PulseCamera(_desperate.ArenaCenter, Vector2.UnitY, 26f, 16f, 32);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.25f, Volume = 1.25f }, _desperate.ArenaCenter);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.30f, Volume = 1.25f }, _desperate.ArenaCenter);
            ScreenPostProcessSystem.TriggerNuclearBw(_desperate.ArenaCenter, strength: 1.0f, contrast: 7.5f, flashBoost: 0.45f, decay: 0.08f);
            ScreenPostProcessSystem.TriggerPixelSort(_desperate.ArenaCenter, strength: 1.0f, angle: 0f, threshold: 0.10f, streakLength: 0.34f, decay: 0.08f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(185, 95, 255), peakAlpha: 0.88f, fadeInTicks: 2, fadeOutTicks: 32, worldCenter: _desperate.ArenaCenter);
        }

        BroadcastLine("THE HOLY MOUNTAIN OPENS. THE GRAND MASTER FALLS INTO SILENCE.", new Color(210, 138, 255));
        TransitionTo(BossPhaseState.DeathSupernova);
    }
}