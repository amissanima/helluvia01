using System;
using Microsoft.Xna.Framework;
using Terraria;
using helluvia01.Content.Mechanics.TinkerWands.Projectiles;
namespace WandPeerProbe;
internal static class DrillGeometry {
    internal static void Observe(Projectile p,NoitaSpellProjectileBase drill) {
        // Exercise the projectile's actual collision callback, not its private aim field.
        var aim=Vector2.Normalize(new Vector2(32,-180));
        bool Hit(Vector2 offset) {
            var c=p.Center+offset; var box=new Rectangle((int)c.X-8,(int)c.Y-8,16,16);
            return drill.Colliding(p.Hitbox,box)==true;
        }
        // Scan a ring within the standard 135-pixel beam to infer aim independently.
        Vector2 ray=Vector2.Zero; int n=0;
        for(int deg=0;deg<360;deg++) { var v=MathHelper.ToRadians(deg).ToRotationVector2(); if(Hit(v*100)) { ray+=v; n++; } }
        Probe.Record("drillGeometry",new { owner=p.owner,id=p.identity,pingPong=drill.Shot?.IsPingPong,near=Hit(aim*85),tip=Hit(aim*125),side=Hit(new Vector2(120,0)),beyond=Hit(aim*180),angle=n==0?(double?)null:MathHelper.ToDegrees(ray.ToRotation()),ringHits=n });
    }
}
