#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Хранит заряды Пружины механического арбалета Mainspring (до 10 зарядов):
/// - За каждый Идеальный Взвод (жёлтая зона ЛКМ): +1 заряд (ускоряет натяжение);
/// - Промах мимо жёлтой зоны ИЛИ получение любого урона сбрасывают ВСЕ заряды до 0!
/// - При 10/10 зарядов (пока в руках Mainspring): +25% скорости бега, -50% получаемого урона (включая сам удар,
///   который сбивает заряды!) и расширение жёлтой зоны на пару пикселей!
/// </summary>
public sealed class MainspringPlayer : ModPlayer
{
    private int _springStacks;
    private int _stackTimer;

    public int SpringStacks => _stackTimer > 0 ? _springStacks : 0;
    public int SpringRemainingTicks => _stackTimer;

    public bool IsHoldingMainspring =>
        Player.active && !Player.dead && Player.HeldItem.type == ModContent.ItemType<Mainspring>();

    private MainspringProfile GetConfig() =>
        BowWeaponProfile.For(ModContent.ItemType<Mainspring>())?.Mainspring ?? new MainspringProfile();

    public bool IsAtMaxOverdrive => IsHoldingMainspring && SpringStacks >= GetConfig().MaxSpringStacks;

    public void AddSpringStack(int maxStacks = 10, int durationTicks = 720)
    {
        _springStacks = Math.Clamp(_springStacks + 1, 1, Math.Max(1, maxStacks));
        _stackTimer = Math.Max(120, durationTicks);
    }

    public int ConsumeAllStacks()
    {
        int consumed = SpringStacks;
        _springStacks = 0;
        _stackTimer = 0;
        return consumed;
    }

    public bool ResetStacks(bool showBrokenText = false, string label = "SPRING BROKEN!")
    {
        int prev = SpringStacks;
        _springStacks = 0;
        _stackTimer = 0;
        if (prev > 0 && showBrokenText && !Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Item53 with { Pitch = -0.35f, Volume = 0.72f }, Player.Center);
            CombatText.NewText(Player.Hitbox, new Color(255, 92, 108), label, dramatic: false);
        }
        return prev > 0;
    }

    public int ResolveFullDrawTicks(int baseTicks, float speedPerStack = 0.06f)
    {
        float mult = 1f + SpringStacks * speedPerStack;
        return Math.Max(20, (int)MathF.Round(baseTicks / MathF.Max(1f, mult)));
    }

    public (float min, float max) ResolveSweetSpotWindow(MainspringProfile cfg)
    {
        if (IsAtMaxOverdrive)
        {
            float exp = cfg.MaxStackSweetSpotExpand; // Расширяет жёлтую зону на пару px с каждой стороны!
            return (MathF.Max(0.30f, cfg.SweetSpotMinRatio - exp), MathF.Min(0.96f, cfg.SweetSpotMaxRatio + exp));
        }
        return (cfg.SweetSpotMinRatio, cfg.SweetSpotMaxRatio);
    }

    public override void ResetEffects()
    {
        if (_stackTimer > 0)
        {
            _stackTimer--;
            if (_stackTimer <= 0)
                _springStacks = 0;
        }
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!IsAtMaxOverdrive)
            return;

        MainspringProfile cfg = GetConfig();
        float bonus = cfg.MaxStackMoveSpeedBonus; // +25% скорости бега на 10 зарядах!
        Player.moveSpeed += bonus;
        Player.maxRunSpeed *= 1f + bonus;
        Player.runAcceleration *= 1f + bonus;
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        // На 10/10 зарядах получаемый урон снижен на -50% (срабатывает ДО сброса зарядов в OnHurt!)
        if (IsAtMaxOverdrive)
        {
            MainspringProfile cfg = GetConfig();
            modifiers.FinalDamage *= 1f - cfg.MaxStackDamageReduction;
        }
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        // Получение урона сбрасывает ВСЕ заряды Mainspring до 0!
        if (SpringStacks > 0)
            ResetStacks(showBrokenText: true, label: "SPRING SHATTERED!");
    }

    public override void UpdateDead()
    {
        _springStacks = 0;
        _stackTimer = 0;
    }

    public override void OnEnterWorld()
    {
        _springStacks = 0;
        _stackTimer = 0;
    }
}
