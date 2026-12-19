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
        private bool _returnShown;
        private Vector2 _lastMoveDir = Vector2.UnitX;

        internal bool ChannelsFrom(Item wand) => SourceHost != null && ReferenceEquals(SourceWand, wand) && ReferenceEquals(SourceHost, wand.ModItem);
        public bool IsChanneling => Shot != null && !Shot.IsLarpaCopy && State == StateChannel;

        public override void SetDefaults()
        {
            Projectile.width = 76;
            Projectile.height = 76;
            Projectile.friendly = true;
            Projectile.DamageType = ModContent.GetInstance<WandDamage>();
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
            _lastMoveDir = InitialAim;
            Projectile.velocity = Vector2.Zero;
            TinkerWandAudio.PlayOmegaSawCast(Projectile.Center);
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead || IsOwner && !ChannelsFrom(owner.HeldItem))
            {
                Projectile.Kill();
                return;
            }

            if (ApplyAnchoredModifiers()) return;
            Projectile.rotation += State == StateReturn ? 0.9f : 0.5f;

            if (State == StateChannel)
            {
                Projectile.timeLeft = 180;
                Timer++;

                if (IsOwner)
                {
                    if (Main.mouseLeft && SourceHost.TryConsumeChannelMana(0.45f))
                    {
                        Vector2 toMouse = Main.MouseWorld - Projectile.Center;
                        float dist = toMouse.Length();
                        if (dist > 8f) _lastMoveDir = toMouse / dist;
                        Projectile.velocity = dist < 4f ? Vector2.Zero : toMouse * 0.35f;
                        if (Projectile.velocity.LengthSquared() > 32f * 32f) Projectile.velocity = _lastMoveDir * 32f;
                        if ((int)Timer % 6 == 0) Projectile.netUpdate = true;
                    }
                    else
                    {
                        State = StateLunge;
                        Timer = 0;
                        Projectile.velocity = _lastMoveDir * 13f;
                        SoundEngine.PlaySound(SoundID.Item71, Projectile.Center);
                        Projectile.netUpdate = true;
                    }
                }
            }
            else if (State == StateLunge)
            {
                Timer++;
                Projectile.velocity *= 0.85f;

                if (Timer >= 15 && IsOwner)
                {
                    State = StateReturn;
                    Timer = 0;
                    Vector2 toOwner = (owner.Center - Projectile.Center).SafeNormalize(-_lastMoveDir);
                    Projectile.velocity = toOwner * 18f;
                    Projectile.timeLeft = 75;
                    Projectile.netUpdate = true;
                }
            }
            else if (State == StateReturn)
            {
                Timer++;
                if (IsOwner) TinkerWandVisualSystem.OnOmegaSawbladeReturnTick(Projectile.Center, owner.Center);

                // 20 тиков жесткого наведения на игрока, затем пролет по прямой (реалистичное окно для уворота)
                if (Timer <= 20)
                {
                    Vector2 desired = (owner.Center - Projectile.Center).SafeNormalize(-_lastMoveDir) * 44f;
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.25f);
                }
                else
                {
                    Projectile.velocity *= 1.03f;
                }

                if (IsOwner && Projectile.Hitbox.Intersects(owner.Hitbox))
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

            if (Main.dedServ) return;
            if (State == StateReturn && !_returnShown)
            {
                _returnShown = true;
                EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 22, 12f, 26f, new Color(255, 22, 48), Color.White, drag: 0.86f, minLife: 18, maxLife: 30);
                if (IsOwner) TinkerWandVisualSystem.OnOmegaSawbladeReturnTrigger(Projectile.Center, (owner.Center - Projectile.Center).SafeNormalize(-_lastMoveDir));
                TinkerWandAudio.PlayOmegaSawReturn(Projectile.Center);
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