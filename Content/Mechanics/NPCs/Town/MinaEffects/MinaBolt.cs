using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Town;

public sealed class MinaBolt : ModProjectile
{
    private static readonly CompiledShot Appearance = new() { SpellId = SpellId.TriplicateBolt };
    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.AmethystBolt;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 8;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Projectile.CloneDefaults(ProjectileID.AmethystBolt);
        AIType = ProjectileID.AmethystBolt;
        Projectile.npcProj = true;
        Projectile.friendly = true;
        Projectile.hostile = false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Span<Vector2> trail = stackalloc Vector2[9];
        int count = 0;
        for (int i = Math.Min(8, Projectile.oldPos.Length) - 1; i >= 0; i--)
            if (Projectile.oldPos[i] != Vector2.Zero)
                trail[count++] = Projectile.oldPos[i] + Projectile.Size * 0.5f;
        trail[count++] = Projectile.Center;
        EffectDrawing.DrawNoitaSpellProjectile(Main.spriteBatch, Projectile.Center, Projectile.velocity,
            trail[..count], Appearance, (int)(Main.GameUpdateCount % 3600));
        return false;
    }
}
