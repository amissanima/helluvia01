using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Players;
using helluvia01.Content.Mechanics.TinkerWands.Systems;
using Terraria.Audio;

namespace helluvia01.Content.Mechanics.TinkerWands.Projectiles
{
    public abstract class NoitaSpellProjectileBase : ModProjectile
    {
        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.AmethystBolt;

        public CompiledShot Shot { get; private set; }

        private bool _triggerFired;
        private int _pierceTriggerCooldown;

        // Поля для Orbit Larpa
        private int _larpaParentWhoAmI = -1;
        private float _larpaAngle;
        private const float LarpaOrbitRadius = 46f;
        private const int NoitaProjectileSoftCap = 380;
        private const int LarpaProjectileSoftCap = 340;
        private int _aiTicks;
        private Vector2 _initialForwardDir = Vector2.UnitX;
        private const int TrailCapacity = 16;
        private readonly Vector2[] _trailHistory = new Vector2[TrailCapacity];
        private int _trailCount;

        protected ReadOnlySpan<Vector2> TrailPoints => new(_trailHistory, 0, _trailCount);
        protected int AiTicks => _aiTicks;

        public void Initialize(CompiledShot shot, int larpaParentWhoAmI = -1, float larpaStartAngle = 0f )
        {
            Shot = shot;
            _larpaParentWhoAmI = larpaParentWhoAmI;
            _larpaAngle = larpaStartAngle;
            Projectile.timeLeft = shot.LifetimeTicks;
            _aiTicks = 0;
            _trailCount = 0;
            if (Projectile.velocity.LengthSquared() > 0.01f)
                _initialForwardDir = Vector2.Normalize(Projectile.velocity);

            if (shot.IsPhasing || shot.IsMatterEater)
                Projectile.tileCollide = false;

            if (shot.IsPiercing && Projectile.friendly)
            {
                Projectile.penetrate = -1;
                Projectile.usesLocalNPCImmunity = true;
                Projectile.localNPCHitCooldown = 6;
            }

            if (shot.IsLarpaCopy)
            {
                Projectile.tileCollide = false;
            }

            OnShotInitialized(shot);

            // Спавним 4 орбитальных копии Orbit Larpa (только для родительского снаряда)
            if (shot.HasOrbitLarpa && !shot.IsLarpaCopy && Projectile.owner == Main.myPlayer &&
                TinkerWandPlayer.CountActiveNoitaProjectiles(Projectile.owner) < LarpaProjectileSoftCap)
            {
                SpawnOrbitLarpaSatellites(shot);
            }
        }

        private void SpawnOrbitLarpaSatellites(CompiledShot parentShot)
        {
            SpellDefinition def = SpellRegistry.Get(parentShot.SpellId);
            if (def?.GetProjectileType == null)
                return;

            int projType = def.GetProjectileType();
            var copyShot = parentShot with
            {
                Damage = Math.Max(1, (int)(parentShot.Damage * 0.55f)),
                HasOrbitLarpa = false,
                IsLarpaCopy = true,
                BurstCount = 1,
                TriggerPayload = new List<CompiledShot>() // Сателлиты не плодят бесконечные триггеры
            };

            int satCount = parentShot.VisualOverloadTier >= 2 ? 6 : 4;
            for (int i = 0; i < satCount; i++)
            {
                float angle = MathHelper.TwoPi * i / satCount;
                Vector2 offset = angle.ToRotationVector2() * LarpaOrbitRadius;
                int idx = Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center + offset,
                    Vector2.Zero,
                    projType,
                    copyShot.Damage,
                    1f,
                    Projectile.owner
                );

                if (idx >= 0 && idx < Main.maxProjectiles && Main.projectile[idx].ModProjectile is NoitaSpellProjectileBase sat)
                {
                    sat.Initialize(copyShot, Projectile.whoAmI, angle);
                }
            }
        }

        protected virtual void OnShotInitialized(CompiledShot shot) { }

