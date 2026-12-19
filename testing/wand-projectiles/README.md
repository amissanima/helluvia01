# TinkerWands projectile hook tests

From the mod root, run (no separate mod build required):

```sh
dotnet run --project testing/wand-projectiles/ProjectileTests.csproj
```

The test executable builds the current mod through a project reference and runs its real projectile/player hooks against the installed tModLoader and SubworldLibrary. It does not package, launch, or replace the active mod. The test creates its own players, projectile slots and 80×80 in-memory tilemap. It calls the real projectile hooks, tile mining and packet encoder. No real saves or network clients are used. The short spell-spawn recorder for the timer test replaces only emission, not the lifetime, collision, or deduplication decisions. This does not establish client rendering or delivery over a live connection; see `testing/integration-wands` for process-level checks.
