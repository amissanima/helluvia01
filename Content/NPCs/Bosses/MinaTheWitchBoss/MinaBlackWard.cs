#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Configs;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaAmuletWardOrbProjectile
{
    // --- ЧЁРНАЯ СФЕРА (SlotIndex == 1): Безопасный Конус Бездны под Рывки Мины ---
    // Акт 1: 5 перестановок (Сверху/Снизу/Слева/Справа -> 2.0 сек активного конуса)
    // Акт 2 (Финал): Статичный конус -> Превращение глифов в звёзды (56 тиков)
    //        -> Протекание линий созвездий (64 тика) -> Вспышка -> Плавное вращение (7.0 сек)!
    private const int BlackStaticShots = 5;
    private const int BlackJump = 8;
    private const int BlackTelegraph = 30;
    private const int BlackLocked = 14;
    private const int BlackHold = 120;      // 2.0 секунды
    private const int BlackFade = 12;
    private const int BlackCycle = BlackJump + BlackTelegraph + BlackHold + BlackFade; // 170 тиков

    private const int BlackStaticEnd = BlackStaticShots * BlackCycle; // 850
    private const int BlackSpinPrep = 24;
    private const int BlackSpinJump = 10;
    private const int BlackSpinTelegraph = 32;
    private const int BlackMorphTicks = 56;       // Глифы превращаются в красные и белые звёзды
    private const int BlackThreadTicks = 64;      // Линии созвездий текут между звёздами
    private const int BlackSpinRotateHold = 420;  // 7.0 сек медленного вращения после вспышки!
    private const int BlackSpinFade = 24;

    private const int BlackSpinStart = BlackStaticEnd + BlackSpinPrep;
    private const int BlackSpinFireAt = BlackSpinStart + BlackSpinJump + BlackSpinTelegraph;
    private const int BlackSpinThreadAt = BlackSpinFireAt + BlackMorphTicks;
    private const int BlackSpinRotateAt = BlackSpinThreadAt + BlackThreadTicks;
    private const int BlackSpinFadeAt = BlackSpinRotateAt + BlackSpinRotateHold;
    private const int BlackDockAt = BlackSpinFadeAt + BlackSpinFade;
    private const int BlackDock = 36;
    private const int BlackCooldown = 36 * 60;

    private const float BlackSpawnOffsetPx = 245f;
    private const float BlackSafeConeHalfAngle = 0.52f;
    private const float BlackSpinAngularSpeed = 0.0076f;  // Чуть медленнее (~26°/сек), удобно следить за Миной!
    private const float BlackBeamLength = 2600f;

    private int _blackLastCardinal = -1;
    private float _blackSpinDir = 1f;
    private float _blackFlashPulse;

    // Параметры ИЗОЛИРОВАННОГО PixelSort (применяется ТОЛЬКО к RenderTarget тьмы, не задевая игрока и лазеры!)
    private float _voidSortIntensity;
    private float _voidSortAngle;
    private float _voidSortStreak = 0.28f;
    private float _voidSortDecay = 0.14f;

    internal float VoidSortIntensity => _voidSortIntensity;
    internal float VoidSortAngle => _voidSortAngle;
    internal float VoidSortStreak => _voidSortStreak;

    private bool BlackInStatic => SlotIndex == 1 && Age > 0 && Age <= BlackStaticEnd;
    private int BlackStep => (Age - 1) % BlackCycle;
    private int BlackShotIndex => (Age - 1) / BlackCycle;

    private bool BlackStaticFiring =>
        BlackInStatic && BlackStep >= BlackJump + BlackTelegraph && BlackStep < BlackJump + BlackTelegraph + BlackHold;

    private bool BlackInSpin => SlotIndex == 1 && Age > BlackSpinStart && Age < BlackDockAt;
    private bool BlackSpinFiring => SlotIndex == 1 && Age >= BlackSpinFireAt && Age < BlackSpinFadeAt;
    private bool BlackSpinRotating => SlotIndex == 1 && Age >= BlackSpinRotateAt && Age < BlackSpinFadeAt;

    internal bool BlackAbyssOpen =>
        SlotIndex == 1 && (
            (BlackInStatic && BlackStep >= BlackJump) ||
            (Age > BlackSpinStart + BlackSpinJump && Age < BlackDockAt)
        );

    internal bool BlackHolding => false;
    internal bool BlackSpectacleVisible => BlackAbyssOpen;
    internal bool BlackFieldActive => BlackAbyssOpen;

    private bool BlackCanDamage => BlackStaticFiring || BlackSpinFiring;

    internal float BlackMorphProgress =>
        !BlackInSpin || Age < BlackSpinFireAt ? 0f : Unit((Age - BlackSpinFireAt) / (float)BlackMorphTicks);

    internal float BlackConstellationProgress =>
        !BlackInSpin || Age < BlackSpinThreadAt ? 0f : Unit((Age - BlackSpinThreadAt) / (float)BlackThreadTicks);

    internal void DebugStartBlack(string key, Player player)
    {
        _blastPlayed = false;
        _fieldAnchored = false;
        _fracturePlayed = false;
        _blackLastCardinal = -1;
        _voidSortIntensity = 0f;

        if (key is "spin" or "collapse")
        {
            Projectile.Center = player.Center + new Vector2(0f, BlackSpawnOffsetPx);
            Projectile.ai[2] = BlackStaticEnd;
        }
        else
        {
            Projectile.Center = player.Center + new Vector2(0f, BlackSpawnOffsetPx);
            Projectile.ai[2] = 0;
        }
        Projectile.netUpdate = true;
    }

    private void TriggerVoidOnlyPixelSort(float strength, float angle, float streak = 0.30f, float decay = 0.14f)
    {
        if (strength >= _voidSortIntensity)
        {
            _voidSortIntensity = strength;
            _voidSortAngle = angle;
            _voidSortStreak = streak;
            _voidSortDecay = decay;
        }
    }

    private static Vector2 GetCardinalOffset(int cardinal) => cardinal switch
    {
        0 => new Vector2(0f, BlackSpawnOffsetPx),
        1 => new Vector2(0f, -BlackSpawnOffsetPx),
        2 => new Vector2(-BlackSpawnOffsetPx, 0f),
        _ => new Vector2(BlackSpawnOffsetPx, 0f)
    };

    private void TickBlack(MinaTheWitchBoss boss, Vector2 orbit)
    {
        if (_blackFlashPulse > 0f)
            _blackFlashPulse = Math.Max(0f, _blackFlashPulse - 0.08f);

        if (_voidSortIntensity > 0.002f)
        {
            _voidSortIntensity = MathHelper.Lerp(_voidSortIntensity, 0f, _voidSortDecay);
            if (_voidSortIntensity < 0.004f) _voidSortIntensity = 0f;
        }

        if (Age <= 0)
        {
            Projectile.Center = orbit;
            if (Age < 0) { Projectile.ai[2]++; return; }
            if (!boss.CanSendWard(1) || Main.netMode == NetmodeID.MultiplayerClient) return;
            boss.ClaimWardSlot(1);
        }

        Projectile.ai[2]++;

        if (boss.NPC.target >= Main.maxPlayers) return;
        Player target = Main.player[boss.NPC.target];

        // Во ВСЮ активную фазу Чёрной сферы — сильно сдвигаем углы экрана на игрока (эффект глубины в центре)!
        if (BlackAbyssOpen && !Main.dedServ && Main.LocalPlayer.active)
        {
            float breathe = 0.10f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.5f);
            float depthStrength = BlackSpinRotating ? (1.72f + breathe) : (1.46f + breathe);
            ScreenPostProcessSystem.TriggerEdgeDepth(Main.LocalPlayer.Center, strength: depthStrength, radius: 1.08f, decay: 0.16f);
            ScreenPostProcessSystem.TriggerFisheye(Main.LocalPlayer.Center, strength: BlackSpinRotating ? -0.24f : -0.18f, radius: 1.06f, decay: 0.16f);
        }

        // =====================================================================
        // АКТ 1: 5 СТАТИЧНЫХ БЕЗОПАСНЫХ КОНУСОВ (Сверху / Снизу / Слева / Справа)
        // =====================================================================
        if (BlackInStatic)
        {
            int step = BlackStep;

            if (step == 0)
            {
                _from = Projectile.Center;
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    int card = Main.rand.Next(4);
                    if (card == _blackLastCardinal)
                        card = (card + 1 + Main.rand.Next(3)) % 4;
                    _blackLastCardinal = card;

                    _to = target.Center + GetCardinalOffset(card);
                    _aim = (target.Center - _to).SafeNormalize(-Vector2.UnitY).ToRotation();
                    Projectile.netUpdate = true;
                }
            }

            if (step < BlackJump)
            {
                float t = Math.Clamp((step + 1f) / BlackJump, 0f, 1f);
                Projectile.Center = Vector2.Lerp(_from, _to, 1f - MathF.Pow(1f - t, 3f));
                if (step == BlackJump - 1)
                    MinaTheWitchBoss.NeedlePath(_from, _to, palm: false, orb: true);
                return;
            }

            boss.OpenVoidSky(Projectile.whoAmI);
            Projectile.Center = _to;

            if (step <= BlackJump + BlackTelegraph - BlackLocked)
            {
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    _aim = (target.Center - Projectile.Center).SafeNormalize(-Vector2.UnitY).ToRotation();
                    if (step == BlackJump + BlackTelegraph - BlackLocked)
                        Projectile.netUpdate = true;
                }
                if (step == BlackJump + BlackTelegraph - BlackLocked && !Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.35f, Volume = 0.72f }, Projectile.Center);
                return;
            }

            int holdTick = step - (BlackJump + BlackTelegraph);
            if (holdTick == 0 && !Main.dedServ)
                PlayVoidConeOpenBurst(isFinale: false);

            if (holdTick >= 0 && holdTick < BlackHold && !Main.dedServ)
                TickVoidAbyssAtmosphere(holdTick, isFinale: false);

            return;
        }

        // Короткий треск перед финальным конусом
        if (Age > BlackStaticEnd && Age <= BlackSpinStart)
        {
            if (Age == BlackStaticEnd + 1 && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.45f, Volume = 1.05f }, Projectile.Center);
                ShakeVoid(14f);
            }
            return;
        }

        // =====================================================================
        // АКТ 2 (ФИНАЛ): МОРФ ГЛИФОВ В ЗВЁЗДЫ -> ЛИНИИ СОЗВЕЗДИЙ -> ВСПЫШКА -> МЕДЛЕННОЕ ВРАЩЕНИЕ
        // =====================================================================
        if (BlackInSpin)
        {
            int spinAge = Age - BlackSpinStart;
            if (spinAge == 1)
            {
                _from = Projectile.Center;
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    int card = Main.rand.Next(4);
                    _to = target.Center + GetCardinalOffset(card);
                    _aim = (target.Center - _to).SafeNormalize(-Vector2.UnitY).ToRotation();
                    _blackSpinDir = Main.rand.NextBool() ? 1f : -1f;
                    Projectile.netUpdate = true;
                }
            }

            if (spinAge <= BlackSpinJump)
            {
                float t = Math.Clamp(spinAge / (float)BlackSpinJump, 0f, 1f);
                Projectile.Center = Vector2.Lerp(_from, _to, 1f - MathF.Pow(1f - t, 3f));
                if (spinAge == BlackSpinJump)
                    MinaTheWitchBoss.NeedlePath(_from, _to, palm: true, orb: true);
                return;
            }

            boss.OpenVoidSky(Projectile.whoAmI);
            Projectile.Center = _to;

            if (Age < BlackSpinFireAt)
            {
                if (Age <= BlackSpinFireAt - 14 && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    _aim = (target.Center - Projectile.Center).SafeNormalize(-Vector2.UnitY).ToRotation();
                    if (Age == BlackSpinFireAt - 14)
                        Projectile.netUpdate = true;
                }
                if (Age == BlackSpinFireAt - 14 && !Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item117 with { Pitch = -0.42f, Volume = 1.15f }, Projectile.Center);
                    ShakeVoid(12f);
                }
                return;
            }

            if (BlackSpinFiring)
            {
                // 1. Старт конуса + превращение глифов в красные и белые звёзды (лазеры ПОКА стоят на месте!)
                if (Age == BlackSpinFireAt && !Main.dedServ)
                {
                    PlayVoidConeOpenBurst(isFinale: false);
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.25f, Volume = 0.95f }, Projectile.Center);
                }

                // Лёгкий abyss-only PixelSort во время морфа глифов
                if (Age >= BlackSpinFireAt && Age < BlackSpinThreadAt && !Main.dedServ && (Age - BlackSpinFireAt) == 24)
                    TriggerVoidOnlyPixelSort(0.88f, _aim + MathHelper.PiOver2, streak: 0.28f, decay: 0.14f);

                // 2. Старт протекания линий созвездий между звёздами (лазеры всё ещё СТОЯТ на месте!)
                if (Age == BlackSpinThreadAt && !Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.15f, Volume = 1.0f }, Projectile.Center);
                    TriggerVoidOnlyPixelSort(0.95f, _aim, streak: 0.32f, decay: 0.13f);
                }

                // 3. ТОЛЬКО ПОСЛЕ СОЗВЕЗДИЯ -> МОЩНАЯ ВСПЫШКА И СТАРТ ПЛАВНОГО ВРАЩЕНИЯ ЛАЗЕРОВ!
                if (Age == BlackSpinRotateAt && !Main.dedServ)
                    PlayVoidConeOpenBurst(isFinale: true);

                if (BlackSpinRotating)
                {
                    int rotTick = Age - BlackSpinRotateAt;
                    float ramp = Math.Clamp(rotTick / 35f, 0f, 1f);
                    _aim = MathHelper.WrapAngle(_aim + _blackSpinDir * BlackSpinAngularSpeed * ramp);

                    if (!Main.dedServ)
                        TickVoidAbyssAtmosphere(rotTick, isFinale: true);
                }
                else if (!Main.dedServ)
                {
                    // Во время морфа и созвездий чёрный огонь и дым уже бьют наружу от лазеров
                    TickVoidAbyssAtmosphere(Age - BlackSpinFireAt, isFinale: false, suppressInverts: true);
                }
            }
            return;
        }

        // Стыковка обратно на орбиту
        float back = (Age - BlackDockAt) / (float)BlackDock;
        if (Age == BlackDockAt)
            _fracture = Projectile.Center;
        Projectile.Center = Vector2.SmoothStep(_fracture, orbit, Math.Clamp(back, 0f, 1f));
        if (back >= 1f)
        {
            Projectile.ai[2] = -BlackCooldown;
            _fieldAnchored = false;
            _voidSortIntensity = 0f;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                boss.ReleaseWardSlot(1);
            Projectile.netUpdate = Main.netMode != NetmodeID.MultiplayerClient;
        }
    }

    private void PlayVoidConeOpenBurst(bool isFinale)
    {
        bool reduce = ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes;
        _blackFlashPulse = 1.0f;

        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = isFinale ? -0.45f : -0.28f, Volume = isFinale ? 1.28f : 0.95f }, Projectile.Center);
        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = 0.88f }, Projectile.Center);
        if (isFinale)
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.50f, Volume = 1.15f }, Projectile.Center);

        ShakeVoid(isFinale ? 25f : 13f);

        // PixelSort запускаем ТОЛЬКО на изолированный слой тьмы!
        TriggerVoidOnlyPixelSort(isFinale ? 1.18f : 0.92f, _aim + MathHelper.PiOver2, streak: isFinale ? 0.42f : 0.28f, decay: 0.13f);

        if (!reduce)
        {
            ScreenPostProcessSystem.TriggerPureInvert(isFinale ? 3 : 2);
            ScreenPostProcessSystem.TriggerNuclearBw(Projectile.Center, isFinale ? 0.98f : 0.78f, 6.0f, isFinale ? 0.34f : 0.26f, invert: false, decay: 0.24f);
            if (isFinale)
                ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, 0.40f, 1, 16, Projectile.Center);
        }

        var pal = EffectDrawing.MinaVoidWardPalette.Default;
        for (int side = -1; side <= 1; side += 2)
        {
            float rayAng = _aim + side * BlackSafeConeHalfAngle;
            float outAng = rayAng + side * MathHelper.PiOver2;
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center + rayAng.ToRotationVector2() * 64f,
                count: isFinale ? 28 : 16, minSpeed: 14f, maxSpeed: 44f,
                glowColor: pal.AbyssCrimson, coreColor: pal.PureWhite,
                drag: 0.91f, minLife: 14, maxLife: 28, lengthScale: 1.45f,
                coneAngle: outAng, coneSpread: 0.95f
            );
        }
    }

    private void TickVoidAbyssAtmosphere(int holdTick, bool isFinale, bool suppressInverts = false)
    {
        bool reduce = ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes;
        var pal = EffectDrawing.MinaVoidWardPalette.Default;

        // Постоянный выплеск чёрного дыма и багровых искр строго НАРУЖУ от границ конуса
        if (holdTick % 3 == 0)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float rayAng = _aim + side * BlackSafeConeHalfAngle;
                Vector2 dir = rayAng.ToRotationVector2();
                Vector2 outNorm = side < 0 ? new Vector2(dir.Y, -dir.X) : new Vector2(-dir.Y, dir.X);
                float outAng = outNorm.ToRotation();
                float distAlong = Main.rand.NextFloat(40f, 920f);
                Vector2 pt = Projectile.Center + dir * distAlong + outNorm * 14f;

                EffectDrawing.SpawnParallaxNeedleWave(
                    pt, count: 2, minSpeed: 10f, maxSpeed: 28f,
                    glowColor: side > 0 ? pal.AbyssCrimson : pal.VoidViolet, coreColor: pal.PureWhite,
                    drag: 0.89f, minLife: 10, maxLife: 20, lengthScale: 1.10f,
                    coneAngle: outAng, coneSpread: 0.65f
                );

                Dust smoke = Dust.NewDustPerfect(pt, DustID.Smoke, outNorm.RotatedByRandom(0.55f) * Main.rand.NextFloat(6f, 16f),
                    Alpha: 45, newColor: Color.Black, Scale: Main.rand.NextFloat(2.0f, 3.2f));
                smoke.noGravity = true;
            }
        }

        // Сильный ИЗОЛИРОВАННЫЙ PixelSort исключительно по глифам и звёздам во тьме!
        int sortPeriod = isFinale ? 58 : 42;
        if (holdTick > 0 && holdTick % sortPeriod == 0)
        {
            _blackFlashPulse = 0.78f;
            float sortAngle = _aim + ((holdTick / sortPeriod) % 2 == 0 ? MathHelper.PiOver2 : 0f);
            TriggerVoidOnlyPixelSort(isFinale ? 1.15f : 1.02f, sortAngle, streak: isFinale ? 0.40f : 0.34f, decay: 0.12f);
        }

        if (suppressInverts) return;

        // Пара резких BW-инверсий / мерцаний
        bool invertBeat = isFinale
            ? (holdTick is 84 or 90 or 204 or 210 or 324 or 330)
            : (holdTick is 52 or 58 or 96);

        if (invertBeat && !reduce)
        {
            _blackFlashPulse = 0.95f;
            ScreenPostProcessSystem.TriggerPureInvert(2);
            ScreenPostProcessSystem.TriggerNuclearBw(
                Main.LocalPlayer.Center,
                strength: 0.92f,
                contrast: 6.4f,
                flashBoost: 0.30f,
                invert: (holdTick % 4 == 0),
                decay: 0.28f
            );
        }
    }

    private bool BlackColliding(Rectangle targetHitbox)
    {
        if (!BlackCanDamage)
            return false;

        Vector2 pCenter = targetHitbox.Center.ToVector2();
        Vector2 rel = pCenter - Projectile.Center;
        float dist = rel.Length();

        if (dist < 38f)
            return true;

        float angleDiff = MathF.Abs(MathHelper.WrapAngle(rel.ToRotation() - _aim));
        if (angleDiff >= BlackSafeConeHalfAngle - 0.032f)
            return true;

        for (int side = -1; side <= 1; side += 2)
        {
            float ang = _aim + side * BlackSafeConeHalfAngle;
            float cp = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                Projectile.Center, Projectile.Center + ang.ToRotationVector2() * BlackBeamLength, 14f, ref cp))
                return true;
        }

        return false;
    }

    private void ShakeVoid(float power) =>
        Main.instance.CameraModifiers.Add(new PunchCameraModifier(Projectile.Center, Vector2.UnitY,
            power, 15f, 18, 2600f, "MinaVoid"));

    internal void GetBlackConeDrawState(out float abyssOpacity, out float telegraphT, out bool firing, out float fireFade)
    {
        telegraphT = 0f;
        abyssOpacity = 1f;
        fireFade = 1f;
        firing = BlackStaticFiring || BlackSpinFiring;

        if (BlackInStatic)
        {
            int step = BlackStep;
            if (step < BlackJump + BlackTelegraph)
            {
                telegraphT = Unit((step - BlackJump) / (float)BlackTelegraph);
                abyssOpacity = MathHelper.SmoothStep(0f, 0.72f, telegraphT);
            }
            else if (step < BlackJump + BlackTelegraph + BlackHold)
            {
                telegraphT = 1f;
                abyssOpacity = 1f;
                fireFade = 1f;
            }
            else
            {
                float f = Unit((step - (BlackJump + BlackTelegraph + BlackHold)) / (float)BlackFade);
                abyssOpacity = 1f - f;
                fireFade = 1f - f;
                firing = true;
            }
        }
        else if (BlackInSpin)
        {
            if (Age < BlackSpinFireAt)
            {
                telegraphT = Unit((Age - (BlackSpinStart + BlackSpinJump)) / (float)BlackSpinTelegraph);
                abyssOpacity = MathHelper.SmoothStep(0f, 0.78f, telegraphT);
            }
            else if (Age < BlackSpinFadeAt)
            {
                telegraphT = 1f;
                abyssOpacity = 1f;
                fireFade = 1f;
            }
            else
            {
                float f = Unit((Age - BlackSpinFadeAt) / (float)BlackSpinFade);
                abyssOpacity = 1f - f;
                fireFade = 1f - f;
                firing = true;
            }
        }
    }

    internal void DrawBlackAbyssElementsOnly(SpriteBatch sb)
    {
        if (!BlackSpectacleVisible) return;
        GetBlackConeDrawState(out float abyssOpacity, out _, out _, out _);
        EffectDrawing.DrawMinaVoidAbyssElements(
            sb: sb,
            originWorld: Projectile.Center,
            coneAngle: _aim,
            safeHalfSpread: BlackSafeConeHalfAngle,
            abyssAlpha: abyssOpacity,
            morphProgress: BlackMorphProgress,
            constellationProgress: BlackConstellationProgress,
            flashPulse: _blackFlashPulse
        );
    }

    internal void DrawBlackSpectacle(SpriteBatch sb, Matrix transform, int canvasWidth, int canvasHeight, Texture2D? preSortedAbyss = null)
    {
        if (!BlackSpectacleVisible) return;

        bool isFinale = BlackInSpin;
        GetBlackConeDrawState(out float abyssOpacity, out float telegraphT, out bool firing, out float fireFade);

        EffectDrawing.DrawMinaVoidConeAbyss(
            sb: sb,
            originWorld: Projectile.Center,
            coneAngle: _aim,
            safeHalfSpread: BlackSafeConeHalfAngle,
            beamLengthPx: BlackBeamLength,
            abyssOpacity: abyssOpacity,
            telegraphCharge: telegraphT,
            firing: firing,
            isRotatingFinale: isFinale,
            fireFade: fireFade,
            morphProgress: BlackMorphProgress,
            constellationProgress: BlackConstellationProgress,
            flashPulse: _blackFlashPulse,
            seed: Projectile.whoAmI * 2.1f + (isFinale ? 99f : BlackShotIndex * 5.3f),
            targetTransform: transform,
            canvasWidth: canvasWidth,
            canvasHeight: canvasHeight,
            preSortedAbyssTexture: preSortedAbyss
        );

        DrawBlackOrbBody(sb, firing ? 1f : telegraphT, isFinale, transform);
    }

    private void DrawBlackOrbBody(SpriteBatch sb, float charge, bool isFinale, Matrix? transform = null)
    {
        Vector2 sc = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        var pal = EffectDrawing.MinaVoidWardPalette.Default;
        float size = (isFinale ? 64f : 52f) + 10f * charge;

        EffectDrawing.Draw3DGyroscopeQuad(
            sb, EffectDrawing.DemonicRuneRing, Projectile.Center,
            radiusPx: size * 1.15f,
            spinZ: time * 2.4f, pitchX: 0.72f, yawY: MathF.Sin(time * 1.3f) * 0.45f, rollAfterZ: _aim,
            tint: pal.AbyssCrimson * (0.78f * Math.Max(0.45f, charge)),
            additive: true, transformMatrix: transform, passes: 1
        );

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(bloom, sc, null, EffectDrawing.Surface(Color.Black, 0.98f),
            0f, bloom.Size() * 0.5f, (size * 1.48f) / bloom.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawSolarPlanetSphere(sb, Projectile.Center, size, charge * 0.55f, 3.1f,
            Color.Black, new Color(12, 2, 20), pal.AbyssCrimson, 1f, transform);

        Ring(sb, sc, size * 1.24f, 1f, time * 1.8f, pal.AbyssCrimson, 0.85f);
        Ring(sb, sc, size * 1.14f, 1f, -time * 2.2f, pal.PureWhite, 0.55f);

        EffectDrawing.DrawSphericalLightningCage(sb, sc, size * 0.64f, time * 2.8f, 1.7f,
            frontHalf: true, darkColor: Color.Black, glowColor: pal.AbyssCrimson, coreColor: pal.PureWhite,
            arcCount: isFinale ? 5 : 3, opacity: 0.92f, thicknessPx: 2.0f);

        if (charge > 0.25f)
        {
            EffectDrawing.DrawSharpCrossFlare(sc, _aim, 0.16f, 46f + 82f * charge, 7.5f,
                pal.PitchBlack, pal.AbyssCrimson, pal.PureWhite, 0.94f, 0.65f);
        }
    }

    private void DrawBlackWard(SpriteBatch sb)
    {
        if (BlackSpectacleVisible)
        {
            if (Main.drawToScreen)
                DrawBlackSpectacle(sb, Main.GameViewMatrix.TransformationMatrix, Main.screenWidth, Main.screenHeight, null);
            return;
        }

        DrawBlackOrbBody(sb, 0.45f, isFinale: false);

        if (Age > BlackStaticEnd && Age <= BlackSpinStart)
        {
            float split = (Age - BlackStaticEnd) / (float)BlackSpinPrep;
            Vector2 sc = Projectile.Center - Main.screenPosition;
            float time = Main.GlobalTimeWrappedHourly;
            var pal = EffectDrawing.MinaVoidWardPalette.Default;
            Ring(sb, sc, 175f * (1f - split) + 28f, 0.80f, -time * 2.5f, pal.AbyssCrimson, split);
            EffectDrawing.DrawSharpCrossFlare(sc, time, 0.16f, 195f * split, 11f,
                pal.PitchBlack, pal.AbyssCrimson, pal.PureWhite, split);
        }
    }
}
