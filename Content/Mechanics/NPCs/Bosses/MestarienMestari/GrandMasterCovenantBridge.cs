#nullable enable
using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.CameraModifiers;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Orbs;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

/// <summary>
/// Изолированный мост интеграции между Mestarien Mestari и системами PerkPlayer / EffectDrawing / ScreenPostProcessSystem.
/// Любая адаптация сигнатур под внутренние классы мода выполняется строго здесь.
/// </summary>
public static class GrandMasterCovenantBridge
{
    /// <summary>
    /// Считывает активные перки и ковенанты игрока для адаптации правил и реплик босса.
    /// </summary>
    public static GrandMasterCovenantState EvaluatePlayerCovenants(Player player)
    {
        bool xaephsMirror = HasActivePerkByName(player, "Xaeph's Mirror", "XaephsMirror");
        bool lucifashCarnage = HasActivePerkByName(player, "Lucifash's Endless Carnage", "LucifashEndlessCarnage");
        bool fourfoldOrHeretic = HasActivePerkByName(player, "Fourfold Heresy", "FourfoldHeresyPerk", "Blinding Rapture", "Crown of Brittle Gold");
        bool angelic = HasActivePerkByName(player, "Saving Grace", "Litany of the Severed Bell", "Concordat of the Pierced Horizon");
        bool diabolical = HasActivePerkByName(player, "Tunnel of Zealotry", "The Midas Pact", "Edict of Zero-Frame Mercy", "Golgotha's Cadence", "Marionette of the Pale Hand");
        bool glassCannon = HasActivePerkByName(player, "Glass Cannon", "GlassCannonPerk");

        return new GrandMasterCovenantState
        {
            HasXaephsMirror = xaephsMirror,
            HasLucifashCarnage = lucifashCarnage,
            HasHereticOrFourfold = fourfoldOrHeretic,
            HasAngelicPerk = angelic,
            HasDiabolicalPerk = diabolical,
            HasGlassCannon = glassCannon
        };
    }

    /// <summary>
    /// Возвращает загадочную вступительную реплику босса (строго EN, с отсылками к Noita)
    /// с приоритетом уникальных реакций на редкие пакты и Сферы Аксиом.
    /// </summary>
    public static string GetMysteriousSpawnLine(GrandMasterCovenantState covenants, int orbCount)
    {
        if (covenants.HasXaephsMirror)
            return "A sliver of stolen silver... Let us see which reflection fractures first.";

        if (covenants.HasLucifashCarnage)
            return "That butcher's brand reeks of old slaughter. Come—drown the salt in crimson.";

        if (covenants.HasHereticOrFourfold)
            return "Stitching severed laws into one vessel... Your formula is an abomination.";

        if (covenants.HasGlassCannon)
            return "All edge, no vessel. Even the ancients knew how quickly thin glass shatters.";

        if (covenants.HasAngelicPerk)
            return "Borrowed light from an eye that shut millennia ago. I will unmake your cadence.";

        if (orbCount >= 11)
            return "All eleven pillars of the Sunken Work... You are no longer an intruder. You are the final variable.";

        if (orbCount >= 8)
            return "You walk the sunken spiral almost to its root. Have you forgotten why the sanctums were sealed in salt?";

        if (orbCount >= 4)
            return "So many stolen theorems humming in your veins. Let us see if your vessel can survive their weight.";

        if (orbCount >= 1)
            return "You have pried open the buried vaults... Those axioms were never meant to be carried in flesh.";

        return "The firmament closed its eyes epochs ago, seeker... yet the ledger of ash remains open.";
    }

