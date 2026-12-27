#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Хардкорная математическая система лука Mournstar («Теорема Умирающей Звезды»):
/// - На каждой цели генерируется Целевое Число T (11..60) и вычисляется точный минимум ходов K_min(T)
///   через операции ЛКМ (+1) и ПКМ-клик (×2; из 0 ставит 2);
/// - Сами стрелы слабые (30%), ошибка или перегрузка N > T сбрасывает Серию Доказательств (Q.E.D. Streak);
/// - Идеальное Доказательство (N == T за K <= K_min ходов) наносит колоссальный урон (сильнейший лук Pre-ML!),
///   100% КРИТ, 50% пробития брони, все эффекты делимости T и растит серию Q.E.D. до ×5 (+175% урона)!
/// </summary>
public sealed class MournstarGravityGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    public int CurrentN { get; private set; }
    public int TargetT { get; private set; }
    public int StepsUsed { get; private set; }
    public int OptimalSteps { get; private set; }
    public int EquationRemainingTicks { get; private set; }
    public int OwnerWhoAmI { get; private set; } = -1;

    private int _evenSunderTicks;
    private float _evenSunderRatio = 0.20f;

    // Двойной отложенный импульс Простых чисел (+55% урона, 70% пробития брони!)
    private int _primePulse1Ticks;
    private int _primePulse2Ticks;
    private int _primePulseDamage;
    private int _primePulseOwner = -1;

    public bool HasActiveEquation => TargetT > 0 && EquationRemainingTicks > 0;
    public bool IsSolvedPerfectly => HasActiveEquation && CurrentN == TargetT && StepsUsed <= OptimalSteps;
    public bool IsSolvedAny => HasActiveEquation && CurrentN == TargetT;

    public static bool IsPrime(int n)
    {
        if (n < 2) return false;
        if (n == 2 || n == 3) return true;
        if (n % 2 == 0 || n % 3 == 0) return false;
        for (int i = 5; i * i <= n; i += 6)
            if (n % i == 0 || n % (i + 2) == 0)
                return false;
        return true;
    }

    /// <summary>
    /// Точный BFS-минимум ходов от 0 до target с операциями (+1) и (×2, где 0 -> 2 за 1 ход).
    /// </summary>
    public static int ComputeExactMinSteps(int target)
    {
        if (target <= 0) return 0;
        int limit = Math.Min(target, 128);
        Span<int> dist = stackalloc int[limit + 1];
        dist.Fill(-1);
        Span<int> queue = stackalloc int[limit + 2];
        int head = 0, tail = 0;

        dist[0] = 0;
        queue[tail++] = 0;

        while (head < tail)
        {
            int cur = queue[head++];
            int d = dist[cur];
            if (cur == limit)
                return d;

            int add1 = cur + 1;
            if (add1 <= limit && dist[add1] < 0)
            {
                dist[add1] = d + 1;
                queue[tail++] = add1;
            }

            int mul2 = cur == 0 ? 2 : cur * 2;
            if (mul2 <= limit && dist[mul2] < 0)
            {
                dist[mul2] = d + 1;
                queue[tail++] = mul2;
            }
        }
        return 8;
    }

    private static int RollTargetNumber(MournstarProfile cfg)
    {
        int lo = Math.Clamp(cfg.TargetMin, 7, 40);
        int hi = Math.Clamp(cfg.TargetMax, lo + 5, 64);
        return Main.rand.Next(lo, hi + 1);
    }

    public void ApplyOperation(NPC npc, int ownerWhoAmI, bool isMultiplyByTwo, int fullWeaponDamage, MournstarProfile cfg)
    {
        if (!HasActiveEquation || OwnerWhoAmI != ownerWhoAmI)
        {
            OwnerWhoAmI = ownerWhoAmI;
            TargetT = RollTargetNumber(cfg);
            OptimalSteps = ComputeExactMinSteps(TargetT);
            CurrentN = 0;
            StepsUsed = 0;
        }

        EquationRemainingTicks = cfg.EquationDurationTicks;
        StepsUsed++;
        int next = isMultiplyByTwo
            ? (CurrentN <= 0 ? 2 : CurrentN * 2)
            : (CurrentN + 1);

        if (next > TargetT)
        {
            // ПЕРЕГРУЗКА (N > T): жалкий разряд на 30%, сброс уравнения и ОБНУЛЕНИЕ Q.E.D. Streak!
            int failedT = TargetT;
            ResetEquation();

            Player owner = Main.player[ownerWhoAmI];
            if (ownerWhoAmI == Main.myPlayer && owner.active)
            {
                owner.GetModPlayer<MournstarPrimePlayer>().ResetStreak();
                int weakDmg = Math.Max(1, (int)MathF.Round(fullWeaponDamage * cfg.WrongOrOverloadDamageRatio));
                int hitDir = npc.Center.X >= owner.Center.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, weakDmg, 1.5f, hitDir, crit: false, ModContent.GetInstance<OccultDamageClass>());
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.55f, Volume = 0.72f }, npc.Center);
                EffectDrawing.SpawnMournstarOverloadPop(npc.Center);
                if (ownerWhoAmI == Main.myPlayer)
                    CombatText.NewText(npc.Hitbox, new Color(255, 78, 86), $"OVERFLOW ({next} > {failedT}) — STREAK LOST!", dramatic: false);
            }
            return;
        }

        CurrentN = next;

        // Звонкий сигнал, когда игрок точно собрал целевое число T!
        if (CurrentN == TargetT && !Main.dedServ)
        {
            bool optimal = StepsUsed <= OptimalSteps;
            SoundEngine.PlaySound(SoundID.Item35 with { Pitch = optimal ? 0.55f : 0.15f, Volume = 0.85f }, npc.Center);
            if (ownerWhoAmI == Main.myPlayer && optimal)
                CombatText.NewText(npc.Hitbox, new Color(255, 238, 142), $"Q.E.D. READY ({TargetT})!", dramatic: false);
        }
    }

    public void ResetEquation()
    {
        CurrentN = 0;
        TargetT = 0;
        StepsUsed = 0;
        OptimalSteps = 0;
        EquationRemainingTicks = 0;
    }

    public void ApplyEvenDefenseSunder(int ticks, float ratio)
    {
        _evenSunderTicks = Math.Max(_evenSunderTicks, ticks);
        _evenSunderRatio = Math.Clamp(ratio, 0.05f, 0.45f);
    }

    public void SchedulePrimeDoublePulse(int ownerWhoAmI, int totalPulseDamage)
    {
        _primePulseOwner = ownerWhoAmI;
        _primePulseDamage = Math.Max(1, totalPulseDamage / 2); // 2 чётких импульса по половине (+55% в сумме!)
        _primePulse1Ticks = 14;
        _primePulse2Ticks = 28;
    }

    public override void ResetEffects(NPC npc)
    {
        if (EquationRemainingTicks > 0)
        {
            EquationRemainingTicks--;
            if (EquationRemainingTicks == 0)
            {
                ResetEquation();
                OwnerWhoAmI = -1;
            }
        }

        if (_evenSunderTicks > 0)
            _evenSunderTicks--;
    }

    public override void PostAI(NPC npc)
    {
        if (_primePulse1Ticks > 0)
        {
            _primePulse1Ticks--;
            if (_primePulse1Ticks == 0)
                FirePrimePulse(npc);
        }
        if (_primePulse2Ticks > 0)
        {
            _primePulse2Ticks--;
            if (_primePulse2Ticks == 0)
                FirePrimePulse(npc);
        }
    }

    private void FirePrimePulse(NPC npc)
    {
        if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
            return;

        if (_primePulseOwner == Main.myPlayer && _primePulseOwner >= 0 && _primePulseOwner < Main.maxPlayers)
        {
            Player pl = Main.player[_primePulseOwner];
            if (pl.active)
            {
                // Игнорирует 70% брони!
                int armorBonus = (int)MathF.Round(npc.defense * 0.35f);
                int dmg = Math.Max(1, _primePulseDamage + armorBonus);
                int hitDir = npc.Center.X >= pl.Center.X ? 1 : -1;
                pl.ApplyDamageToNPC(npc, dmg, 4.5f, hitDir, crit: true, ModContent.GetInstance<OccultDamageClass>());
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.48f, Volume = 0.85f }, npc.Center);
            EffectDrawing.SpawnMournstarPrimeEchoPop(npc.Center);
        }
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (_evenSunderTicks > 0)
            modifiers.Defense *= 1f - _evenSunderRatio; // -20% защиты цели!
    }

    public static bool HasAnyEquationForPlayer(int ownerWhoAmI)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.life <= 0) continue;
            if (npc.TryGetGlobalNPC(out MournstarGravityGlobalNPC mg) && mg.HasActiveEquation && mg.OwnerWhoAmI == ownerWhoAmI)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Детонирует все активные уравнения игрока:
    /// - N == T и K <= K_min: Q.E.D. PERFECT PROOF -> колоссальный урон, 100% КРИТ, 50% пробитие, делимость и +1 Streak!
    /// - N == T и K == K_min + 1: Sloppy Proof (-40% урона, без роста серии);
    /// - N != T или K >= K_min + 2: Жалкий разряд 30% и сброс серии в 0!
    /// </summary>
    public static int DetonateAllEquationsForPlayer(Player player, Item item, int fullWeaponDamage, float knockback, MournstarProfile cfg)
    {
        int detonatedCount = 0;
        bool anyPerfectProof = false;
        bool triggeredPrimeSpeed = false;
        Vector2 lastEpicenter = player.MountedCenter;

        MournstarPrimePlayer mpp = player.GetModPlayer<MournstarPrimePlayer>();
        int echoType = ModContent.ProjectileType<MournstarDyingStarSpike>();
        int itemType = item.type;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.TryGetGlobalNPC(out MournstarGravityGlobalNPC mg) || !mg.HasActiveEquation || mg.OwnerWhoAmI != player.whoAmI)
                continue;

            int n = mg.CurrentN;
            int targetT = mg.TargetT;
            int steps = mg.StepsUsed;
            int minSteps = mg.OptimalSteps;
            mg.ResetEquation();
            detonatedCount++;
            lastEpicenter = npc.Center;

            int extraSteps = steps - minSteps;

            // СЛУЧАЙ 1: ОШИБКА (N != T или >= +2 лишних ходов) -> бесполезный срыв 30% и сброс серии!
            if (n != targetT || extraSteps >= 2)
            {
                mpp.ResetStreak();
                int weakDmg = Math.Max(1, (int)MathF.Round(fullWeaponDamage * cfg.WrongOrOverloadDamageRatio));
                int hitDir = npc.Center.X >= player.Center.X ? 1 : -1;
                player.ApplyDamageToNPC(npc, weakDmg, 1.5f, hitDir, crit: false, ModContent.GetInstance<OccultDamageClass>());

                if (!Main.dedServ)
                {
                    EffectDrawing.SpawnMournstarOverloadPop(npc.Center);
                    if (player.whoAmI == Main.myPlayer)
                    {
                        string reason = n != targetT ? $"WRONG ({n} ≠ {targetT})" : $"INEFFICIENT ({steps}/{minSteps})";
                        CombatText.NewText(npc.Hitbox, new Color(255, 84, 92), $"{reason} — STREAK 0", dramatic: false);
                    }
                }
                continue;
            }

            // СЛУЧАЙ 2: Q.E.D. PROOF!
            bool isPerfect = extraSteps <= 0;
            if (isPerfect)
            {
                anyPerfectProof = true;
                mpp.IncrementStreak(cfg.MaxProofStreak);
            }

            int streakNow = mpp.ProofStreak;
            float streakMult = 1f + Math.Max(0, streakNow - 1) * cfg.StreakBonusPerStack; // до +175% на x5!
            float sloppyFactor = isPerfect ? 1.0f : (1f - cfg.ExtraStepPenalty);          // -40% за +1 лишний ход!

            bool isEven = (targetT % 2) == 0;
            bool div3 = (targetT % 3) == 0;
            bool div5 = (targetT % 5) == 0;
            bool isPrime = IsPrime(targetT);
            if (isPrime) triggeredPrimeSpeed = true;

            float proofMult = (cfg.ProofBaseMultiplier + targetT * cfg.ProofBonusPerTargetValue) * streakMult * sloppyFactor;
            if (div5) proofMult *= 1f + cfg.Div5DamageBonus; // +40% урона!

            float armorPen = isPrime ? cfg.PrimeArmorPenRatio : cfg.ProofArmorPenRatio; // 70% или 50% пробития брони!
            int coreDmg = Math.Max(1, (int)MathF.Round(fullWeaponDamage * proofMult));

            if (isEven)
            {
                // Чётное T: широкий 360px AoE-взрыв + -20% брони на 5с + стяжка!
                float rSq = cfg.EvenBlastRadiusPx * cfg.EvenBlastRadiusPx;
                for (int j = 0; j < Main.maxNPCs; j++)
                {
                    NPC victim = Main.npc[j];
                    if (!victim.active || victim.friendly || victim.dontTakeDamage || victim.life <= 0)
                        continue;
                    Vector2 closest = Vector2.Clamp(npc.Center, victim.Hitbox.TopLeft(), victim.Hitbox.BottomRight());
                    if (Vector2.DistanceSquared(npc.Center, closest) > rSq)
                        continue;

                    if (victim.TryGetGlobalNPC(out MournstarGravityGlobalNPC vmg))
                        vmg.ApplyEvenDefenseSunder(cfg.EvenDebuffTicks, cfg.EvenDefenseReduction);

                    if (!victim.boss && victim.knockBackResist > 0f && victim.whoAmI != npc.whoAmI)
                    {
                        Vector2 pull = (npc.Center - victim.Center).SafeNormalize(Vector2.Zero) * 8.5f * victim.knockBackResist;
                        victim.velocity = Vector2.Lerp(victim.velocity, pull, 0.58f);
                    }

                    int penAdd = (int)MathF.Round(victim.defense * armorPen * 0.5f);
                    int hitDir = victim.Center.X >= npc.Center.X ? 1 : -1;
                    player.ApplyDamageToNPC(victim, coreDmg + penAdd, knockback * 1.55f, hitDir, crit: isPerfect, ModContent.GetInstance<OccultDamageClass>());
                }
            }
            else
            {
                int penAdd = (int)MathF.Round(npc.defense * armorPen * 0.5f);
                int hitDir = npc.Center.X >= player.Center.X ? 1 : -1;
                player.ApplyDamageToNPC(npc, coreDmg + penAdd, knockback * 1.65f, hitDir, crit: isPerfect, ModContent.GetInstance<OccultDamageClass>());
            }

            // Делится на 3 -> 6 самонаводящихся копий пустоты (Triune Echo)!
            if (div3)
            {
                int echoDmg = Math.Max(1, (int)MathF.Round(fullWeaponDamage * cfg.EchoSpearDamageRatio * streakMult * sloppyFactor));
                for (int k = 0; k < 6; k++)
                {
                    float a = (MathHelper.TwoPi * k / 6f) + Main.rand.NextFloat(-0.20f, 0.20f);
                    Projectile.NewProjectile(
                        player.GetSource_ItemUse(item),
                        npc.Center,
                        a.ToRotationVector2() * Main.rand.NextFloat(16f, 22f),
                        echoType,
                        echoDmg,
                        knockback * 0.70f,
                        player.whoAmI,
                        ai0: 2f,
                        ai1: 0f,
                        ai2: itemType
                    );
                }
            }

            // Простое число T -> двойной отложенный импульс (+55% урона, 70% пробития брони)!
            if (isPrime)
                mg.SchedulePrimeDoublePulse(player.whoAmI, Math.Max(1, (int)MathF.Round(coreDmg * cfg.PrimeDelayedEchoRatio)));

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnMournstarArithmeticDetonation(npc.Center, targetT, isEven, div3, div5, isPrime, isPerfect, isEven ? cfg.EvenBlastRadiusPx : 250f);
                if (player.whoAmI == Main.myPlayer)
                {
                    string lbl = isPerfect ? $"Q.E.D. ({targetT}) ×{streakNow}!" : $"SOLVED ({targetT}) -40%";
                    Color col = isPerfect ? new Color(255, 236, 142) : new Color(216, 168, 255);
                    CombatText.NewText(npc.Hitbox, col, lbl, dramatic: isPerfect);
                }
            }
        }

        if (detonatedCount > 0)
        {
            if (triggeredPrimeSpeed)
                mpp.GrantPrimeSpeedBuff(cfg.PrimeSpeedBuffTicks);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = anyPerfectProof ? -0.35f : -0.15f, Volume = 1.0f }, lastEpicenter);
                if (anyPerfectProof)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 0.92f }, lastEpicenter);
                    float sScale = 0.98f;
                    WeaponScreenEffectSystem.TriggerImpactFrame(player, lastEpicenter, ticks: 3, withDesaturate: false, item: item, weaponBaseScale: sScale);
                    WeaponScreenEffectSystem.TriggerFisheye(player, lastEpicenter, -0.40f, 0.88f, 0.14f, item, sScale);
                    WeaponScreenEffectSystem.TriggerPixelSort(player, lastEpicenter, 0.72f, 0f, 0.10f, 0.25f, 0.16f, item, sScale);
                    WeaponScreenEffectSystem.AddCameraPunch(player, lastEpicenter, Vector2.Zero, 11.4f, 12f, 10, 1700f, "MournQED", item, sScale);
                }
            }
        }

        return detonatedCount;
    }
}

