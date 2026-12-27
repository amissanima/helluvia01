#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

/// <summary>
/// Полная карта музыкальных слотов всех фаз, переходов и атак боя с Миной.
/// Поддерживает `.ogg`, `.mp3` и `.wav` в `Content/Assets/Music/` (tModLoader читает `.wav` и `.ogg` нативно).
/// </summary>
public enum MinaMusicCue : byte
{
    None = 0,
    Phase1_Main = 1,            // Dimrain47 - The Disturbance (0:05.704 -> 0:50.880, 32 такта, бесшовный цикл)
    Phase1_ThirdAttack = 2,     // Dimrain47 - The Disturbance (2:28.293 -> 3:51.800, 3-я атака — Белая сфера)
    Phase2_Transition = 3,      // The Glory of Legends (0:34.286 -> 1:20.000, 32 такта, переход на 2-ю фазу)
    Phase2_Main = 4,            // The Glory of Legends (2:14.286 -> 3:40.000, 60 тактов = 85.71 с, покрывает ВСЕ 3 атаки + баллистику!)
    Phase3_TransitionAct1 = 5,  // The Last Dimension (1:06.980 -> 1:29.306, 16 тактов, Акт 1 перехода)
    Phase3_TransitionAct2 = 6,  // The Last Dimension (1:40.465 -> 2:25.116, 32 такта, Акт 2 перехода)
    Phase3_Attack1 = 7,         // Shatterpoint (3:20.080 -> 4:03.966, 32 такта, Фаза 3 — Атака 1)
    Phase3_Attack2 = 8,         // Shatterpoint (1:52.286 -> 28 тактов = 38.40 с, Фаза 3 — Атака 2)
    Phase3_Attack3 = 9,         // Shatterpoint (2:14.229 -> 2:58.115, 32 такта, Фаза 3 — Атака 3)
    Desperate_Full = 10         // Forgotten Dreams (0:00.000 -> 2:50.344 целиком от начала и до конца!)
}

/// <summary>
/// Декларативное описание одного музыкального отрезка Мины.
/// Если `Author` пустой — плашка слева снизу аккуратно выводит только `TrackTitle`.
/// Если у соседних отрезков совпадают `Author` и `TrackTitle` — плашка при кроссфейде не дублируется.
/// </summary>
public sealed record MinaMusicTrackSpec(
    MinaMusicCue Cue,
    string AssetPath,
    string Author,
    string TrackTitle,
    Color AccentColor,
    float BaseVolume = 1.0f,
    float FadeInRate = 0.032f,
    float FadeOutRate = 0.035f,
    MinaMusicCue FallbackCue = MinaMusicCue.None,
    bool ShowCredit = true
);

/// <summary>
/// Ежетиковая директива от босса к `MinaMusicSystem`:
/// - `VolumeMultiplier`: 1.0 = полная громкость, 0.55 = мягкое приглушение (например, во время стана в Фазе 3);
/// - `HardSilence`: true = мгновенная тишина без утечки биомной музыки;
/// - `DuckLerpRate`: скорость плавного приглушения/возврата громкости.
/// </summary>
public readonly record struct MinaMusicDirective(
    MinaMusicCue Cue,
    float VolumeMultiplier = 1.0f,
    bool HardSilence = false,
    float DuckLerpRate = 0.10f
);

public sealed partial class MinaTheWitchBoss
{
    private bool _p1ThirdAttackMusicLatched;
    private MinaMusicCue _p3LastAttackMusicCue = MinaMusicCue.Phase3_Attack1;

