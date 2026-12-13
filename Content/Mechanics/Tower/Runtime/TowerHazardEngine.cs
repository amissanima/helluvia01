#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

/// Модульный движок активных дебафов и ивентов этажа башни (детонирующие пентаграммы,
/// вращающиеся мечи, объёмные лучи с прицелом, случайный объёмный туман и др.).
public static class TowerHazardEngine
{
    private sealed class DetonatingSealInstance
    {
        public Vector2 WorldCenter;
        public int RemainingTicks;
        public int MaxTicks;
        public float RadiusPx;
        public float DamagePercent;
        public Color PrimaryColor;
        public Color AccentColor;
        public Color CoreColor;
    }

    private sealed class PhantomBladeInstance
    {
        public Vector2 WorldPos;
        public Vector2 Velocity;
        public float OrbitAngle;
        public float BladeRotation;
        public int State; // 0 = патруль/орбита, 1 = телеграф прицеливания, 2 = рывок в игрока
        public int StateTimer;
        public Vector2 DashDir;
        public float DamagePercent;
        public Color PrimaryColor;
        public Color AccentColor;
        public Color CoreColor;
    }

    private sealed class JudgementRayInstance
    {
        public Vector2 OriginWorld;
        public Vector2 EndWorld;
        public int RemainingTicks;
        public int TelegraphTicks;
        public int FireTicks;
        public float HalfWidthPx;
        public float DamagePercent;
        public Color PrimaryColor;
        public Color AccentColor;
        public Color CoreColor;
    }

    private sealed class GravityWellInstance
    {
        public Vector2 WorldCenter;
        public int RemainingTicks;
        public float RadiusPx;
        public float DamagePercent;
        public Color PrimaryColor;
        public Color AccentColor;
    }

    private static readonly List<TowerHazardProfile> _activeProfiles = new();
    private static readonly List<DetonatingSealInstance> _seals = new();
    private static readonly List<PhantomBladeInstance> _blades = new();
    private static readonly List<JudgementRayInstance> _rays = new();
    private static readonly List<GravityWellInstance> _wells = new();

    private static int _engineTicks;
    private static float _activeFogIntensity;
    private static string _activeFogTierName = string.Empty;
    private static Color _fogPrimaryColor = new(175, 16, 42);

    public static IReadOnlyList<TowerHazardProfile> ActiveProfiles => _activeProfiles;
    public static float ActiveFogIntensity => _activeFogIntensity;
    public static string ActiveFogTierName => _activeFogTierName;

    public static void Reset()
    {
        _activeProfiles.Clear();
        _seals.Clear();
        _blades.Clear();
        _rays.Clear();
        _wells.Clear();
        _engineTicks = 0;
        _activeFogIntensity = 0f;
        _activeFogTierName = string.Empty;
    }

    public static void InitializeForFloor(TowerFloorProfile floorProfile, UnifiedRandom rng)
    {
        Reset();

        HashSet<string> addedIds = new(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < floorProfile.GuaranteedHazardIds.Count; i++)
        {
            string id = floorProfile.GuaranteedHazardIds[i];
            if (addedIds.Add(id) && TowerHazardRegistry.TryGet(id, out var hp) && hp != null)
                _activeProfiles.Add(hp);
        }

        if (floorProfile.RandomHazardPool.Count > 0 && floorProfile.RandomHazardCount > 0)
        {
            List<string> candidates = new(floorProfile.RandomHazardPool);
            int picks = Math.Min(floorProfile.RandomHazardCount, candidates.Count);
            for (int p = 0; p < picks; p++)
            {
                int idx = rng.Next(candidates.Count);
                string pickedId = candidates[idx];
                candidates.RemoveAt(idx);

                if (addedIds.Add(pickedId) && TowerHazardRegistry.TryGet(pickedId, out var hp) && hp != null)
                    _activeProfiles.Add(hp);
            }
        }

        // Инициализируем постоянные эффекты (например, случайную силу багрового тумана)
        for (int i = 0; i < _activeProfiles.Count; i++)
        {
            TowerHazardProfile hp = _activeProfiles[i];
            if (hp.Mechanic == TowerHazardMechanicType.VolumetricCrimsonFog)
            {
                int tierRoll = rng.Next(3); // 0 = Слабый, 1 = Средний, 2 = Сильный
                if (tierRoll == 0)
                {
                    _activeFogIntensity = hp.MinFogIntensity;
                    _activeFogTierName = "WEAK FOG";
                }
                else if (tierRoll == 1)
                {
                    _activeFogIntensity = MathHelper.Lerp(hp.MinFogIntensity, hp.MaxFogIntensity, 0.5f);
                    _activeFogTierName = "DENSE FOG";
                }
                else
                {
                    _activeFogIntensity = hp.MaxFogIntensity;
                    _activeFogTierName = "ABYSSAL FOG";
                }
                _fogPrimaryColor = hp.PrimaryColor;
            }
        }
    }

