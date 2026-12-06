#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Items;

namespace helluvia01.Content.Projectiles;

public sealed class DeadeyeBullet : ModProjectile
{
    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.BulletHighVelocity;

    public bool IsOvercharged;

    private int TargetIndex
    {
        get => (int)Projectile.ai[0];
        set => Projectile.ai[0] = value;
    }

    private float CurveStrength => Projectile.ai[1];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 14;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = 10;
        Projectile.height = 10;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;

        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        // Проверяем весь отрезок пути за текущий подшаг, чтобы пуля не перепрыгивала тонких врагов
        float collisionPoint = 0f;
        Vector2 start = Projectile.Center - Projectile.velocity;
        Vector2 end = Projectile.Center;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            start,
            end,
            Projectile.width * 0.5f,
            ref collisionPoint
        );
    }

    public override void AI()
    {
        if (Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers)
        {
            Player owner = Main.player[Projectile.owner];
            if (owner.active && owner.TryGetModPlayer(out DeadeyePlayer dp) && dp.IsInHitStop)
            {
                Projectile.position -= Projectile.velocity;
                Projectile.timeLeft++;
                return;
            }
        }
        Projectile.localAI[0]++;
        float flightTicks = Projectile.localAI[0];

        NPC? target = GetValidTarget();
        if (target == null)
        {
            target = FindFallbackTarget();
            if (target != null)
                TargetIndex = target.whoAmI;
        }

        if (target != null)
        {
            Vector2 toTarget = target.Center - Projectile.Center;
            float dist = toTarget.Length();
            float speed = IsOvercharged ? 33f : 25f;

            if (dist <= speed)
            {
                Projectile.Center = target.Center;
            }
            else
            {
                Vector2 desiredDir = toTarget / dist;
                float turnResponsiveness = MathHelper.Clamp(0.14f + flightTicks * 0.022f, 0.14f, 0.72f);

                if (flightTicks < 8f && MathF.Abs(CurveStrength) > 0.01f)
                {
                    Vector2 perp = new(-desiredDir.Y, desiredDir.X);
                    desiredDir = Vector2.Normalize(desiredDir + perp * CurveStrength * (1f - flightTicks / 8f));
                }

                Vector2 currentDir = Projectile.velocity.SafeNormalize(desiredDir);
                Vector2 nextDir = Vector2.Normalize(Vector2.Lerp(currentDir, desiredDir, turnResponsiveness));
                Projectile.velocity = nextDir * speed;
            }
        }

        if (Projectile.velocity.LengthSquared() > 0.01f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        if (Main.rand.NextBool(IsOvercharged ? 2 : 3))
        {
            int dustType = IsOvercharged ? DustID.Electric : DustID.GoldFlame;
            Color sparkColor = IsOvercharged ? new Color(130, 240, 255) : new Color(255, 210, 110);
            Dust spark = Dust.NewDustPerfect(Projectile.Center, dustType,
                -Projectile.velocity * 0.12f + Main.rand.NextVector2Circular(1f, 1f),
                0, sparkColor, IsOvercharged ? 0.95f : 0.85f);
            spark.noGravity = true;
        }

        if (IsOvercharged)
            Lighting.AddLight(Projectile.Center, 0.45f, 0.9f, 1.0f);
        else
            Lighting.AddLight(Projectile.Center, 1.0f, 0.62f, 0.2f);
    }

    public override bool? CanHitNPC(NPC target)
    {
        if (target.whoAmI == TargetIndex)
            return true;

        NPC? primary = GetValidTarget();
        return primary == null ? null : false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            base.OnHitNPC(target, hit, damageDone);

            // 1. Синхронизация урона должна срабатывать ДО проверки Main.dedServ
            DeadeyeNetHandler.SyncDamageToOwner(Projectile.owner, damageDone);

            // 2. Визуальные искры запускаем только на клиентах / в одиночной игре
            if (Main.dedServ)
                return;

            WeaponFireProfile? profile = null;
            if (Main.player.IndexInRange(Projectile.owner))
            {
                Player owner = Main.player[Projectile.owner];
                profile = (owner.HeldItem?.ModItem as CustomFireGun)?.FireProfile;
            }

            Color? overrideCol = IsOvercharged
                ? new Color(110, 235, 255)
                : (hit.Crit ? new Color(255, 240, 130) : null);

            ModContent.GetInstance<ShotVisualSystem>().EmitImpact(Projectile, profile, overrideCol);
        }

     public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            base.ModifyHitNPC(target, ref modifiers);

            // Отключаем стандартный спам цифр урона над врагами от пуль Deadeye
            modifiers.HideCombatText();
        }

    public override void OnKill(int timeLeft)
    {
        SoundEngine.PlaySound(SoundID.Item10 with { Volume = 0.28f, Pitch = IsOvercharged ? 0.55f : 0.3f, MaxInstances = 10 }, Projectile.Center);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        Color tailStart = IsOvercharged ? new Color(55, 165, 255) : new Color(220, 40, 55);
        Color tailTip = IsOvercharged ? new Color(185, 250, 255) : new Color(255, 220, 115);
        Color coreBase = IsOvercharged ? new Color(235, 255, 255) : new Color(255, 250, 220);
        float widthMult = IsOvercharged ? 1.3f : 1.0f;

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
            Color outerCol = Color.Lerp(tailStart, tailTip, progress) * (progress * 0.88f);

            sb.Draw(pixel, start, new Rectangle(0, 0, 1, 1), outerCol,
                diff.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len + 1.5f, 4.2f * widthMult * progress),
                SpriteEffects.None, 0f);

            if (i < 5)
            {
                Color coreCol = coreBase * (progress * 0.92f);
                sb.Draw(pixel, start, new Rectangle(0, 0, 1, 1), coreCol,
                    diff.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len + 1f, 1.8f * widthMult * progress),
                    SpriteEffects.None, 0f);
            }
        }

        return false;
    }

    private NPC? GetValidTarget()
    {
        int idx = TargetIndex;
        if (idx < 0 || idx >= Main.maxNPCs)
            return null;

        NPC npc = Main.npc[idx];
        return npc.active && npc.CanBeChasedBy() && !npc.dontTakeDamage ? npc : null;
    }

    private NPC? FindFallbackTarget()
    {
        NPC? best = null;
        float bestDistSq = 1400f * 1400f;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || !npc.CanBeChasedBy() || npc.dontTakeDamage)
                continue;

            float dSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = npc;
            }
        }

        return best;
    }
}