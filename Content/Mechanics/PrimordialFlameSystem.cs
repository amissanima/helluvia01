#nullable enable
using System;
using helluvia01.Content.Buffs;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Per-player модификаторы Primordial Flame (для будущих аксессуаров, сетов и перков — точно как у TOXYN!).
/// </summary>
public sealed class PrimordialFlamePlayer : ModPlayer
{
    public float DamageMultiplier = 1f;
    public int BonusMaxStacks;
    public float DurationMultiplier = 1f;
    public int BonusDefenseShred;

    public override void ResetEffects()
    {
        DamageMultiplier = 1f;
        BonusMaxStacks = 0;
        DurationMultiplier = 1f;
        BonusDefenseShred = 0;
    }

    public override void UpdateDead() => ResetEffects();
}

/// <summary>
/// Единая точка наложения и расчёта сквозного дебаффа Primordial Flame:
/// - Накапливается до 20+ стаков;
/// - Мощно скейлится по всем этапам игры (Pre-HM -> Early HM -> Mechs -> Plantera -> Golem -> Moon Lord -> Post-ML Calamity/Infernum);
/// - Срезает защиту цели (-6..-28+) и вызывает первородную вспышку каждые 10 стаков!
/// </summary>
public static class PrimordialFlameSystem
{
    public const int BaseMaxStacks = 20;

    private static bool TryCalamityDowned(string bossKey)
    {
        try
        {
            if (ModLoader.TryGetMod("CalamityMod", out Mod cal)
                && cal.Call("GetBossDowned", bossKey) is bool downed)
                return downed;
        }
        catch
        {
            // Игнорируем, если версия Calamity не поддерживает строковый ключ
        }
        return false;
    }

    /// <summary>
    /// Возвращает глобальный множитель прогрессии мира для Primordial Flame (от 1.0x в Pre-HM до 18.0x в Endgame).
    /// </summary>
    public static float EvaluateWorldProgressionMultiplier()
    {
        if (TryCalamityDowned("supremewitchcalamitas") || TryCalamityDowned("exomechs"))
            return 18.0f;
        if (TryCalamityDowned("yharon"))
            return 12.5f;
        if (TryCalamityDowned("devourerofgods"))
            return 8.8f;
        if (TryCalamityDowned("providence"))
            return 5.8f;
        if (NPC.downedMoonlord)
            return 4.2f;
        if (NPC.downedGolemBoss)
            return 3.0f;
        if (NPC.downedPlantBoss)
            return 2.35f;
        if (NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3)
            return 1.85f;
        if (NPC.downedMechBossAny)
            return 1.48f;
        if (Main.hardMode)
            return 1.18f;
        return 0.72f;
    }

    public static int EvaluateDefenseShred(int stacks, int bonusShred = 0)
    {
        if (stacks <= 0)
            return 0;

        float prog = EvaluateWorldProgressionMultiplier();
        int baseShred = prog switch
        {
            >= 8.0f => 18,
            >= 4.0f => 14,
            >= 2.0f => 10,
            >= 1.1f => 7,
            _ => 4
        };
        return baseShred + (stacks / 2) + bonusShred;
    }

    public static void ApplyPrimordialFlame(
        NPC target,
        Player owner,
        int stacks = 1,
        int durationTicks = 6 * 60,
        float weaponPotency = 1.0f,
        DamageClass? sourceClass = null)
    {
        if (!target.active || target.friendly || target.dontTakeDamage || target.life <= 0)
            return;

        NPC root = target.realLife >= 0 && target.realLife < Main.maxNPCs && Main.npc[target.realLife].active
            ? Main.npc[target.realLife]
            : target;

        if (!root.TryGetGlobalNPC(out PrimordialFlameGlobalNPC pf))
            return;

        var pp = owner.GetModPlayer<PrimordialFlamePlayer>();
        int maxStacks = BaseMaxStacks + Math.Max(0, pp.BonusMaxStacks);
        int finalDur = Math.Max(60, (int)MathF.Round(durationTicks * pp.DurationMultiplier));

        DamageClass cls = sourceClass ?? ModContent.GetInstance<OccultDamageClass>();
        float classMult = Math.Clamp(owner.GetTotalDamage(cls).ApplyTo(100f) / 100f, 0.75f, 8.0f);
        float effectivePower = Math.Clamp(weaponPotency, 0.4f, 4.0f) * classMult * pp.DamageMultiplier;

        int oldStacks = pf.Stacks;
        pf.ApplyFrom(owner.whoAmI, stacks, maxStacks, finalDur, effectivePower, pp.BonusDefenseShred);
        root.AddBuff(ModContent.BuffType<PrimordialFlameDebuff>(), finalDur);

        // Первородная детонация при пересечении 10 и 20 стаков!
        bool crossed10 = oldStacks < 10 && pf.Stacks >= 10;
        bool crossed20 = oldStacks < maxStacks && pf.Stacks >= maxStacks;
        if (crossed10 || crossed20)
            TriggerPrimordialFlareBurst(root, owner, pf.Stacks, effectivePower, isFullCap: crossed20);
    }