    /// <summary>
    /// Единственная точка связи между фазами/атаками Мины и `MinaMusicSystem`.
    /// </summary>
    internal MinaMusicDirective EvaluateMusicDirective()
    {
        if (_readyToDie)
            return new MinaMusicDirective(MinaMusicCue.None, VolumeMultiplier: 0f, HardSilence: true, DuckLerpRate: 0.25f);

        // Сбрасываем защёлку 3-й атаки Фазы 1, если вышли из Фазы 1 (для чистых рестартов и дебага!)
        if (_state != BossPhaseState.Phase1_HexWaltz && _state != BossPhaseState.IntroRitual)
            _p1ThirdAttackMusicLatched = false;

        switch (_state)
        {
            case BossPhaseState.IntroRitual:
                return new MinaMusicDirective(MinaMusicCue.Phase1_Main, VolumeMultiplier: 0.88f, DuckLerpRate: 0.08f);

            case BossPhaseState.Phase1_HexWaltz:
            {
                // Как только запускается 3-я атака 1-й фазы (Белая сфера) — защёлкиваем плавный кроссфейд на 2:28!
                if (!_p1ThirdAttackMusicLatched &&
                    (IvorySkyActive || (WhiteWard is { WhiteTunnelActive: true } or { WhiteSpectacleVisible: true })))
                {
                    _p1ThirdAttackMusicLatched = true;
                }

                return _p1ThirdAttackMusicLatched
                    ? new MinaMusicDirective(MinaMusicCue.Phase1_ThirdAttack)
                    : new MinaMusicDirective(MinaMusicCue.Phase1_Main);
            }

            case BossPhaseState.Phase2Transition_MeditationHell:
                return new MinaMusicDirective(MinaMusicCue.Phase2_Transition);

            case BossPhaseState.Phase2_UnboundArcana:
            case BossPhaseState.Phase25_AxiomSchism:
            case BossPhaseState.Desperate_SampoCollapse:
            case BossPhaseState.Desperate_TrueAxiomApotheosis:
                // Единый 60.00-секундный цикл 2:14.29 -> 3:14.29 (кадр-в-кадр выровнен с баллистикой, лазерами и коридором!)
                return new MinaMusicDirective(MinaMusicCue.Phase2_Main);

            case BossPhaseState.Phase3Transition_CosmicDescent:
                return _p3Stage switch
                {
                    // 1.5с слепящий белый экран: чистая тишина, чтобы на 1-м кадре Акта 1 ровно в 1:07 ударил дроп!
                    1 => new MinaMusicDirective(MinaMusicCue.None, VolumeMultiplier: 0f, HardSilence: true, DuckLerpRate: 0.35f),
                    2 or 3 => new MinaMusicDirective(MinaMusicCue.Phase3_TransitionAct1),
                    4 => new MinaMusicDirective(MinaMusicCue.Phase3_TransitionAct2),
                    _ => new MinaMusicDirective(MinaMusicCue.Phase3_TransitionAct1)
                };

            case BossPhaseState.Phase3_StarlightCollapse:
            {
                switch (_p3VoidMode)
                {
                    case Phase3VoidMode.Attack1_HyperBlitz:
                        _p3LastAttackMusicCue = MinaMusicCue.Phase3_Attack1;
                        return new MinaMusicDirective(MinaMusicCue.Phase3_Attack1);

                    case Phase3VoidMode.Attack2_WhiteFlashIaijutsu:
                        _p3LastAttackMusicCue = MinaMusicCue.Phase3_Attack2;
                        return new MinaMusicDirective(MinaMusicCue.Phase3_Attack2);

                    case Phase3VoidMode.Attack3_MirageEclipse:
                        _p3LastAttackMusicCue = MinaMusicCue.Phase3_Attack3;
                        return new MinaMusicDirective(MinaMusicCue.Phase3_Attack3);

                    case Phase3VoidMode.VulnerableWindow:
                        // Во время окна стана не обрываем музыку — мягко приглушаем до 55% до старта следующей атаки!
                        return new MinaMusicDirective(_p3LastAttackMusicCue, VolumeMultiplier: 0.55f, DuckLerpRate: 0.08f);

                    default:
                        return new MinaMusicDirective(_p3LastAttackMusicCue);
                }
            }

            case BossPhaseState.Phase3Desperate_FinalAxiom:
                // Forgotten Dreams целиком от 0:00 и до конца; плавный fade-out только в финальные 2с возврата в мир!
                if (_despStage == Phase3DesperateStage.Act3_VictoryReturnFade)
                    return new MinaMusicDirective(MinaMusicCue.Desperate_Full, VolumeMultiplier: 0f, HardSilence: false, DuckLerpRate: 0.045f);
                return new MinaMusicDirective(MinaMusicCue.Desperate_Full, VolumeMultiplier: 1.0f, HardSilence: false, DuckLerpRate: 0.12f);

            case BossPhaseState.DeathSupernova:
                return new MinaMusicDirective(MinaMusicCue.None, VolumeMultiplier: 0f, HardSilence: true, DuckLerpRate: 0.30f);

            default:
                return new MinaMusicDirective(MinaMusicCue.None);
        }
    }
}

