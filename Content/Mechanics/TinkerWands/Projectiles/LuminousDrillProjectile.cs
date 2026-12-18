using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Particles;
using helluvia01.Content.Mechanics.TinkerWands.Systems;

namespace helluvia01.Content.Mechanics.TinkerWands.Projectiles
{
    public class LuminousDrillProjectile : NoitaSpellProjectileBase
    {
        private float CurrentBeamLength => Shot != null && Shot.IsPingPong ? 540f : 135f;
        private Vector2 _beamDir = Vector2.UnitX;
        private int _maxLife = 8;

        public override void SetDefaults()
        {
            Projectile.width = 20;
            Projectile.height = 20;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 8;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 4;
        }

        protected override void OnShotInitialized(CompiledShot shot)
        {
            TinkerWandVisualSystem.OnLuminousDrillCast(Projectile.Center, _beamDir.ToRotation(), shot.IsPingPong);
            TinkerWandAudio.PlayLuminousDrill(Projectile.Center, shot.IsPingPong);
            _maxLife = Math.Max(4, Projectile.timeLeft);
            _beamDir = Projectile.velocity.LengthSquared() > 0.001f
                ? Vector2.Normalize(Projectile.velocity)
                : Vector2.UnitX;

            Projectile.velocity = Vector2.Zero;

            if (Main.netMode != NetmodeID.MultiplayerClient)
                CarveBeamTiles();
        }

        public override void AI()
        {
            // Временная визуализация луча (заменим на яркий лазерный шейдер в EffectDrawing)
            for (int i = 0; i < 10; i++)
            {
                float t = i / 9f;
                Vector2 pos = Projectile.Center + _beamDir * (CurrentBeamLength * t);
                Dust d = Dust.NewDustPerfect(pos, DustID.UltraBrightTorch, _beamDir * 2f, 0, new Color(90, 245, 255), 1.35f);
                d.noGravity = true;
            }
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            float collisionPoint = 0f;
            Vector2 endPoint = Projectile.Center + _beamDir * CurrentBeamLength;
            return Collision.CheckAABBvLineCollision(
                targetHitbox.TopLeft(),
                targetHitbox.Size(),
                Projectile.Center,
                endPoint,
                22f,
                ref collisionPoint
            );
        }

        private void CarveBeamTiles()
        {
            for (float dist = 16f; dist <= CurrentBeamLength; dist += 14f)
            {
                Vector2 point = Projectile.Center + _beamDir * dist;
                int tx = (int)(point.X / 16f);
                int ty = (int)(point.Y / 16f);

                for (int ox = -1; ox <= 1; ox++)
                {
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        int x = tx + ox;
                        int y = ty + oy;
                        if (x < 4 || x >= Main.maxTilesX - 4 || y < 4 || y >= Main.maxTilesY - 4)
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
                    }
                }
            }
        }

        public override void OnKill(int timeLeft)
        {
            Vector2 beamTip = Projectile.Center + _beamDir * CurrentBeamLength;
            FireTriggerPayload(beamTip, _beamDir);
        }
        public override bool PreDraw(ref Color lightColor)
        {
            if (Shot != null)
            {
                float lifeProgress = 1f - (Projectile.timeLeft / (float)Math.Max(1, _maxLife));
                EffectDrawing.DrawNoitaLuminousDrill(
                    Main.spriteBatch,
                    Projectile.Center,
                    _beamDir.ToRotation(),
                    CurrentBeamLength,
                    lifeProgress,
                    Shot.IsPingPong,
                    Shot.IsHeavyVisual || Shot.FriendlyFire,
                    Shot.CritChanceBonus > 0
                );
            }
            return false;
        }
    }
}