    private static void TriggerPrimordialFlareBurst(NPC target, Player owner, int stacks, float power, bool isFullCap)
    {
        float prog = EvaluateWorldProgressionMultiplier();
        int burstDmg = Math.Max(12, (int)MathF.Round((isFullCap ? 190f : 110f) * prog * power));

        if (owner.whoAmI == Main.myPlayer && owner.active)
        {
            float rSq = (isFullCap ? 210f : 150f) * (isFullCap ? 210f : 150f);
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0)
                    continue;
                if (!n.CanBeChasedBy() && n.type != NPCID.TargetDummy)
                    continue;

                Vector2 closest = Vector2.Clamp(target.Center, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(target.Center, closest) > rSq)
                    continue;

                int dir = n.Center.X >= target.Center.X ? 1 : -1;
                owner.ApplyDamageToNPC(n, burstDmg, 2.5f, dir, crit: isFullCap, ModContent.GetInstance<OccultDamageClass>());
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = isFullCap ? -0.25f : 0.05f, Volume = 0.80f }, target.Center);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, isFullCap ? 22 : 14, 10f, 36f, new Color(255, 118, 24), new Color(255, 240, 192), 0.89f, 8, 17, isFullCap ? 1.38f : 1.12f);
            ParticleSystem.SpawnBurst(EffectDrawing.PrimordialAshFlameParticle, target.Center, isFullCap ? 18 : 12, 4f, 14f, 0.80f, 1.55f);
            ParticleSystem.SpawnBurst(EffectDrawing.PrimordialEmberSparkParticle, target.Center, isFullCap ? 14 : 9, 4.5f, 16f, 0.70f, 1.40f);
        }
    }
}

public sealed class PrimordialFlameGlobalNPC : GlobalNPC
{
    private static readonly Color FlameVoid = new(14, 3, 6);
    private static readonly Color FlameBurgundy = new(198, 24, 36);
    private static readonly Color FlameOrange = new(255, 134, 28);
    private static readonly Color FlameCore = new(255, 242, 198);

    public override bool InstancePerEntity => true;

    public int Stacks { get; private set; }
    public int RemainingTicks { get; private set; }
    public int OwnerWhoAmI { get; private set; } = -1;
    public float EffectivePower { get; private set; } = 1f;
    public int BonusDefenseShred { get; private set; }

    private int _dotTickCounter;

    public void ApplyFrom(int ownerWhoAmI, int addStacks, int maxStacks, int durationTicks, float effectivePower, int bonusShred)
    {
        OwnerWhoAmI = ownerWhoAmI;
        Stacks = Math.Clamp(Stacks + Math.Max(1, addStacks), 1, Math.Max(1, maxStacks));
        RemainingTicks = Math.Max(RemainingTicks, durationTicks);
        EffectivePower = MathF.Max(EffectivePower * 0.92f, effectivePower);
        BonusDefenseShred = Math.Max(BonusDefenseShred, bonusShred);
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (Stacks <= 0 || RemainingTicks <= 0)
            return;

        int shred = PrimordialFlameSystem.EvaluateDefenseShred(Stacks, BonusDefenseShred);
        modifiers.Defense.Flat -= shred;
    }