/// <summary>
/// SceneEffect с приоритетом `BossHigh` — корректно перебивает музыку Calamity / Fargo's Souls,
/// уважает ползунок Music Volume в Terraria и активируется только если для текущей фазы найден аудиофайл.
/// </summary>
public sealed class MinaBossMusicSceneEffect : ModSceneEffect
{
    public override SceneEffectPriority Priority => SceneEffectPriority.BossHigh;
    public override int Music => MinaMusicSystem.ActiveMusicSlot;
    public override bool IsSceneEffectActive(Player player) => MinaMusicSystem.IsOverrideActive;
}

/// <summary>
/// Центральная модульная система музыки босса Мины:
/// 1) Резолвит `.ogg` / `.mp3` / `.wav` треки из `Content/Assets/Music/`;
/// 2) Управляет плавными кроссфейдами, приглушением (ducking) и чистой тишиной через `On_Main.UpdateAudio`;
/// 3) Показывает минималистичную credit-плашку слева снизу (`Author - Track Title`) при смене песни.
/// </summary>
public sealed class MinaMusicSystem : ModSystem
{
    // =========================================================================
    // КАТАЛОГ ТРЕКОВ МИНЫ (можешь в любой момент вписать имена авторов в поле `Author`)
    // =========================================================================
    public static readonly IReadOnlyDictionary<MinaMusicCue, MinaMusicTrackSpec> TrackCatalog =
        new Dictionary<MinaMusicCue, MinaMusicTrackSpec>
        {
            [MinaMusicCue.Phase1_Main] = new(
                Cue: MinaMusicCue.Phase1_Main,
                AssetPath: "Content/Assets/Music/Mina_Phase1_Main",
                Author: "Dimrain47",
                TrackTitle: "The Disturbance",
                AccentColor: new Color(214, 156, 255),
                BaseVolume: 1.0f,
                FadeInRate: 0.040f,
                FadeOutRate: 0.022f
            ),
            [MinaMusicCue.Phase1_ThirdAttack] = new(
                Cue: MinaMusicCue.Phase1_ThirdAttack,
                AssetPath: "Content/Assets/Music/Mina_Phase1_ThirdAttack",
                Author: "Dimrain47",
                TrackTitle: "The Disturbance",
                AccentColor: new Color(242, 245, 255),
                BaseVolume: 1.0f,
                FadeInRate: 0.022f,     // Плавный ~0.75 с кроссфейд при входе в 3-ю атаку (Белую сферу)!
                FadeOutRate: 0.036f,
                FallbackCue: MinaMusicCue.Phase1_Main
            ),
            [MinaMusicCue.Phase2_Transition] = new(
                Cue: MinaMusicCue.Phase2_Transition,
                AssetPath: "Content/Assets/Music/Mina_Phase2_Transition",
                Author: "",             // При желании впиши сюда автора The Glory of Legends
                TrackTitle: "The Glory of Legends",
                AccentColor: new Color(255, 68, 102),
                BaseVolume: 1.0f,
                FadeInRate: 0.055f,
                FadeOutRate: 0.045f,
                FallbackCue: MinaMusicCue.Phase2_Main
            ),
            [MinaMusicCue.Phase2_Main] = new(
                Cue: MinaMusicCue.Phase2_Main,
                AssetPath: "Content/Assets/Music/Mina_Phase2_Main",
                Author: "",             // При желании впиши сюда автора The Glory of Legends
                TrackTitle: "The Glory of Legends",
                AccentColor: new Color(255, 42, 76),
                BaseVolume: 1.0f,
                FadeInRate: 0.085f,     // Чёткий мгновенный вход в 2:14.29 для точной синхронизации атак!
                FadeOutRate: 0.055f,
                FallbackCue: MinaMusicCue.Phase2_Transition
            ),
            [MinaMusicCue.Phase3_TransitionAct1] = new(
                Cue: MinaMusicCue.Phase3_TransitionAct1,
                AssetPath: "Content/Assets/Music/Mina_Phase3_Transition1",
                Author: "",             // При желании впиши сюда автора The Last Dimension
                TrackTitle: "The Last Dimension",
                AccentColor: new Color(56, 240, 148),
                BaseVolume: 1.0f,
                FadeInRate: 0.095f,     // Мгновенный вход ровно на дроп 1:07!
                FadeOutRate: 0.055f
            ),
            [MinaMusicCue.Phase3_TransitionAct2] = new(
                Cue: MinaMusicCue.Phase3_TransitionAct2,
                AssetPath: "Content/Assets/Music/Mina_Phase3_Transition2",
                Author: "",             // При желании впиши сюда автора The Last Dimension
                TrackTitle: "The Last Dimension",
                AccentColor: new Color(96, 214, 255),
                BaseVolume: 1.0f,
                FadeInRate: 0.075f,     // Чёткий вход ровно на 1:40!
                FadeOutRate: 0.048f,
                FallbackCue: MinaMusicCue.Phase3_TransitionAct1
            ),
            [MinaMusicCue.Phase3_Attack1] = new(
                Cue: MinaMusicCue.Phase3_Attack1,
                AssetPath: "Content/Assets/Music/Mina_Phase3_Attack1",
                Author: "",             // При желании впиши сюда автора Shatterpoint
                TrackTitle: "Shatterpoint",
                AccentColor: new Color(138, 184, 255),
                BaseVolume: 1.0f,
                FadeInRate: 0.036f,     // Плавный кроссфейд между атаками Фазы 3
                FadeOutRate: 0.036f
            ),
            [MinaMusicCue.Phase3_Attack2] = new(
                Cue: MinaMusicCue.Phase3_Attack2,
                AssetPath: "Content/Assets/Music/Mina_Phase3_Attack2",
                Author: "",             // При желании впиши сюда автора Shatterpoint
                TrackTitle: "Shatterpoint",
                AccentColor: new Color(245, 248, 255),
                BaseVolume: 1.0f,
                FadeInRate: 0.042f,
                FadeOutRate: 0.036f,
                FallbackCue: MinaMusicCue.Phase3_Attack1
            ),
            [MinaMusicCue.Phase3_Attack3] = new(
                Cue: MinaMusicCue.Phase3_Attack3,
                AssetPath: "Content/Assets/Music/Mina_Phase3_Attack3",
                Author: "",             // При желании впиши сюда автора Shatterpoint
                TrackTitle: "Shatterpoint",
                AccentColor: new Color(255, 58, 96),
                BaseVolume: 1.0f,
                FadeInRate: 0.036f,
                FadeOutRate: 0.040f,
                FallbackCue: MinaMusicCue.Phase3_Attack1
            ),
            [MinaMusicCue.Desperate_Full] = new(
                Cue: MinaMusicCue.Desperate_Full,
                AssetPath: "Content/Assets/Music/Mina_Desperate",
                Author: "",             // При желании впиши сюда автора Forgotten Dreams
                TrackTitle: "Forgotten Dreams",
                AccentColor: new Color(92, 206, 255),
                BaseVolume: 1.0f,
                FadeInRate: 0.032f,
                FadeOutRate: 0.040f
            )
        };