    public static void UpdateHazards(TowerFloorLayoutData layout, Player focusPlayer)
    {
        if (_activeProfiles.Count == 0)
            return;

        _engineTicks++;

        for (int i = 0; i < _activeProfiles.Count; i++)
        {
            TowerHazardProfile hp = _activeProfiles[i];
            switch (hp.Mechanic)
            {
                case TowerHazardMechanicType.DetonatingHexSeal:
                    if (_engineTicks % hp.TriggerIntervalTicks == 60 && _seals.Count < hp.MaxActiveInstances)
                    {
                        Vector2 spawnPos = focusPlayer.Center + Main.rand.NextVector2Circular(150f, 110f);
                        _seals.Add(new DetonatingSealInstance
                        {
                            WorldCenter = spawnPos,
                            RemainingTicks = hp.TelegraphTicks,
                            MaxTicks = hp.TelegraphTicks,
                            RadiusPx = hp.RadiusPx,
                            DamagePercent = hp.BaseDamagePercent,
                            PrimaryColor = hp.PrimaryColor,
                            AccentColor = hp.AccentColor,
                            CoreColor = hp.CoreColor
                        });
                    }
                    break;

                case TowerHazardMechanicType.PhantomCirclingBlades:
                    while (_blades.Count < hp.MaxActiveInstances)
                    {
                        float startAngle = (_blades.Count / (float)Math.Max(1, hp.MaxActiveInstances)) * MathHelper.TwoPi;
                        _blades.Add(new PhantomBladeInstance
                        {
                            WorldPos = focusPlayer.Center + startAngle.ToRotationVector2() * 340f,
                            OrbitAngle = startAngle,
                            State = 0,
                            StateTimer = 90 + _blades.Count * 35,
                            DamagePercent = hp.BaseDamagePercent,
                            PrimaryColor = hp.PrimaryColor,
                            AccentColor = hp.AccentColor,
                            CoreColor = hp.CoreColor
                        });
                    }
                    break;

                case TowerHazardMechanicType.VolumetricJudgementRays:
                    if (_engineTicks % hp.TriggerIntervalTicks == 90 && _rays.Count < hp.MaxActiveInstances)
                    {
                        SpawnJudgementRay(layout, focusPlayer, hp);
                    }
                    break;

                case TowerHazardMechanicType.AbyssalGravityWell:
                    if (_engineTicks % hp.TriggerIntervalTicks == 80 && _wells.Count < hp.MaxActiveInstances)
                    {
                        Vector2 wellPos = focusPlayer.Center + Main.rand.NextVector2CircularEdge(260f, 220f);
                        _wells.Add(new GravityWellInstance
                        {
                            WorldCenter = wellPos,
                            RemainingTicks = hp.TelegraphTicks,
                            RadiusPx = hp.RadiusPx,
                            DamagePercent = hp.BaseDamagePercent,
                            PrimaryColor = hp.PrimaryColor,
                            AccentColor = hp.AccentColor
                        });
                    }
                    break;

                case TowerHazardMechanicType.SpireLightningStorm:
                    if (_engineTicks % hp.TriggerIntervalTicks == 110 && _rays.Count < hp.MaxActiveInstances)
                    {
                        // Молниевой разряд по диагонали через позицию игрока
                        Vector2 dir = Main.rand.NextVector2Unit();
                        _rays.Add(new JudgementRayInstance
                        {
                            OriginWorld = focusPlayer.Center - dir * 1100f,
                            EndWorld = focusPlayer.Center + dir * 1100f,
                            TelegraphTicks = hp.TelegraphTicks,
                            FireTicks = 24,
                            RemainingTicks = hp.TelegraphTicks + 24,
                            HalfWidthPx = hp.RadiusPx,
                            DamagePercent = hp.BaseDamagePercent,
                            PrimaryColor = hp.PrimaryColor,
                            AccentColor = hp.AccentColor,
                            CoreColor = hp.CoreColor
                        });
                    }
                    break;
            }
        }

        UpdateDetonatingSeals();
        UpdatePhantomBlades(focusPlayer);
        UpdateJudgementRays();
        UpdateGravityWells();
    }