    public override void PostAI(NPC npc)
    {
        if (Stacks <= 0 || RemainingTicks <= 0)
        {
            Stacks = 0;
            RemainingTicks = 0;
            return;
        }

        RemainingTicks--;
        if (RemainingTicks <= 0)
        {
            Stacks = 0;
            EffectivePower = 1f;
            BonusDefenseShred = 0;
            return;
        }

        // Тик первородного урона каждые 15 тиков (4 раза в секунду) с мощным скейлингом по миру!
        _dotTickCounter++;
        if (_dotTickCounter >= 15)
        {
            _dotTickCounter = 0;
            float prog = PrimordialFlameSystem.EvaluateWorldProgressionMultiplier();
            // Формула DPS: на 10 стаках в Early HM (prog 1.18) ~ 145 DPS; на 20 стаках ~ 280 DPS;
            // к Moon Lord (4.2x) ~ 950+ DPS; к Yharon/Endgame ~ 2800-4200+ DPS!
            float stackFactor = MathF.Pow(Stacks, 0.92f);
            float dps = (12.5f * stackFactor + 18f) * prog * EffectivePower;
            int tickDmg = Math.Max(4, (int)MathF.Round(dps * 0.25f));

            if (OwnerWhoAmI >= 0 && OwnerWhoAmI < Main.maxPlayers)
            {
                Player owner = Main.player[OwnerWhoAmI];
                if (owner.active && OwnerWhoAmI == Main.myPlayer)
                {
                    // Пробивающий DoT-урон, игнорирующий мелкое снижение от брони
                    NPC.HitInfo hit = new()
                    {
                        Damage = tickDmg,
                        Knockback = 0f,
                        HitDirection = 0,
                        Crit = false,
                        DamageType = ModContent.GetInstance<OccultDamageClass>()
                    };
                    npc.StrikeNPC(hit, fromNet: false, noPlayerInteraction: false);
                    if (Main.netMode != NetmodeID.SinglePlayer)
                        NetMessage.SendStrikeNPC(npc, hit);
                }
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(npc.Center, new Vector3(1.05f, 0.34f, 0.10f) * Math.Clamp(0.45f + Stacks * 0.04f, 0.45f, 1.25f));
            int rate = Stacks >= 12 ? 3 : 5;
            if (Main.GameUpdateCount % rate == 0)
            {
                Vector2 pos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.PrimordialAshFlameParticle : EffectDrawing.PrimordialEmberSparkParticle,
                    pos,
                    new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-3.8f, -1.2f)),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.25f),
                    lifetimeOverride: 16
                );
            }
        }
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (Stacks > 0 && RemainingTicks > 0)
            drawColor = Color.Lerp(drawColor, new Color(255, 118, 52), Math.Clamp(0.18f + Stacks * 0.015f, 0.18f, 0.42f));
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || Stacks <= 0 || RemainingTicks <= 0 || OwnerWhoAmI != Main.myPlayer)
            return;

        string label = $"PF×{Stacks}";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 textSize = font.MeasureString(label);
        Vector2 origin = textSize * 0.5f;
        Vector2 badgePos = npc.Top - screenPos + new Vector2(0f, -24f);
        float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
        Color textCol = Stacks >= 15 ? Color.Lerp(FlameOrange, FlameCore, pulse) : Color.Lerp(FlameBurgundy, FlameOrange, 0.55f + 0.45f * pulse);
        float scale = Stacks >= 15 ? 0.88f : 0.76f;

        Color outline = new(14, 2, 4, 235);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(-1.5f, 0f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(1.5f, 0f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(0f, -1.5f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(0f, 1.5f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos, textCol, 0f, origin, scale, SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Переиспользуемый слой IMeleeSwingLayer для наложения Primordial Flame любыми будущими оружиями через MeleeWeaponProfile!
/// </summary>
public sealed record ApplyPrimordialFlameOnHitLayer(
    int Stacks = 1,
    int DurationTicks = 6 * 60,
    float Potency = 1.0f,
    int FinisherBonusStacks = 1
) : IMeleeSwingLayer
{
    public void OnHit(in MeleeSwingContext ctx, NPC target, NPC.HitInfo hit, int damageDone)
    {
        int totalStacks = Stacks + (ctx.IsFinisher ? FinisherBonusStacks : 0);
        PrimordialFlameSystem.ApplyPrimordialFlame(
            target,
            ctx.Owner,
            stacks: totalStacks,
            durationTicks: DurationTicks,
            weaponPotency: Potency,
            sourceClass: ctx.Projectile.DamageType
        );
    }
}
