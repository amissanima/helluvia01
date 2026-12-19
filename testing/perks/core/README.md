# Palladium Seal and named perk stats

## Seal behavior

RMB in the Codex selects one owned, supported pact while the **Palladium Seal** is in a functional accessory slot, or clears the selection if that pact is already selected. The selected ID is saved per character; taking the accessory off pauses the effect, and equipping it again resumes it. Removing the last rank clears the selection. Inventory, vanity, inactive loadouts, and disabled accessory slots do not count.

| Regular pact rarity | Remaining downside when sealed |
| --- | ---: |
| Profane | 0% |
| Cataclysmic | 40% |
| Diabolical | 60% |
| Ascendant, Angelic, Heretic Covenants | Unsupported |

Owned ranks, boons and Heretic unlock requirements are not changed. `PerkPlayer.GetEffectiveStacks(id)` returns the same ranks as `GetStacks(id)`. `PactSealPlayer.SealedPactId` returns the saved ID or `""`; `IsSealed(id)` also requires functional equip. `CanSeal(id)` checks the current character's eligibility; `RequestToggleSeal(id)` requests a change without applying it optimistically in multiplayer.

## API for external mods

Reference `helluvia01` as a tModLoader `modReferences` dependency and import `helluvia01.Content.Mechanics.Perks`. Register during mod load and dispose the returned handle during unload. Example: halve Vicious Edge's incoming damage increase before any seal reduction.

```csharp
private IDisposable? _viciousEdgeAdjustment;

public override void Load() => _viciousEdgeAdjustment = PerkStatPipeline.Register(
    "ExampleMod/ViciousEdgeToll", nameof(ViciousEdgePerk), "DamageTaken",
    static (_, current) => current * 0.5f);

public override void Unload() => _viciousEdgeAdjustment?.Dispose();
```

- Keys are case-sensitive and exact: use `PerkDefinition.Name` (for built-ins, the class name) and the consumer's stat ID. For example the shared tradeoff stats use `Damage`, `AttackSpeed`, `CritChance`, `ArmorPenetration`, `MoveSpeed`, `DamageReduction`, `DamageTaken`, `Defense`, `MaxLife`, `MaxMana`, `ManaCost`, and `LifeRegenRatio`. Other consumers declare their keys where they call the pipeline.
- IDs are unique per perk/stat pair. Use a mod-qualified provider ID. Providers run in ascending ordinal provider-ID order, receiving the previous provider's result. Registration order does not matter. Duplicate IDs for a pair throw; disposing a registration twice is safe.
- Provider outputs are clamped per stage to the interval from zero to four times the **original** signed base value. An exception or non-finite output skips that provider. Zero stays zero and non-finite base values resolve to zero. Keep providers pure and deterministic: do not draw random numbers, mutate state, perform I/O, or call back into the same stat. Mirror providers and any gameplay-relevant context on gameplay peers; this API does not synchronize third-party callbacks.
- Use `Resolve(player, perkId, statId, baseValue)` for boons and `ResolveDownside(...)` only for costs. A base value is an amount (`24` armor penetration) or a neutral delta (`0.20f` for +20%, `-0.20f` for −20%), **not** the full multiplier. For example, resolve a `+20%` vulnerability as `1f + ResolveDownside(..., 0.20f)`. The seal is applied after providers; a fully sealed downside skips providers. Consumers still clamp meaningful domains such as probability, timers and minimum health.
- Only wired branches change. The resolver does not infer a toll from tooltip text, cancel projectiles already emitted, or rewrite unrelated effects. The existing ink overlay's visual obscuration is unchanged; the seal affects the pool's enemy damage and regeneration. A late joiner can see the cosmetic spread animation restart.

## Multiplayer trust and verification

The server commits toggle requests for the sender's character only, testing equipped slots, registered rarity and its synchronized owned ranks. Character ranks still follow tModLoader's client-owned saves and the existing bind, unbind, and relic flows. The server imports a validated, bounded snapshot and replicates later rank changes and authoritative selections to peers; it does not make the Codex or relic a server-side economy. An imported unequipped selection is inert. Snapshots never overwrite the owning client's saved ranks. This is not anti-cheat for edited saves or a hostile client; the original inventory and perk economy are still client-owned.

The server owns gameplay ink creation, NPC healing and the vanilla coin payout, and is the only multiplayer peer that creates Lucifash's extra hostile shot. Projectile size metadata applies once and preserves the already synchronized position. Eclipse shield consumption still follows Terraria's hit hooks; it was not moved to a new server-authoritative combat protocol.

```text
dotnet run --project testing/perks/core/Checks.csproj
python -m unittest discover -s testing/perks/core -p "test_*.py"
```

The C# probe exercises production selection, packet read/write and stat-pipeline code with a minimal host. The Python checks guard integration call sites. Neither replaces a live tModLoader client/server run.