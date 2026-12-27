#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Единый data-driven профиль для всех оружий подкласса Кинжалов (CustomDaggerWeapon).
/// </summary>
public sealed record DaggerProfile(
    int MaxActiveDaggers = 2,                 // Парные кинжалы: можно бросить 2 даггера на ПКМ!
    int ThrowCadenceTicks = 10,               // Мини-пауза между 1-м и 2-м броском ПКМ
    float LmbReachPx = 132f,
    float LmbLongThrustReachPx = 208f,        // Частый колющий дальний выпад ЛКМ!
    float LmbHitWidthPx = 48f,
    int LmbDiagonalTicks = 8,
    int LmbForwardTicks = 8,
    float LmbDiagonalTiltRad = 0.76f,
    float DaggerVisualScale = 0.245f,         // -20% от 0.306f

    float ThrowSpeed = 25f,
    float ThrowGravity = 0.18f,
    float RedirectSpeed = 28f,
    int MaxTileStickTicks = 15 * 60,
    int MaxNpcStickTicks = 12 * 60,

    int LodgedTickInterval = 15,
    float LodgedTickDamageMultiplier = 1.05f,
    float LodgedMoveSpeedBonus = 0.30f,       // +30% скорости бега пока кинжал во враге
    int LodgedLifeRegenPerSec = 2,            // +2 HP/сек пока кинжал во враге
    float PentagramRadiusPx = 44f,

    float ShadowFlightSpeed = 48f,
    float GrazeShadowFlightSpeed = 66f,
    float GrazeRadiusPx = 42f,
    float ExecutionArcDegrees = 120f,
    float ExecutionStandoffPx = 150f,
    float ExecutionDamageMultiplier = 4.65f,
    float ExecutionSlashLengthPx = 225f,
    int ExecutionCooldownTicks = 8 * 60,      // 8 сек КД при обычной казни
    int GrazeCooldownTicks = 4 * 60,          // 4 сек КД (-50%) при идеальном Graze-уклонении
    int GrazePostStrikeInvulnTicks = 12,

    Color? DarkColor = null,
    Color? PrimaryColor = null,
    Color? CoreColor = null
)
{
    public Color ResolvedDark => DarkColor ?? new Color(18, 4, 10);
    public Color ResolvedPrimary => PrimaryColor ?? new Color(235, 22, 54);
    public Color ResolvedCore => CoreColor ?? Color.White;
    public float ExecutionArcRadians => MathHelper.ToRadians(ExecutionArcDegrees);
}

public sealed class DaggerPlayer : ModPlayer
{
    private int _lodgedBuffGraceTicks;
    private float _lodgedMoveSpeedBonus;
    private int _lodgedLifeRegenPerSec;

    private int _shadowInvulnTicks;
    private int _shadowVisualTicks;
    private int _recentGrazeTicks;
    private int _throwCadenceTimer;
    private int _recentAttackSuppressTicks;
    private Vector2 _lastGrazeProjWorld;

    public bool HasLodgedNpcBuff => _lodgedBuffGraceTicks > 0;
    public bool IsShadowInvulnerable => _shadowInvulnTicks > 0;
    public bool IsShadowFormVisual => _shadowVisualTicks > 0;
    public bool CanThrowAnotherNow => _throwCadenceTimer <= 0;
    public bool IsRecentlyAttacking => _recentAttackSuppressTicks > 0;

    public void NotifyActiveAttack(int suppressTicks = 14) => _recentAttackSuppressTicks = Math.Max(_recentAttackSuppressTicks, suppressTicks);

    public void StartThrowCadence(int ticks) => _throwCadenceTimer = Math.Max(_throwCadenceTimer, ticks);

    public void ReportLodgedNpcBuff(float moveSpeedBonus, int lifeRegenPerSec)
    {
        _lodgedBuffGraceTicks = 3;
        _lodgedMoveSpeedBonus = MathF.Max(_lodgedMoveSpeedBonus, moveSpeedBonus);
        _lodgedLifeRegenPerSec = Math.Max(_lodgedLifeRegenPerSec, lifeRegenPerSec);
    }

    public void SetShadowForm(bool active, bool invulnerable, int holdTicks = 3)
    {
        if (active)
            _shadowVisualTicks = Math.Max(_shadowVisualTicks, holdTicks);
        else
            _shadowVisualTicks = 0;

        if (invulnerable)
            _shadowInvulnTicks = Math.Max(_shadowInvulnTicks, holdTicks);
        else
            ClearShadowInvulnerabilityImmediate();
    }

    public void GrantPostStrikeGrazeInvuln(int ticks)
    {
        _shadowInvulnTicks = Math.Max(_shadowInvulnTicks, ticks);
        _shadowVisualTicks = Math.Max(_shadowVisualTicks, Math.Min(ticks, 8));
    }

    public void ClearShadowInvulnerabilityImmediate()
    {
        _shadowInvulnTicks = 0;
        Player.immune = false;
        Player.immuneTime = 0;
    }