        /// <summary>
        /// Вызывается в начале AI() каждого снаряда-наследника: обрабатывает Orbit Larpa, Accelerating и Homing.
        /// Возвращает true, если движение полностью перехвачено (например, сателлит Larpa).
        /// </summary>
        protected bool ApplyCommonModifierAI(float maxAccelSpeed = 34f, float accelFactor = 1.07f)
        {
            if (_pierceTriggerCooldown > 0)
                _pierceTriggerCooldown--;

            if (Shot == null)
                return false;

            // Сателлиты Orbit Larpa крутятся вокруг родительского снаряда
            if (Shot.IsLarpaCopy)
            {
                if (_larpaParentWhoAmI < 0 || _larpaParentWhoAmI >= Main.maxProjectiles || !Main.projectile[_larpaParentWhoAmI].active)
                {
                    Projectile.Kill();
                    return true;
                }

                Projectile parent = Main.projectile[_larpaParentWhoAmI];
                _larpaAngle += 0.22f;
                Projectile.Center = parent.Center + _larpaAngle.ToRotationVector2() * LarpaOrbitRadius;
                Projectile.velocity = parent.velocity;
                return true;
            }

            // Accelerating Shot
            if (Shot.IsAccelerating)
            {
                float speed = Projectile.velocity.Length();
                if (speed > 0.05f)
                {
                    float nextSpeed = Math.Min(speed * accelFactor, maxAccelSpeed);
                    Projectile.velocity = Vector2.Normalize(Projectile.velocity) * nextSpeed;
                }
            }

            // Homing (мягкое, но агрессивное доведение на ближайшего врага в радиусе 520 px)
            if (Shot.IsHoming && Projectile.friendly)
            {
                NPC target = FindClosestEnemy(520f);
                if (target != null)
                {
                    float currentSpeed = Math.Max(8f, Projectile.velocity.Length());
                    Vector2 desired = Vector2.Normalize(target.Center - Projectile.Center) * currentSpeed;
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.14f);
                }
            }
            _aiTicks++;
            int shift = Math.Min(_trailCount, TrailCapacity - 1);
            for (int t = shift; t > 0; t--)
                _trailHistory[t] = _trailHistory[t - 1];
            _trailHistory[0] = Projectile.Center;
            if (_trailCount < TrailCapacity)
                _trailCount++;

            // Ping-Pong Path: резкие колебания туда-обратно
            if (Shot.IsPingPong)
            {
                float wave = MathF.Cos(_aiTicks * 0.35f);
                Projectile.velocity = _initialForwardDir * (Math.Max(6f, Shot.Speed) * wave * 1.4f);
            }

            // Spiral Arc: закручивает траекторию в спираль
            if (Shot.IsSpiralArc)
            {
                Projectile.velocity = Projectile.velocity.RotatedBy(0.14f);
            }

