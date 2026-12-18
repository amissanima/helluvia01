#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;

namespace helluvia01.Content.Mechanics.TinkerWands.Systems
{
    public class TinkerWandAudio : ModSystem
    {
        private const string BasePath = "helluvia01/Content/Assets/Sounds/TinkerWands/";

        private static readonly Dictionary<string, bool> _assetExistsCache = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, uint> _lastPlayTick = new(StringComparer.Ordinal);

        public override void Unload()
        {
            _assetExistsCache.Clear();
            _lastPlayTick.Clear();
        }

        private static bool HasCustomSound(string soundName)
        {
            if (_assetExistsCache.TryGetValue(soundName, out bool exists))
                return exists;

            exists = ModContent.HasAsset(BasePath + soundName);
            _assetExistsCache[soundName] = exists;
            return exists;
        }

        private static bool TryConsumeRateLimit(string key, uint minTicks)
        {
            if (_lastPlayTick.TryGetValue(key, out uint last) && Main.GameUpdateCount - last < minTicks)
                return false;

            _lastPlayTick[key] = Main.GameUpdateCount;
            return true;
        }

        private static bool TryPlayCustom(
            string soundName,
            Vector2 pos,
            float volume = 0.85f,
            float pitch = 0f,
            float pitchVariance = 0.08f,
            int maxInstances = 3)
        {
            if (Main.dedServ || !HasCustomSound(soundName))
                return false;

            var style = new SoundStyle(BasePath + soundName)
            {
                Volume = volume,
                Pitch = pitch,
                PitchVariance = pitchVariance,
                MaxInstances = maxInstances,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            };
            SoundEngine.PlaySound(style, pos);
            return true;
        }

