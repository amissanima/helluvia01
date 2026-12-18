using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.TinkerWands.Data;

namespace helluvia01.Content.Mechanics.TinkerWands.Engine
{
    public sealed class SpellCastContext
    {
        public int CastDelayTicks;
        public int RechargeTicks;
        public float SpreadDegrees;

        public int DamageFlatBonus;
        public float DamageMultiplier = 1f;
        public float SpeedMultiplier = 1f;
        public int LifetimeBonusTicks;

        public bool IsNolla;
        public bool IsAccelerating;
        public bool IsHeavyVisual;
        public bool IsHoming;
        public bool IsPiercing;
        public bool HasOrbitLarpa;
        public bool ForceZeroCastDelay;

        public bool PendingAddTrigger;
        public bool FreeModifiersUntilProjectile;

        public bool IsPingPong;
        public bool IsSpiralArc;
        public bool IsPhasing;
        public bool IsBoomerang;
        public bool HasChaosLarpa;
        public bool IsExplosive;
        public bool FriendlyFire;
        public bool IsMatterEater;
        public int CritChanceBonus;
        public bool AppliesWet;
        public int CritOnWetBonus;
        public int DamageFieldStacks;
        public float BloodSacrificePercent;
        public int PendingDivideMultiplier = 1;
        public int VisualOverloadTier;
        public bool IsBloodToPower;

        public static SpellCastContext CreateRoot(WandStats stats) => new()
        {
            CastDelayTicks = stats.BaseCastDelayTicks,
            RechargeTicks = stats.BaseRechargeTicks,
            SpreadDegrees = stats.BaseSpreadDegrees
        };

        public static SpellCastContext CreateTriggerChild() => new()
        {
            CastDelayTicks = 0,
            RechargeTicks = 0,
            SpreadDegrees = 3f
        };
    }

    public sealed record CompiledShot
    {
        public SpellId SpellId { get; init; }
        public int Damage { get; init; }
        public float Speed { get; init; }
        public int LifetimeTicks { get; init; }
        public float SpreadDegrees { get; init; }
        public int BurstCount { get; init; } = 1;
        public bool IsNolla { get; init; }
        public bool IsAccelerating { get; init; }
        public bool IsHeavyVisual { get; init; }
        public bool IsHoming { get; init; }
        public bool IsPiercing { get; init; }
        public bool HasOrbitLarpa { get; init; }
        public bool IsLarpaCopy { get; init; }
        public bool SpawnAtCursor { get; init; }
        public bool ScalesDamageWithSpeed { get; init; }
        public bool IsPingPong { get; init; }
        public bool IsSpiralArc { get; init; }
        public bool IsPhasing { get; init; }
        public bool IsBoomerang { get; init; }
        public bool HasChaosLarpa { get; init; }
        public bool IsExplosive { get; init; }
        public bool FriendlyFire { get; init; }
        public bool IsMatterEater { get; init; }
        public int CritChanceBonus { get; init; }
        public bool AppliesWet { get; init; }
        public int CritOnWetBonus { get; init; }
        public int DamageFieldStacks { get; init; }
        public int VisualOverloadTier { get; init; }
        public bool IsBloodToPower { get; init; }
        public List<CompiledShot> TriggerPayload { get; init; } = new();
    }

    public sealed class CastResult
    {
        public List<CompiledShot> Shots { get; init; } = new();
        public int AppliedCooldownTicks { get; init; }
        public bool Reloaded { get; init; }
        public bool Wrapped { get; init; }
        public string Trace { get; init; } = string.Empty;
        public float BloodSacrificePercent { get; init; }
    }

    public sealed class WandCastEngine
    {
        private const int MaxRecursionDepth = 6;
        private const int MinCastDelayTicks = 3;
        private const int MaxShotsPerCast = 48;

        private readonly List<SpellId> _slots = new();
        private readonly List<SpellId> _deck = new();
        private readonly List<SpellId> _hand = new();
        private readonly List<SpellId> _discard = new();
        private readonly Random _rng = new();