    private static void SpawnJudgementRay(TowerFloorLayoutData layout, Player focusPlayer, TowerHazardProfile hp)
    {
        bool verticalStrike = Main.rand.NextBool();
        Vector2 origin;
        Vector2 end;

        if (verticalStrike)
        {
            float targetX = focusPlayer.Center.X + Main.rand.NextFloat(-48f, 48f);
            origin = new Vector2(targetX, layout.TileBounds.Top * 16f);
            end = new Vector2(targetX, (layout.WalkableFloorY + 2) * 16f);
        }
        else
        {
            float targetY = focusPlayer.Center.Y + Main.rand.NextFloat(-36f, 36f);
            origin = new Vector2(layout.TileBounds.Left * 16f, targetY);
            end = new Vector2(layout.TileBounds.Right * 16f, targetY);
        }

        _rays.Add(new JudgementRayInstance
        {
            OriginWorld = origin,
            EndWorld = end,
            TelegraphTicks = hp.TelegraphTicks,
            FireTicks = 32,
            RemainingTicks = hp.TelegraphTicks + 32,
            HalfWidthPx = hp.RadiusPx,
            DamagePercent = hp.BaseDamagePercent,
            PrimaryColor = hp.PrimaryColor,
            AccentColor = hp.AccentColor,
            CoreColor = hp.CoreColor
        });
    }

