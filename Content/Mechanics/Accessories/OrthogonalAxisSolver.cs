#nullable enable
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Accessories;

public enum OrthogonalDirection : byte
{
    None = 0,
    Left = 1,
    Right = 2,
    Up = 3,
    Down = 4
}

/// <summary>
/// Детерминированный 4-направленный резолвер ввода с приоритетом последнего нажатия (Last-Pressed Axis + SOCD).
/// Гарантирует строгий инвариант: одновременно никогда не активны X и Y — диагональ математически невозможна.
/// </summary>
public struct OrthogonalAxisSolver
{
    private bool prevLeft;
    private bool prevRight;
    private bool prevUp;
    private bool prevDown;

    private ulong leftStamp;
    private ulong rightStamp;
    private ulong upStamp;
    private ulong downStamp;

    private OrthogonalDirection lastOutput;

    public void Reset()
    {
        prevLeft = prevRight = prevUp = prevDown = false;
        leftStamp = rightStamp = upStamp = downStamp = 0UL;
        lastOutput = OrthogonalDirection.None;
    }

    public OrthogonalDirection Resolve(bool left, bool right, bool up, bool down, ulong tick)
    {
        // Фиксируем тик свежего нажатия для каждой из 4 кардинальных клавиш.
        if (left && !prevLeft) leftStamp = tick;
        if (right && !prevRight) rightStamp = tick;
        if (up && !prevUp) upStamp = tick;
        if (down && !prevDown) downStamp = tick;

        prevLeft = left;
        prevRight = right;
        prevUp = up;
        prevDown = down;

        // 1. Разрешаем конфликт противоположных клавиш на оси X (SOCD: последнее нажатие побеждает).
        OrthogonalDirection horizDir = OrthogonalDirection.None;
        ulong horizStamp = 0UL;
        if (left && right)
        {
            if (rightStamp > leftStamp || (rightStamp == leftStamp && lastOutput == OrthogonalDirection.Right))
            {
                horizDir = OrthogonalDirection.Right;
                horizStamp = rightStamp;
            }
            else
            {
                horizDir = OrthogonalDirection.Left;
                horizStamp = leftStamp;
            }
        }
        else if (left)
        {
            horizDir = OrthogonalDirection.Left;
            horizStamp = leftStamp;
        }
        else if (right)
        {
            horizDir = OrthogonalDirection.Right;
            horizStamp = rightStamp;
        }

        // 2. Разрешаем конфликт противоположных клавиш на оси Y (SOCD: последнее нажатие побеждает).
        OrthogonalDirection vertDir = OrthogonalDirection.None;
        ulong vertStamp = 0UL;
        if (up && down)
        {
            if (upStamp >= downStamp)
            {
                vertDir = OrthogonalDirection.Up;
                vertStamp = upStamp;
            }
            else
            {
                vertDir = OrthogonalDirection.Down;
                vertStamp = downStamp;
            }
        }
        else if (up)
        {
            vertDir = OrthogonalDirection.Up;
            vertStamp = upStamp;
        }
        else if (down)
        {
            vertDir = OrthogonalDirection.Down;
            vertStamp = downStamp;
        }

        // 3. Строгое взаимное исключение осей X и Y (диагональ полностью заблокирована).
        OrthogonalDirection chosen;
        if (horizDir != OrthogonalDirection.None && vertDir != OrthogonalDirection.None)
        {
            if (vertStamp > horizStamp)
            {
                chosen = vertDir;
            }
            else if (horizStamp > vertStamp)
            {
                chosen = horizDir;
            }
            else
            {
                // Нажатие обеих осей в один и тот же тик:
                // если двигались горизонтально — переходим на вертикаль (удобный резкий взлёт с разбега), и наоборот.
                chosen = IsHorizontal(lastOutput) ? vertDir : horizDir;
            }
        }
        else if (horizDir != OrthogonalDirection.None)
        {
            chosen = horizDir;
        }
        else
        {
            chosen = vertDir;
        }

        lastOutput = chosen;
        return chosen;
    }

    public static bool IsHorizontal(OrthogonalDirection dir) =>
        dir is OrthogonalDirection.Left or OrthogonalDirection.Right;

    public static bool IsVertical(OrthogonalDirection dir) =>
        dir is OrthogonalDirection.Up or OrthogonalDirection.Down;

    public static bool ArePerpendicular(OrthogonalDirection a, OrthogonalDirection b) =>
        (IsHorizontal(a) && IsVertical(b)) || (IsVertical(a) && IsHorizontal(b));

    public static Vector2 ToVelocity(OrthogonalDirection dir, float horizontalSpeed, float verticalSpeed) =>
        dir switch
        {
            OrthogonalDirection.Left => new Vector2(-horizontalSpeed, 0f),
            OrthogonalDirection.Right => new Vector2(horizontalSpeed, 0f),
            OrthogonalDirection.Up => new Vector2(0f, -verticalSpeed),
            OrthogonalDirection.Down => new Vector2(0f, verticalSpeed),
            _ => Vector2.Zero
        };

    public static float ToRotation(OrthogonalDirection dir) =>
        dir switch
        {
            OrthogonalDirection.Right => 0f,
            OrthogonalDirection.Down => MathHelper.PiOver2,
            OrthogonalDirection.Left => MathHelper.Pi,
            OrthogonalDirection.Up => -MathHelper.PiOver2,
            _ => 0f
        };
}