        public WandStats Stats { get; private set; }
        public float CurrentMana { get; private set; }
        public int CooldownTicks { get; private set; }
        public IReadOnlyList<SpellId> Slots => _slots;

        public bool CanCast => CooldownTicks <= 0 && (_slots.Count > 0 || Stats.AlwaysCast != SpellId.None);

        public WandCastEngine(WandStats stats, IEnumerable<SpellId> initialSpells)
        {
            Configure(stats, initialSpells);
        }

        public void Configure(WandStats stats, IEnumerable<SpellId> spells)
        {
            Stats = stats;
            _slots.Clear();
            foreach (var spell in spells)
            {
                if (spell != SpellId.None && _slots.Count < stats.Capacity)
                    _slots.Add(spell);
            }

            CurrentMana = stats.ManaMax;
            CooldownTicks = 0;
            ResetDeckFromSlots();
        }

        public void TickUpdate(bool pauseManaRegen = false)
        {
            if (CooldownTicks > 0)
                CooldownTicks--;

            if (!pauseManaRegen && CurrentMana < Stats.ManaMax)
            {
                CurrentMana = Math.Min(Stats.ManaMax, CurrentMana + Stats.ManaChargePerSecond / 60f);
            }
        }

        public bool TryConsumeMana(float amount)
        {
            if (CurrentMana < amount)
                return false;

            CurrentMana = Math.Max(0f, CurrentMana - amount);
            return true;
        }

        public bool TryCast(out CastResult result)
        {
            result = null;
            if (!CanCast)
                return false;

            if (_deck.Count == 0 && _slots.Count > 0)
                ResetDeckFromSlots();

            var rootContext = SpellCastContext.CreateRoot(Stats);
            var trace = new List<string>();
            bool wrappedThisCast = false;
            bool forceReload = false;
            int totalShotsCount = 0;

            var shots = CompileBlock(
                context: rootContext,
                initialDrawBudget: Math.Max(1, Stats.SpellsPerCast),
                depth: 0,
                includeAlwaysCast: true,
                wrappedThisCast: ref wrappedThisCast,
                forceReload: ref forceReload,
                totalShotsCount: ref totalShotsCount,
                trace: trace
            );

            _discard.AddRange(_hand);
            _hand.Clear();

            bool reloaded = false;
            if (_slots.Count > 0 && (_deck.Count == 0 || forceReload))
            {
                ResetDeckFromSlots();
                reloaded = true;
            }

            int castDelay = rootContext.ForceZeroCastDelay ? 0 : Math.Max(0, rootContext.CastDelayTicks);
            int recharge = Math.Max(0, rootContext.RechargeTicks);

            int appliedCooldown = reloaded
                ? Math.Max(castDelay, recharge)
                : castDelay;

            CooldownTicks = Math.Max(MinCastDelayTicks, appliedCooldown);

            result = new CastResult
            {
                Shots = shots,
                AppliedCooldownTicks = CooldownTicks,
                BloodSacrificePercent = Math.Clamp(rootContext.BloodSacrificePercent, 0f, 0.30f),
                Reloaded = reloaded,
                Wrapped = wrappedThisCast,
                Trace = string.Join(" -> ", trace)
            };

            return true;
        }

