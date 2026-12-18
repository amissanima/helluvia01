using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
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
            Projectile.width = 56;
            Projectile.height = 56;
            Projectile.friendly = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.extraUpdates = 1; // Чтобы на пике скорости не перескакивать тонкие стены
            Projectile.timeLeft = 420;
        }

        protected override void OnShotInitialized(CompiledShot shot)
        {
            _maxDistancePixels = shot.IsAccelerating ? 300f * 16f : 90f * 16f;
            Projectile.timeLeft = shot.IsAccelerating ? 420 : 260;
            TinkerWandAudio.PlayBlackHoleLaunch(Projectile.Center, shot.IsAccelerating);
        }

        public override void AI()
        {
            if (Shot == null)
                return;
            _bhAge++;
            float speedRatio = Math.Clamp(Projectile.velocity.Length() / 22f, 0f, 1f);
            TinkerWandVisualSystem.OnBlackHoleTick(Projectile.Center, speedRatio, Shot.IsAccelerating);

            float speed = Projectile.velocity.Length();
            if (Shot.IsAccelerating && speed > 0.01f)
            {
                float nextSpeed = Math.Min(speed * 1.022f, 22f);
                Projectile.velocity = Vector2.Normalize(Projectile.velocity) * nextSpeed;
                speed = nextSpeed;
            }

            DistanceTraveled += speed;
            if (DistanceTraveled >= _maxDistancePixels)
            {
                Projectile.Kill();
                return;
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                CarveTunnel();
            }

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

            bool carvedAny = false;

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    float dx = x - centerX;
                    float dy = y - centerY;
                    if (dx * dx + dy * dy > CarveRadiusTiles * CarveRadiusTiles + 0.5f)
                        continue;

                    Tile tile = Main.tile[x, y];
                    if (!tile.HasTile)
                        continue;

                    if (Main.tileContainer[tile.TileType] ||
                        TileID.Sets.BasicChest[tile.TileType] ||
                        tile.TileType == TileID.LihzahrdAltar ||
                        !WorldGen.CanKillTile(x, y))
                        continue;

                    WorldGen.KillTile(x, y, fail: false, effectOnly: false, noItem: true);
                    carvedAny = true;
                }
            }

            if (carvedAny && Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendTileSquare(-1, centerX, centerY, CarveRadiusTiles * 2 + 2);
            }
        }

        public override void OnKill(int timeLeft)
        {
            TinkerWandAudio.PlayBlackHoleImplode(Projectile.Center, Shot?.IsAccelerating == true);
            TinkerWandVisualSystem.SpawnBlackHoleImplosion(Projectile.Center, Shot?.IsAccelerating == true);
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