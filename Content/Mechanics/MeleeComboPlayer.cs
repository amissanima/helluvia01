#nullable enable
using System;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public sealed class MeleeComboPlayer : ModPlayer
{
    private const int MaxShadowBuffer = 24;

    private int nextStroke, activeSlot = -1, itemType;
    private int recovery, comboWindow;

    private int awakenHits;
    private int awakenDecayTimer;
    private readonly Vector2[] shadowPositions = new Vector2[MaxShadowBuffer];
    private int shadowCount;

    private int spinCooldown;
    private int spinCooldownMax;

    internal bool Ready => recovery == 0;
    public int NextStroke => nextStroke;
    public int AwakenHits => awakenHits;

    // Обратная совместимость для CrimsonAvengerSpin / CrimsonAwakeningHUD
    internal bool IsSpinning =>
        Player.ownedProjectileCounts[ModContent.ProjectileType<Projectiles.CrimsonAvengerSpin>()] > 0;
    internal bool IsSpinOnCooldown => spinCooldown > 0;
    internal float SpinCooldownRatio => spinCooldownMax > 0
        ? Math.Clamp(spinCooldown / (float)spinCooldownMax, 0f, 1f)
        : 0f;
    internal bool CanStartSpin => spinCooldown == 0 && Ready;

    internal void SetSpinCooldown(int ticks)
    {
        if (ticks > spinCooldown)
        {
            spinCooldown = ticks;
            spinCooldownMax = ticks;
        }
    }

    public bool TryConsumeAwakening(int amount = 1)
    {
        if (amount <= 0 || awakenHits < amount)
            return false;

        awakenHits -= amount;
        awakenDecayTimer = ModWeaponProfile.For(Player.HeldItem.type)?.Awakening?.DecayDelayTicks ?? 240;
        return true;
    }

    internal bool DrainAwakeningForSpin() => TryConsumeAwakening(1);

    public float AwakeningCharge
    {
        get
        {
            var cfg = ModWeaponProfile.For(Player.HeldItem.type)?.Awakening;
            if (cfg == null || cfg.HitsRequired <= 0) return 0f;
            return Math.Clamp(awakenHits / (float)cfg.HitsRequired, 0f, 1f);
        }
    }

    public bool IsAwakened => AwakeningCharge >= 1f;

    internal void RegisterAwakeningHit(int bladeType)
    {
        if (IsSpinOnCooldown || IsSpinning)
            return;

        var cfg = ModWeaponProfile.For(bladeType)?.Awakening;
        if (cfg == null || Player.HeldItem.type != bladeType)
            return;

        bool wasAwakened = IsAwakened;
        awakenHits = Math.Min(cfg.HitsRequired, awakenHits + 1);
        awakenDecayTimer = cfg.DecayDelayTicks;

        if (!wasAwakened && IsAwakened && !Main.dedServ)
        {
            if (cfg.AwakenSound is { } sound)
                SoundEngine.PlaySound(sound, Player.Center);

            if (cfg.OnAwaken != null)
            {
                cfg.OnAwaken(Player);
            }
            else
            {
                for (int i = 0; i < 22; i++)
                {
                    Vector2 vel = Main.rand.NextVector2CircularEdge(4.5f, 4.5f);
                    Dust d = Dust.NewDustPerfect(Player.Center, cfg.AwakenDustType, vel, Alpha: 60, Scale: 1.5f);
                    d.noGravity = true;
                }
            }
        }
    }

    internal int Begin(bool alternate, int duration, MeleeWeaponProfile profile)
    {
        if (Player.selectedItem != activeSlot || Player.HeldItem.type != itemType)
        {
            nextStroke = 0;
            awakenHits = 0;
        }

        int stroke = alternate ? profile.ComboCount : nextStroke;
        nextStroke = alternate ? 0 : (stroke + 1) % profile.ComboCount;
        activeSlot = Player.selectedItem;
        itemType = Player.HeldItem.type;
        recovery = duration;
        comboWindow = duration + (profile.ComboWindowTicks ?? 24);

        // Автоматический прокрут клинка после финального удара комбо
        if (!alternate && stroke == profile.ComboCount - 1 && profile.IdleStance is { PostComboFlourishTicks: > 0 } stance)
            Player.GetModPlayer<MeleeIdleStancePlayer>().TriggerFlourish(duration + stance.PostComboFlourishTicks);

        return stroke;
    }

    /// <summary>
    /// Универсальный шаг комбо для кастомных Holdout-оружий (вместо полей _comboStep в ModItem).
    /// </summary>
    public int AdvanceCustomCombo(int weaponType, int comboCount, int durationTicks, int comboWindowTicks = 28)
    {
        comboCount = Math.Max(1, comboCount);
        if (Player.selectedItem != activeSlot || weaponType != itemType)
        {
            nextStroke = 0;
            awakenHits = 0;
        }

        int stroke = nextStroke % comboCount;
        nextStroke = (stroke + 1) % comboCount;
        activeSlot = Player.selectedItem;
        itemType = weaponType;
        recovery = Math.Max(1, durationTicks);
        comboWindow = recovery + Math.Max(1, comboWindowTicks);
        return stroke;
    }

    public void ResetCombo()
    {
        nextStroke = 0;
        comboWindow = 0;
    }

    public override void PostUpdate()
    {
        if (spinCooldown > 0)
        {
            spinCooldown--;
            if (spinCooldown == 0)
                spinCooldownMax = 0;
        }

        if (recovery > 0) recovery--;
        if (comboWindow > 0) comboWindow--;
        if (comboWindow == 0 || activeSlot != Player.selectedItem || itemType != Player.HeldItem.type)
            nextStroke = 0;

        if (Player.HeldItem.type != itemType)
            awakenHits = 0;

        if (awakenHits > 0 && !IsSpinOnCooldown)
        {
            if (awakenDecayTimer > 0)
                awakenDecayTimer--;
            else if (Main.GameUpdateCount % 25 == 0)
                awakenHits--;
        }

        var heldProfile = ModWeaponProfile.For(Player.HeldItem.type);
        if (!Main.dedServ && Main.myPlayer == Player.whoAmI && heldProfile != null)
        {
            ScreenDistortionProfile activeDistortion = heldProfile.HeldDistortion;
            if (IsAwakened && heldProfile.Awakening is { AwakenedDistortion.IsEmpty: false } awakenDist)
            {
                ScreenDistortionProfile awakenProfile = awakenDist.AwakenedDistortion;
                activeDistortion = ScreenDistortionProfile.Max(in activeDistortion, in awakenProfile);
            }

            if (!activeDistortion.IsEmpty)
                activeDistortion.SubmitTo(Player.MountedCenter);
        }

        var cfg = heldProfile?.Awakening;
        int maxShadows = (IsAwakened && cfg != null)
            ? Math.Clamp(cfg.PlayerAfterimageCount, 0, shadowPositions.Length)
            : 0;

        if (maxShadows > 0 && Player.velocity.LengthSquared() > 1.2f)
        {
            for (int i = shadowPositions.Length - 1; i > 0; i--)
                shadowPositions[i] = shadowPositions[i - 1];
            shadowPositions[0] = Player.position;
            shadowCount = Math.Min(shadowCount + 1, maxShadows);
        }
        else if (shadowCount > 0)
        {
            shadowCount--;
        }
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (drawInfo.shadow != 0f || shadowCount <= 0)
            return;

        var cfg = ModWeaponProfile.For(Player.HeldItem.type)?.Awakening;
        if (cfg == null)
            return;

        for (int i = shadowCount - 1; i >= 0; i--)
        {
            float progress = (i + 1) / (float)(shadowCount + 1);
            float shadowAlpha = (1f - progress) * cfg.PlayerAfterimageOpacity;

            Main.PlayerRenderer.DrawPlayer(
                Main.Camera,
                Player,
                shadowPositions[i],
                Player.fullRotation,
                Player.fullRotationOrigin,
                shadow: 1f - shadowAlpha
            );
        }
    }

    public override void UpdateDead()
    {
        recovery = comboWindow = nextStroke = awakenHits = shadowCount = 0;
        spinCooldown = 0;
        spinCooldownMax = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}