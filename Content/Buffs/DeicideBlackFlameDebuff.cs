#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Buffs;

/// <summary>
/// Дебафф «Чёрное Пламя» (Deicide Black Flame, 5 сек), накладываемый взрывающимися 360°-стрелами Deicide.
/// Наносит высокий периодический DOT-урон, напрямую скейлящийся от RangedDamage владельца!
/// </summary>
public sealed class DeicideBlackFlameDebuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.ShadowFlame}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.LongerExpertDebuff[Type] = true;
    }

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
    {
        buffName = "Deicide Black Flame";
        tip = "Consumed by abyssal crimson-black fire, rapidly losing life.";
        rare = ItemRarityID.Purple;
    }
}

public sealed class DeicideBlackFlameGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private float _rangedDamageScale = 1f;

    /// <summary>
    /// Накладывает Чёрное Пламя на 5 сек (300 тиков) и сохраняет максимальный множитель RangedDamage владельца.
    /// </summary>
    public static void ApplyBlackFlame(NPC npc, Player? owner, int durationTicks = 300)
    {
        if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
            return;

        npc.AddBuff(ModContent.BuffType<DeicideBlackFlameDebuff>(), Math.Max(60, durationTicks));

        if (npc.TryGetGlobalNPC(out DeicideBlackFlameGlobalNPC g))
        {
            float rangedMult = 1f;
            if (owner != null && owner.active)
                rangedMult = Math.Clamp(owner.GetTotalDamage(DamageClass.Ranged).ApplyTo(1f), 1.0f, 12.0f);

            g._rangedDamageScale = MathF.Max(g._rangedDamageScale, rangedMult);
        }
    }

    public override void ResetEffects(NPC npc)
    {
        if (!npc.HasBuff<DeicideBlackFlameDebuff>())
            _rangedDamageScale = 1f;
    }

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (!npc.HasBuff<DeicideBlackFlameDebuff>())
            return;

        if (npc.lifeRegen > 0)
            npc.lifeRegen = 0;

        // Высокий Post-Moon Lord DOT: база 260 урона/сек (lifeRegen -520) × множитель RangedDamage игрока!
        float dps = 260f * Math.Clamp(_rangedDamageScale, 1.0f, 12.0f);
        int lifeRegenLoss = Math.Max(520, (int)MathF.Round(dps * 2f));
        npc.lifeRegen -= lifeRegenLoss;

        int tickPopup = Math.Max(45, (int)MathF.Round(dps * 0.25f));
        if (damage < tickPopup)
            damage = tickPopup;
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (!npc.HasBuff<DeicideBlackFlameDebuff>())
            return;

        drawColor = Color.Lerp(drawColor, new Color(72, 8, 22), 0.50f);

        if (Main.dedServ)
            return;

        Lighting.AddLight(npc.Center, new Vector3(0.95f, 0.08f, 0.14f));

        if (Main.rand.NextBool(2))
        {
            int d = Dust.NewDust(
                npc.position,
                npc.width,
                npc.height,
                Main.rand.NextBool(3) ? DustID.CrimsonTorch : DustID.Wraith,
                Main.rand.NextFloat(-1.4f, 1.4f),
                Main.rand.NextFloat(-4.0f, -1.2f),
                Alpha: 45,
                Scale: Main.rand.NextFloat(1.35f, 2.25f)
            );
            Main.dust[d].noGravity = true;
            Main.dust[d].color = Main.rand.NextBool(2) ? new Color(18, 2, 8) : new Color(226, 12, 24);
        }

        if (Main.rand.NextBool(4))
        {
            Vector2 pos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.UmbralDarkWispParticle : EffectDrawing.DeicidePlasmaSparkParticle,
                pos,
                new Vector2(Main.rand.NextFloat(-1.5f, 1.5f), Main.rand.NextFloat(-4.2f, -1.5f)),
                scaleMult: Main.rand.NextFloat(0.75f, 1.45f),
                lifetimeOverride: 16
            );
        }
    }
}
