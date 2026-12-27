#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace helluvia01.Content.DamageClasses;

/// <summary>
/// Класс урона подкласса Кинжалов (DaggerDamageClass):
/// - Наследует 100% всех бонусов DamageClass.Melee (урон, скорость, крит, пробивание, аксессуары);
/// - +20% пробивания брони;
/// - +50% урона при ударе в спину (Backstab);
/// - +25% критического урона.
/// </summary>
public sealed class DaggerDamageClass : DamageClass
{
    public const float ArmorPenetrationRatio = 0.20f;
    public const float BackstabDamageBonus = 0.50f;
    public const float CritDamageBonus = 0.25f;

    public override LocalizedText DisplayName =>
        Language.GetOrRegister("Mods.helluvia01.DamageClasses.DaggerDamageClass.DisplayName", () => "dagger damage");

    public override StatInheritanceData GetModifierInheritance(DamageClass damageClass)
    {
        if (damageClass == this || damageClass == DamageClass.Melee || damageClass == DamageClass.Generic)
            return StatInheritanceData.Full;

        return StatInheritanceData.None;
    }

    public override bool GetEffectInheritance(DamageClass damageClass) =>
        damageClass == DamageClass.Melee;

    public override bool UseStandardCritCalcs => true;
}

/// <summary>
/// Глобальный обработчик врождённых свойств DaggerDamageClass (+20% пробивания брони, +25% крит-урона, +50% бэкстаб в спину).
/// </summary>
public sealed class DaggerDamageGlobalNPC : GlobalNPC
{
    private ulong _lastBackstabVfxTick;

    public override bool InstancePerEntity => true;

    public static bool IsBackstabAttack(NPC target, Vector2 attackerWorldPos, Vector2? attackVelocity = null)
    {
        // Определяем направление взгляда врага (у неподвижных/боссов берём direction/spriteDirection, у бегущих — velocity.X)
        int enemyFacing = target.direction;
        if (MathF.Abs(target.velocity.X) > 0.65f)
            enemyFacing = target.velocity.X > 0f ? 1 : -1;
        else if (enemyFacing == 0)
            enemyFacing = target.spriteDirection != 0 ? target.spriteDirection : 1;

        // Если атакующий находится ПОЗАДИ врага (со стороны спины относительно enemyFacing)
        float dx = attackerWorldPos.X - target.Center.X;
        if (MathF.Abs(dx) > 6f)
        {
            int attackerSide = dx > 0f ? 1 : -1;
            if (attackerSide == -enemyFacing)
                return true;
        }

        // Дополнительная проверка для метательных кинжалов: если нож влетел в спину попутно движению врага
        if (attackVelocity is { } vel && MathF.Abs(vel.X) > 1.5f)
        {
            int moveDir = vel.X > 0f ? 1 : -1;
            if (moveDir == enemyFacing && MathF.Abs(dx) < target.width * 0.75f)
                return true;
        }

        return false;
    }

    private void ApplyDaggerClassModifiers(NPC npc, Vector2 attackerPos, Vector2? attackVel, ref NPC.HitModifiers modifiers)
    {
        // +20% пробивания брони
        modifiers.ScalingArmorPenetration += DaggerDamageClass.ArmorPenetrationRatio;

        // +25% критического урона
        modifiers.CritDamage += DaggerDamageClass.CritDamageBonus;

        // +50% урона в спину (Backstab)
        if (IsBackstabAttack(npc, attackerPos, attackVel))
        {
            modifiers.SourceDamage *= 1f + DaggerDamageClass.BackstabDamageBonus;

            if (!Main.dedServ && Main.GameUpdateCount - _lastBackstabVfxTick >= 18)
            {
                _lastBackstabVfxTick = Main.GameUpdateCount;
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.65f, Volume = 0.42f }, npc.Center);
                EffectDrawing.SpawnParallaxNeedleWave(
                    npc.Center, 8, 7f, 22f, new Color(255, 228, 128), Color.White, 0.89f, 6, 12, 0.90f
                );
            }
        }
    }

    public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        if (!projectile.DamageType.CountsAsClass<DaggerDamageClass>())
            return;

        Player owner = projectile.owner >= 0 && projectile.owner < Main.maxPlayers ? Main.player[projectile.owner] : null!;
        Vector2 origin = owner != null && owner.active && projectile.velocity.LengthSquared() < 2f
            ? owner.MountedCenter
            : projectile.Center;

        ApplyDaggerClassModifiers(npc, origin, projectile.velocity, ref modifiers);
    }

    public override void ModifyHitByItem(NPC npc, Player player, Item item, ref NPC.HitModifiers modifiers)
    {
        if (!item.DamageType.CountsAsClass<DaggerDamageClass>())
            return;

        ApplyDaggerClassModifiers(npc, player.MountedCenter, null, ref modifiers);
    }
}
