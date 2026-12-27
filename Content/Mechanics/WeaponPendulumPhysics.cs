#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Переиспользуемая физика Verlet-цепи для подвесных элементов на оружиях (фонарь-филактерия, кадило, цепи, талисманы).
/// Живо реагирует на бег, прыжки, вращение оружия и резкие рывки, с анти-выстрел страховкой при блинках/телепортах!
/// </summary>
public sealed class WeaponPendulumChain
{
    private readonly Vector2[] _pos;
    private readonly Vector2[] _prev;
    private readonly float _segmentLength;
    private readonly float _gravity;
    private readonly float _damping;
    private bool _initialized;

    public int NodeCount => _pos.Length;
    public Vector2 AnchorWorld => _pos[0];
    public Vector2 TipWorld => _pos[^1];

    public WeaponPendulumChain(int nodeCount = 4, float segmentLengthPx = 8.5f, float gravity = 0.68f, float damping = 0.90f)
    {
        int n = Math.Clamp(nodeCount, 2, 12);
        _pos = new Vector2[n];
        _prev = new Vector2[n];
        _segmentLength = MathF.Max(2f, segmentLengthPx);
        _gravity = gravity;
        _damping = Math.Clamp(damping, 0.70f, 0.985f);
    }

    public void Reset(Vector2 anchorWorld)
    {
        for (int i = 0; i < _pos.Length; i++)
        {
            Vector2 pt = anchorWorld + new Vector2(0f, i * _segmentLength);
            _pos[i] = pt;
            _prev[i] = pt;
        }
        _initialized = true;
    }

    public void Update(Vector2 anchorWorld, Vector2 extraImpulse = default)
    {
        if (!_initialized)
        {
            Reset(anchorWorld);
            return;
        }

        Vector2 anchorDelta = anchorWorld - _pos[0];
        float jumpDist = anchorDelta.Length();

        // Анти-телепорт страховка: при резком блинке/рывку мягко переносим всю цепь с остаточным инерционным импульсом!
        if (jumpDist > 165f)
        {
            Vector2 carry = anchorDelta * 0.92f;
            for (int i = 0; i < _pos.Length; i++)
            {
                _pos[i] += carry;
                _prev[i] += carry * 0.88f;
            }
        }

        _pos[0] = anchorWorld;
        _prev[0] = anchorWorld;

        // 1. Интеграция Верле с гравитацией, сопротивлением воздуха и импульсом от замаха
        for (int i = 1; i < _pos.Length; i++)
        {
            Vector2 vel = (_pos[i] - _prev[i]) * _damping;
            // Ограничиваем предельную скорость звена, чтобы цепь не взрывалась на сверхбыстрых 360°-крутках
            float spdSq = vel.LengthSquared();
            if (spdSq > 26f * 26f)
                vel = Vector2.Normalize(vel) * 26f;

            _prev[i] = _pos[i];
            float weight = i / (float)(_pos.Length - 1);
            _pos[i] += vel + new Vector2(0f, _gravity) + extraImpulse * (0.35f + 0.65f * weight);
        }

        // 2. Релаксация связей длины (4 прохода для упругой, но естественной цепи)
        for (int iter = 0; iter < 4; iter++)
        {
            _pos[0] = anchorWorld;
            for (int i = 1; i < _pos.Length; i++)
            {
                Vector2 diff = _pos[i] - _pos[i - 1];
                float dist = diff.Length();
                if (dist < 0.001f)
                    diff = Vector2.UnitY * _segmentLength;
                else
                    diff *= _segmentLength / dist;

                if (i == 1)
                {
                    _pos[1] = _pos[0] + diff;
                }
                else
                {
                    Vector2 corr = (_pos[i] - _pos[i - 1]) - diff;
                    _pos[i - 1] += corr * 0.35f;
                    _pos[i] -= corr * 0.65f;
                }
            }
        }
    }

