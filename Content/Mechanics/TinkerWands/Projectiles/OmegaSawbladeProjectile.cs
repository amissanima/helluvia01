using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Particles;
using helluvia01.Content.Mechanics.TinkerWands.Systems;

namespace helluvia01.Content.Mechanics.TinkerWands.Projectiles
{
    public class OmegaSawbladeProjectile : NoitaSpellProjectileBase
    {
        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.LightDisc;

        private const int StateChannel = 0;
        private const int StateLunge = 1;
        private const int StateReturn = 2;

        private ref float State => ref Projectile.ai[0];
        private ref float Timer => ref Projectile.ai[1];
        private Vector2 _lastMoveDir = Vector2.UnitX;

        public bool IsChanneling => State == StateChannel;

        public override void SetDefaults()
        {
            Projectile.width = 76;
            Projectile.height = 76;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 600;
            Projectile.scale = 1.9f;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 4;
        }

        protected override void OnShotInitialized(CompiledShot shot)
        {
            State = StateChannel;
            Timer = 0;
            Projectile.velocity = Vector2.Zero;
            TinkerWandAudio.PlayOmegaSawCast(Projectile.Center);
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead)
            {
                Projectile.Kill();
                return;
            }

            Projectile.rotation += State == StateReturn ? 0.9f : 0.5f;

            if (State == StateChannel)
            {
                Projectile.timeLeft = 180;
                Timer++;

                bool holdingLmb = Projectile.owner != Main.myPlayer || Main.mouseLeft;
                bool hasWandMana = owner.HeldItem?.ModItem is ITinkerWandHost wandHost && wandHost.TryConsumeChannelMana(0.45f);

                if (holdingLmb && hasWandMana)
                {
                    if (Projectile.owner == Main.myPlayer)
                    {
                        Vector2 toMouse = Main.MouseWorld - Projectile.Center;
                        float dist = toMouse.Length();
                        if (dist > 8f)
                            _lastMoveDir = toMouse / dist;

                        // Четкое следование за курсором без перелета и орбиты
                        Projectile.velocity = dist < 4f
                            ? Vector2.Zero
                            : toMouse * 0.35f;

                        if (Projectile.velocity.Length() > 32f)
                            Projectile.velocity = Vector2.Normalize(Projectile.velocity) * 32f;

                        Projectile.netUpdate = true;
                    }
                }
                else
                {
                    State = StateLunge;
                    Timer = 0;

                    Vector2 lungeDir = _lastMoveDir.LengthSquared() > 0.1f
                        ? _lastMoveDir
                        : Vector2.Normalize(Projectile.Center - owner.Center);

                    Projectile.velocity = lungeDir * 13f;
                    SoundEngine.PlaySound(SoundID.Item71, Projectile.Center);
                    Projectile.netUpdate = true;
                }
            }
            else if (State == StateLunge)
            {
                Timer++;
                Projectile.velocity *= 0.85f;

                if (Timer >= 15)
                {
                    State = StateReturn;
                    Timer = 0;
                    Vector2 toOwner = Vector2.Normalize(owner.Center - Projectile.Center);
                    Projectile.velocity = toOwner * 18f;
                    Projectile.timeLeft = 75;
                    EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 22, 12f, 26f, new Color(255, 22, 48), Color.White, drag: 0.86f, minLife: 18, maxLife: 30);
                    TinkerWandVisualSystem.OnOmegaSawbladeReturnTrigger(Projectile.Center, toOwner);
                    TinkerWandAudio.PlayOmegaSawReturn(Projectile.Center);
                }
            }
            else if (State == StateReturn)
            {
                Timer++;
                TinkerWandVisualSystem.OnOmegaSawbladeReturnTick(Projectile.Center, owner.Center);

                // 20 тиков жесткого наведения на игрока, затем пролет по прямой (реалистичное окно для уворота)
                if (Timer <= 20)
                {
                    Vector2 desired = Vector2.Normalize(owner.Center - Projectile.Center) * 44f;
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.25f);
                }
                else
                {
                    Projectile.velocity *= 1.03f;
                }

                if (Projectile.Hitbox.Intersects(owner.Hitbox))
                {
                    int selfDamage = Math.Max(350, (int)(owner.statLifeMax2 * 0.55f));
                    string deathMsg = $"{owner.name} was bisected by their own Omega Sawblade.";

                    owner.Hurt(
                        PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral(deathMsg)),
                        selfDamage,
                        Math.Sign(Projectile.velocity.X),
                        dodgeable: false,
                        armorPenetration: 9999f
                    );
                    TinkerWandVisualSystem.OnOmegaSawbladeSelfHit(owner.Center);
                    Projectile.Kill();
                }
            }

            for (int i = 0; i < 2; i++)
            {
                Color dustColor = State == StateReturn ? new Color(255, 25, 45) : new Color(255, 110, 60);
                Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Blood, -Projectile.velocity.X * 0.25f, -Projectile.velocity.Y * 0.25f, 0, dustColor, 1.55f);
                d.noGravity = true;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Player owner = Main.player[Projectile.owner];
            EffectDrawing.DrawNoitaOmegaSawblade(
                Main.spriteBatch,
                Projectile.Center,
                Projectile.velocity,
                Projectile.rotation,
                (int)State,
                Timer,
                owner.Center,
                Shot?.IsHeavyVisual == true,
                Shot?.FriendlyFire == true
            );
            return false;
        }
    }
}