    /// <summary>
    /// Проверяет, сработал ли у игрока ангельский скилл-чек LastChanceWheel (Saving Grace),
    /// чтобы босс немедленно накрыл игрока сжимающимся кругом Hex.
    /// </summary>
    public static bool DidTriggerSavingGraceRecently(Player player)
    {
        var orbPlayer = player.GetModPlayer<AxiomOrbPlayer>();
        if (orbPlayer.IsHexNeutralized)
            return false;

        foreach (ModPlayer mp in player.ModPlayers)
        {
            if (mp.GetType().Name != "PerkPlayer")
                continue;

            PropertyInfo? prop = mp.GetType().GetProperty("JustTriggeredSavingGrace", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (prop?.GetValue(mp) is bool triggered && triggered)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Универсальная проверка наличия перка/ковенанта в PerkPlayer без жёсткой привязки к внутренним коллекциям.
    /// </summary>
    public static bool HasActivePerkByName(Player player, params string[] candidateNames)
    {
        var orbPlayer = player.GetModPlayer<AxiomOrbPlayer>();
        if (orbPlayer.IsHexNeutralized)
            return false;

        foreach (ModPlayer mp in player.ModPlayers)
        {
            Type type = mp.GetType();
            if (type.Name != "PerkPlayer")
                continue;

            MethodInfo? hasPerkMethod = type.GetMethod("HasPerk", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, new[] { typeof(string) });
            if (hasPerkMethod != null)
            {
                foreach (string name in candidateNames)
                {
                    if (hasPerkMethod.Invoke(mp, new object[] { name }) is bool active && active)
                        return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Импульсная тряска камеры через PunchCameraModifier.
    /// </summary>
    public static void PulseCamera(Vector2 origin, Vector2 direction, float strength, float vibrationCyclesPerSecond = 8f, int frames = 18)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = direction.LengthSquared() > 0.001f ? Vector2.Normalize(direction) : Vector2.UnitY;
        PunchCameraModifier modifier = new(origin, dir, strength, vibrationCyclesPerSecond, frames, 1600f, "MestarienMestari");
        Main.instance.CameraModifiers.Add(modifier);
    }

    /// <summary>
    /// Передаёт режиссёрский запрос на полноэкранные проходы в ScreenPostProcessSystem.
    /// Подключи здесь прямой вызов полей своего ScreenDistortionProfile / ScreenPostProcessSystem.
    /// </summary>
    public static void ApplyBattleScreenPostProcess(
        Vector2 focusWorldPos,
        float focusWarpIntensity,
        float fisheyeIntensity,
        float edgeDepthIntensity,
        float desaturateIntensity,
        float volumetricFogIntensity,
        float blindspotIntensity,
        int nuclearBwTicks,
        int pixelSortTicks)
    {
        if (Main.dedServ)
            return;

        // Точка подключения к ScreenPostProcessSystem.Instance / ScreenDistortionProfile:
        // Пример:
        // var profile = ScreenPostProcessSystem.ActiveProfile;
        // profile.FocusWorldPosition = focusWorldPos;
        // profile.FocusWarp = MathF.Max(profile.FocusWarp, focusWarpIntensity);
        // profile.Fisheye = MathF.Max(profile.Fisheye, fisheyeIntensity);
        // profile.EdgeDepth = MathF.Max(profile.EdgeDepth, edgeDepthIntensity);
        // profile.Desaturate = MathF.Max(profile.Desaturate, desaturateIntensity);
        // profile.VolumetricBlackFog = MathF.Max(profile.VolumetricBlackFog, volumetricFogIntensity);
        // profile.BlindspotIntensity = MathF.Max(profile.BlindspotIntensity, blindspotIntensity);
        // if (nuclearBwTicks > 0) ScreenPostProcessSystem.TriggerNuclearBw(nuclearBwTicks);
        // if (pixelSortTicks > 0) ScreenPostProcessSystem.TriggerPixelSort(pixelSortTicks);
        _ = focusWorldPos;
        _ = focusWarpIntensity;
        _ = fisheyeIntensity;
        _ = edgeDepthIntensity;
        _ = desaturateIntensity;
        _ = volumetricFogIntensity;
        _ = blindspotIntensity;
        _ = nuclearBwTicks;
        _ = pixelSortTicks;
    }

    /// <summary>
    /// Безопасный хелпер отрисовки концентрических рунических колец за спиной босса через EffectDrawing.
    /// </summary>
    public static void DrawBossBackdropSanctum(SpriteBatch spriteBatch, Vector2 screenPos, float rotation, int orbCount, float intensity)
    {
        GrandMasterVisualProfile vis = GrandMasterVisualProfile.Default;

        // Базовое багровое кольцо (всегда активно)
        Texture2D demonicRing = EffectDrawing.DemonicRuneRing;
        if (demonicRing != null)
        {
            Vector2 origin = demonicRing.Size() * 0.5f;
            spriteBatch.Draw(demonicRing, screenPos, null, EffectDrawing.Surface(vis.ObsidianShadow, 0.72f * intensity), rotation * 0.6f, origin, 1.35f, SpriteEffects.None, 0f);
            spriteBatch.Draw(demonicRing, screenPos, null, EffectDrawing.Emission(vis.ArterialCrimson, 0.85f * intensity), rotation * 0.6f, origin, 1.35f, SpriteEffects.None, 0f);
        }

        // При 4+ Orbs подключается кольцо проклятий CursedHexSeal
        if (orbCount >= 4 && EffectDrawing.CursedHexSeal != null)
        {
            Texture2D hexSeal = EffectDrawing.CursedHexSeal;
            Vector2 origin = hexSeal.Size() * 0.5f;
            spriteBatch.Draw(hexSeal, screenPos, null, EffectDrawing.Emission(vis.HexViolet, 0.75f * intensity), -rotation * 0.85f, origin, 1.65f, SpriteEffects.None, 0f);
        }

        // При 8+ Orbs подключается серафический нимб SeraphicRuneRing
        if (orbCount >= 8 && EffectDrawing.SeraphicRuneRing != null)
        {
            Texture2D seraphicRing = EffectDrawing.SeraphicRuneRing;
            Vector2 origin = seraphicRing.Size() * 0.5f;
            spriteBatch.Draw(seraphicRing, screenPos, null, EffectDrawing.Emission(vis.MoltenGold, 0.90f * intensity), rotation * 1.15f, origin, 1.95f, SpriteEffects.None, 0f);
            spriteBatch.Draw(seraphicRing, screenPos, null, EffectDrawing.Emission(vis.BlindingCore, 0.45f * intensity), rotation * 1.15f, origin, 1.92f, SpriteEffects.None, 0f);
        }
    }
    /// <summary>
    /// Обёртка под точную сигнатуру EffectDrawing.SpawnParallaxNeedleWave(Vector2, int, float, float, Color, Color, ...).
    /// </summary>
    public static void SpawnNeedleBurst(Vector2 origin, int count, float baseSpeed, Color glowColor, Color? coreColor = null)
    {
        if (Main.dedServ)
            return;

        Color core = coreColor ?? GrandMasterVisualProfile.Default.BlindingCore;
        EffectDrawing.SpawnParallaxNeedleWave(
            origin,
            count,
            baseSpeed * 0.65f,
            baseSpeed * 1.25f,
            core,
            glowColor
        );
    }
}