    // === ВНУТРЕННЕЕ СОСТОЯНИЕ МУЗЫКИ ===
    private static readonly Dictionary<MinaMusicCue, int> ResolvedSlots = new();
    private static readonly HashSet<int> OwnedMusicSlots = new();
    private static bool _slotsResolved;

    private static MinaMusicCue _activeCue;
    private static MinaMusicTrackSpec? _activeSpec;
    private static int _activeMusicSlot;
    private static int _previousMusicSlot;
    private static float _previousFadeOutRate = 0.036f;
    private static float _currentVolumeMul = 1.0f;
    private static float _targetVolumeMul = 1.0f;
    private static float _duckLerpRate = 0.10f;
    private static bool _hardSilence;
    private static float _manualDuckOverride = -1f;

    // === СОСТОЯНИЕ CREDIT-ПЛАШКИ СЛЕВА СНИЗУ ===
    private const int CreditSlideInTicks = 22;
    private const int CreditHoldTicks = 170;
    private const int CreditFadeOutTicks = 36;
    private const int CreditTotalTicks = CreditSlideInTicks + CreditHoldTicks + CreditFadeOutTicks; // ~3.8 с

    private static string _creditLine = string.Empty;
    private static Color _creditAccent = Color.White;
    private static int _creditTick;
    private static bool _creditVisible;
    private static string _lastShownCreditKey = string.Empty;

