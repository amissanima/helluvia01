using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.TinkerWands.Projectiles
{
    public class BouncingBurstProjectile : NoitaSpellProjectileBase
    {
        private int _bouncesLeft = 6;

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.friendly = true;
            Projectile.DamageType = ModContent.GetInstance<WandDamage>();
            Projectile.penetrate = 1;
            Projectile.tileCollide = true;
            Projectile.ignoreWater = true;
            Projectile.extraUpdates = 1;
            Projectile.timeLeft = 180;
        }

        public override void AI()
        {
            if (Shot == null)
                return;

            // Разгоняется мощнее обычных снарядов, раскрывая синергию Accelerating + SpeedUp
            if (ApplyCommonModifierAI(maxAccelSpeed: 42f, accelFactor: 1.045f) || Main.dedServ) return;

            float speedRatio = Math.Clamp(Projectile.velocity.Length() / 20f, 0.5f, 3.0f);
            Color glow = Color.Lerp(new Color(100, 255, 140), new Color(255, 255, 120), (speedRatio - 0.5f) / 2.5f);

            Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.TerraBlade, -Projectile.velocity * 0.1f, 0, glow, 0.9f + speedRatio * 0.35f);
            d.noGravity = true;
        }

        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            base.ModifyHitNPC(target, ref modifiers);
            if (Shot == null || !Shot.ScalesDamageWithSpeed)
                return;

            // Каноничный velocity-scaling из Noita: чем быстрее летит шар, тем безумнее множитель
            float speed = Projectile.velocity.Length();
            float speedMultiplier = 0.6f + (speed * speed) / 140f;
            modifiers.FinalDamage *= Math.Clamp(speedMultiplier, 0.6f, 8.5f);
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            if (_bouncesLeft > 0)
            {
                _bouncesLeft--;
                if (Math.Abs(Projectile.velocity.X - oldVelocity.X) > float.Epsilon)
                    Projectile.velocity.X = -oldVelocity.X * 0.96f;
                if (Math.Abs(Projectile.velocity.Y - oldVelocity.Y) > float.Epsilon)
                    Projectile.velocity.Y = -oldVelocity.Y * 0.96f;

                SoundEngine.PlaySound(SoundID.Item10 with { Pitch = 0.4f, Volume = 0.4f }, Projectile.Center);
                return false;
            }

            return base.OnTileCollide(oldVelocity);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (Shot != null)
            {
                EffectDrawing.DrawNoitaSpellProjectile(
                    Main.spriteBatch,
                    Projectile.Center,
                    Projectile.velocity,
                    TrailPoints,
                    Shot,
                    AiTicks
                );
            }
            return false;
        }
    }
}