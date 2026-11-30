using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class BladeBloom : ModProjectile
{
    // Preserve the registered projectile ID used by existing content and scenarios.
    public override string Name => "SakuraBloom";

    private BloomProfile Style => MeleeWeaponProfile.For((int)Projectile.ai[2])?.Crescent?.Bloom;
    private int Radius => System.Math.Clamp(Style?.Radius ?? 55, 1, 2048);
    private int Duration => System.Math.Max(1, Style?.Lifetime ?? 39);
    private bool started;
    private int Age => Duration - Projectile.timeLeft;

    public override string Texture => "helluvia01/Content/Assets/Sakura/Bloom";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 39;
    }

    public override bool? CanDamage() => Age == 0 ? null : false;
    public override bool? CanCutTiles() => false;

    // ai[0] is the original target's index plus one. A tile impact has no excluded target.
    public override bool? CanHitNPC(NPC target) => target.whoAmI + 1 == (int)Projectile.ai[0] ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 nearest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(nearest, Projectile.Center) <= Radius * Radius;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        => MeleeHitEffects.OnHit(Projectile, target, hit, (int)Projectile.ai[2]);

    public override void AI()
    {
        if (!started)
        {
            Projectile.Resize(2 * Radius, 2 * Radius);
            Projectile.timeLeft = Duration;
            started = true;
        }
        if (Main.dedServ)
            return;

        var particles = MeleeWeaponProfile.For((int)Projectile.ai[2])?.Particles;
        using var style = BladeParticles.Use(particles);
        switch (Age)
        {
            case 0:
                if (Style?.Sound is { } sound) SoundEngine.PlaySound(sound, Projectile.Center);
                if (particles != null) BladeParticles.Burst(Projectile.Center, 12);
                break;
            case 3:
                if (particles != null) BladeParticles.Burst(Projectile.Center, 66);
                break;
            case 8:
                if (particles != null) BladeParticles.Burst(Projectile.Center, 18);
                break;
        }

        float light = Projectile.timeLeft / (float)Duration;
        if (Style?.Light is Vector3 color) Lighting.AddLight(Projectile.Center, color * light);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D bloom = Style?.Texture is string path ? EffectDrawing.Texture(path).Value : TextureAssets.Projectile[Type].Value;

        Vector2 center = Projectile.Center - Main.screenPosition;
        Vector2 origin = new(bloom.Width * .51f, bloom.Height * .51f);
        float opening = MathHelper.Clamp((Age + 1) / 9f, 0f, 1f);
        float unfurl = 1f - (1f - opening) * (1f - opening);
        float decay = MathHelper.Clamp((Age - 8f) / System.Math.Max(1f, Duration - 8f), 0f, 1f);
        float opacity = (1f - decay * decay) * MathHelper.Lerp(.28f, .92f, unfurl);
        float sizeMult = Style?.Scale ?? 1f;
        float scale = ((24f + 83f * unfurl + 22f * decay) / bloom.Width) * sizeMult;
        float twist = MathHelper.Lerp(-.27f, .03f, unfurl) + .14f * decay + Projectile.ai[1] * .12f;

        Color glowColor = Style?.GlowTint is Color gt ? gt with { A = 0 } : new Color(255, 142, 205, 0);
        Color mainColor = Style?.Tint ?? Color.White;

        Main.EntitySpriteDraw(bloom, center, null, glowColor * (.28f * opacity),
            twist - .08f, origin, scale * 1.08f, SpriteEffects.None);
        Main.EntitySpriteDraw(bloom, center, null, mainColor * opacity, twist, origin,
            scale, SpriteEffects.None);

        float flash = MathHelper.Clamp(1f - Age / 10f, 0f, 1f);
        if (flash > 0f && Style?.Spark is string sparkPath)
        {
            Texture2D glint = EffectDrawing.Texture(sparkPath).Value;
            Color sparkColor = Style?.GlowTint is Color st ? st with { A = 0 } : new Color(255, 229, 196, 0);
            Main.EntitySpriteDraw(glint, center, null, sparkColor * flash,
                twist + .1f, glint.Size() * .5f, ((18f + 36f * flash) / glint.Width) * sizeMult, SpriteEffects.None);
        }
        return false;
    }
}