    public override void ResetEffects()
    {
        if (_lodgedBuffGraceTicks > 0)
        {
            _lodgedBuffGraceTicks--;
            if (_lodgedBuffGraceTicks == 0)
            {
                _lodgedMoveSpeedBonus = 0f;
                _lodgedLifeRegenPerSec = 0;
            }
        }

        if (_shadowInvulnTicks > 0)
            _shadowInvulnTicks--;

        if (_shadowVisualTicks > 0)
            _shadowVisualTicks--;

        if (_recentGrazeTicks > 0)
            _recentGrazeTicks--;

        if (_throwCadenceTimer > 0)
            _throwCadenceTimer--;

        if (_recentAttackSuppressTicks > 0)
            _recentAttackSuppressTicks--;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (_lodgedBuffGraceTicks > 0 && _lodgedMoveSpeedBonus > 0f)
        {
            Player.moveSpeed += _lodgedMoveSpeedBonus;
            Player.maxRunSpeed *= 1f + _lodgedMoveSpeedBonus;
            Player.runAcceleration *= 1f + _lodgedMoveSpeedBonus * 0.75f;
        }
    }

    public override void UpdateLifeRegen()
    {
        if (_lodgedBuffGraceTicks > 0 && _lodgedLifeRegenPerSec > 0)
            Player.lifeRegen += _lodgedLifeRegenPerSec * 2;
    }

    public override void PostUpdate()
    {
        if (_shadowInvulnTicks > 0)
        {
            Player.immune = true;
            Player.immuneTime = Math.Max(Player.immuneTime, 2);
            Player.immuneNoBlink = true;
        }

        if (Player.HeldItem.ModItem is CustomDaggerWeapon dagger && IsHostileProjectileWithin(dagger.Dagger.GrazeRadiusPx, out Vector2 projPos))
        {
            _recentGrazeTicks = 5;
            _lastGrazeProjWorld = projPos;
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot) => _shadowInvulnTicks > 0 ? false : base.CanBeHitByNPC(npc, ref cooldownSlot);
    public override bool CanBeHitByProjectile(Projectile proj) => _shadowInvulnTicks > 0 ? false : base.CanBeHitByProjectile(proj);
    public override bool FreeDodge(Player.HurtInfo info) => _shadowInvulnTicks > 0 ? true : base.FreeDodge(info);

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (_shadowVisualTicks <= 0)
            return;

        r *= 0.14f;
        g *= 0.04f;
        b *= 0.08f;
        a *= 0.42f;
    }

    public bool CheckGrazeNow(float radiusPx, out Vector2 grazedPos)
    {
        if (IsHostileProjectileWithin(radiusPx, out grazedPos))
            return true;

        if (_recentGrazeTicks > 0)
        {
            grazedPos = _lastGrazeProjWorld;
            return true;
        }

        grazedPos = Player.Center;
        return false;
    }

    private bool IsHostileProjectileWithin(float marginPx, out Vector2 projWorld)
    {
        Rectangle expanded = Player.Hitbox;
        int pad = Math.Max(6, (int)MathF.Ceiling(marginPx));
        expanded.Inflate(pad, pad);

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.hostile || p.damage <= 0)
                continue;

            if (expanded.Intersects(p.Hitbox))
            {
                projWorld = p.Center;
                return true;
            }
        }

        projWorld = Player.Center;
        return false;
    }

    public int CountActiveThrownDaggers(int sourceItemType)
    {
        int projType = ModContent.ProjectileType<DaggerThrownProjectile>();
        int count = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == projType
                && p.ModProjectile is DaggerThrownProjectile dt
                && dt.SourceItemType == sourceItemType)
            {
                count++;
            }
        }
        return count;
    }

    public int CountLodgedOnSameNpc(int sourceItemType, int npcWhoAmI)
    {
        int projType = ModContent.ProjectileType<DaggerThrownProjectile>();
        int count = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == projType
                && p.ModProjectile is DaggerThrownProjectile dt
                && dt.SourceItemType == sourceItemType
                && dt.IsLodgedInNpc
                && dt.LodgedNpcIndex == npcWhoAmI)
            {
                count++;
            }
        }
        return count;
    }

    public List<(Projectile Proj, DaggerThrownProjectile Mod)> CollectLodgedNpcDaggers(int sourceItemType)
    {
        var list = new List<(Projectile, DaggerThrownProjectile)>(2);
        int projType = ModContent.ProjectileType<DaggerThrownProjectile>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == projType
                && p.ModProjectile is DaggerThrownProjectile dt
                && dt.SourceItemType == sourceItemType
                && dt.IsLodgedInNpc)
            {
                list.Add((p, dt));
            }
        }
        return list;
    }

    public static bool IsWithinPlayerScreen(Player player, Vector2 worldPos, float extraMarginPx = 32f)
    {
        if (player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            float left = Main.screenPosition.X - extraMarginPx;
            float top = Main.screenPosition.Y - extraMarginPx;
            float right = Main.screenPosition.X + Main.screenWidth + extraMarginPx;
            float bottom = Main.screenPosition.Y + Main.screenHeight + extraMarginPx;
            return worldPos.X >= left && worldPos.X <= right && worldPos.Y >= top && worldPos.Y <= bottom;
        }

        return MathF.Abs(worldPos.X - player.Center.X) <= 980f
            && MathF.Abs(worldPos.Y - player.Center.Y) <= 580f;
    }

    public override void UpdateDead()
    {
        _lodgedBuffGraceTicks = 0;
        _lodgedMoveSpeedBonus = 0f;
        _lodgedLifeRegenPerSec = 0;
        _shadowInvulnTicks = 0;
        _shadowVisualTicks = 0;
        _recentGrazeTicks = 0;
        _throwCadenceTimer = 0;
        _recentAttackSuppressTicks = 0;
    }

    public override void OnEnterWorld() => UpdateDead();
}