    /// <summary>
    /// Вычисляет точную мировую позицию точки крепления (например, кольца под обухом косы)
    /// с учётом поворота оружия, FlipVertically, масштаба и 2.5D-плоскости (scaleY)!
    /// </summary>
    public static Vector2 ComputeWorldAnchorOnWeapon(
        Vector2 weaponPivotWorld,
        Vector2 localAnchorFromGripPx,
        float bladeAngleInPlane,
        float tipAngle,
        bool flipVertically,
        float weaponScale,
        float planeRotation = 0f,
        float scaleY = 1.0f)
    {
        float drawRot = bladeAngleInPlane + (flipVertically ? tipAngle : -tipAngle);
        Vector2 local = new(localAnchorFromGripPx.X, flipVertically ? -localAnchorFromGripPx.Y : localAnchorFromGripPx.Y);
        local *= weaponScale;
        Vector2 rotated = local.RotatedBy(drawRot);

        if (scaleY < 0.995f)
        {
            Vector2 inPlane = rotated.RotatedBy(-planeRotation);
            inPlane.Y *= Math.Clamp(scaleY, 0.22f, 1.0f);
            rotated = inPlane.RotatedBy(planeRotation);
        }

        return weaponPivotWorld + rotated;
    }

    public void Draw(
        SpriteBatch sb,
        Texture2D ornamentTex,
        Texture2D? ornamentGlowTex,
        Vector2 ornamentTopPivot,
        float ornamentScale,
        Color lightColor,
        Color glowPrimaryColor,
        float glowPrimaryIntensity,
        Color glowCoreColor,
        float glowCoreIntensity,
        Color chainDarkColor,
        Color chainAccentColor,
        float chainThicknessPx = 3.8f)
    {
        if (Main.dedServ || !_initialized)
            return;

        // 1. Рисуем металлические звенья цепи от кольца косы до верхнего кольца фонаря
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        for (int i = 0; i < _pos.Length - 1; i++)
        {
            Vector2 a = _pos[i];
            Vector2 b = _pos[i + 1];
            Vector2 d = b - a;
            float len = d.Length();
            if (len < 0.5f)
                continue;

            float rot = d.ToRotation();
            Vector2 aScreen = a - Main.screenPosition;
            sb.Draw(ribbon, aScreen, null, EffectDrawing.Surface(chainDarkColor, 0.95f), rot, ribOrig, new Vector2((len + 1.5f) / ribbon.Width, (chainThicknessPx + 2.0f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, aScreen, null, EffectDrawing.Surface(chainAccentColor, 0.85f), rot, ribOrig, new Vector2((len + 0.5f) / ribbon.Width, chainThicknessPx / ribbon.Height), SpriteEffects.None, 0f);
        }

        // 2. Сам физический фонарь-филактерия: поворачивается естественно по вектору последнего звена!
        Vector2 tailDir = (_pos[^1] - _pos[^2]).SafeNormalize(Vector2.UnitY);
        float ornamentRot = tailDir.ToRotation() - MathHelper.PiOver2;
        Vector2 tipScreen = _pos[^1] - Main.screenPosition;

        sb.Draw(ornamentTex, tipScreen, null, lightColor, ornamentRot, ornamentTopPivot, ornamentScale, SpriteEffects.None, 0f);
        if (ornamentGlowTex != null)
        {
            if (glowPrimaryIntensity > 0.01f)
                sb.Draw(ornamentGlowTex, tipScreen, null, EffectDrawing.Emission(glowPrimaryColor, glowPrimaryIntensity), ornamentRot, ornamentTopPivot, ornamentScale, SpriteEffects.None, 0f);
            if (glowCoreIntensity > 0.01f)
                sb.Draw(ornamentGlowTex, tipScreen, null, EffectDrawing.Emission(glowCoreColor, glowCoreIntensity), ornamentRot, ornamentTopPivot, ornamentScale, SpriteEffects.None, 0f);
        }
    }
}
