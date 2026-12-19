using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Players;
using helluvia01.Content.Particles;
using helluvia01.Content.Mechanics.TinkerWands.Systems;

namespace helluvia01.Content.Mechanics.TinkerWands.Projectiles
{
    public class CircleOfVigourProjectile : NoitaSpellProjectileBase
    {
        private const float FieldRadius = 78f;
        private int _maxLife = 120;
        private bool _healedLocalPlayer;

        public override void SetDefaults()
                {
            Projectile.DamageType = ModContent.GetInstance<WandDamage>();
            Projectile.width = 156;
            Projectile.height = 156;
            Projectile.friendly = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 120;
        }

        protected override void OnShotConfigured(CompiledShot shot)
        {
            if (!shot.IsLarpaCopy) Projectile.velocity = Vector2.Zero;
            if (shot.IsNolla) Projectile.timeLeft = 25;
            _maxLife = Math.Max(1, Projectile.timeLeft);
        }

        protected override void OnShotInitialized(CompiledShot shot)
        {
            if (!IsOwner) return;
            var owner = Main.player[Projectile.owner];
            Projectile.Center = owner.Center;
            TryHeal(owner, instant:true);
        }

        public override void AI()
        {
            if (Shot == null || ApplyAnchoredModifiers()) return;
            if (Shot.IsNolla) Projectile.Center = Main.player[Projectile.owner].Center;
            else if (Projectile.timeLeft % 20 == 0 && !Main.dedServ && Main.netMode != NetmodeID.Server)
            {
                // As with self-damage, each target owns its health, not each observing machine.
                Player local = Main.LocalPlayer;
                if (local.active && local.Distance(Projectile.Center) <= FieldRadius) TryHeal(local, instant:false);
            }
            if (Main.dedServ) return;
            // Контур кольца (позже заменим на рунный шейдер в EffectDrawing)
            for (int i = 0; i < 4; i++)
            {
                Vector2 ringPos = Projectile.Center + Main.rand.NextVector2CircularEdge(FieldRadius, FieldRadius);
                Dust d = Dust.NewDustPerfect(ringPos, DustID.TerraBlade, Vector2.Zero, 0, new Color(90, 255, 150), 1.15f);
                d.noGravity = true;
            }
        }

        private void TryHeal(Player player, bool instant)
        {
            if (_healedLocalPlayer || player.dead || player.whoAmI != Main.myPlayer) return;
            var tp = player.GetModPlayer<TinkerWandPlayer>();
            if (tp.CircleOfVigourHealCooldown > 0) return;
            _healedLocalPlayer = true;
            player.Heal(instant ? Math.Max(18, (int)(player.statLifeMax2 * .06f)) : Math.Max(8, (int)(player.statLifeMax2 * .02f)));
            if (instant) TinkerWandAudio.PlayCircleOfVigour(player.Center);
            tp.CircleOfVigourHealCooldown = instant ? 120 : 35;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (Shot != null)
            {
                float progress = 1f - (Projectile.timeLeft / (float)Math.Max(1, _maxLife));
                EffectDrawing.DrawNoitaCircleOfVigour(
                    Main.spriteBatch,
                    Projectile.Center,
                    FieldRadius,
                    progress,
                    Shot.IsNolla
                );
            }
            return false;
        }
    }
}