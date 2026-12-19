using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Systems;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.TinkerWands.Projectiles
{
    public class BlackHoleProjectile : NoitaSpellProjectileBase
    {
        private const int CarveRadiusTiles = 3; // Диаметр тоннеля ~7 тайлов

        private ref float DistanceTraveled => ref Projectile.ai[0];
        private float _maxDistancePixels = 90f * 16f;
        private int _bhAge;

        public override void SetDefaults()
                {
            Projectile.DamageType = ModContent.GetInstance<WandDamage>();
            Projectile.width = 56;
            Projectile.height = 56;
            Projectile.friendly = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.extraUpdates = 1; // Чтобы на пике скорости не перескакивать тонкие стены
            Projectile.timeLeft = 420;
        }

        protected override void OnShotConfigured(CompiledShot shot)
        {
            _maxDistancePixels = shot.IsAccelerating ? 300f * 16f : 90f * 16f;
        }

        protected override void OnShotInitialized(CompiledShot shot)
        {
            TinkerWandAudio.PlayBlackHoleLaunch(Projectile.Center, shot.IsAccelerating);
        }

        public override void AI()
        {
            if (Shot == null)
                return;
            _bhAge++;
            float speedRatio = Math.Clamp(Projectile.velocity.Length() / 22f, 0f, 1f);
            if (IsOwner) TinkerWandVisualSystem.OnBlackHoleTick(Projectile.Center, speedRatio, Shot.IsAccelerating);

            if (ApplyCommonModifierAI(maxAccelSpeed:22f, accelFactor:1.022f)) return;
            DistanceTraveled += Projectile.velocity.Length();
            if (DistanceTraveled >= _maxDistancePixels)
            {
                Projectile.Kill();
                return;
            }

            if (WandTerrain.CanEdit)
            {
                CarveTunnel();
            }

            if (Main.dedServ) return;
            // Гравитационное втягивание частиц (линзу позже подключим в ScreenPostProcessSystem)
            for (int i = 0; i < 3; i++)
            {
                Vector2 offset = Main.rand.NextVector2CircularEdge(66f, 66f);
                Vector2 vel = -Vector2.Normalize(offset) * Main.rand.NextFloat(4.5f, 8.5f);
                Dust d = Dust.NewDustPerfect(Projectile.Center + offset, DustID.ShadowbeamStaff, vel, 0, new Color(170, 70, 255), 1.45f);
                d.noGravity = true;
            }
        }

        private void CarveTunnel()
        {
            int centerX = (int)(Projectile.Center.X / 16f);
            int centerY = (int)(Projectile.Center.Y / 16f);

            int minX = Math.Max(4, centerX - CarveRadiusTiles);
            int maxX = Math.Min(Main.maxTilesX - 5, centerX + CarveRadiusTiles);
            int minY = Math.Max(4, centerY - CarveRadiusTiles);
            int maxY = Math.Min(Main.maxTilesY - 5, centerY + CarveRadiusTiles);

            var edit = new WandTerrain.Batch();
            for (int x = minX; x <= maxX; x++)
                for (int y = minY; y <= maxY; y++)
                {
                    int dx=x-centerX, dy=y-centerY;
                    if (dx*dx + dy*dy <= CarveRadiusTiles*CarveRadiusTiles) edit.Carve(x,y);
                }
            edit.Sync();
        }

        public override void OnKill(int timeLeft)
        {
            if (Shot == null || Main.dedServ) { base.OnKill(timeLeft); return; }
            TinkerWandAudio.PlayBlackHoleImplode(Projectile.Center, Shot?.IsAccelerating == true);
            if (IsOwner) TinkerWandVisualSystem.SpawnBlackHoleImplosion(Projectile.Center, Shot.IsAccelerating);
            else EffectDrawing.SpawnHoleCollapseLasers(Projectile.Center, Shot.IsAccelerating ? 16 : 9, 150f, Shot.IsAccelerating ? 360f : 240f, 18, 28);
            for (int i = 0; i < 24; i++)
            {
                Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.PurpleTorch, Main.rand.NextVector2Circular(8f, 8f), 0, default, 1.7f);
                d.noGravity = true;
            }

            base.OnKill(timeLeft);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (Shot != null)
            {
                float ratio = Math.Clamp(DistanceTraveled / Math.Max(1f, _maxDistancePixels), 0f, 1f);
                EffectDrawing.DrawNoitaBlackHole(
                    Main.spriteBatch,
                    Projectile.Center,
                    Projectile.velocity,
                    _bhAge,
                    ratio,
                    Shot.IsAccelerating
                );
            }
            return false;
        }
    }
}