public sealed class MournstarPrimePlayer : ModPlayer
{
    private int _primeSpeedTicks;
    private int _rmbTapCooldown;
    private int _proofStreak;

    public bool HasPrimeSpeedBuff => _primeSpeedTicks > 0;
    public bool CanFireRmbTapNow => _rmbTapCooldown <= 0;
    public int ProofStreak => _proofStreak;

    public void StartRmbTapCooldown(int ticks) => _rmbTapCooldown = Math.Max(_rmbTapCooldown, ticks);
    public void GrantPrimeSpeedBuff(int ticks) => _primeSpeedTicks = Math.Max(_primeSpeedTicks, ticks);
    public void IncrementStreak(int maxStreak) => _proofStreak = Math.Min(Math.Max(1, maxStreak), _proofStreak + 1);
    public void ResetStreak() => _proofStreak = 0;

    public override void ResetEffects()
    {
        if (_primeSpeedTicks > 0) _primeSpeedTicks--;
        if (_rmbTapCooldown > 0) _rmbTapCooldown--;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (_primeSpeedTicks <= 0) return;
        MournstarProfile cfg = BowWeaponProfile.For(ModContent.ItemType<Mournstar>())?.Mournstar ?? new MournstarProfile();
        Player.moveSpeed += cfg.PrimeSpeedBuffBonus;
        Player.maxRunSpeed *= 1f + cfg.PrimeSpeedBuffBonus;
        Player.runAcceleration *= 1f + cfg.PrimeSpeedBuffBonus;
    }

    public override void UpdateDead() { _primeSpeedTicks = 0; _rmbTapCooldown = 0; _proofStreak = 0; }
    public override void OnEnterWorld() { _primeSpeedTicks = 0; _rmbTapCooldown = 0; _proofStreak = 0; }
}
