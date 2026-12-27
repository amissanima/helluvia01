#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.CameraModifiers;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Контракт для любого оружия или профиля, задающего базовый множитель своих экранных эффектов (0..1+).
/// </summary>
public interface IHasScreenEffectScale
{
    float ScreenEffectScale { get; }
}

/// <summary>
/// Контракт для будущих перков (PerkDefinition), снижающих или усиливающих экранные искажения и вспышки от оружия.
/// </summary>
public interface IScreenEffectModifierPerk
{
    /// <summary>Возвращает множитель интенсивности экранных эффектов (например, 0.65f = -35% искажений и вспышек).</summary>
    float ModifyWeaponScreenEffectMultiplier(Player player, Item? item, int stacks);
}

/// <summary>
/// Per-player модификатор экранных эффектов оружия.
/// Любой аксессуар, броня или бафф может просто умножать ScreenEffectScale в UpdateAccessory/UpdateEquip:
/// player.GetModPlayer&lt;WeaponScreenEffectPlayer&gt;().ScreenEffectScale *= 0.5f;
/// </summary>
public sealed class WeaponScreenEffectPlayer : ModPlayer
{
    /// <summary>
    /// Множитель экранных эффектов (вспышек, Fisheye, PixelSort, ImpactFrame) на текущий тик.
    /// 1.0f = полная сила, 0.5f = вдвое слабее, 0.0f = полностью отключены.
    /// Сбрасывается в 1.0f каждый тик в ResetEffects().
    /// </summary>
    public float ScreenEffectScale = 1f;

    public override void ResetEffects()
    {
        ScreenEffectScale = 1f;
    }

    public override void UpdateDead()
    {
        ScreenEffectScale = 1f;
    }
}

/// <summary>
/// Единый шлюз для всех экранных эффектов оружия (вспышки, Fisheye, PixelSort, ImpactFrame, тряска камеры).
/// Собирает множитель из:
/// 1) Базовой переменной оружия (weaponBaseScale / IHasScreenEffectScale);
/// 2) Переменной игрока WeaponScreenEffectPlayer.ScreenEffectScale (аксессуары, броня, баффы);
/// 3) Перков через PerkStatPipeline ("WeaponScreenEffects", "Scale") и IScreenEffectModifierPerk;
/// 4) Праведности (RighteousnessPlayer.DistortionMultiplier).
/// </summary>
public static class WeaponScreenEffectSystem
{
    public const string PipelineKey = "WeaponScreenEffects";
    public const string PipelineScaleStat = "Scale";

    public static float ResolveScale(Player? player, Item? item = null, float weaponBaseScale = 1f)
    {
        float scale = Math.Clamp(weaponBaseScale, 0f, 2f);
        if (scale <= 0.001f)
            return 0f;

        if (item?.ModItem is IHasScreenEffectScale itemScaled)
            scale *= Math.Clamp(itemScaled.ScreenEffectScale, 0f, 2f);
        else if (item?.ModItem is IHasWeaponProfile { WeaponProfile: IHasScreenEffectScale profScaled })
            scale *= Math.Clamp(profScaled.ScreenEffectScale, 0f, 2f);

        if (player == null || !player.active)
            return Math.Clamp(scale, 0f, 2f);

        if (player.TryGetModPlayer(out WeaponScreenEffectPlayer sep))
            scale *= Math.Clamp(sep.ScreenEffectScale, 0f, 2f);

        if (player.TryGetModPlayer(out RighteousnessPlayer rp) && rp.DistortionMultiplier < 0.999f)
            scale *= Math.Clamp(rp.DistortionMultiplier, 0f, 1f);

        scale = PerkStatPipeline.Resolve(player, PipelineKey, PipelineScaleStat, scale);

        if (player.TryGetModPlayer(out PerkPlayer perkPlayer))
        {
            foreach (var pair in perkPlayer.ActiveStacks)
            {
                if (pair.Value <= 0)
                    continue;

                if (PerkRegistry.TryGet(pair.Key, out PerkDefinition? perk)
                    && perk is IScreenEffectModifierPerk modPerk)
                {
                    float factor = modPerk.ModifyWeaponScreenEffectMultiplier(player, item, pair.Value);
                    if (float.IsFinite(factor))
                        scale *= Math.Clamp(factor, 0f, 2f);
                }
            }
        }

        return Math.Clamp(scale, 0f, 2f);
    }

    public static void TriggerFisheye(
        Player player,
        Vector2 worldCenter,
        float strength,
        float radius = 0.65f,
        float decay = 0.18f,
        Item? item = null,
        float weaponBaseScale = 1f)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer)
            return;

        float mult = ResolveScale(player, item, weaponBaseScale);
        float finalStrength = strength * mult;
        if (MathF.Abs(finalStrength) <= 0.005f)
            return;

        ScreenPostProcessSystem.TriggerFisheye(worldCenter, finalStrength, radius, decay);
    }

    public static void TriggerPixelSort(
        Player player,
        Vector2 worldCenter,
        float strength,
        float angle,
        float threshold = 0.14f,
        float streakLength = 0.20f,
        float decay = 0.20f,
        Item? item = null,
        float weaponBaseScale = 1f)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer)
            return;

        float mult = ResolveScale(player, item, weaponBaseScale);
        float finalStrength = strength * mult;
        if (finalStrength <= 0.008f)
            return;

        float finalStreak = streakLength * MathHelper.Lerp(0.45f, 1f, Math.Clamp(mult, 0f, 1f));
        ScreenPostProcessSystem.TriggerPixelSort(worldCenter, finalStrength, angle, threshold, finalStreak, decay);
    }

    public static void RequestSoftScreenFlash(
        Player player,
        Color color,
        float peakAlpha,
        int fadeInTicks = 1,
        int fadeOutTicks = 10,
        Vector2? worldCenter = null,
        Item? item = null,
        float weaponBaseScale = 1f)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer)
            return;

        float mult = ResolveScale(player, item, weaponBaseScale);
        float finalAlpha = peakAlpha * mult;
        if (finalAlpha <= 0.008f)
            return;

        ScreenPostProcessSystem.RequestSoftScreenFlash(color, finalAlpha, fadeInTicks, fadeOutTicks, worldCenter);
    }

    public static void TriggerImpactFrame(
        Player player,
        Vector2 epicenter,
        int ticks = 3,
        bool withDesaturate = false,
        Item? item = null,
        float weaponBaseScale = 1f)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer)
            return;

        float mult = ResolveScale(player, item, weaponBaseScale);
        if (mult < 0.25f)
            return;

        int scaledTicks = Math.Max(1, (int)MathF.Round(ticks * Math.Clamp(mult, 0f, 1.5f)));
        ScreenPostProcessSystem.TriggerImpactFrame(epicenter, scaledTicks, withDesaturate && mult >= 0.55f);
    }

    public static void AddCameraPunch(
        Player player,
        Vector2 worldCenter,
        Vector2 direction,
        float strength,
        float vibrationCycles = 10f,
        int frames = 10,
        float distanceFalloff = 1000f,
        string? uniqueId = null,
        Item? item = null,
        float weaponBaseScale = 1f)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer)
            return;

        float mult = ResolveScale(player, item, weaponBaseScale);
        float finalStrength = strength * mult;
        if (finalStrength <= 0.15f)
            return;

        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
            worldCenter,
            direction,
            finalStrength,
            vibrationCycles,
            frames,
            distanceFalloff,
            uniqueId
        ));
    }
}
