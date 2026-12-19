using System.Collections.Generic;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;

namespace helluvia01.Content.Mechanics.TinkerWands.Projectiles;

// Retain the original public API and registered projectile name; do not maintain a
// second, unsynchronized spell executor. New casts dispatch to the registered spell type.
public class NoitaSpellProjectile : BasicNoitaProjectile
{
    public void Initialize(CompiledShot shot) => base.Initialize(shot);
    public new static void SpawnCompiledShots(IEntitySource source, Player owner, Vector2 origin,
        Vector2 baseDirection, IReadOnlyList<CompiledShot> shots) =>
        NoitaSpellProjectileBase.SpawnCompiledShots(source, owner, origin, baseDirection, shots);
}
