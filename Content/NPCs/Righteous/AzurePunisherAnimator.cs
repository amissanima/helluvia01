#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.NPCs.Righteous;

public enum AzureAnimState : byte
{
    Idle = 0,       // Кадры 0..2
    Move = 1,       // Кадры 3..5
    Attack = 2,     // Кадры 6..9 (6=замах, 7=пик удара, 8=протяжка/импакт, 9=возврат)
    CastLoop = 3,   // Цикл каста 6 -> 7 -> 8 -> 7
    Hurt = 4,       // Кадр 10
    Stagger = 5     // Кадр 11
}

/// <summary>
/// Единый контроллер анимаций под 12-кадровые вертикальные спрайтшиты Инквизиции
/// (Lancer, Arbalist, Wisp, Warden, Prelate). Все спрайты смотрят ВПРАВО по умолчанию.
///
/// Раскладка кадров (сверху вниз):
///  0, 1, 2  — Idle / парение
///  3, 4, 5  — Полёт / разгон / рывок
///  6        — Замах / прицеливание / подготовка каста
///  7        — Пик атаки / выстрел / вспышка каста
///  8        — Протяжка / удар о землю / отдача
///  9        — Возврат в боевую стойку
/// 10        — Реакция на получение урона (Hurt)
/// 11        — Оглушение / потеря щита / изнеможение (Stagger)
/// </summary>
public sealed class AzurePunisherAnimator
{
    public const int TotalFrames = 12;

    public const int IdleStart = 0;
    public const int IdleCount = 3;

    public const int MoveStart = 3;
    public const int MoveCount = 3;

    public const int AttackWindupFrame = 6;
    public const int AttackStrikeFrame = 7;
    public const int AttackImpactFrame = 8;
    public const int AttackRecoveryFrame = 9;

    public const int HurtFrame = 10;
    public const int StaggerFrame = 11;

    private float _counter;
    private int _hurtTicks;
    private int _staggerTicks;
    private int _oneShotAttackTicks;
    private int _oneShotAttackDuration;

    public int CurrentFrame { get; private set; }
    public bool IsHurt => _hurtTicks > 0;
    public bool IsStaggered => _staggerTicks > 0;
    public bool IsPlayingOneShotAttack => _oneShotAttackTicks > 0;

    /// <summary>Вызывается в начале кадра NPC для обновления таймеров реакций.</summary>
    public void TickTimers()
    {
        if (_hurtTicks > 0)
            _hurtTicks--;

        if (_staggerTicks > 0)
            _staggerTicks--;

        if (_oneShotAttackTicks > 0)
            _oneShotAttackTicks--;
    }

    public void TriggerHurt(int ticks = 9)
    {
        _hurtTicks = Math.Max(_hurtTicks, ticks);
    }

    public void TriggerStagger(int ticks = 26)
    {
        _staggerTicks = Math.Max(_staggerTicks, ticks);
    }

    public void TriggerOneShotAttack(int durationTicks = 24)
    {
        _oneShotAttackDuration = Math.Max(4, durationTicks);
        _oneShotAttackTicks = _oneShotAttackDuration;
    }

    /// <summary>Свободное движение: автоматически выбирает Idle (0..2) или Move (3..5) по скорости.</summary>
    public void PlayLocomotion(Vector2 velocity, float moveThreshold = 2.6f, float dashThreshold = 8.5f, float animSpeed = 0.14f)
    {
        if (TryApplyPriorityOverrides())
            return;

        float speed = velocity.Length();
        if (speed >= dashThreshold)
        {
            // Быстрый рывок/полёт — держим 4..5
            _counter += animSpeed * 1.4f;
            CurrentFrame = 4 + ((int)_counter % 2);
            return;
        }

        if (speed >= moveThreshold)
        {
            _counter += animSpeed * 1.15f;
            CurrentFrame = MoveStart + ((int)_counter % MoveCount);
            return;
        }

        // Спокойное парение: плавный цикл 0 -> 1 -> 2 -> 1
        _counter += animSpeed;
        int step = (int)_counter % 4;
        CurrentFrame = step switch
        {
            0 => 0,
            1 => 1,
            2 => 2,
            _ => 1
        };
    }

