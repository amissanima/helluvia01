using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using Terraria.ModLoader;
using Microsoft.Xna.Framework.Graphics;
using helluvia01.Content.Mechanics.TinkerWands.Systems;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.TinkerWands.Projectiles
{
    public class BasicNoitaProjectile : NoitaSpellProjectileBase
    {
        private bool _teleported;

        public override void SetDefaults()
        {
            Projectile.width = 14;
            Projectile.height = 14;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.penetrate = 1;
            Projectile.tileCollide = true;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 60;
        }

        protected override void OnShotInitialized(CompiledShot shot)
        {
            if (shot.SpellId == SpellId.Chainsaw)
            {
                Projectile.width = 34;
                Projectile.height = 34;
                Projectile.penetrate = -1;
                Projectile.tileCollide = false;
                Projectile.usesLocalNPCImmunity = true;
                Projectile.localNPCHitCooldown = 2;
            }
            else if (shot.SpellId == SpellId.SmallTeleportBolt)
            {
                Projectile.friendly = false;
                Projectile.damage = 0;

                if (shot.IsNolla && Projectile.owner == Main.myPlayer)
                {
                    Player owner = Main.player[Projectile.owner];
                    Vector2 toMouse = Main.MouseWorld - owner.Center;
                    float maxDist = 520f;
                    if (toMouse.Length() > maxDist)
                        toMouse = Vector2.Normalize(toMouse) * maxDist;

                    Vector2 originCenter = owner.Center;
                    Projectile.Center = originCenter + toMouse;
                    Projectile.velocity = Vector2.Zero;

                    ExecuteTeleport(originCenter);
                    _teleported = true;
                }
            }
        }

        public override void AI()
        {
            if (Shot == null)
                return;

            ApplyCommonModifierAI();

            var def = SpellRegistry.Get(Shot.SpellId);
            Color color = Shot.IsHeavyVisual ? new Color(235, 45, 65) : (def?.AccentColor ?? Color.White);
            float scale = Shot.IsHeavyVisual ? 1.65f : 1.15f;

            Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.RainbowMk2, -Projectile.velocity * 0.15f, 0, color, scale);
            d.noGravity = true;
        }

        public override void OnKill(int timeLeft)
        {
            if (Shot != null && Shot.SpellId == SpellId.SmallTeleportBolt && !_teleported)
            {
                Player owner = Main.player[Projectile.owner];
                ExecuteTeleport(owner.Center);
                _teleported = true;
            }

            base.OnKill(timeLeft);
        }

        private void ExecuteTeleport(Vector2 originCenter)
        {
            if (Projectile.owner != Main.myPlayer)
                return;

            Player owner = Main.player[Projectile.owner];
            Vector2 targetPos = Projectile.Center - new Vector2(owner.width * 0.5f, owner.height * 0.5f);

            if (targetPos.X < 64 || targetPos.X > (Main.maxTilesX - 4) * 16 ||
                targetPos.Y < 64 || targetPos.Y > (Main.maxTilesY - 4) * 16)
                return;

            if (Collision.SolidCollision(targetPos, owner.width, owner.height))
            {
                Vector2 nudged = targetPos - new Vector2(0f, 32f);
                if (Collision.SolidCollision(nudged, owner.width, owner.height))
                    return;
                targetPos = nudged;
            }

            owner.Teleport(targetPos, TeleportationStyleID.RodOfDiscord);
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, owner.whoAmI, targetPos.X, targetPos.Y, TeleportationStyleID.RodOfDiscord);
            owner.velocity *= 0.25f;
            owner.fallStart = (int)(owner.position.Y / 16f);
            TinkerWandAudio.PlayNollaBlink(owner.Center);

            TinkerWandVisualSystem.SpawnNollaBlinkRift(originCenter, owner.Center);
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