    private static void UpdateDetonatingSeals()
    {
        for (int i = _seals.Count - 1; i >= 0; i--)
        {
            DetonatingSealInstance seal = _seals[i];
            seal.RemainingTicks--;

            if (seal.RemainingTicks <= 0)
            {
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f }, seal.WorldCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(seal.WorldCenter, 28, 10f, 22f, seal.PrimaryColor, seal.CoreColor);
                    ScreenPostProcessSystem.TriggerPixelSort(seal.WorldCenter, strength: 0.55f);
                }

                for (int p = 0; p < Main.maxPlayers; p++)
                {
                    Player plr = Main.player[p];
                    if (!plr.active || plr.dead || plr.immune)
                        continue;

                    if (Vector2.DistanceSquared(plr.Center, seal.WorldCenter) <= seal.RadiusPx * seal.RadiusPx)
                    {
                        int dmg = Math.Max(25, (int)(plr.statLifeMax2 * seal.DamagePercent));
                        plr.Hurt(PlayerDeathReason.ByCustomReason($"{plr.name} was obliterated by a Spire Hex Seal."), dmg, 0);
                    }
                }

                _seals.RemoveAt(i);
            }
        }
    }

    private static void UpdatePhantomBlades(Player focusPlayer)
    {
        for (int i = 0; i < _blades.Count; i++)
        {
            PhantomBladeInstance blade = _blades[i];
            blade.StateTimer--;

            if (blade.State == 0)
            {
                // Орбитальное патрулирование вокруг игрока по этажу
                blade.OrbitAngle += 0.032f;
                blade.BladeRotation += 0.24f;
                Vector2 desired = focusPlayer.Center + new Vector2(
                    MathF.Cos(blade.OrbitAngle + i) * 320f,
                    MathF.Sin(blade.OrbitAngle * 1.3f + i) * 220f
                );
                blade.WorldPos = Vector2.Lerp(blade.WorldPos, desired, 0.06f);

                if (blade.StateTimer <= 0)
                {
                    blade.State = 1;
                    blade.StateTimer = 50;
                    blade.DashDir = Vector2.Normalize(focusPlayer.Center - blade.WorldPos + Vector2.UnitY * 0.001f);
                }
            }
            else if (blade.State == 1)
            {
                // Фаза прицеливания прямо в игрока
                blade.DashDir = Vector2.Normalize(focusPlayer.Center - blade.WorldPos + Vector2.UnitY * 0.001f);
                blade.BladeRotation = blade.DashDir.ToRotation();

                if (blade.StateTimer <= 0)
                {
                    blade.State = 2;
                    blade.StateTimer = 42;
                    blade.Velocity = blade.DashDir * 21f;
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.2f }, blade.WorldPos);
                }
            }
            else
            {
                // Скоростной выпад сквозь игрока
                blade.WorldPos += blade.Velocity;
                blade.BladeRotation = blade.Velocity.ToRotation();

                for (int p = 0; p < Main.maxPlayers; p++)
                {
                    Player plr = Main.player[p];
                    if (!plr.active || plr.dead || plr.immune)
                        continue;

                    if (Vector2.DistanceSquared(plr.Center, blade.WorldPos) <= 38f * 38f)
                    {
                        int dmg = Math.Max(20, (int)(plr.statLifeMax2 * blade.DamagePercent));
                        plr.Hurt(PlayerDeathReason.ByCustomReason($"{plr.name} was skewered by a Phantom Spire Blade."), dmg, 0);
                    }
                }

                if (blade.StateTimer <= 0)
                {
                    blade.State = 0;
                    blade.StateTimer = 140 + Main.rand.Next(60);
                }
            }
        }
    }

    private static void UpdateJudgementRays()
    {
        for (int i = _rays.Count - 1; i >= 0; i--)
        {
            JudgementRayInstance ray = _rays[i];
            ray.RemainingTicks--;

            if (ray.RemainingTicks == ray.FireTicks && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.15f }, Main.LocalPlayer.Center);
            }

            // Активная фаза луча — наносим урон всем на линии огня
            if (ray.RemainingTicks <= ray.FireTicks && ray.RemainingTicks > 0)
            {
                for (int p = 0; p < Main.maxPlayers; p++)
                {
                    Player plr = Main.player[p];
                    if (!plr.active || plr.dead || plr.immune)
                        continue;

                    float hitPoint = 0f;
                    if (Collision.CheckAABBvLineCollision(plr.position, plr.Size, ray.OriginWorld, ray.EndWorld, ray.HalfWidthPx * 1.4f, ref hitPoint))
                    {
                        int dmg = Math.Max(25, (int)(plr.statLifeMax2 * ray.DamagePercent));
                        plr.Hurt(PlayerDeathReason.ByCustomReason($"{plr.name} was incinerated by a Seraphic Judgement Beam."), dmg, 0);
                    }
                }
            }

            if (ray.RemainingTicks <= 0)
                _rays.RemoveAt(i);
        }
    }

    private static void UpdateGravityWells()
    {
        for (int i = _wells.Count - 1; i >= 0; i--)
        {
            GravityWellInstance well = _wells[i];
            well.RemainingTicks--;

            for (int p = 0; p < Main.maxPlayers; p++)
            {
                Player plr = Main.player[p];
                if (!plr.active || plr.dead)
                    continue;

                Vector2 toCenter = well.WorldCenter - plr.Center;
                float dist = toCenter.Length();
                if (dist > 12f && dist < well.RadiusPx)
                {
                    float pull = (1f - dist / well.RadiusPx) * 0.55f;
                    plr.velocity += Vector2.Normalize(toCenter) * pull;
                }
            }

            if (well.RemainingTicks <= 0)
                _wells.RemoveAt(i);
        }
    }

    public static void DrawHazards(SpriteBatch sb)
    {
        if (_activeProfiles.Count == 0)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D beam = EffectDrawing.SoftBeamRibbon;
        Vector2 playerScreen = Main.LocalPlayer.Center - Main.screenPosition;

        // 1. Багровый объёмный туман (Weak / Medium / Strong)
        if (_activeFogIntensity > 0.01f)
        {
            for (int layer = 0; layer < 5; layer++)
            {
                float ang = time * (0.18f + layer * 0.05f) + layer * 1.25f;
                Vector2 drift = new(MathF.Cos(ang) * 260f, MathF.Sin(ang * 0.8f) * 180f);
                Vector2 fogPos = playerScreen + drift;
                float scalePx = (780f + layer * 160f) * (0.75f + _activeFogIntensity * 0.55f);

                sb.Draw(
                    bloom,
                    fogPos,
                    null,
                    new Color(14, 2, 6, (byte)(155 * _activeFogIntensity)),
                    ang,
                    bloom.Size() * 0.5f,
                    scalePx / bloom.Width,
                    SpriteEffects.None,
                    0f
                );

                sb.Draw(
                    bloom,
                    fogPos - drift * 0.5f,
                    null,
                    EffectDrawing.Emission(_fogPrimaryColor, 0.24f * _activeFogIntensity),
                    -ang,
                    bloom.Size() * 0.5f,
                    (scalePx * 0.75f) / bloom.Width,
                    SpriteEffects.None,
                    0f
                );
            }

            var fogDistortion = new ScreenDistortionProfile(
                Desaturate: 0.14f * _activeFogIntensity,
                EdgeDepth: 0.35f * _activeFogIntensity,
                BlindspotIntensity: 0.42f * _activeFogIntensity
            );
            fogDistortion.SubmitTo(Main.LocalPlayer.MountedCenter);
        }

        // 2. Детонирующие через 3 секунды пентаграммы
        for (int i = 0; i < _seals.Count; i++)
        {
            DetonatingSealInstance seal = _seals[i];
            float progress = 1f - (seal.RemainingTicks / (float)Math.Max(1, seal.MaxTicks));
            Vector2 screenPos = seal.WorldCenter - Main.screenPosition;

            sb.Draw(
                bloom,
                screenPos,
                null,
                EffectDrawing.Emission(seal.PrimaryColor, 0.35f + 0.55f * progress),
                0f,
                bloom.Size() * 0.5f,
                (seal.RadiusPx * 2.2f) / bloom.Width,
                SpriteEffects.None,
                0f
            );

            // Внешнее кольцо опасной зоны + сжимающееся внутреннее кольцо таймера
            EffectDrawing.DrawDemonicHexSeal(
                sb,
                screenPos,
                radiusPx: seal.RadiusPx,
                rotation: time * 0.45f,
                intensity: 0.72f + 0.28f * progress,
                primaryColor: seal.PrimaryColor,
                accentColor: seal.AccentColor,
                blackOuterRing: false,
                includePentagram: false,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );

            EffectDrawing.DrawDemonicHexSeal(
                sb,
                screenPos,
                radiusPx: Math.Max(12f, seal.RadiusPx * (1f - progress)),
                rotation: -time * 0.75f,
                intensity: 0.95f,
                primaryColor: seal.AccentColor,
                accentColor: seal.CoreColor,
                blackOuterRing: false,
                includePentagram: false,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );
        }

        // 3. Вращающиеся призрачные мечи
        for (int i = 0; i < _blades.Count; i++)
        {
            PhantomBladeInstance blade = _blades[i];
            Vector2 screenPos = blade.WorldPos - Main.screenPosition;

            if (blade.State == 1)
            {
                // Линия прицеливания перед рывком в игрока
                float aimRot = blade.DashDir.ToRotation();
                sb.Draw(
                    beam,
                    screenPos,
                    null,
                    EffectDrawing.Emission(blade.PrimaryColor, 0.55f),
                    aimRot,
                    new Vector2(0f, beam.Height * 0.5f),
                    new Vector2(720f / beam.Width, 6f / beam.Height),
                    SpriteEffects.None,
                    0f
                );
            }

            // Клинок + гарда + багровое свечение
            sb.Draw(
                bloom,
                screenPos,
                null,
                EffectDrawing.Emission(blade.PrimaryColor, 0.45f),
                0f,
                bloom.Size() * 0.5f,
                76f / bloom.Width,
                SpriteEffects.None,
                0f
            );

            sb.Draw(
                beam,
                screenPos,
                null,
                EffectDrawing.Emission(blade.PrimaryColor, 0.92f),
                blade.BladeRotation,
                beam.Size() * 0.5f,
                new Vector2(68f / beam.Width, 14f / beam.Height),
                SpriteEffects.None,
                0f
            );

            sb.Draw(
                beam,
                screenPos,
                null,
                EffectDrawing.Emission(blade.CoreColor, 0.98f),
                blade.BladeRotation,
                beam.Size() * 0.5f,
                new Vector2(56f / beam.Width, 5f / beam.Height),
                SpriteEffects.None,
                0f
            );

            // Гарда меча
            Vector2 hiltPos = screenPos - blade.BladeRotation.ToRotationVector2() * 18f;
            sb.Draw(
                beam,
                hiltPos,
                null,
                EffectDrawing.Emission(blade.AccentColor, 0.95f),
                blade.BladeRotation + MathHelper.PiOver2,
                beam.Size() * 0.5f,
                new Vector2(26f / beam.Width, 6f / beam.Height),
                SpriteEffects.None,
                0f
            );
        }

        // 4. Полноэкранные объёмные лучи с прицеливанием
        for (int i = 0; i < _rays.Count; i++)
        {
            JudgementRayInstance ray = _rays[i];
            Vector2 startScreen = ray.OriginWorld - Main.screenPosition;
            Vector2 endScreen = ray.EndWorld - Main.screenPosition;
            Vector2 delta = endScreen - startScreen;
            float len = delta.Length();
            float rot = delta.ToRotation();
            Vector2 midScreen = (startScreen + endScreen) * 0.5f;

            if (ray.RemainingTicks > ray.FireTicks)
            {
                // Фаза телеграфа (прицеливание)
                float charge = 1f - ((ray.RemainingTicks - ray.FireTicks) / (float)Math.Max(1, ray.TelegraphTicks));
                sb.Draw(
                    beam,
                    midScreen,
                    null,
                    EffectDrawing.Emission(ray.PrimaryColor, 0.35f + 0.45f * charge),
                    rot,
                    beam.Size() * 0.5f,
                    new Vector2(len / beam.Width, (6f + 10f * charge) / beam.Height),
                    SpriteEffects.None,
                    0f
                );
            }
            else
            {
                // Фаза выстрела объёмного луча на весь экран
                float fade = ray.RemainingTicks / (float)Math.Max(1, ray.FireTicks);
                float width = ray.HalfWidthPx * 2.4f * (0.65f + 0.35f * fade);

                sb.Draw(
                    beam,
                    midScreen,
                    null,
                    EffectDrawing.Emission(ray.PrimaryColor, 0.85f * fade),
                    rot,
                    beam.Size() * 0.5f,
                    new Vector2(len / beam.Width, width / beam.Height),
                    SpriteEffects.None,
                    0f
                );

                sb.Draw(
                    beam,
                    midScreen,
                    null,
                    EffectDrawing.Emission(ray.CoreColor, 0.98f * fade),
                    rot,
                    beam.Size() * 0.5f,
                    new Vector2(len / beam.Width, (width * 0.32f) / beam.Height),
                    SpriteEffects.None,
                    0f
                );

                EffectDrawing.DrawUltraHDLightning(
                    sb,
                    startScreen,
                    endScreen,
                    seed: MathF.Floor(time * 24f) + i * 19f,
                    thicknessPx: 3.4f,
                    maxDisplacementPx: 24f,
                    opacity: 0.90f * fade,
                    darkShadowColor: new Color(16, 2, 6),
                    primaryGlowColor: ray.PrimaryColor,
                    coreColor: ray.CoreColor,
                    spawnBranches: true
                );
            }
        }

        // 5. Гравитационные разломы Бездны (glow + radialRays + warp)
        for (int i = 0; i < _wells.Count; i++)
        {
            GravityWellInstance well = _wells[i];
            Vector2 wellScreen = well.WorldCenter - Main.screenPosition;
            float pulse = 0.85f + 0.15f * MathF.Sin(time * 3.4f + i);

            sb.Draw(
                bloom,
                wellScreen,
                null,
                EffectDrawing.Emission(well.PrimaryColor, 0.58f * pulse),
                0f,
                bloom.Size() * 0.5f,
                240f / bloom.Width,
                SpriteEffects.None,
                0f
            );

            const int wellRays = 10;
            for (int r = 0; r < wellRays; r++)
            {
                float ang = -time * 0.85f + r * (MathHelper.TwoPi / wellRays);
                float len = 105f + 35f * MathF.Sin(time * 4.0f + r + i);
                sb.Draw(
                    beam,
                    wellScreen,
                    null,
                    EffectDrawing.Emission(well.AccentColor, 0.48f * pulse),
                    ang,
                    new Vector2(0f, beam.Height * 0.5f),
                    new Vector2(len / beam.Width, 14f / beam.Height),
                    SpriteEffects.None,
                    0f
                );
            }

            EffectDrawing.DrawDimensionalTear(
                worldCenter: well.WorldCenter,
                rotation: MathHelper.PiOver2 + MathF.Sin(time * 1.4f + i) * 0.1f,
                lengthPx: 112f,
                widthPx: 54f,
                openProgress: 0.95f,
                seed: 5.1f + i,
                abyssColor: new Color(6, 1, 10),
                nebulaColor: well.PrimaryColor,
                rimColor: well.AccentColor,
                intensity: 1.25f
            );

            float distSq = Vector2.DistanceSquared(well.WorldCenter, Main.LocalPlayer.Center);
            if (distSq < 520f * 520f)
            {
                float prox = 1f - MathF.Sqrt(distSq) / 520f;
                var wellWarp = new ScreenDistortionProfile(
                    EdgeDepth: 0.28f * prox,
                    BlindspotIntensity: 0.18f * prox
                );
                wellWarp.SubmitTo(well.WorldCenter);
            }
        }
    }
}