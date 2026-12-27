#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Buffs;

/// <summary>
/// Модовый DOT-эффект «Адское горение» (Hellfire Incineration), накладываемый взрывами арбалета Pyroclast.
/// Наносит стабильный высокий периодический урон от огня и окутывает врага адскими искрами и пламенем.
/// </summary>
public sealed class HellfireIncinerationDebuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.OnFire3}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.LongerExpertDebuff[Type] = true;
    }

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
    {
        buffName = "Hellfire Incineration";
        tip = "Engulfed in volcanic hellfire, rapidly losing life.";
        rare = ItemRarityID.Orange;
    }
}

public sealed class HellfireIncinerationGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (!npc.HasBuff<HellfireIncinerationDebuff>())
            return;

        if (npc.lifeRegen > 0)
            npc.lifeRegen = 0;

        // 28 ед. урона в секунду (lifeRegen -56), заметные всплывающие тики по 7 ед.!
        npc.lifeRegen -= 56;
        if (damage < 7)
            damage = 7;
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (!npc.HasBuff<HellfireIncinerationDebuff>())
            return;

        drawColor = Color.Lerp(drawColor, new Color(255, 118, 42), 0.36f);

        if (Main.dedServ)
            return;

        Lighting.AddLight(npc.Center, new Vector3(0.95f, 0.32f, 0.08f));

        if (Main.rand.NextBool(2))
        {
            int d = Dust.NewDust(
                npc.position,
                npc.width,
                npc.height,
                Main.rand.NextBool(3) ? DustID.SolarFlare : DustID.Torch,
                Main.rand.NextFloat(-1.2f, 1.2f),
                Main.rand.NextFloat(-3.2f, -1.0f),
                Alpha: 40,
                Scale: Main.rand.NextFloat(1.25f, 2.05f)
            );
            Main.dust[d].noGravity = true;
        }

        if (Main.rand.NextBool(5))
        {
            Vector2 pos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
            ParticleSystem.Spawn(
                EffectDrawing.TartarusEmberParticle,
                pos,
                new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-3.5f, -1.2f)),
                scaleMult: Main.rand.NextFloat(0.70f, 1.25f),
                lifetimeOverride: 16
            );
        }
    }
}