        // 1. Основной каст палочки (автовыбор тяжелого или стандартного профиля)
        public static void PlayCast(Vector2 pos, CastResult result)
        {
            if (Main.dedServ || result.Shots.Count == 0)
                return;

            // Особые спеллы озвучивают себя сами при инициализации — не дублируем
            if (result.Shots.Count == 1 && result.Shots[0].SpellId is SpellId.SmallTeleportBolt or SpellId.BlackHole or SpellId.OmegaSawblade or SpellId.LuminousDrill or SpellId.LuminousDrillTimer)
                return;

            bool isHeavy = result.BloodSacrificePercent > 0f;
            if (!isHeavy)
            {
                for (int i = 0; i < result.Shots.Count; i++)
                {
                    if (result.Shots[i].VisualOverloadTier >= 2 || result.Shots[i].IsHeavyVisual)
                    {
                        isHeavy = true;
                        break;
                    }
                }
            }

            if (!TryConsumeRateLimit("Cast", isHeavy ? 6u : 4u))
                return;

            if (isHeavy)
            {
                if (TryPlayCustom("WandCast_Heavy", pos, volume: 0.90f, pitchVariance: 0.10f, maxInstances: 3))
                    return;

                // Плотный 2-слойный фолбэк: саб-удар + оккультный разряд
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.55f, Volume = 0.65f, MaxInstances = 2 }, pos);
                SoundEngine.PlaySound(SoundID.Item73 with { Pitch = -0.35f, Volume = 0.55f, MaxInstances = 2 }, pos);
            }
            else
            {
                if (TryPlayCustom("WandCast_Arcane", pos, volume: 0.72f, pitch: result.Wrapped ? 0.12f : 0f, pitchVariance: 0.12f, maxInstances: 4))
                    return;

                SoundEngine.PlaySound(SoundID.Item117 with { Pitch = result.Wrapped ? 0.25f : 0.05f, Volume = 0.55f, MaxInstances = 3 }, pos);
            }
        }

        // 2. Nolla-блинк (пространственный разрез)
        public static void PlayNollaBlink(Vector2 pos)
        {
            if (Main.dedServ || !TryConsumeRateLimit("Blink", 5u))
                return;

            if (TryPlayCustom("Blink_Nolla", pos, volume: 0.92f, pitchVariance: 0.07f, maxInstances: 2))
                return;

            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.25f, Volume = 0.75f }, pos);
            SoundEngine.PlaySound(SoundID.Item105 with { Pitch = -0.35f, Volume = 0.60f }, pos);
        }

        // 3. Circle of Vigour (глубокий резонансный аккорд исцеления)
        public static void PlayCircleOfVigour(Vector2 pos)
        {
            if (Main.dedServ || !TryConsumeRateLimit("CoV", 12u))
                return;

            if (TryPlayCustom("CircleOfVigour_Chime", pos, volume: 0.85f, pitchVariance: 0.04f, maxInstances: 2))
                return;

            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.20f, Volume = 0.75f }, pos);
            SoundEngine.PlaySound(SoundID.Item4 with { Pitch = -0.35f, Volume = 0.55f }, pos);
        }

        // 4. Omega Sawblade — вызов диска
        public static void PlayOmegaSawCast(Vector2 pos)
        {
            if (Main.dedServ)
                return;

            if (TryPlayCustom("OmegaSaw_Spin", pos, volume: 0.90f, pitchVariance: 0.06f, maxInstances: 2))
                return;

            SoundEngine.PlaySound(SoundID.Item23 with { Pitch = -0.45f, Volume = 0.85f }, pos);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.30f, Volume = 0.65f }, pos);
        }

        // 5. Omega Sawblade — срыв в смертельный возврат ("NOITA'D")
        public static void PlayOmegaSawReturn(Vector2 pos)
        {
            if (Main.dedServ)
                return;

            if (TryPlayCustom("OmegaSaw_Return", pos, volume: 1.0f, pitchVariance: 0.05f, maxInstances: 2))
                return;

            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.25f, Volume = 0.90f }, pos);
            SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.55f, Volume = 0.65f }, pos);
        }

        // 6. Black Hole — запуск сингулярности
        public static void PlayBlackHoleLaunch(Vector2 pos, bool isAccelerating)
        {
            if (Main.dedServ)
                return;

            if (TryPlayCustom("BlackHole_Launch", pos, volume: 0.95f, pitch: isAccelerating ? -0.10f : 0f, pitchVariance: 0.05f, maxInstances: 2))
                return;

            SoundEngine.PlaySound(SoundID.Item117 with { Pitch = -0.55f, Volume = 0.95f }, pos);
            SoundEngine.PlaySound(SoundID.Item105 with { Pitch = -0.60f, Volume = 0.75f }, pos);
        }

        // 7. Black Hole — финальная имплозия
        public static void PlayBlackHoleImplode(Vector2 pos, bool wasAccelerating)
        {
            if (Main.dedServ)
                return;

            if (TryPlayCustom("BlackHole_Implode", pos, volume: wasAccelerating ? 1.0f : 0.82f, pitchVariance: 0.06f, maxInstances: 2))
                return;

            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.65f, Volume = 0.95f }, pos);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.50f, Volume = 0.80f }, pos);
        }

        // 8. Luminous Drill / Ping-Pong гиперлазер
        public static void PlayLuminousDrill(Vector2 pos, bool isPingPong)
        {
            if (Main.dedServ || !TryConsumeRateLimit("Lumi", 5u))
                return;

            if (TryPlayCustom("LuminousDrill_Beam", pos, volume: isPingPong ? 0.88f : 0.68f, pitch: isPingPong ? -0.12f : 0.08f, pitchVariance: 0.09f, maxInstances: 3))
                return;

            SoundEngine.PlaySound(SoundID.Item91 with { Pitch = isPingPong ? -0.35f : 0.15f, Volume = 0.65f, MaxInstances = 2 }, pos);
            if (isPingPong)
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.15f, Volume = 0.45f, MaxInstances = 2 }, pos);
        }

        // 9. Срабатывание триггера (Add Trigger / Spark Bolt Trigger)
        public static void PlayTriggerSnap(Vector2 pos)
        {
            if (Main.dedServ || !TryConsumeRateLimit("Trigger", 5u))
                return;

            if (TryPlayCustom("Trigger_Detonate", pos, volume: 0.72f, pitchVariance: 0.14f, maxInstances: 3))
                return;

            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.25f, Volume = 0.50f, MaxInstances = 2 }, pos);
        }

        // 10. Взрыв Explosive Shot / перегруженный залп
        public static void PlayExplosion(Vector2 pos, bool overloaded)
        {
            if (Main.dedServ || !TryConsumeRateLimit("Explode", 6u))
                return;

            if (TryPlayCustom("Wand_Explosion", pos, volume: overloaded ? 0.92f : 0.72f, pitch: overloaded ? -0.15f : 0f, pitchVariance: 0.12f, maxInstances: 3))
                return;

            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = overloaded ? -0.45f : -0.15f, Volume = overloaded ? 0.78f : 0.58f, MaxInstances = 2 }, pos);
        }
    }
}