    /// <summary>Принудительный цикл движения/рывка (кадры 3..5).</summary>
    public void PlayDash(bool fullSpeed = true, float animSpeed = 0.22f)
    {
        if (_staggerTicks > 0)
        {
            CurrentFrame = StaggerFrame;
            return;
        }

        if (fullSpeed)
        {
            CurrentFrame = 5;
            return;
        }

        _counter += animSpeed;
        CurrentFrame = MoveStart + ((int)_counter % MoveCount);
    }

    /// <summary>Фиксирует конкретный кадр атаки (6=замах, 7=удар, 8=протяжка, 9=возврат).</summary>
    public void SetAttackFrame(int frameIndex, bool allowHurtOverride = false)
    {
        if (_staggerTicks > 0)
        {
            CurrentFrame = StaggerFrame;
            return;
        }

        if (allowHurtOverride && _hurtTicks > 0)
        {
            CurrentFrame = HurtFrame;
            return;
        }

        CurrentFrame = Math.Clamp(frameIndex, AttackWindupFrame, AttackRecoveryFrame);
    }

    /// <summary>Проигрывает 4-кадровую фазу атаки (6 -> 7 -> 8 -> 9) по прогрессу 0..1.</summary>
    public void PlayAttackByProgress(float progress01)
    {
        if (_staggerTicks > 0)
        {
            CurrentFrame = StaggerFrame;
            return;
        }

        float t = Math.Clamp(progress01, 0f, 0.999f);
        CurrentFrame = AttackWindupFrame + Math.Clamp((int)(t * 4f), 0, 3);
    }

    /// <summary>Пульсирующий цикл каста (для воскрешения/баффов Priest: 6 -> 7 -> 8 -> 7).</summary>
    public void PlayCastLoop(float animSpeed = 0.14f)
    {
        if (TryApplyPriorityOverrides(allowOneShot: false))
            return;

        _counter += animSpeed;
        int step = (int)_counter % 4;
        CurrentFrame = step switch
        {
            0 => AttackWindupFrame,
            1 => AttackStrikeFrame,
            2 => AttackImpactFrame,
            _ => AttackStrikeFrame
        };
    }

    private bool TryApplyPriorityOverrides(bool allowOneShot = true)
    {
        if (_staggerTicks > 0)
        {
            CurrentFrame = StaggerFrame;
            return true;
        }

        if (allowOneShot && _oneShotAttackTicks > 0)
        {
            float progress = 1f - (_oneShotAttackTicks / (float)Math.Max(1, _oneShotAttackDuration));
            CurrentFrame = AttackWindupFrame + Math.Clamp((int)(progress * 4f), 0, 3);
            return true;
        }

        if (_hurtTicks > 0)
        {
            CurrentFrame = HurtFrame;
            return true;
        }

        return false;
    }

    /// <summary>Синхронизирует ванильный NPC.frame для совместимости с движком и бестиарием.</summary>
    public void ApplyToVanillaFrame(NPC npc, int frameHeight)
    {
        if (frameHeight <= 0)
            return;

        npc.frame.Y = Math.Clamp(CurrentFrame, 0, TotalFrames - 1) * frameHeight;
    }

    /// <summary>
    /// Точно вырезает кадр по высоте текстуры — работает без вертикального дрейфа,
    /// даже если высота листа не делится на 12 нацело (например, 1024 / 12 = 85.33).
    /// </summary>
    public static Rectangle GetSourceRect(Texture2D texture, int frameIndex)
    {
        int clamped = Math.Clamp(frameIndex, 0, TotalFrames - 1);
        float step = texture.Height / (float)TotalFrames;
        int y0 = (int)MathF.Round(clamped * step);
        int y1 = (int)MathF.Round((clamped + 1) * step);
        return new Rectangle(0, y0, texture.Width, Math.Max(1, y1 - y0));
    }
}
