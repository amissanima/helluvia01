#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed class CovenantGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private float _regenAccumulator;
    private int _sanctuaryShieldHp;
    private int _sanctuaryShieldCooldown;

    public int SanctuaryShieldHp => _sanctuaryShieldHp;

    private static bool IsBossEntity(NPC npc)
    {
        if (IsDirectBoss(npc))
            return true;

        // Учитываем сегменты многосоставных боссов-червей (Destroyer, DoG и т.д.)
        if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs)
        {
            NPC head = Main.npc[npc.realLife];
            if (head.active && IsDirectBoss(head))
                return true;
        }

        return false;
    }

    private static bool IsDirectBoss(NPC npc) =>
        npc.boss || (npc.type >= 0 && npc.type < NPCID.Sets.ShouldBeCountedAsBoss.Length && NPCID.Sets.ShouldBeCountedAsBoss[npc.type]);

    public override void ResetEffects(NPC npc)
    {
        if (_sanctuaryShieldCooldown > 0)
            _sanctuaryShieldCooldown--;
    }

    public override void AI(NPC npc)
    {
        Player? sanctuaryOwner = FindSanctuaryOwner(npc.Center);
        Player? inkOwner = InkPoolState.FindOwner(npc.Center);
        if (sanctuaryOwner == null && inkOwner == null)
        {
            _regenAccumulator = 0f;
            return;
        }

        bool isBoss = IsBossEntity(npc);

        // 1. Регенерация ХП внутри круга затмения и/или чернильной зоны
        if (Main.netMode != NetmodeID.MultiplayerClient && npc.life < npc.lifeMax)
        {
            float ratePerSec = 0f;
            if (sanctuaryOwner != null)
            {
                float regen = isBoss ? EclipseMartyrPerk.BossRegenPercentPerSec : EclipseMartyrPerk.NonBossRegenPercentPerSec;
                ratePerSec += PerkStatPipeline.ResolveDownside(sanctuaryOwner, nameof(EclipseMartyrPerk), "EnemyRegenRatio", regen);
            }
            if (inkOwner != null && !isBoss)
                ratePerSec += PerkStatPipeline.ResolveDownside(inkOwner, nameof(InkBleedCovenantPerk), "EnemyRegenRatio", InkBleedCovenantPerk.NonBossRegenPercentPerSec);

            _regenAccumulator = ratePerSec > 0f ? _regenAccumulator + npc.lifeMax * ratePerSec / 60f : 0f;
            // Batch the life sync; send once per half second per NPC while it regenerates.
            if (_regenAccumulator >= 1f && Main.GameUpdateCount % 30 == (ulong)npc.whoAmI % 30)
            {
                int heal = (int)Math.Min(npc.lifeMax - npc.life, _regenAccumulator);
                _regenAccumulator -= heal;
                npc.life += heal;
                npc.netUpdate = true;
            }
        }
        else
        {
            _regenAccumulator = 0f;
        }

        // 2. Щит 25% от макс. ХП для всех врагов, кроме боссов (КД 12 сек)
        if (sanctuaryOwner != null && !isBoss && _sanctuaryShieldHp <= 0 && _sanctuaryShieldCooldown <= 0)
        {
            float shieldRatio = PerkStatPipeline.ResolveDownside(sanctuaryOwner, nameof(EclipseMartyrPerk), "EnemyShieldRatio", EclipseMartyrPerk.SanctuaryShieldRatio);
            if (shieldRatio <= 0f)
                return;

            _sanctuaryShieldHp = Math.Max(1, (int)(npc.lifeMax * Math.Min(1f, shieldRatio)));
            _sanctuaryShieldCooldown = EclipseMartyrPerk.SanctuaryShieldCooldownTicks;

            if (!Main.dedServ)
            {
                CombatText.NewText(npc.Hitbox, new Color(235, 75, 95), $"Shield +{_sanctuaryShieldHp}", dramatic: false);
                ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, npc.Center, 6, 2.5f, 6f);
            }
        }
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (_sanctuaryShieldHp <= 0)
            return;

        modifiers.ModifyHitInfo += (ref NPC.HitInfo info) =>
        {
            if (_sanctuaryShieldHp <= 0 || info.Damage <= 0)
                return;

            int absorbed = Math.Min(_sanctuaryShieldHp, info.Damage);
            _sanctuaryShieldHp -= absorbed;
            info.Damage = Math.Max(1, info.Damage - absorbed);

            if (!Main.dedServ)
            {
                CombatText.NewText(npc.Hitbox, new Color(255, 145, 160), $"[{absorbed}]");
                if (_sanctuaryShieldHp <= 0)
                    SoundEngine.PlaySound(SoundID.Item27 with { Pitch = 0.1f, Volume = 0.55f }, npc.Center);
            }
        };
    }

    public override void ModifyHitByItem(NPC npc, Player player, Item item, ref NPC.HitModifiers modifiers)
    {
        ApplyEclipseSanctuaryToEnemyHit(npc, player, ref modifiers);
    }

    public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        if (projectile.owner >= 0 && projectile.owner < Main.maxPlayers)
        {
            Player owner = Main.player[projectile.owner];
            if (owner.active)
                ApplyEclipseSanctuaryToEnemyHit(npc, owner, ref modifiers);
        }
    }

    private static void ApplyEclipseSanctuaryToEnemyHit(NPC npc, Player player, ref NPC.HitModifiers modifiers)
    {
        if (!EclipseMartyrPerk.IsInsideSanctuary(player, npc.Center))
            return;

        modifiers.SourceDamage += EclipseMartyrPerk.SanctuaryDamageBonus;
        modifiers.CritDamage += EclipseMartyrPerk.SanctuaryCritDamageBonus;
    }

    public override void ModifyHitPlayer(NPC npc, Player target, ref Player.HurtModifiers modifiers)
    {
        // Prefer the hurt player's own sanctuary when several overlap, otherwise use the nearest owner.
        Player? sanctuaryOwner = EclipseMartyrPerk.IsInsideSanctuary(target, npc.Center) ? target : FindSanctuaryOwner(npc.Center);
        if (sanctuaryOwner != null)
        {
            modifiers.SourceDamage += PerkStatPipeline.ResolveDownside(sanctuaryOwner, nameof(EclipseMartyrPerk), "EnemyDamageBonus", EclipseMartyrPerk.SanctuaryEnemyDamageBonus);
            modifiers.ArmorPenetration += PerkStatPipeline.ResolveDownside(sanctuaryOwner, nameof(EclipseMartyrPerk), "EnemyArmorPenetration", EclipseMartyrPerk.SanctuaryEnemyArmorPen);
        }

        if (InkPoolState.FindOwner(npc.Center) is { } inkOwner)
            modifiers.SourceDamage += PerkStatPipeline.ResolveDownside(inkOwner, nameof(InkBleedCovenantPerk), "EnemyDamageBonus", InkBleedCovenantPerk.EnemyDamageBonus);
    }

    public override bool PreKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || npc.value <= 0f)
            return true;

        Player? owner = FindNearestPlayerWithMidas(npc.Center, out int stacks);
        if (owner == null)
            return true;

        float delta = TheMidasPact.ComputeCoinDropMultiplier(TheMidasPact.GetHpRatio(owner), TheMidasPact.GetRankScale(stacks)) - 1f;
        delta = delta < 0f
            ? PerkStatPipeline.ResolveDownside(owner, nameof(TheMidasPact), "CoinDropDelta", delta)
            : PerkStatPipeline.Resolve(owner, nameof(TheMidasPact), "CoinDropDelta", delta);
        // Vanilla performs the one authoritative drop, including the normal luck/coin rules.
        npc.value *= Math.Max(0f, 1f + delta);
        return true;
    }

    private static Player? FindSanctuaryOwner(Vector2 worldPos)
    {
        Player? owner = null;
        float closest = float.PositiveInfinity;
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead || !EclipseMartyrPerk.IsInsideSanctuary(player, worldPos))
                continue;

            float distance = Vector2.DistanceSquared(player.MountedCenter, worldPos);
            if (distance < closest)
            {
                closest = distance;
                owner = player;
            }
        }
        return owner;
    }

    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        // Приоритетная логика The Midas Pact:
        // при HP <= 35% спавн полностью останавливается; при 100% HP разгоняется до 9x.
        if (player.active && !player.dead && player.TryGetModPlayer(out PerkPlayer midasPp))
        {
            int midasStacks = midasPp.GetStacks(nameof(TheMidasPact));
            if (midasStacks > 0)
            {
                float hpRatio = TheMidasPact.GetHpRatio(player);
                float midasMult = TheMidasPact.ComputeEnemySpawnMultiplier(hpRatio, TheMidasPact.GetRankScale(midasStacks));

                float delta = midasMult - 1f;
                midasMult = 1f + (delta > 0f
                    ? PerkStatPipeline.ResolveDownside(player, nameof(TheMidasPact), "EnemySpawnRateDelta", delta)
                    : PerkStatPipeline.Resolve(player, nameof(TheMidasPact), "EnemySpawnRateDelta", delta));
                if (midasMult <= 0.001f)
                {
                    spawnRate = int.MaxValue;
                    maxSpawns = 0;
                    return;
                }

                spawnRate = Math.Max(1, (int)(spawnRate / midasMult));
                maxSpawns = Math.Min(250, Math.Max(1, (int)(maxSpawns * Math.Min(midasMult, 5.0f))));
                return;
            }
        }

        if (!player.TryGetModPlayer(out PerkPlayer pp) || pp.ActiveDiabolicalProfile is not { } cfg)
            return;

        if (cfg.DisableSpawnBoostDuringBoss && AnyBossAlive())
            return;

        float mult = 1f + PerkStatPipeline.ResolveDownside(player, nameof(LucifashsEndlessCarnagePerk), "EnemySpawnRateDelta", Math.Max(0f, cfg.SpawnRateMultiplier - 1f));
        spawnRate = Math.Max(1, (int)(spawnRate / mult));
        maxSpawns = Math.Min(cfg.MaxSpawnsCap, (int)(maxSpawns * mult));
    }

    private static Player? FindNearestPlayerWithMidas(Vector2 worldPos, out int stacks)
    {
        Player? best = null;
        int bestStacks = 0;
        float bestDistSq = 2400f * 2400f;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || !p.TryGetModPlayer(out PerkPlayer pp))
                continue;

            int s = pp.GetStacks(nameof(TheMidasPact));
            if (s <= 0)
                continue;

            float dSq = Vector2.DistanceSquared(p.Center, worldPos);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = p;
                bestStacks = s;
            }
        }

        stacks = bestStacks;
        return best;
    }

    private static bool AnyBossAlive()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (Main.npc[i].active && IsBossEntity(Main.npc[i]))
                return true;
        }
        return false;
    }
    public void ShatterSanctuaryShield(NPC npc, float fraction)
    {
        if (_sanctuaryShieldHp <= 0 || fraction <= 0f)
            return;

        int lost = Math.Max(1, (int)MathF.Round(_sanctuaryShieldHp * Math.Clamp(fraction, 0f, 1f)));
        _sanctuaryShieldHp = Math.Max(0, _sanctuaryShieldHp - lost);

        if (!Main.dedServ)
        {
            CombatText.NewText(npc.Hitbox, new Color(255, 195, 110), $"SHATTER -{lost}", dramatic: true);
        }
    }
}