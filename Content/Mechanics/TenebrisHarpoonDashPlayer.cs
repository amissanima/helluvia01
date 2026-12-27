#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет супер-резким ease-in рывком игрока ПРЯМО В ЗОНУ НАЖАТИЯ ПКМ (на 50% быстрее прежнего:
/// сначала медленное сжатие-разгон, затем мгновенный взрывной прострел в точку с букетом MinaBoss!),
/// после чего игрок выпускает тёмный гарпун строго по траектории телеграфа!
/// </summary>
public sealed class TenebrisHarpoonDashPlayer : ModPlayer
{
    private bool _isDashing;
    private int _age;
    private int _duration = 6;
    private float _easeInPower = 2.75f;
    private Vector2 _dashStartCenter;
    private Vector2 _targetAnchorWorld;

    private bool _pendingHarpoonShot;
    private float _harpoonFireAngle;
    private int _harpoonDamage;
    private float _harpoonKnockback;
    private float _harpoonSpeed;
    private int _sourceItemType;
    private int _harpoonProjType;
    private float _fxScale = 1f;
    private float _weaponScreenScale = 1f;

    public bool IsDashing => _isDashing;

    public void TriggerMinaDashToAnchorAndFire(
        Vector2 targetAnchorWorld,
        float harpoonFireAngle,
        float maxDashDistancePx,
        float avgDashSpeedPxPerTick,
        float easeInPower,
        int harpoonDamage,
        float harpoonKnockback,
        float harpoonSpeed,
        int sourceItemType,
        float weaponScreenScale,
        int? harpoonProjectileType = null,
        float fxScale = 1f)
    {
        if (Player.dead || !Player.active)
            return;

        Vector2 startCenter = Player.Center;
        Vector2 toAnchor = targetAnchorWorld - startCenter;
        float dist = toAnchor.Length();

        if (dist > maxDashDistancePx)
        {
            toAnchor = toAnchor * (maxDashDistancePx / dist);
            targetAnchorWorld = startCenter + toAnchor;
            dist = maxDashDistancePx;
        }

        _pendingHarpoonShot = true;
        _harpoonFireAngle = harpoonFireAngle;
        _harpoonDamage = harpoonDamage;
        _harpoonKnockback = harpoonKnockback;
        _harpoonSpeed = harpoonSpeed;
        _sourceItemType = sourceItemType;
        _harpoonProjType = harpoonProjectileType ?? ModContent.ProjectileType<TenebrisDarkHarpoon>();
        _fxScale = Math.Clamp(fxScale, 0.35f, 1.25f);
        _weaponScreenScale = weaponScreenScale;
        _dashStartCenter = startCenter;
        _targetAnchorWorld = targetAnchorWorld;
        _easeInPower = Math.Clamp(easeInPower, 1.5f, 4.2f);

        Player.RemoveAllGrapplingHooks();
        Player.mount?.Dismount(Player);
        Player.fallStart = (int)(Player.position.Y / 16f);

        if (dist < 32f)
        {
            _isDashing = false;
            EmitTakeoffEffects(startCenter, harpoonFireAngle, weaponScreenScale);
            FireLockedHarpoonNow();
            return;
        }

        Vector2 dir = toAnchor / dist;
        float dashAngle = dir.ToRotation();
        float speed = Math.Clamp(avgDashSpeedPxPerTick, 22f, 130f);
        // Для TenebrisHarpoon — 96px/тик (5..11 тиков); для Duskfang (200px) — 32px/тик (слегка медленнее, 6..12 тиков)!
        int duration = Math.Clamp((int)MathF.Ceiling(dist / speed), 5, 14);

        _isDashing = true;
        _age = 0;
        _duration = duration;

        Player.direction = dir.X >= 0f ? 1 : -1;
        Player.velocity = Vector2.Zero;
        Player.SetImmuneTimeForAllTypes(Math.Max(14, duration + 6));

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnTenebrisLockedTelegraph(targetAnchorWorld, harpoonFireAngle, duration + 4);
            EmitTakeoffEffects(startCenter, dashAngle, weaponScreenScale);
        }
    }

    private void EmitTakeoffEffects(Vector2 originWorld, float dashAngle, float weaponScreenScale)
    {
        if (Main.dedServ)
            return;

        if (_fxScale >= 0.75f)
        {
            EffectDrawing.SpawnTenebrisMinaDashBouquet(originWorld, dashAngle);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.25f, Volume = 1.0f }, originWorld);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.05f, Volume = 0.92f }, originWorld);
        }
        else
        {
            EffectDrawing.SpawnDuskfangDashBurst(originWorld, dashAngle);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.15f, Volume = 0.72f }, originWorld);
        }

        float backAngle = dashAngle + MathHelper.Pi;
        EffectDrawing.SpawnParallaxNeedleWave(
            originWorld,
            count: Math.Max(10, (int)MathF.Round(38 * _fxScale)),
            minSpeed: 18f,
            maxSpeed: 58f,
            glowColor: new Color(24, 132, 255),
            coreColor: new Color(235, 248, 255),
            drag: 0.92f,
            minLife: 12,
            maxLife: 24,
            lengthScale: 1.85f,
            coneAngle: backAngle,
            coneSpread: 1.10f
        );
        EffectDrawing.SpawnParallaxNeedleWave(
            originWorld,
            count: 18,
            minSpeed: 24f,
            maxSpeed: 68f,
            glowColor: new Color(6, 12, 34),
            coreColor: new Color(115, 224, 255),
            drag: 0.93f,
            minLife: 9,
            maxLife: 18,
            lengthScale: 2.05f,
            coneAngle: backAngle,
            coneSpread: 0.48f
        );

        ParticleSystem.SpawnBurst(EffectDrawing.TenebrisVoidWispParticle, originWorld, 16, 4f, 15f, 1.15f, 1.95f);

        if (Player.whoAmI == Main.myPlayer)
        {
            if (_fxScale >= 0.75f)
                WeaponScreenEffectSystem.TriggerImpactFrame(Player, originWorld, ticks: 2, withDesaturate: false, item: Player.HeldItem, weaponBaseScale: weaponScreenScale);
            WeaponScreenEffectSystem.TriggerFisheye(Player, originWorld, strength: -0.42f * _fxScale, radius: 0.85f * _fxScale, decay: 0.16f, item: Player.HeldItem, weaponBaseScale: weaponScreenScale);
            WeaponScreenEffectSystem.TriggerPixelSort(Player, originWorld, strength: 0.70f * _fxScale, angle: dashAngle, threshold: 0.12f, streakLength: 0.24f * _fxScale, decay: 0.18f, item: Player.HeldItem, weaponBaseScale: weaponScreenScale);
            WeaponScreenEffectSystem.AddCameraPunch(Player, originWorld, dashAngle.ToRotationVector2(), strength: 10.5f * _fxScale, vibrationCycles: 11f, frames: 9, distanceFalloff: 1400f, uniqueId: "TenebrisMinaDash", item: Player.HeldItem, weaponBaseScale: weaponScreenScale);
        }
    }

    private void FireLockedHarpoonNow()
    {
        if (!_pendingHarpoonShot)
            return;
        _pendingHarpoonShot = false;

        Vector2 fireDir = _harpoonFireAngle.ToRotationVector2();
        Player.direction = fireDir.X >= 0f ? 1 : -1;
        Player.velocity = -fireDir * 6.5f;
        if (Player.velocity.Y > 1.5f)
            Player.velocity.Y = -1.5f;
        Player.fallStart = (int)(Player.position.Y / 16f);

        Vector2 fireOrigin = CustomBowWeapon.GetPlayerVisualAnchor(Player);

        if (Player.whoAmI == Main.myPlayer)
        {
            Projectile.NewProjectile(
                Player.GetSource_ItemUse(Player.HeldItem),
                fireOrigin + fireDir * 24f,
                fireDir * _harpoonSpeed,
                _harpoonProjType > 0 ? _harpoonProjType : ModContent.ProjectileType<TenebrisDarkHarpoon>(),
                _harpoonDamage,
                _harpoonKnockback,
                Player.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: _sourceItemType
            );
        }

        if (!Main.dedServ)
        {
            if (_fxScale >= 0.75f)
            {
                EffectDrawing.SpawnTenebrisMinaDashBouquet(fireOrigin, _harpoonFireAngle);
                SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = 0.22f, Volume = 0.85f }, fireOrigin);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.15f, Volume = 0.95f }, fireOrigin);
            }
            else
            {
                EffectDrawing.SpawnDuskfangDashBurst(fireOrigin, _harpoonFireAngle);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.18f, Volume = 0.75f }, fireOrigin);
            }

            EffectDrawing.SpawnParallaxNeedleWave(
                fireOrigin,
                count: 32,
                minSpeed: 16f,
                maxSpeed: 56f,
                glowColor: new Color(24, 132, 255),
                coreColor: Color.White,
                drag: 0.91f,
                minLife: 10,
                maxLife: 22,
                lengthScale: 1.78f,
                coneAngle: _harpoonFireAngle + MathHelper.Pi,
                coneSpread: 0.95f
            );

            if (Player.whoAmI == Main.myPlayer)
            {
                if (_fxScale >= 0.75f)
                    WeaponScreenEffectSystem.RequestSoftScreenFlash(Player, new Color(86, 186, 255), 0.20f, 1, 10, fireOrigin, Player.HeldItem, _weaponScreenScale);
                WeaponScreenEffectSystem.TriggerPixelSort(Player, fireOrigin, 0.80f * _fxScale, _harpoonFireAngle, 0.10f, 0.25f * _fxScale, 0.17f, Player.HeldItem, _weaponScreenScale);
                WeaponScreenEffectSystem.AddCameraPunch(Player, fireOrigin, -fireDir, 10.5f * _fxScale, 11f, 9, 1400f, "TenebrisHarpoonRelease", Player.HeldItem, _weaponScreenScale);
            }
        }
    }

    public override void UpdateDead()
    {
        _isDashing = false;
        _pendingHarpoonShot = false;
    }

    public override void OnEnterWorld()
    {
        _isDashing = false;
        _pendingHarpoonShot = false;
    }

    public override void PreUpdateMovement()
    {
        if (!_isDashing)
            return;

        _age++;
        float t = Math.Clamp(_age / (float)_duration, 0f, 1f);
        // Выраженный EASE-IN: первые 1-2 тика плавное натяжение, затем сверхбыстрый рывок в точку ПКМ!
        float eased = MathF.Pow(t, _easeInPower);
        Vector2 desiredCenter = Vector2.Lerp(_dashStartCenter, _targetAnchorWorld, eased);
        Vector2 step = desiredCenter - Player.Center;

        Player.gravity = 0f;
        Player.maxFallSpeed = 120f;
        Player.noFallDmg = true;
        Player.fallStart = (int)(Player.position.Y / 16f);

        // Дробим крупный финальный шаг на подшаги по 28px, чтобы на сверхскорости не проскакивать сквозь стены!
        float stepLen = step.Length();
        if (stepLen > 0.25f)
        {
            int subSteps = Math.Clamp((int)MathF.Ceiling(stepLen / 28f), 1, 12);
            Vector2 sub = step / subSteps;
            bool blocked = false;
            for (int s = 0; s < subSteps; s++)
            {
                Vector2 allowed = Collision.TileCollision(Player.position, sub, Player.width, Player.height);
                Player.position += allowed;
                if (allowed.LengthSquared() < sub.LengthSquared() * 0.20f)
                {
                    blocked = true;
                    break;
                }
            }

            if (blocked)
            {
                _isDashing = false;
                Player.velocity = Vector2.Zero;
                FireLockedHarpoonNow();
                return;
            }
        }

        Player.velocity = Vector2.Zero;

        if (_age >= _duration)
        {
            _isDashing = false;
            FireLockedHarpoonNow();
        }
    }
}