        private List<CompiledShot> CompileBlock(
            SpellCastContext context,
            int initialDrawBudget,
            int depth,
            bool includeAlwaysCast,
            ref bool wrappedThisCast,
            ref bool forceReload,
            ref int totalShotsCount,
            List<string> trace)
        {
            var pendingShots = new List<(SpellDefinition Def, List<CompiledShot> Payload)>();
            if (depth >= MaxRecursionDepth)
                return new List<CompiledShot>();

            if (includeAlwaysCast && Stats.AlwaysCast != SpellId.None)
            {
                SpellDefinition alwaysDef = SpellRegistry.Get(Stats.AlwaysCast);
                if (alwaysDef != null)
                {
                    int dummyDraw = 0;
                    trace.Add($"AC({alwaysDef.ShortCode})");
                    var freeAlways = alwaysDef with { ManaCost = 0f };
                    ProcessSpell(freeAlways, context, ref dummyDraw, depth, ref wrappedThisCast, ref forceReload, ref totalShotsCount, pendingShots, trace);
                }
            }

            int drawBudget = initialDrawBudget;
            int safetyIterations = 0;

            while (drawBudget > 0 && safetyIterations++ < 64)
            {
                if (!TryDrawFromDeck(ref wrappedThisCast, ref forceReload, trace, out SpellId drawnId))
                    break;

                SpellDefinition def = SpellRegistry.Get(drawnId);
                if (def == null)
                    continue;

                drawBudget--;
                ProcessSpell(def, context, ref drawBudget, depth, ref wrappedThisCast, ref forceReload, ref totalShotsCount, pendingShots, trace);
            }

            var compiled = new List<CompiledShot>(pendingShots.Count);
            foreach (var (def, payload) in pendingShots)
            {
                int finalDamage = def.BaseDamage > 0
                    ? Math.Max(1, (int)((def.BaseDamage + context.DamageFlatBonus) * context.DamageMultiplier))
                    : 0;

                float finalSpeed = def.BaseSpeed > 0f
                    ? Math.Max(1.0f, def.BaseSpeed * context.SpeedMultiplier)
                    : 0f;

                int finalLifetime = context.IsNolla
                    ? 1
                    : Math.Max(2, def.BaseLifetimeTicks + context.LifetimeBonusTicks);

                compiled.Add(new CompiledShot
                {
                    SpellId = def.Id,
                    Damage = finalDamage,
                    Speed = finalSpeed,
                    LifetimeTicks = finalLifetime,
                    SpreadDegrees = Math.Max(0f, context.SpreadDegrees),
                    BurstCount = Math.Max(1, def.BurstCount),
                    IsNolla = context.IsNolla,
                    IsAccelerating = context.IsAccelerating,
                    IsHeavyVisual = context.IsHeavyVisual,
                    IsHoming = context.IsHoming,
                    IsPiercing = context.IsPiercing,
                    HasOrbitLarpa = context.HasOrbitLarpa,
                    SpawnAtCursor = def.SpawnAtCursor,
                    ScalesDamageWithSpeed = def.ScalesDamageWithSpeed,
                    TriggerPayload = payload,
                    AppliesWet = context.AppliesWet,
                    CritOnWetBonus = context.CritOnWetBonus,
                    DamageFieldStacks = context.DamageFieldStacks,
                    VisualOverloadTier = context.VisualOverloadTier + (context.IsHeavyVisual ? 1 : 0) + (context.BloodSacrificePercent > 0f ? 1 : 0),
                    IsBloodToPower = context.BloodSacrificePercent > 0f,
                });
            }

            return compiled;
        }

        private void ProcessSpell(
            SpellDefinition def,
            SpellCastContext context,
            ref int drawBudget,
            int depth,
            ref bool wrappedThisCast,
            ref bool forceReload,
            ref int totalShotsCount,
            List<(SpellDefinition Def, List<CompiledShot> Payload)> pendingShots,
            List<string> trace)
        {
            float effectiveManaCost = (def.Category == SpellCategory.Modifier && context.FreeModifiersUntilProjectile && def.ManaCost > 0f)
                ? 0f
                : def.ManaCost;

            if (effectiveManaCost > 0f && CurrentMana < effectiveManaCost)
            {
                trace.Add($"!Mana({def.ShortCode})");
                return;
            }

            CurrentMana = Math.Clamp(CurrentMana - effectiveManaCost, 0f, Stats.ManaMax);

            context.CastDelayTicks += def.CastDelayDeltaTicks;
            context.RechargeTicks += def.RechargeDeltaTicks;
            context.SpreadDegrees += def.SpreadDeltaDegrees;

            if (def.ResetsCastDelay)
                context.ForceZeroCastDelay = true;

            switch (def.Category)
            {
                case SpellCategory.Modifier:
                    def.ApplyModifier?.Invoke(context);
                    trace.Add(context.FreeModifiersUntilProjectile ? $"{def.ShortCode}*" : def.ShortCode);
                    drawBudget++;
                    break;

                case SpellCategory.Multicast:
                    trace.Add(def.ShortCode);
                    drawBudget += def.DrawCount;
                    break;

                case SpellCategory.Meta:
                    ExecuteMetaSpell(def, context, ref drawBudget, depth, ref wrappedThisCast, ref forceReload, ref totalShotsCount, pendingShots, trace);
                    break;

                case SpellCategory.Projectile:
                    if (totalShotsCount >= MaxShotsPerCast)
                        return;

                    totalShotsCount++;
                    bool hasTrigger = def.HasTrigger || context.PendingAddTrigger;
                    context.PendingAddTrigger = false;
                    context.FreeModifiersUntilProjectile = false;

                    trace.Add(def.ShortCode);

                    List<CompiledShot> payload = new();
                    if (hasTrigger)
                    {
                        var childCtx = SpellCastContext.CreateTriggerChild();
                        trace.Add("[TRIG{");
                        payload = CompileBlock(childCtx, 1, depth + 1, includeAlwaysCast: false, ref wrappedThisCast, ref forceReload, ref totalShotsCount, trace);
                        trace.Add("}]");

                        context.BloodSacrificePercent += childCtx.BloodSacrificePercent;
                        context.RechargeTicks += childCtx.RechargeTicks;
                    }

                    pendingShots.Add((def, payload));
                    break;
            }
        }

