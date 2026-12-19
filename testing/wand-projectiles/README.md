# TinkerWands projectile hook tests

From the mod root, after a normal Debug compile has produced `bin/Debug/net8.0/helluvia01.dll`:

```sh
dotnet run --project testing/wand-projectiles/ProjectileTests.csproj
```

The test executable compiles the current projectile and player **sources**, links the remaining mod types from the built mod, and uses the installed tModLoader and SubworldLibrary. It does not package, launch, or replace the active mod. The test creates its own players, projectile slots and 80×80 in-memory tilemap. It calls the real projectile hooks, tile mining and packet encoder. No real saves or network clients are used. The short spell-spawn recorder for the timer test replaces only emission, not the lifetime, collision, or deduplication decisions. This does not establish client rendering or delivery over a live connection; see `testing/integration-wands` for process-level checks.
