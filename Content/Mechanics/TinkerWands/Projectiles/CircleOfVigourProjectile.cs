using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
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

        public override void SetDefaults()
        {
            Projectile.width = 156;
            Projectile.height = 156;
            Projectile.friendly = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 120;
        }

        protected override void OnShotInitialized(CompiledShot shot)
        {
            Projectile.velocity = Vector2.Zero;
            Player owner = Main.player[Projectile.owner];
            Projectile.Center = owner.Center;

            // Даже с Nolla даем короткую 25-тиковую визуальную вспышку кольца, но лечим мгновенно
            if (shot.IsNolla)
                Projectile.timeLeft = 25;

            _maxLife = Math.Max(1, Projectile.timeLeft);

            TryInstantHeal(owner);
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            if (Shot != null && Shot.IsNolla)
            {
                // Приклеиваем вспышку Nolla-хила к игроку, даже если CoV сработал раньше Tele
                Projectile.Center = owner.Center;
            }
            else if (Projectile.timeLeft % 20 == 0)
            {
                foreach (Player p in Main.ActivePlayers)
                {
                    if (!p.dead && p.Distance(Projectile.Center) <= FieldRadius)
                    {
                        var tp = p.GetModPlayer<TinkerWandPlayer>();
                        if (tp.CircleOfVigourHealCooldown <= 0)
                        {
                            p.Heal(Math.Max(8, (int)(p.statLifeMax2 * 0.02f)));
                            tp.CircleOfVigourHealCooldown = 35;
                        }
                    }
                }
            }

            // Контур кольца (позже заменим на рунный шейдер в EffectDrawing)
            for (int i = 0; i < 4; i++)
            {
                Vector2 ringPos = Projectile.Center + Main.rand.NextVector2CircularEdge(FieldRadius, FieldRadius);
                Dust d = Dust.NewDustPerfect(ringPos, DustID.TerraBlade, Vector2.Zero, 0, new Color(90, 255, 150), 1.15f);
                d.noGravity = true;
            }
        }

        private static void TryInstantHeal(Player player)
        {
            if (player.dead || player.whoAmI != Main.myPlayer)
                return;

            var tp = player.GetModPlayer<TinkerWandPlayer>();
            if (tp.CircleOfVigourHealCooldown > 0)
                return;

            int heal = Math.Max(18, (int)(player.statLifeMax2 * 0.06f));
            player.Heal(heal);
            TinkerWandAudio.PlayCircleOfVigour(player.Center);
            tp.CircleOfVigourHealCooldown = 120; // 2 секунды до следующего бурст-хила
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