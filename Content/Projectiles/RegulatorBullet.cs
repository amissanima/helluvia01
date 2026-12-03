#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Terraria.DataStructures;

namespace helluvia01.Content.Projectiles;

public sealed class RegulatorBullet : ModProjectile
{
    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.BulletHighVelocity;

    public bool IsMirageShot;

    private int bouncesLeft = 2;
    private float distanceTraveled;
    private bool hitAnyEnemy;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 10;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 240;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = false;
        Projectile.extraUpdates = 3;

        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float collisionPoint = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            Projectile.Center - Projectile.velocity,
            Projectile.Center,
            Projectile.width * 0.5f,
            ref collisionPoint
        );
    }

    public override void AI()
    {
        float stepLen = Projectile.velocity.Length();
        distanceTraveled += stepLen;

        if (stepLen > 0.01f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        // Ограничиваем дальность, чтобы при промахе мимо врага мираж появлялся в пределах экрана, а не в темноте
        float maxRange = IsMirageShot ? 950f : 760f;
        if (distanceTraveled >= maxRange)
        {
            Projectile.Kill();
            return;
        }

        if (Main.rand.NextBool(4))
        {
            Dust spark = Dust.NewDustPerfect(Projectile.Center, DustID.GoldFlame,
                -Projectile.velocity * 0.1f + Main.rand.NextVector2Circular(0.8f, 0.8f),
                0, new Color(255, 205, 95), 0.75f);
            spark.noGravity = true;
        }

        Lighting.AddLight(Projectile.Center, 0.85f, 0.55f, 0.18f);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (bouncesLeft <= 0)
            return true;

        bouncesLeft--;
        Collision.HitTiles(Projectile.position, oldVelocity, Projectile.width, Projectile.height);
        SoundEngine.PlaySound(SoundID.Item10 with { Volume = 0.42f, Pitch = 0.45f, MaxInstances = 8 }, Projectile.Center);

        Vector2 reflected = oldVelocity;
        if (Math.Abs(Projectile.velocity.X - oldVelocity.X) > float.Epsilon)
            reflected.X = -oldVelocity.X;
        if (Math.Abs(Projectile.velocity.Y - oldVelocity.Y) > float.Epsilon)
            reflected.Y = -oldVelocity.Y;

        float speed = oldVelocity.Length();

        // Умный рикошет: если в конусе отскока есть враг — доворачиваем пулю в него и усиливаем урон
        NPC? snapTarget = FindRicochetTarget(Projectile.Center, reflected, 680f);
        if (snapTarget != null)
        {
            Vector2 toNpc = (snapTarget.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
            Projectile.velocity = toNpc * speed;
            Projectile.damage = (int)(Projectile.damage * 1.2f);
        }
        else
        {
            Projectile.velocity = reflected;
        }

        for (int i = 0; i < 6; i++)
        {
            Dust spark = Dust.NewDustPerfect(Projectile.Center, DustID.GoldFlame,
                Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedByRandom(0.6f) * Main.rand.NextFloat(3f, 7f),
                0, new Color(255, 225, 110), 1.0f);
            spark.noGravity = true;
        }

        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        hitAnyEnemy = true;

        if (Main.dedServ)
            return;

        WeaponFireProfile? profile = null;
        if (Main.player.IndexInRange(Projectile.owner))
        {
            Player owner = Main.player[Projectile.owner];
            profile = (owner.HeldItem?.ModItem as CustomFireGun)?.FireProfile;
        }

        Color? overrideCol = hit.Crit ? new Color(255, 240, 130) : null;
        ModContent.GetInstance<ShotVisualSystem>().EmitImpact(Projectile, profile, overrideCol);
    }
     public override void OnSpawn(IEntitySource source)
    {
        if (IsMirageShot || !Main.player.IndexInRange(Projectile.owner))
            return;

        Player owner = Main.player[Projectile.owner];
        if (owner.active && owner.whoAmI == Main.myPlayer
            && owner.HeldItem?.ModItem is CustomFireGun gun
            && owner.TryGetModPlayer(out DeadeyePlayer dp))
        {
            dp.OnRegulatorPrimaryFired(gun, Projectile.velocity.SafeNormalize(Vector2.UnitX));
        }
    }

    public override void OnKill(int timeLeft)
    {
        // Если пуля игрока промахнулась (не задела ни одного врага), на её месте возникает мираж-корректор
        if (!hitAnyEnemy && !IsMirageShot && Main.player.IndexInRange(Projectile.owner))
        {
            Player owner = Main.player[Projectile.owner];
            if (owner.active && owner.whoAmI == Main.myPlayer && owner.TryGetModPlayer(out DeadeyePlayer dp))
                dp.TrySpawnMissCorrectionMirage(Projectile.Center, Projectile.damage, Projectile.knockBack);
        }

        Collision.HitTiles(Projectile.position, Projectile.velocity, Projectile.width, Projectile.height);
        SoundEngine.PlaySound(SoundID.Item10 with { Volume = 0.35f, Pitch = 0.2f, MaxInstances = 8 }, Projectile.Center);
    }

    private static NPC? FindRicochetTarget(Vector2 origin, Vector2 reflectDir, float maxRange)
    {
        Vector2 dirNorm = reflectDir.SafeNormalize(Vector2.UnitX);
        NPC? best = null;
        float bestDistSq = maxRange * maxRange;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.life <= 0 || npc.friendly || npc.dontTakeDamage || !npc.CanBeChasedBy() && npc.type != NPCID.TargetDummy)
                continue;

            Vector2 toNpc = npc.Center - origin;
            float distSq = toNpc.LengthSquared();
            if (distSq > bestDistSq || distSq < 16f)
                continue;

            // Доворот работает в широкой передней полусфере отскока (~115 градусов), чтобы не разворачивать пулю сквозь ту же стену
            if (Vector2.Dot(dirNorm, toNpc / MathF.Sqrt(distSq)) >= -0.25f)
            {
                bestDistSq = distSq;
                best = npc;
            }
        }

        return best;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        Color tailStart = IsMirageShot ? new(255, 165, 35) : new(215, 75, 25);
        Color tailTip = IsMirageShot ? new(255, 245, 165) : new(255, 215, 100);
        Color coreBase = new(255, 250, 225);

        for (int i = 0; i < Projectile.oldPos.Length - 1; i++)
        {
            if (Projectile.oldPos[i] == Vector2.Zero || Projectile.oldPos[i + 1] == Vector2.Zero)
                continue;

            Vector2 start = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
            Vector2 end = Projectile.oldPos[i + 1] + Projectile.Size * 0.5f - Main.screenPosition;
            Vector2 diff = end - start;
            float len = diff.Length();
            if (len < 0.5f)
                continue;

            float progress = 1f - i / (float)Projectile.oldPos.Length;
            Color outerCol = Color.Lerp(tailStart, tailTip, progress) * (progress * 0.85f);

            sb.Draw(pixel, start, new Rectangle(0, 0, 1, 1), outerCol,
                diff.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len + 1.5f, 3.2f * progress),
                SpriteEffects.None, 0f);

            if (i < 4)
            {
                Color coreCol = coreBase * (progress * 0.9f);
                sb.Draw(pixel, start, new Rectangle(0, 0, 1, 1), coreCol,
                    diff.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len + 1f, 1.4f * progress),
                    SpriteEffects.None, 0f);
            }
        }

        return false;
    }
}