#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles;

public sealed class GlassHeartShard : ModProjectile
{
    public override string Texture => "helluvia01/Content/Particles/Accessories/GlassHeart_Shard";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 9;
        Projectile.friendly = true; Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = 1; Projectile.tileCollide = true;
        Projectile.timeLeft = GlassHeartProfile.Default.Damage.ShardLifetimeTicks;
    }
    public override bool CanHitPvp(Player target) => false;
    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;
        if (!Main.dedServ) Lighting.AddLight(Projectile.Center, new Vector3(.10f, .20f, .25f));
    }
    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D tex = EffectDrawing.Texture(Texture).Value;
        Texture2D bloom = EffectDrawing.SoftSharpDiamond;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        Main.spriteBatch.Draw(bloom, pos, null, EffectDrawing.Emission(new Color(175, 225, 245), .22f * fade),
            Projectile.velocity.ToRotation(), bloom.Size() * .5f, new Vector2(26f / bloom.Width, 6f / bloom.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(tex, pos, null, EffectDrawing.Surface(Color.White, fade), Projectile.rotation,
            tex.Size() * .5f, 11f / tex.Width, SpriteEffects.None, 0f);
        return false;
    }
}
