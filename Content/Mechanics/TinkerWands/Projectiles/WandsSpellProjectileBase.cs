using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Players;
using helluvia01.Content.Mechanics.TinkerWands.Systems;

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

        private int _orbitIdentity = -1;
        private NoitaSpellProjectileBase _boundParent;
        protected bool IsOwner => Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers && Projectile.owner == Main.myPlayer && Main.netMode != NetmodeID.Server;
        protected Vector2 InitialAim => _initialForwardDir;
        private bool IsReady => Shot != null && (uint)Projectile.owner < Main.maxPlayers;
        public override bool PreAI()
        {
            if (!IsReady) return false;
            if (!Shot.IsLarpaCopy) return true;
            ApplyCommonModifierAI(); // Copies never channel, teleport, heal or launch another family.
            return false;
        }
        public override bool? CanDamage() => IsReady ? null : false;
        private bool _exploded;
        private CastFamily _family;
        protected Item SourceWand => _family?.Wand;
        protected ITinkerWandHost SourceHost => _family?.Host;

        // Owner-local, shared by every burst, trigger and copy descended from a single cast.
        private sealed class CastFamily(Item wand)
        {
            public readonly Item Wand = wand;
            public readonly ITinkerWandHost Host = wand?.ModItem as ITinkerWandHost;
            private int remaining = 128;
            public bool Reserve(int owner, int cap)
            {
                if (remaining <= 0 || TinkerWandPlayer.CountActiveNoitaProjectiles(owner) >= cap) return false;
                remaining--;
                return true;
            }
        }

        public void Initialize(CompiledShot shot, int larpaParentWhoAmI = -1, float larpaStartAngle = 0f)
        {
            int nodes = WandShotWire.Nodes;
            var safe = WandShotWire.Snapshot(shot, damage => damage, ref nodes);
            if (safe != null)
            {
                if (IsOwner) _family = new CastFamily(Main.player[Projectile.owner]?.HeldItem);
                InitializeSnapshot(safe, larpaParentWhoAmI, larpaStartAngle);
            }
        }

        private void InitializeSnapshot(CompiledShot shot, int parentIndex = -1, float angle = 0f)
        {
            _larpaParentWhoAmI = parentIndex;
            _orbitIdentity = (uint)parentIndex < Main.maxProjectiles ? Main.projectile[parentIndex].identity : -1;
            _larpaAngle = angle;
            var parent = (uint)parentIndex < Main.maxProjectiles ? Main.projectile[parentIndex]?.ModProjectile as NoitaSpellProjectileBase : null;
            _initialForwardDir = Projectile.velocity.SafeNormalize(parent?.InitialAim ?? Vector2.UnitX);
            Configure(shot);
            if (!shot.IsLarpaCopy)
            {
                TinkerWandVisualSystem.SpawnPactSigils(Projectile, shot.PactMarks, _initialForwardDir);
                OnShotInitialized(shot);
            }
            Projectile.netUpdate = true;
            if (IsOwner && Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.SyncProjectile, number: Projectile.whoAmI);

            // Спавним 4 орбитальных копии Orbit Larpa (только для родительского снаряда)
            if (shot.HasOrbitLarpa && !shot.IsLarpaCopy && IsOwner &&
                TinkerWandPlayer.CountActiveNoitaProjectiles(Projectile.owner) < LarpaProjectileSoftCap)
            {
                SpawnOrbitLarpaSatellites(shot);
            }
        }

        private void Configure(CompiledShot shot)
        {
            Shot = shot;
            Projectile.damage = Projectile.originalDamage = shot.Damage;
            Projectile.timeLeft = shot.LifetimeTicks;
            if (shot.IsPhasing || shot.IsMatterEater)
                Projectile.tileCollide = false;

            if (shot.IsPiercing && Projectile.friendly)
            {
                Projectile.penetrate = -1;
                Projectile.usesLocalNPCImmunity = true;
                Projectile.localNPCHitCooldown = 6;
            }

            if (_orbitIdentity >= 0)
            {
                Projectile.tileCollide = false;
            }

            OnShotConfigured(shot);
        }

        protected virtual void OnShotConfigured(CompiledShot shot) { }

        public override void SendExtraAI(BinaryWriter writer)
        {
            if (Shot == null) { writer.Write((ushort)0); return; }
            using var stream = new MemoryStream();
            using var frame = new BinaryWriter(stream);
            frame.Write((byte)1); frame.Write((ushort)Math.Clamp(Projectile.timeLeft, 1, 3600));
            frame.Write(_initialForwardDir.ToRotation()); frame.Write(_orbitIdentity); frame.Write(_larpaAngle); frame.Write(_aiTicks);
            int remaining = WandShotWire.Nodes;
            WandShotWire.Write(frame, Shot, ref remaining);
            writer.Write((ushort)stream.Length);
            writer.Write(stream.GetBuffer(), 0, (int)stream.Length);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            try
            {
                int length = reader.ReadUInt16();
                if (length > WandShotWire.FrameBytes) { for (int i = 0; i < length; i++) reader.ReadByte(); return; }
                var bytes = reader.ReadBytes(length);
                if (bytes.Length != length || length == 0 || (uint)Projectile.owner >= Main.maxPlayers) return;
                if (Shot != null)
                {
                    // Preserve the source damage snapshot on subsequent steering packets.
                    Projectile.damage = Projectile.originalDamage = Projectile.friendly ? Shot.Damage : 0;
                    return;
                }
                using var stream = new MemoryStream(bytes); using var frame = new BinaryReader(stream);
                if (frame.ReadByte() != 1) return;
                int life = frame.ReadUInt16(); float aim = frame.ReadSingle(); int parent = frame.ReadInt32();
                float angle = frame.ReadSingle(); int age = frame.ReadInt32();
                if (life is < 1 or > 3600 || !float.IsFinite(aim) || !float.IsFinite(angle) || parent < -1 || age is < 0 or > 100000) return;
                int remaining = WandShotWire.Nodes;
                var shot = WandShotWire.Read(frame, ref remaining);
                int expectedType = SpellRegistry.Get(shot.SpellId).GetProjectileType();
                bool legacyBasic = this is NoitaSpellProjectile && expectedType == ModContent.ProjectileType<BasicNoitaProjectile>();
                if (stream.Position != length || (!legacyBasic && expectedType != Projectile.type) || parent >= 0 && !shot.IsLarpaCopy) return;
                _initialForwardDir = aim.ToRotationVector2(); _orbitIdentity = parent; _larpaAngle = angle; _aiTicks = age;
                Configure(shot); // Only local projectile fields. Never spawn, heal, teleport, charge or mine on receipt.
                Projectile.timeLeft = life;
                if (!IsOwner && age <= 4 && !shot.IsLarpaCopy)
                    TinkerWandVisualSystem.SpawnPactSigils(Projectile, shot.PactMarks, _initialForwardDir);
            }
            catch (EndOfStreamException) { }
            catch (InvalidDataException) { }
        }

        internal static int CopyDamage(int damage, float fraction) => damage <= 0 ? 0 : Math.Max(1, (int)(damage * fraction));

        private void SpawnOrbitLarpaSatellites(CompiledShot parentShot)
        {
            SpellDefinition def = SpellRegistry.Get(parentShot.SpellId);
            if (def?.GetProjectileType == null)
                return;

            int projType = def.GetProjectileType();
            var copyShot = parentShot with
            {
                Damage = CopyDamage(parentShot.Damage, 0.55f),
                HasChaosLarpa = false,
                HasOrbitLarpa = false,
                IsLarpaCopy = true,
                BurstCount = 1,
                TriggerPayload = new List<CompiledShot>() // Сателлиты не плодят бесконечные триггеры
            };

            int satCount = parentShot.VisualOverloadTier >= 2 ? 6 : 4;
            for (int i = 0; i < satCount; i++)
            {
                if (_family == null || !_family.Reserve(Projectile.owner, LarpaProjectileSoftCap)) break;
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
                    sat._family = _family;
                    sat.InitializeSnapshot(copyShot, Projectile.whoAmI, angle);
                }
            }
        }

        protected virtual void OnShotInitialized(CompiledShot shot) { }

        /// <summary>
        /// Вызывается в начале AI() каждого снаряда-наследника: обрабатывает Orbit Larpa, Accelerating и Homing.
        /// Возвращает true, если движение полностью перехвачено (например, сателлит Larpa).
        /// </summary>
        protected bool ApplyCommonModifierAI(float maxAccelSpeed = 34f, float accelFactor = 1.07f) =>
            ApplyModifiers(true, maxAccelSpeed, accelFactor);

        protected bool ApplyAnchoredModifiers() => ApplyModifiers(false, 0f, 1f);

        private bool ApplyModifiers(bool move, float maxAccelSpeed, float accelFactor)
        {
            if (_pierceTriggerCooldown > 0)
                _pierceTriggerCooldown--;

            if (Shot == null)
                return false;

            // Сателлиты Orbit Larpa крутятся вокруг родительского снаряда
            if (_orbitIdentity >= 0)
            {
                bool Matches(Projectile p) => p != null && p.active && p.owner == Projectile.owner && p.identity == _orbitIdentity &&
                    p.type == Projectile.type && p.whoAmI != Projectile.whoAmI && p.ModProjectile is NoitaSpellProjectileBase mod &&
                    mod.Shot?.IsLarpaCopy == false && (_boundParent == null || ReferenceEquals(mod, _boundParent));
                Projectile parent = (uint)_larpaParentWhoAmI < Main.maxProjectiles ? Main.projectile[_larpaParentWhoAmI] : null;
                if (!Matches(parent))
                {
                    parent = null;
                    if (_boundParent == null)
                        foreach (var candidate in Main.ActiveProjectiles)
                            if (Matches(candidate)) { parent = candidate; _larpaParentWhoAmI = candidate.whoAmI; break; }
                }
                if (parent == null)
                {
                    if (IsOwner) Projectile.Kill(); // Remote spawn packets may arrive out of order.
                    return true;
                }
                _boundParent ??= (NoitaSpellProjectileBase)parent.ModProjectile;
                _larpaAngle += 0.22f;
                Projectile.Center = parent.Center + _larpaAngle.ToRotationVector2() * LarpaOrbitRadius;
                Projectile.velocity = Vector2.Zero;
                move = false;
            }

            // Accelerating Shot
            if (move && Shot.IsAccelerating)
            {
                float speed = Projectile.velocity.Length();
                if (speed > 0.05f)
                {
                    float nextSpeed = Math.Min(speed * accelFactor, maxAccelSpeed);
                    Projectile.velocity = Vector2.Normalize(Projectile.velocity) * nextSpeed;
                }
            }

            // Homing (мягкое, но агрессивное доведение на ближайшего врага в радиусе 520 px)
            if (move && Shot.IsHoming && Projectile.friendly)
            {
                NPC target = FindClosestEnemy(520f);
                if (target != null)
                {
                    float currentSpeed = Math.Max(8f, Projectile.velocity.Length());
                    Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(_initialForwardDir) * currentSpeed;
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
            if (move && Shot.IsPingPong)
            {
                float wave = MathF.Cos(_aiTicks * 0.35f);
                Projectile.velocity = _initialForwardDir * (Math.Max(6f, Shot.Speed) * wave * 1.4f);
            }

            // Spiral Arc: закручивает траекторию в спираль
            if (move && Shot.IsSpiralArc)
            {
                Projectile.velocity = Projectile.velocity.RotatedBy(0.14f);
            }

            // Phasing Arc: каждые 14 тиков телепортируется рывком вперед сквозь стены
            if (move && Shot.IsPhasing && _aiTicks % 14 == 0 && Projectile.velocity.LengthSquared() > 0.1f)
            {
                Vector2 jumpDir = Vector2.Normalize(Projectile.velocity);
                Projectile.Center += jumpDir * 96f;
                for (int i = 0; !Main.dedServ && i < 6; i++)
                {
                    Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.DungeonSpirit, Main.rand.NextVector2Circular(2f, 2f), 0, new Color(120, 190, 255), 1.2f);
                    d.noGravity = true;
                }
            }

            // Boomerang: заворачивает обратно к игроку
            if (move && Shot.IsBoomerang)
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
            if (Shot.HasChaosLarpa && !Shot.IsLarpaCopy && _aiTicks % 8 == 0 && IsOwner &&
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
            if (IsOwner && Shot.FriendlyFire && _aiTicks > 14 && Projectile.friendly)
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
                    return true;
                }
            }

            // Damage Field: пульсирующее поле плазмы вокруг летящего снаряда
            if (Shot.DamageFieldStacks > 0 && _aiTicks % 6 == 0 && Projectile.friendly)
            {
                float fieldRadius = 110f + Math.Min(Shot.DamageFieldStacks, 8) * 14f;
                float fieldRadiusSq = fieldRadius * fieldRadius;

                if (IsOwner)
                {
                    int auraDmg = Math.Max(35, (int)(Projectile.damage * (0.28f + Shot.DamageFieldStacks * 0.14f)));
                    foreach (NPC npc in Main.ActiveNPCs)
                    {
                        if (npc.CanBeChasedBy(this) && Vector2.DistanceSquared(Projectile.Center, npc.Center) <= fieldRadiusSq)
                        {
                            if (Shot.AppliesWet)
                                npc.AddBuff(BuffID.Wet, 300);

                            npc.SimpleStrikeNPC(auraDmg, Math.Sign(npc.Center.X - Projectile.Center.X), crit: false, knockBack: 0.5f, damageType: ModContent.GetInstance<WandDamage>());
                        }
                    }
                }

            }

            return _orbitIdentity >= 0;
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
                Damage = CopyDamage(Shot.Damage, 0.45f),
                LifetimeTicks = Math.Min(Shot.LifetimeTicks, 32),
                HasChaosLarpa = false,
                HasOrbitLarpa = false,
                IsLarpaCopy = true,
                BurstCount = 1,
                TriggerPayload = new List<CompiledShot>()
            };

            if (_family == null || !_family.Reserve(Projectile.owner, LarpaProjectileSoftCap)) return;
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
            {
                copy._family = _family;
                copy.InitializeSnapshot(copyShot);
            }
        }

        protected void TriggerExplosion()
        {
            if (_exploded || Shot == null || !Shot.IsExplosive)
                return;

            _exploded = true;
            Detonate();
        }

        protected virtual void Detonate()
        {
            TinkerWandAudio.PlayExplosion(Projectile.Center, Shot.VisualOverloadTier >= 1);
            Color blastCol = Shot.FriendlyFire ? new Color(245, 24, 52) : new Color(255, 125, 35);
            TinkerWandVisualSystem.SpawnExplosionBurst(Projectile.Center, 95f, blastCol, overloaded: IsOwner && Shot.VisualOverloadTier >= 1);

            for (int i = 0; !Main.dedServ && i < 16; i++)
            {
                Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.Torch, Main.rand.NextVector2Circular(7f, 7f), 0, new Color(255, 130, 50), 1.8f);
                d.noGravity = true;
            }

            if (!IsOwner)
                return;

            const float radiusSq = 95f * 95f;
            int aoeDmg = Math.Max(30, (int)(Projectile.damage * 0.75f));

            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.CanBeChasedBy(this) && Vector2.DistanceSquared(Projectile.Center, npc.Center) <= radiusSq)
                {
                    npc.SimpleStrikeNPC(aoeDmg, Math.Sign(npc.Center.X - Projectile.Center.X), crit: false, knockBack: 3f, damageType: ModContent.GetInstance<WandDamage>());
                }
            }
        }

        private void EatTilesSmall()
        {
            int cx = (int)(Projectile.Center.X / 16f);
            int cy = (int)(Projectile.Center.Y / 16f);

            var edit = new WandTerrain.Batch();
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++) edit.Carve(x, y);
            edit.Sync();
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
            if (!IsOwner || _family == null || Shot == null || Shot.TriggerPayload.Count == 0)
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

            EmitPayload(origin, directionRef.SafeNormalize(InitialAim));
        }

        protected virtual void EmitPayload(Vector2 origin, Vector2 baseDir)
        {
            if (TinkerWandPlayer.CountActiveNoitaProjectiles(Projectile.owner) >= NoitaProjectileSoftCap) return;
            TinkerWandVisualSystem.SpawnTriggerBurst(origin, baseDir.ToRotation(), new Color(255, 110, 235));
            TinkerWandAudio.PlayTriggerSnap(origin);
            SpawnSnapshot(
                Projectile.GetSource_FromThis(),
                Main.player[Projectile.owner],
                origin,
                baseDir,
                Shot.TriggerPayload, _family
            );
        }

        public static void SpawnCompiledShots(
            IEntitySource source,
            Player owner,
            Vector2 origin,
            Vector2 baseDirection,
            IReadOnlyList<CompiledShot> shots)
        {
            if (owner == null || owner.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server || shots == null) return;
            var family = new CastFamily(source is EntitySource_ItemUse itemUse ? itemUse.Item : owner.HeldItem);
            var wandClass = ModContent.GetInstance<WandDamage>();
            var wandDamage = owner.GetTotalDamage(wandClass);
            float crit = owner.GetTotalCritChance(wandClass) + (source is EntitySource_ItemUse use ? use.Item.crit : 0);
            float crossMod = TinkerWandCrossMod.GetSpellDamageMultiplier();
            Func<int, float> scale = d => wandDamage.ApplyTo(d) * crossMod;
            int remaining = WandShotWire.Nodes;
            var snapshot = new List<CompiledShot>();
            for (int i = 0; i < Math.Min(shots.Count, WandShotWire.Nodes) && remaining > 0; i++)
            {
                var shot = WandShotWire.Snapshot(shots[i], scale, ref remaining, crit: (int)crit);
                if (shot != null) snapshot.Add(shot);
            }
            SpawnSnapshot(source, owner, origin, baseDirection, snapshot, family);
        }

        private static void SpawnSnapshot(IEntitySource source, Player owner, Vector2 origin, Vector2 baseDirection,
            IReadOnlyList<CompiledShot> shots, CastFamily family)
        {
            baseDirection = baseDirection.SafeNormalize(Vector2.UnitX);
            // Stable partition: teleport first, preserve deck order for the remaining shots.
            for (int pass = 0; pass < 2; pass++)
                foreach (CompiledShot shot in shots)
                {
                    if ((shot.SpellId == SpellId.SmallTeleportBolt) != (pass == 0)) continue;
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
                        if (!family.Reserve(owner.whoAmI, NoitaProjectileSoftCap)) return;
                        float spreadDeg = shot.SpreadDegrees + (burst > 1 ? 6f : 0f);
                        float spreadRad = MathHelper.ToRadians(Main.rand.NextFloat(-spreadDeg, spreadDeg));
                        Vector2 velocity = baseDirection.RotatedBy(spreadRad) * shot.Speed;

                        int idx = Projectile.NewProjectile(source, spawnPos, velocity, projType, shot.Damage, 2f, owner.whoAmI);
                        if (idx >= 0 && idx < Main.maxProjectiles && Main.projectile[idx].ModProjectile is NoitaSpellProjectileBase noitaProj)
                        {
                            noitaProj._family = family;
                            noitaProj.InitializeSnapshot(shot);
                        }
                    }
                }
        }
    }
}