        private void ExecuteMetaSpell(
            SpellDefinition metaDef,
            SpellCastContext context,
            ref int drawBudget,
            int depth,
            ref bool wrappedThisCast,
            ref bool forceReload,
            ref int totalShotsCount,
            List<(SpellDefinition Def, List<CompiledShot> Payload)> pendingShots,
            List<string> trace)
        {
            if (metaDef.Id == SpellId.AddTrigger)
            {
                context.PendingAddTrigger = true;
                context.FreeModifiersUntilProjectile = true;
                drawBudget++;
                trace.Add("+Trig");
                return;
            }
            if (metaDef.Id == SpellId.DivideBy4 || metaDef.Id == SpellId.DivideBy10)
            {
                if (_deck.Count == 0 || depth >= MaxRecursionDepth)
                    return;

                int factor = metaDef.Id == SpellId.DivideBy10 ? 10 : 4;
                int totalFactor = Math.Min(100, context.PendingDivideMultiplier * factor);
                context.PendingDivideMultiplier = 1;

                SpellId nextId = _deck[0];
                _deck.RemoveAt(0);
                _hand.Add(nextId);

                SpellDefinition nextDef = SpellRegistry.Get(nextId);
                if (nextDef == null)
                    return;

                // Каскад Divide By -> Divide By (как на 26-слотовом God Wand!)
                if (nextId == SpellId.DivideBy4 || nextId == SpellId.DivideBy10)
                {
                    context.PendingDivideMultiplier = totalFactor;
                    trace.Add($"÷{factor}");
                    var freeNext = nextDef with { ManaCost = 0f, CastDelayDeltaTicks = 0 };
                    ProcessSpell(freeNext, context, ref drawBudget, depth + 1, ref wrappedThisCast, ref forceReload, ref totalShotsCount, pendingShots, trace);
                    return;
                }

                // Сворачивание модификаторов: применяем N раз к контексту без спама лишних снарядов!
                if (nextDef.Category == SpellCategory.Modifier)
                {
                    trace.Add($"÷{totalFactor}({nextDef.ShortCode})");
                    for (int i = 0; i < totalFactor; i++)
                        nextDef.ApplyModifier?.Invoke(context);

                    context.VisualOverloadTier = Math.Min(context.VisualOverloadTier + (totalFactor >= 10 ? 2 : 1), 6);

                    // Ограничиваем безумное переполнение урона, оставляя его на уровне эндгейма Calamity/Infernum
                    context.DamageFlatBonus = Math.Min(context.DamageFlatBonus, 25000);
                    context.DamageMultiplier = Math.Min(context.DamageMultiplier, 12f);
                    context.CritChanceBonus = Math.Min(context.CritChanceBonus, 1200);
                    context.CritOnWetBonus = Math.Min(context.CritOnWetBonus, 1200);
                    context.DamageFieldStacks = Math.Min(context.DamageFieldStacks, 12);

                    drawBudget++;
                    return;
                }

                // Для снарядов / мультикастов: ограничиваем физическое число копий до 6, остаток вливаем в множитель урона
                int physicalCopies = Math.Min(totalFactor, 16);
                float foldedDamageBoost = Math.Clamp((float)totalFactor / physicalCopies * 0.82f, 0.85f, 5.5f);
                context.DamageMultiplier = Math.Min(context.DamageMultiplier * foldedDamageBoost, 12f);
                context.VisualOverloadTier = Math.Min(context.VisualOverloadTier + (totalFactor >= 10 ? 2 : 1), 6);

                // Легкий веер, чтобы 16 копий красиво рассыпались по экрану, а не слипались в 1 пиксель
                if (physicalCopies > 1)
                    context.SpreadDegrees = Math.Max(context.SpreadDegrees, 5.5f);

                trace.Add($"÷{totalFactor}({nextDef.ShortCode})");
                var freeCopy = nextDef with { ManaCost = 0f, CastDelayDeltaTicks = 0 };

                for (int i = 0; i < physicalCopies; i++)
                {
                    int copyDraw = 0;
                    ProcessSpell(freeCopy, context, ref copyDraw, depth + 1, ref wrappedThisCast, ref forceReload, ref totalShotsCount, pendingShots, trace);
                    drawBudget += copyDraw;
                }
                return;
            }

            if (_slots.Count == 0 || depth >= MaxRecursionDepth - 1)
                return;

            // Tau копирует 2 следующих заклинания в колоде (без их удаления и без траты их маны)
            if (metaDef.Id == SpellId.Tau)
            {
                int copies = Math.Min(2, _deck.Count);
                for (int i = 0; i < copies; i++)
                {
                    SpellId peekId = _deck[i];
                    if (peekId == SpellId.Tau)
                        continue;

                    SpellDefinition copied = SpellRegistry.Get(peekId);
                    if (copied != null)
                    {
                        trace.Add($"Τ({copied.ShortCode})");
                        var freeCopy = copied with { ManaCost = 0f };
                        ProcessSpell(freeCopy, context, ref drawBudget, depth + 1, ref wrappedThisCast, ref forceReload, ref totalShotsCount, pendingShots, trace);
                    }
                }
                return;
            }

            SpellId copiedId = metaDef.Id switch
            {
                SpellId.Alpha => _slots[0],
                SpellId.Gamma => _slots[^1],
                _ => SpellId.None
            };

            if (copiedId == SpellId.None || copiedId == metaDef.Id)
                return;

            SpellDefinition targetDef = SpellRegistry.Get(copiedId);
            if (targetDef != null)
            {
                trace.Add($"{metaDef.ShortCode}({targetDef.ShortCode})");
                var freeCopy = targetDef with { ManaCost = 0f };
                ProcessSpell(freeCopy, context, ref drawBudget, depth + 1, ref wrappedThisCast, ref forceReload, ref totalShotsCount, pendingShots, trace);
            }
        }

        private bool TryDrawFromDeck(ref bool wrappedThisCast, ref bool forceReload, List<string> trace, out SpellId spellId)
        {
            spellId = SpellId.None;
            if (_slots.Count == 0)
                return false;

            if (_deck.Count == 0)
            {
                if (!wrappedThisCast && _discard.Count > 0)
                {
                    _deck.AddRange(_discard);
                    _discard.Clear();

                    if (Stats.Shuffle)
                        ShuffleList(_deck);

                    wrappedThisCast = true;
                    forceReload = true;
                    trace.Add("WRAP");
                }
                else
                {
                    forceReload = true;
                    return false;
                }
            }

            spellId = _deck[0];
            _deck.RemoveAt(0);
            _hand.Add(spellId);
            return true;
        }

        private void ResetDeckFromSlots()
        {
            _deck.Clear();
            _hand.Clear();
            _discard.Clear();
            _deck.AddRange(_slots);

            if (Stats.Shuffle)
                ShuffleList(_deck);
        }

        private void ShuffleList(List<SpellId> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}