    internal static int ActiveMusicSlot => _activeMusicSlot;
    internal static bool IsOverrideActive => _activeMusicSlot > 0;
    internal static MinaMusicCue ActiveCue => _activeCue;
    internal static float CurrentVolumeMultiplier => _currentVolumeMul;

    public override void Load()
    {
        if (!Main.dedServ)
            On_Main.UpdateAudio += HookUpdateAudio;
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            On_Main.UpdateAudio -= HookUpdateAudio;

        ResolvedSlots.Clear();
        OwnedMusicSlots.Clear();
        _slotsResolved = false;
        ResetRuntimeState();
    }

    public override void OnWorldUnload()
    {
        ResetRuntimeState();
    }

    private static void ResetRuntimeState()
    {
        _activeCue = MinaMusicCue.None;
        _activeSpec = null;
        _activeMusicSlot = 0;
        _previousMusicSlot = 0;
        _previousFadeOutRate = 0.036f;
        _currentVolumeMul = 1.0f;
        _targetVolumeMul = 1.0f;
        _duckLerpRate = 0.10f;
        _hardSilence = false;
        _manualDuckOverride = -1f;
        _creditVisible = false;
        _creditTick = 0;
        _creditLine = string.Empty;
        _lastShownCreditKey = string.Empty;
    }

    private void EnsureMusicSlotsResolved()
    {
        if (_slotsResolved || Main.dedServ)
            return;

        _slotsResolved = true;
        ResolvedSlots.Clear();
        OwnedMusicSlots.Clear();

        foreach (var (cue, spec) in TrackCatalog)
        {
            int slot = TryResolveAssetSlot(Mod, spec.AssetPath);
            ResolvedSlots[cue] = slot;
            if (slot > 0)
                OwnedMusicSlots.Add(slot);
        }
    }

    private static int TryResolveAssetSlot(Mod mod, string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return 0;

        bool exists = mod.FileExists(assetPath + ".ogg")
            || mod.FileExists(assetPath + ".mp3")
            || mod.FileExists(assetPath + ".wav");
        if (!exists)
            return 0;

        int slot = MusicLoader.GetMusicSlot(mod, assetPath);
        return slot > 0 ? slot : 0;
    }

    private bool TryResolveCueWithFallback(MinaMusicCue requested, out int slot, [NotNullWhen(true)] out MinaMusicTrackSpec? resolvedSpec)
    {
        EnsureMusicSlotsResolved();

        MinaMusicCue cursor = requested;
        for (int hops = 0; hops < 6 && cursor != MinaMusicCue.None; hops++)
        {
            if (!TrackCatalog.TryGetValue(cursor, out MinaMusicTrackSpec? spec))
                break;

            if (ResolvedSlots.TryGetValue(cursor, out int s) && s > 0)
            {
                slot = s;
                resolvedSpec = spec;
                return true;
            }

            cursor = spec.FallbackCue;
        }

        slot = 0;
        resolvedSpec = null;
        return false;
    }