            // Phasing Arc: каждые 14 тиков телепортируется рывком вперед сквозь стены
            if (Shot.IsPhasing && _aiTicks % 14 == 0 && Projectile.velocity.LengthSquared() > 0.1f)
            {
                Vector2 jumpDir = Vector2.Normalize(Projectile.velocity);
                Projectile.Center += jumpDir * 96f;
                for (int i = 0; i < 6; i++)
                {
                    Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.DungeonSpirit, Main.rand.NextVector2Circular(2f, 2f), 0, new Color(120, 190, 255), 1.2f);
                    d.noGravity = true;
                }
            }

            // Boomerang: заворачивает обратно к игроку
            if (Shot.IsBoomerang)
            {
                Player owner = Main.player[Projectile.owner];
                if (owner.active && !owner.dead)
                {
                    Vector2 toOwner = owner.Center - Projectile.Center;
                    if (toOwner.LengthSquared() > 16f)
                        Projectile.velocity += Vector2.Normalize(toOwner) * 0.95f;
                }
            }

            // Chaos Larpa: разбрасывает мини-копии в случайные стороны
            if (Shot.HasChaosLarpa && !Shot.IsLarpaCopy && _aiTicks % 8 == 0 && Projectile.owner == Main.myPlayer &&
                TinkerWandPlayer.CountActiveNoitaProjectiles(Projectile.owner) < LarpaProjectileSoftCap)
            {
                SpawnChaosLarpaBurst();
                if (Shot.VisualOverloadTier >= 1)
                    SpawnChaosLarpaBurst();
            }

            // Matter Eater: любой снаряд прогрызает блоки 3x3 вокруг себя
            if (Shot.IsMatterEater && Main.netMode != NetmodeID.MultiplayerClient)
            {
                EatTilesSmall();
            }

            // Bloodlust: каноничный friendly-fire после короткой задержки (чтобы не бить при вылете из ствола)
            if (Shot.FriendlyFire && _aiTicks > 14 && Projectile.friendly)
            {
                Player owner = Main.player[Projectile.owner];
                if (owner.active && !owner.dead && Projectile.Hitbox.Intersects(owner.Hitbox))
                {
                    int selfDmg = Math.Max(40, Projectile.damage / 3);
                    owner.Hurt(
                        PlayerDeathReason.ByCustomReason(Terraria.Localization.NetworkText.FromLiteral($"{owner.name} succumbed to Bloodlust.")),
                        selfDmg,
                        Math.Sign(Projectile.velocity.X)
                    );
                    Projectile.Kill();
                }
            }

            // Damage Field: пульсирующее поле плазмы вокруг летящего снаряда
            if (Shot.DamageFieldStacks > 0 && _aiTicks % 6 == 0 && Projectile.friendly)
            {
                float fieldRadius = 110f + Math.Min(Shot.DamageFieldStacks, 8) * 14f;
                float fieldRadiusSq = fieldRadius * fieldRadius;

                if (Projectile.owner == Main.myPlayer)
                {
                    int auraDmg = Math.Max(35, (int)(Projectile.damage * (0.28f + Shot.DamageFieldStacks * 0.14f)));
                    foreach (NPC npc in Main.ActiveNPCs)
                    {
                        if (npc.CanBeChasedBy(this) && Vector2.DistanceSquared(Projectile.Center, npc.Center) <= fieldRadiusSq)
                        {
                            if (Shot.AppliesWet)
                                npc.AddBuff(BuffID.Wet, 300);

                            npc.SimpleStrikeNPC(auraDmg, Math.Sign(npc.Center.X - Projectile.Center.X), crit: false, knockBack: 0.5f, damageType: DamageClass.Magic);
                        }
                    }
                }

            }

            return false;
        }

        private NPC FindClosestEnemy(float maxRange)
        {
            NPC best = null;
            float bestDistSq = maxRange * maxRange;

            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!npc.CanBeChasedBy(this))
                    continue;

                float distSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = npc;
                }
            }

            return best;
        }
        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            if (Shot == null)
                return;

            if (Shot.AppliesWet)
                target.AddBuff(BuffID.Wet, 300);

            int totalCrit = Shot.CritChanceBonus;
            bool isWet = Shot.AppliesWet || target.HasBuff(BuffID.Wet);
            if (isWet && Shot.CritOnWetBonus > 0)
                totalCrit += Shot.CritOnWetBonus;

            if (totalCrit <= 0)
                return;

            if (totalCrit >= 100)
            {
                modifiers.SetCrit();
                // Переполнение крита >100% дает супер-крит (канон God Wand из Noita, потолок x13)
                float overflowMult = 1f + Math.Min(totalCrit - 100, 1200) / 100f;
                modifiers.CritDamage *= overflowMult;
            }
            else if (Main.rand.Next(100) < totalCrit)
            {
                modifiers.SetCrit();
            }
        }

        private void SpawnChaosLarpaBurst()
        {
            SpellDefinition def = SpellRegistry.Get(Shot.SpellId);
            if (def?.GetProjectileType == null)
                return;

            var copyShot = Shot with
            {
                Damage = Math.Max(1, (int)(Shot.Damage * 0.45f)),
                LifetimeTicks = Math.Min(Shot.LifetimeTicks, 32),
                HasChaosLarpa = false,
                HasOrbitLarpa = false,
                IsLarpaCopy = true,
                BurstCount = 1,
                TriggerPayload = new List<CompiledShot>()
            };

            Vector2 randDir = Main.rand.NextVector2Unit();
            int idx = Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                Projectile.Center,
                randDir * Math.Max(10f, Shot.Speed),
                def.GetProjectileType(),
                copyShot.Damage,
                1f,
                Projectile.owner
            );

            if (idx >= 0 && idx < Main.maxProjectiles && Main.projectile[idx].ModProjectile is NoitaSpellProjectileBase copy)
                copy.Initialize(copyShot);
        }

        protected void TriggerExplosion()
        {
            if (Shot == null || !Shot.IsExplosive)
                return;

            SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.55f, Pitch = 0.15f }, Projectile.Center);
            Color blastCol = Shot.FriendlyFire ? new Color(245, 24, 52) : new Color(255, 125, 35);
            TinkerWandVisualSystem.SpawnExplosionBurst(Projectile.Center, 95f, blastCol, overloaded: Shot.VisualOverloadTier >= 1);

            for (int i = 0; i < 16; i++)
            {
                Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.Torch, Main.rand.NextVector2Circular(7f, 7f), 0, new Color(255, 130, 50), 1.8f);
                d.noGravity = true;
            }

            if (Projectile.owner != Main.myPlayer)
                return;

            const float radiusSq = 95f * 95f;
            int aoeDmg = Math.Max(30, (int)(Projectile.damage * 0.75f));

            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.CanBeChasedBy(this) && Vector2.DistanceSquared(Projectile.Center, npc.Center) <= radiusSq)
                {
                    npc.SimpleStrikeNPC(aoeDmg, Math.Sign(npc.Center.X - Projectile.Center.X), crit: false, knockBack: 3f, damageType: DamageClass.Magic);
                }
            }
        }

        private void EatTilesSmall()
        {
            int cx = (int)(Projectile.Center.X / 16f);
            int cy = (int)(Projectile.Center.Y / 16f);

            for (int x = cx - 1; x <= cx + 1; x++)
            {
                for (int y = cy - 1; y <= cy + 1; y++)
                {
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

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            TriggerExplosion();
            FireTriggerPayload(Projectile.Center, Projectile.velocity, fromPiercingHit: Shot?.IsPiercing == true);
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            Projectile.Center -= oldVelocity * 0.5f;
            FireTriggerPayload(Projectile.Center, oldVelocity);
            return true;
        }

        public override void OnKill(int timeLeft)
        {
            TriggerExplosion();
            FireTriggerPayload(Projectile.Center, Projectile.velocity);
        }

        protected void FireTriggerPayload(Vector2 origin, Vector2 directionRef, bool fromPiercingHit = false)
        {
            if (Shot == null || Shot.TriggerPayload.Count == 0)
                return;

            // Пробивной триггер (Piercing + Trigger) может срабатывать многократно с защитным КД!
            if (fromPiercingHit)
            {
                if (_pierceTriggerCooldown > 0)
                    return;
                _pierceTriggerCooldown = 6;
            }
            else
            {
                if (_triggerFired)
                    return;
                _triggerFired = true;
            }

            if (Projectile.owner != Main.myPlayer)
                return;

            // Предохранитель от переполнения лимита снарядов Terraria
            if (TinkerWandPlayer.CountActiveNoitaProjectiles(Projectile.owner) >= NoitaProjectileSoftCap)
                return;

            Vector2 baseDir = directionRef.LengthSquared() > 0.01f
                ? Vector2.Normalize(directionRef)
                : Vector2.UnitX;

            TinkerWandVisualSystem.SpawnTriggerBurst(origin, baseDir.ToRotation(), new Color(255, 110, 235));
            TinkerWandAudio.PlayTriggerSnap(origin);
            SpawnCompiledShots(
                Projectile.GetSource_FromThis(),
                Main.player[Projectile.owner],
                origin,
                baseDir,
                Shot.TriggerPayload
            );
        }

        public static void SpawnCompiledShots(
            IEntitySource source,
            Player owner,
            Vector2 origin,
            Vector2 baseDirection,
            IReadOnlyList<CompiledShot> shots)
        {
            // Гарантируем, что SmallTeleportBolt срабатывает первым в блоке — тогда CircleOfVigour спавнится уже в точке приземления!
            var ordered = new List<CompiledShot>(shots);
            ordered.Sort((a, b) =>
            {
                int pa = a.SpellId == SpellId.SmallTeleportBolt ? 0 : 1;
                int pb = b.SpellId == SpellId.SmallTeleportBolt ? 0 : 1;
                return pa.CompareTo(pb);
            });

            foreach (CompiledShot shot in ordered)
            {
                if (TinkerWandPlayer.CountActiveNoitaProjectiles(owner.whoAmI) >= NoitaProjectileSoftCap + 40)
                    break;
                SpellDefinition def = SpellRegistry.Get(shot.SpellId);
                if (def?.GetProjectileType == null)
                    continue;

                int projType = def.GetProjectileType();
                Vector2 spawnPos = (shot.SpawnAtCursor && owner.whoAmI == Main.myPlayer)
                    ? Main.MouseWorld
                    : (shot.SpellId == SpellId.CircleOfVigour ? owner.Center : origin);

                int burst = Math.Max(1, shot.BurstCount);
                for (int b = 0; b < burst; b++)
                {
                    float spreadDeg = shot.SpreadDegrees + (burst > 1 ? 6f : 0f);
                    float spreadRad = MathHelper.ToRadians(Main.rand.NextFloat(-spreadDeg, spreadDeg));
                    Vector2 velocity = baseDirection.RotatedBy(spreadRad) * shot.Speed;

                    int scaledDamage = shot.Damage > 0
                        ? Math.Max(1, (int)(shot.Damage * TinkerWandCrossMod.GetSpellDamageMultiplier()))
                        : 0;
                    int idx = Projectile.NewProjectile(source, spawnPos, velocity, projType, scaledDamage, 2f, owner.whoAmI);
                    if (idx >= 0 && idx < Main.maxProjectiles && Main.projectile[idx].ModProjectile is NoitaSpellProjectileBase noitaProj)
                    {
                        noitaProj.Initialize(shot);
                    }
                }
            }
        }
    }
}