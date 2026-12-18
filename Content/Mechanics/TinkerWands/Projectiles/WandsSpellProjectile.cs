using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.TinkerWands.Projectiles
{
    public class NoitaSpellProjectile : ModProjectile
    {
        // Безопасная ванильная заглушка, чтобы сразу компилировалось без PNG
        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.AmethystBolt;

        private CompiledShot _shot;
        private bool _triggerFired;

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

        public void Initialize(CompiledShot shot)
        {
            _shot = shot;
            Projectile.timeLeft = shot.LifetimeTicks;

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

                // Если на телепорте висит Nolla — мгновенно сдвигаем точку срабатывания к курсору (с защитой стен)
                if (shot.IsNolla && Projectile.owner == Main.myPlayer)
                {
                    Player owner = Main.player[Projectile.owner];
                    Vector2 toMouse = Main.MouseWorld - owner.Center;
                    float maxDist = 480f;
                    if (toMouse.Length() > maxDist)
                        toMouse = Vector2.Normalize(toMouse) * maxDist;

                    Projectile.Center = owner.Center + toMouse;
                    Projectile.velocity = Vector2.Zero;
                }
            }
        }

        public override void AI()
        {
            if (_shot == null)
                return;

            if (_shot.IsAccelerating)
            {
                float speed = Projectile.velocity.Length();
                float nextSpeed = Math.Min(speed * 1.08f, 34f);
                if (speed > 0.05f)
                    Projectile.velocity = Vector2.Normalize(Projectile.velocity) * nextSpeed;
            }

            SpawnPlaceholderVisuals();
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            FireTriggerPayload(Projectile.Center, Projectile.velocity);
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            // Немного откатываем позицию назад от стены, чтобы телепорт/триггер не застрял в блоке
            Projectile.Center -= oldVelocity * 0.5f;
            FireTriggerPayload(Projectile.Center, oldVelocity);
            return true;
        }

        public override void OnKill(int timeLeft)
        {
            if (_shot == null)
                return;

            if (_shot.SpellId == SpellId.SmallTeleportBolt)
            {
                ExecuteTeleport();
            }

            FireTriggerPayload(Projectile.Center, Projectile.velocity);
        }

        private void ExecuteTeleport()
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
            owner.fallStart = (int)(owner.position.Y / 16f);
            SoundEngine.PlaySound(SoundID.Item8, owner.Center);
        }

        private void FireTriggerPayload(Vector2 origin, Vector2 directionRef)
        {
            if (_triggerFired || _shot == null || _shot.TriggerPayload.Count == 0)
                return;

            _triggerFired = true;
            if (Projectile.owner != Main.myPlayer)
                return;

            Vector2 baseDir = directionRef.LengthSquared() > 0.01f
                ? Vector2.Normalize(directionRef)
                : Vector2.UnitX;

            SpawnCompiledShots(
                Projectile.GetSource_FromThis(),
                Main.player[Projectile.owner],
                origin,
                baseDir,
                _shot.TriggerPayload
            );
        }

        public static void SpawnCompiledShots(
            IEntitySource source,
            Player owner,
            Vector2 origin,
            Vector2 baseDirection,
            IReadOnlyList<CompiledShot> shots)
        {
            int projType = ModContent.ProjectileType<NoitaSpellProjectile>();

            foreach (CompiledShot shot in shots)
            {
                float spreadRad = MathHelper.ToRadians(Main.rand.NextFloat(-shot.SpreadDegrees, shot.SpreadDegrees));
                Vector2 velocity = baseDirection.RotatedBy(spreadRad) * shot.Speed;

                int idx = Projectile.NewProjectile(source, origin, velocity, projType, shot.Damage, 2f, owner.whoAmI);
                if (idx >= 0 && idx < Main.maxProjectiles && Main.projectile[idx].ModProjectile is NoitaSpellProjectile noitaProj)
                {
                    noitaProj.Initialize(shot);
                }
            }
        }

        private void SpawnPlaceholderVisuals()
        {
            // Точка интеграции: позже заменим на рендер и шейдеры через EffectDrawing
            var def = SpellRegistry.Get(_shot.SpellId);
            Color color = _shot.IsHeavyVisual ? new Color(235, 45, 65) : (def?.AccentColor ?? Color.White);
            float scale = _shot.IsHeavyVisual ? 1.65f : 1.15f;

            Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.RainbowMk2, -Projectile.velocity * 0.15f, 0, color, scale);
            d.noGravity = true;
        }

        public override bool PreDraw(ref Color lightColor) => false;
    }
}