    private static bool TryFindActiveMina([NotNullWhen(true)] out MinaTheWitchBoss? boss)
    {
        boss = null;
        if (Main.dedServ || Main.gameMenu)
            return false;

        int bossType = ModContent.NPCType<MinaTheWitchBoss>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == bossType && npc.ModNPC is MinaTheWitchBoss active)
            {
                boss = active;
                return true;
            }
        }
        return false;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        if (_creditVisible)
        {
            _creditTick++;
            if (_creditTick >= CreditTotalTicks)
                _creditVisible = false;
        }

        if (Main.gameMenu || !TryFindActiveMina(out MinaTheWitchBoss? boss))
        {
            if (_activeMusicSlot > 0)
            {
                _previousMusicSlot = _activeMusicSlot;
                _previousFadeOutRate = _activeSpec?.FadeOutRate ?? 0.040f;
                _activeMusicSlot = 0;
            }
            _activeCue = MinaMusicCue.None;
            _activeSpec = null;
            _hardSilence = false;
            _targetVolumeMul = 1.0f;
            _currentVolumeMul = MathHelper.Lerp(_currentVolumeMul, 1.0f, 0.12f);
            _lastShownCreditKey = string.Empty;
            return;
        }

        MinaMusicDirective dir = boss.EvaluateMusicDirective();
        _hardSilence = dir.HardSilence;
        _duckLerpRate = Math.Clamp(dir.DuckLerpRate, 0.02f, 0.50f);

        if (!dir.HardSilence && TryResolveCueWithFallback(dir.Cue, out int slot, out MinaMusicTrackSpec? spec))
        {
            bool changedSlot = slot != _activeMusicSlot;
            if (changedSlot)
            {
                if (_activeMusicSlot > 0)
                {
                    _previousMusicSlot = _activeMusicSlot;
                    _previousFadeOutRate = _activeSpec?.FadeOutRate ?? spec.FadeOutRate;
                }
                _activeMusicSlot = slot;
            }

            _activeCue = spec.Cue;
            _activeSpec = spec;

            float baseGain = Math.Clamp(spec.BaseVolume, 0f, 1f);
            float requestedMul = _manualDuckOverride >= 0f ? _manualDuckOverride : dir.VolumeMultiplier;
            _targetVolumeMul = Math.Clamp(requestedMul * baseGain, 0f, 1f);

            // Показываем credit-плашку слева снизу только при смене самой песни (Author + TrackTitle)!
            if (spec.ShowCredit && (!string.IsNullOrWhiteSpace(spec.TrackTitle) || !string.IsNullOrWhiteSpace(spec.Author)))
            {
                string key = $"{spec.Author}|{spec.TrackTitle}";
                if (key != _lastShownCreditKey)
                {
                    _lastShownCreditKey = key;
                    TriggerCreditBanner(spec.Author, spec.TrackTitle, spec.AccentColor);
                }
            }
        }
        else
        {
            if (dir.HardSilence)
            {
                // Сохраняем последний слот с нулевой громкостью, чтобы биомная музыка не прорвалась в тишину!
                _targetVolumeMul = 0f;
            }
            else
            {
                _activeCue = dir.Cue;
                _activeSpec = null;
                _activeMusicSlot = 0;
                _targetVolumeMul = 1.0f;
            }
        }

        if (_hardSilence)
            _currentVolumeMul = MathHelper.Lerp(_currentVolumeMul, 0f, Math.Max(0.28f, _duckLerpRate));
        else
            _currentVolumeMul = MathHelper.Lerp(_currentVolumeMul, _targetVolumeMul, _duckLerpRate);

        if (MathF.Abs(_currentVolumeMul - _targetVolumeMul) < 0.002f)
            _currentVolumeMul = _targetVolumeMul;
    }

    private static void HookUpdateAudio(On_Main.orig_UpdateAudio orig, Main self)
    {
        ApplyMusicFadeEnvelope(beforeUpdate: true);
        orig(self);
        ApplyMusicFadeEnvelope(beforeUpdate: false);
    }

    private static void ApplyMusicFadeEnvelope(bool beforeUpdate)
    {
        if (Main.dedServ || Main.gameMenu || Main.musicFade == null)
            return;

        int fadeLen = Main.musicFade.Length;

        if (_activeMusicSlot > 0 && _activeMusicSlot < fadeLen)
        {
            float ceiling = _hardSilence ? 0f : Math.Clamp(_currentVolumeMul, 0f, 1f);
            if (_hardSilence)
            {
                Main.musicFade[_activeMusicSlot] = 0f;
            }
            else
            {
                float cur = Main.musicFade[_activeMusicSlot];
                if (cur > ceiling)
                    Main.musicFade[_activeMusicSlot] = ceiling;
                else if (beforeUpdate && _activeSpec != null && Main.curMusic == _activeMusicSlot)
                {
                    float step = Math.Max(0.010f, _activeSpec.FadeInRate);
                    Main.musicFade[_activeMusicSlot] = Math.Min(ceiling, cur + step * 0.55f);
                }
            }
        }

        if (beforeUpdate && _previousMusicSlot > 0 && _previousMusicSlot != _activeMusicSlot && _previousMusicSlot < fadeLen)
        {
            float outRate = Math.Max(0.012f, _previousFadeOutRate);
            float next = Math.Max(0f, Main.musicFade[_previousMusicSlot] - outRate);
            Main.musicFade[_previousMusicSlot] = next;
            if (next <= 0.001f)
                _previousMusicSlot = 0;
        }
    }

    // =========================================================================
    // ПУБЛИЧНЫЕ ХЕЛПЕРЫ CREDIT-ПЛАШКИ И ДЕБАГА
    // =========================================================================
    internal static void TriggerCreditBanner(string author, string trackTitle, Color accentColor)
    {
        if (Main.dedServ)
            return;

        string cleanAuthor = author?.Trim() ?? string.Empty;
        string cleanTitle = trackTitle?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(cleanAuthor) && string.IsNullOrEmpty(cleanTitle))
            return;

        _creditLine = string.IsNullOrEmpty(cleanAuthor)
            ? cleanTitle
            : (string.IsNullOrEmpty(cleanTitle) ? cleanAuthor : $"{cleanAuthor} - {cleanTitle}");
        _creditAccent = accentColor;
        _creditTick = 0;
        _creditVisible = true;
    }

    internal static void SetManualDuckOverride(float valueOrNegativeToClear) =>
        _manualDuckOverride = valueOrNegativeToClear < 0f ? -1f : Math.Clamp(valueOrNegativeToClear, 0f, 1f);

    internal static string BuildStatusSummary()
    {
        int loadedCount = 0;
        foreach (int slot in ResolvedSlots.Values)
            if (slot > 0) loadedCount++;

        return $"MinaMusic: cue={_activeCue}, slot={_activeMusicSlot}, volMul={_currentVolumeMul:0.00}, silence={_hardSilence}, loadedTracks={loadedCount}/{TrackCatalog.Count}";
    }

    // =========================================================================
    // РЕНДЕР МИНИМАЛИСТИЧНОЙ CREDIT-ПЛАШКИ СЛЕВА СНИЗУ (`Author - Track Title`)
    // =========================================================================
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int insertIdx = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        if (insertIdx < 0)
            insertIdx = layers.Count;

        layers.Insert(insertIdx, new LegacyGameInterfaceLayer(
            "helluvia01: MinaMusicCreditToast",
            delegate
            {
                DrawMusicCreditToast(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawMusicCreditToast(SpriteBatch sb)
    {
        if (!_creditVisible || string.IsNullOrEmpty(_creditLine) || Main.gameMenu)
            return;

        float slideT = Math.Clamp(_creditTick / (float)CreditSlideInTicks, 0f, 1f);
        float slideEase = 1f - MathF.Pow(1f - slideT, 3f);

        float alpha;
        if (_creditTick < CreditSlideInTicks)
            alpha = slideEase;
        else if (_creditTick < CreditSlideInTicks + CreditHoldTicks)
            alpha = 1.0f;
        else
        {
            float outT = Math.Clamp((_creditTick - CreditSlideInTicks - CreditHoldTicks) / (float)CreditFadeOutTicks, 0f, 1f);
            alpha = MathF.Pow(1f - outT, 1.6f);
        }

        if (alpha <= 0.01f)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        const string headerText = "NOW PLAYING";
        const float headerScale = 0.72f;
        const float titleScale = 0.96f;

        Vector2 headerSize = font.MeasureString(headerText) * headerScale;
        Vector2 titleSize = font.MeasureString(_creditLine) * titleScale;

        float contentW = Math.Max(headerSize.X, titleSize.X);
        int padX = 14;
        int padY = 8;
        int barW = 3;
        int boxW = (int)MathF.Ceiling(barW + padX * 2 + contentW + 6f);
        int boxH = (int)MathF.Ceiling(padY * 2 + headerSize.Y + titleSize.Y - 2f);

        float slideOffset = (1f - slideEase) * -42f;
        int x = (int)MathF.Round(24f + slideOffset);
        int y = Main.screenHeight - boxH - 36;

        Color bgCol = new Color(8, 8, 14) * (0.78f * alpha);
        Color hairline = _creditAccent * (0.42f * alpha);
        sb.Draw(pixel, new Rectangle(x, y, boxW, boxH), bgCol);
        sb.Draw(pixel, new Rectangle(x, y, boxW, 1), hairline);
        sb.Draw(pixel, new Rectangle(x, y + boxH - 1, boxW, 1), hairline);
        sb.Draw(pixel, new Rectangle(x + boxW - 1, y, 1, boxH), hairline * 0.55f);

        sb.Draw(pixel, new Rectangle(x, y, barW, boxH), _creditAccent * (0.96f * alpha));

        float textX = x + barW + padX;
        float headerY = y + padY;
        float titleY = headerY + headerSize.Y - 2f;

        Color shadow = Color.Black * (0.88f * alpha);
        Color headerFill = Color.Lerp(_creditAccent, Color.White, 0.45f) * (0.90f * alpha);
        Color titleFill = Color.White * alpha;

        sb.DrawString(font, headerText, new Vector2(textX + 1f, headerY + 1f), shadow, 0f, Vector2.Zero, headerScale, SpriteEffects.None, 0f);
        sb.DrawString(font, headerText, new Vector2(textX, headerY), headerFill, 0f, Vector2.Zero, headerScale, SpriteEffects.None, 0f);

        sb.DrawString(font, _creditLine, new Vector2(textX + 1.5f, titleY + 1.5f), shadow, 0f, Vector2.Zero, titleScale, SpriteEffects.None, 0f);
        sb.DrawString(font, _creditLine, new Vector2(textX, titleY), titleFill, 0f, Vector2.Zero, titleScale, SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Чат-команда для проверки музыки и превью credit-плашки:
/// `/minamusic status`, `/minamusic preview Author Track`, `/minamusic duck 0.25`, `/minamusic clear`
/// </summary>
public sealed class MinaMusicDebugCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "minamusic";
    public override string Usage => "/minamusic [status|preview|duck <0..1>|clear]";
    public override string Description => "Inspect MinaMusicSystem state, preview bottom-left credit toast, or test music ducking.";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (args.Length == 0 || args[0].Equals("status", StringComparison.OrdinalIgnoreCase))
        {
            caller.Reply(MinaMusicSystem.BuildStatusSummary(), Color.LightSkyBlue);
            return;
        }

        string cmd = args[0].ToLowerInvariant();
        if (cmd is "preview" or "toast" or "credit")
        {
            string author = args.Length >= 2 ? args[1] : "Dimrain47";
            string title = args.Length >= 3 ? string.Join(' ', args, 2, args.Length - 2) : "The Disturbance";
            MinaMusicSystem.TriggerCreditBanner(author, title, new Color(255, 58, 92));
            caller.Reply($"Previewing bottom-left music credit: {author} - {title}", Color.Gold);
            return;
        }

        if (cmd == "duck" && args.Length >= 2 && float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float mul))
        {
            MinaMusicSystem.SetManualDuckOverride(mul);
            caller.Reply($"MinaMusic manual duck override set to {Math.Clamp(mul, 0f, 1f):0.00}", Color.Gold);
            return;
        }

        if (cmd is "clear" or "reset")
        {
            MinaMusicSystem.SetManualDuckOverride(-1f);
            caller.Reply("MinaMusic manual duck override cleared.", Color.LightGreen);
            return;
        }

        caller.Reply($"Usage: {Usage}", Color.Orange);
    }
}
