#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class LonginusSpatialRift : ModProjectile
{
    public override string Texture => LonginusCrimsonSpear.AssetPath;

    private const int TotalLife = 26;
    private const int SlashTriggerTick = 10;

    private Vector2 Epicenter => new(Projectile.ai[0], Projectile.ai[1]);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        int age = TotalLife - Projectile.timeLeft;
        return age >= SlashTriggerTick && age <= SlashTriggerTick + 5 ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 dir = (Epicenter - Projectile.Center).SafeNormalize(Vector2.UnitX);
        Vector2 start = Projectile.Center - dir * 120f;
        Vector2 end = Epicenter + dir * 2400f;
        float contact = 0f;

        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            start,
            end,
            36f,
            ref contact
        );
    }

    public override void AI()
    {
        int age = TotalLife - Projectile.timeLeft;
        Projectile.rotation = (Epicenter - Projectile.Center).ToRotation();

        if (age == SlashTriggerTick && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.45f, Volume = 0.75f }, Projectile.Center);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        int age = TotalLife - Projectile.timeLeft;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;

        Color abyssDark = new(22, 2, 6);
        Color bloodCrimson = new(215, 16, 40);
        Color hotCore = new(255, 195, 205);

        float openT = Math.Clamp(age / (float)SlashTriggerTick, 0f, 1f);
        float closeT = age > SlashTriggerTick
            ? 1f - Math.Clamp((age - SlashTriggerTick) / (float)(TotalLife - SlashTriggerTick), 0f, 1f)
            : 1f;
        float riftScale = MathF.Sin(openT * MathHelper.PiOver2) * closeT;
        float riftRot = Projectile.rotation + MathHelper.PiOver2;

        Main.EntitySpriteDraw(
            diamond, screenPos, null,
            EffectDrawing.Surface(abyssDark, 0.95f * closeT),
            riftRot, diamond.Size() * 0.5f,
            new Vector2((190f * riftScale) / diamond.Width, (34f * riftScale) / diamond.Height),
            SpriteEffects.None, 0f
        );
        Main.EntitySpriteDraw(
            diamond, screenPos, null,
            EffectDrawing.Emission(bloodCrimson, 0.95f * closeT),
            riftRot, diamond.Size() * 0.5f,
            new Vector2((175f * riftScale) / diamond.Width, (18f * riftScale) / diamond.Height),
            SpriteEffects.None, 0f
        );

        if (age >= SlashTriggerTick)
        {
            float slashT = (age - SlashTriggerTick) / (float)(TotalLife - SlashTriggerTick);
            float slashFade = MathF.Pow(1f - slashT, 1.35f);
            float stretch = MathHelper.Lerp(0.45f, 1.0f, Math.Clamp(slashT * 4.5f, 0f, 1f));

            Vector2 dir = Projectile.rotation.ToRotationVector2();
            float distToCenter = Vector2.Distance(Projectile.Center, Epicenter);
            float beamLen = (distToCenter + 2400f) * stretch;
            Vector2 beamMid = Projectile.Center + dir * (beamLen * 0.5f - 60f) - Main.screenPosition;

            Main.EntitySpriteDraw(
                diamond, beamMid, null,
                EffectDrawing.Surface(abyssDark, 0.92f * slashFade),
                Projectile.rotation, diamond.Size() * 0.5f,
                new Vector2(beamLen / diamond.Width, (44f * slashFade) / diamond.Height),
                SpriteEffects.None, 0f
            );
            Main.EntitySpriteDraw(
                diamond, beamMid, null,
                EffectDrawing.Emission(bloodCrimson, 1.0f * slashFade),
                Projectile.rotation, diamond.Size() * 0.5f,
                new Vector2(beamLen / diamond.Width, (24f * slashFade) / diamond.Height),
                SpriteEffects.None, 0f
            );
            Main.EntitySpriteDraw(
                diamond, beamMid, null,
                EffectDrawing.Emission(hotCore, 0.98f * slashFade),
                Projectile.rotation, diamond.Size() * 0.5f,
                new Vector2((beamLen * 0.96f) / diamond.Width, (7f * slashFade) / diamond.Height),
                SpriteEffects.None, 0f
            );
        }

        return false;
    }
}