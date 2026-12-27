#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Якорный болт-ловушка арбалета Dreadwire:
/// - Макс. кол-во ловушек (5..10) и макс. длина нити (600..975px) растут вместе с прогрессией мира!
/// - В обычном режиме: натянутая бритвенная тетива (+20% урона, вешает уязвимость на врагов);
/// - Во взрывном режиме (ПКМ-переключение): при активации взрывается по радиусу 230px на +30% больше урона!
/// </summary>
public sealed class DreadwireAnchorBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private static int _nextPairId = 1;

    private bool _embedded;
    private int _pairId;
    private bool _isPairLeader;
    private int _partnerWhoAmI = -1;
    private int _wireTickCooldown;
    private float _tripPulse;
    private float _embedAngle;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public bool IsEmbedded => _embedded;
    public int PairId => _pairId;
    public bool IsPairLeader => _pairId > 0 && _isPairLeader;
    public float TripPulse01 => _tripPulse;

    public bool IsExplosiveModeForOwner
    {
        get
        {
            Player owner = Main.player[Projectile.owner];
            return owner.active && owner.TryGetModPlayer(out DreadwirePlayer dp) && dp.IsExplosiveMode;
        }
    }

    public bool TryGetPartner(out DreadwireAnchorBolt? partner)
    {
        if (_partnerWhoAmI >= 0 && _partnerWhoAmI < Main.maxProjectiles)
        {
            Projectile p = Main.projectile[_partnerWhoAmI];
            if (p.active && p.owner == Projectile.owner && p.type == Type
                && p.ModProjectile is DreadwireAnchorBolt other && other.IsEmbedded && other.PairId == _pairId)
            {
                partner = other;
                return true;
            }
        }
        partner = null;
        return false;
    }

    public void TriggerTripPulse() => _tripPulse = 1.0f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
    }

    public override bool? CanDamage() => !_embedded;

    private static bool OwnerStillHasDreadwire(Player owner, int itemType)
    {
        if (!owner.active || owner.dead)
            return false;
        if (owner.HeldItem.type == itemType || Main.mouseItem.type == itemType)
            return true;
        for (int i = 0; i < Main.InventorySlotsTotal; i++)
        {
            if (owner.inventory[i].type == itemType && owner.inventory[i].stack > 0)
                return true;
        }
        return false;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!OwnerStillHasDreadwire(owner, SourceItemType > 0 ? SourceItemType : ModContent.ItemType<Items.Weapons.Dreadwire>()))
        {
            Projectile.Kill();
            return;
        }

        if (_tripPulse > 0f)
            _tripPulse = MathF.Max(0f, _tripPulse - 0.08f);

        if (!_embedded)
        {
            if (Projectile.velocity.LengthSquared() > 0.5f)
            {
                _embedAngle = Projectile.velocity.ToRotation();
                Projectile.rotation = _embedAngle;
            }

            int keep = Math.Min(_trailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _trail[i] = _trail[i - 1];
            _trail[0] = Projectile.Center;
            _trailCount = keep + 1;
            return;
        }

        Projectile.timeLeft = 60;
        Projectile.velocity = Vector2.Zero;
        Projectile.rotation = _embedAngle;

        if (_pairId > 0 && !TryGetPartner(out _))
        {
            Projectile.Kill();
            return;
        }

        if (!Main.dedServ)
        {
            bool exp = IsExplosiveModeForOwner;
            Lighting.AddLight(Projectile.Center, exp ? new Vector3(1.05f, 0.42f, 0.12f) : new Vector3(0.85f, 0.12f, 0.28f));
        }

        if (IsPairLeader && TryGetPartner(out DreadwireAnchorBolt? partnerBolt) && partnerBolt != null)
        {
            if (_wireTickCooldown > 0)
            {
                _wireTickCooldown--;
                return;
            }

            DreadwireProfile cfg = Profile?.Dreadwire ?? new DreadwireProfile();
            bool explosiveMode = IsExplosiveModeForOwner;
            _wireTickCooldown = explosiveMode ? 4 : Math.Max(8, cfg.WireHitTickInterval);

            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 a = Projectile.Center;
                Vector2 b = partnerBolt.Projectile.Center;
                float wireAng = (b - a).ToRotation();
                int normalWireDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.WireDamageMult));
                int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);
                float perTrapVuln = DreadwireTrapNpc.ComputePerTrapBonus(owner, cfg);

                if (explosiveMode)
                {
                    // ВЗРЫВНОЙ РЕЖИМ: проверяем первого врага, пересекшего растяжку -> детонация всей ловушки (+30% урона, 230px)!
                    NPC? triggerNpc = null;
                    for (int i = 0; i < Main.maxNPCs; i++)
                    {
                        NPC npc = Main.npc[i];
                        if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                            continue;

                        float col = 0f;
                        if (Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), a, b, 20f, ref col))
                        {
                            triggerNpc = npc;
                            break;
                        }
                    }

                    if (triggerNpc != null)
                    {
                        DetonateExplosiveTrap(owner, cfg, a, b, triggerNpc.Center, normalWireDmg, critChance, perTrapVuln, partnerBolt);
                        return;
                    }
                }
                else
                {
                    for (int i = 0; i < Main.maxNPCs; i++)
                    {
                        NPC npc = Main.npc[i];
                        if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                            continue;

                        float col = 0f;
                        if (!Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), a, b, 18f, ref col))
                            continue;

                        bool crit = Main.rand.Next(100) < critChance;
                        int hitDir = npc.Center.X >= a.X ? 1 : -1;
                        owner.ApplyDamageToNPC(npc, normalWireDmg, 1.0f, hitDir, crit, DamageClass.Ranged);

                        if (npc.TryGetGlobalNPC(out DreadwireTrapNpc trapDebuff))
                            trapDebuff.ApplyTrapDebuff(_pairId, cfg.DebuffDurationTicks, perTrapVuln);

                        TriggerTripPulse();
                        partnerBolt.TriggerTripPulse();

                        if (!Main.dedServ)
                            EffectDrawing.SpawnDreadwireSnapSpark(npc.Center, wireAng);
                    }
                }
            }
        }
    }

    private void DetonateExplosiveTrap(
        Player owner,
        DreadwireProfile cfg,
        Vector2 anchorA,
        Vector2 anchorB,
        Vector2 triggerCenter,
        int normalWireDmg,
        int critChance,
        float perTrapVuln,
        DreadwireAnchorBolt partnerBolt)
    {
        float radius = cfg.ExplosiveBlastRadiusPx; // 230px!
        float rSq = radius * radius;
        int blastDmg = Math.Max(1, (int)MathF.Round(normalWireDmg * cfg.ExplosiveWireBonusMult)); // +30% больше урона!
        Vector2 mid = (anchorA + anchorB) * 0.5f;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            Vector2 closestTrigger = Vector2.Clamp(triggerCenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
            Vector2 closestMid = Vector2.Clamp(mid, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
            float lineCol = 0f;
            bool inBlast = Vector2.DistanceSquared(triggerCenter, closestTrigger) <= rSq
                || Vector2.DistanceSquared(mid, closestMid) <= (radius * 0.78f) * (radius * 0.78f)
                || Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), anchorA, anchorB, radius * 0.70f, ref lineCol);

            if (!inBlast)
                continue;

            bool crit = Main.rand.Next(100) < critChance;
            int hitDir = npc.Center.X >= triggerCenter.X ? 1 : -1;
            owner.ApplyDamageToNPC(npc, blastDmg, Projectile.knockBack * 1.45f, hitDir, crit, DamageClass.Ranged);

            if (npc.TryGetGlobalNPC(out DreadwireTrapNpc trapDebuff))
                trapDebuff.ApplyTrapDebuff(_pairId, cfg.DebuffDurationTicks, perTrapVuln);
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.15f, Volume = 0.94f }, triggerCenter);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = 0.05f, Volume = 0.85f }, triggerCenter);
            EffectDrawing.SpawnDreadwireExplosiveDetonation(triggerCenter, anchorA, anchorB, radius);

            if (owner.whoAmI == Main.myPlayer)
            {
                float sScale = Profile?.ScreenEffectScale ?? 0.90f;
                WeaponScreenEffectSystem.TriggerFisheye(owner, triggerCenter, -0.22f, 0.62f, 0.18f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, triggerCenter, Vector2.Zero, 6.2f, 10f, 8, 1200f, "DreadwireBlast", owner.HeldItem, sScale);
            }
        }

        // Расходуем взорвавшуюся ловушку (обе половинки)
        partnerBolt.Projectile.Kill();
        Projectile.Kill();
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_embedded)
            return false;

        _embedAngle = oldVelocity.SafeNormalize(Vector2.UnitX).ToRotation();
        Projectile.Center += _embedAngle.ToRotationVector2() * 4f;
        EmbedInTile();
        return false;
    }

    private void EmbedInTile()
    {
        _embedded = true;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.extraUpdates = 0;
        Projectile.timeLeft = 60;

        DreadwireProfile cfg = Profile?.Dreadwire ?? new DreadwireProfile();
        float maxWireLen = DreadwirePlayer.ResolveMaxWireLengthPx(cfg);
        float maxWireSq = maxWireLen * maxWireLen;
        int maxTraps = DreadwirePlayer.ResolveMaxTraps(cfg, IsExplosiveModeForOwner);

        DreadwireAnchorBolt? bestPartner = null;
        float bestDistSq = maxWireSq;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            if (i == Projectile.whoAmI) continue;
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Projectile.owner || p.type != Type) continue;
            if (p.ModProjectile is not DreadwireAnchorBolt other || !other.IsEmbedded || other.PairId > 0)
                continue;

            float dSq = Vector2.DistanceSquared(Projectile.Center, p.Center);
            if (dSq > maxWireSq || dSq < 16f * 16f)
                continue;

            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                bestPartner = other;
            }
        }

        if (bestPartner != null)
        {
            int newId = _nextPairId++;
            _pairId = newId;
            _isPairLeader = true;
            _partnerWhoAmI = bestPartner.Projectile.whoAmI;
            bestPartner._pairId = newId;
            bestPartner._isPairLeader = false;
            bestPartner._partnerWhoAmI = Projectile.whoAmI;

            TriggerTripPulse();
            bestPartner.TriggerTripPulse();
            EnforceMaxTrapPairs(Projectile.owner, maxTraps);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -0.15f, Volume = 0.78f }, Projectile.Center);
                EffectDrawing.SpawnDreadwireSnapSpark((Projectile.Center + bestPartner.Projectile.Center) * 0.5f, (bestPartner.Projectile.Center - Projectile.Center).ToRotation());
            }
        }
        else
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                if (i == Projectile.whoAmI) continue;
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == Projectile.owner && p.type == Type
                    && p.ModProjectile is DreadwireAnchorBolt other && other.IsEmbedded && other.PairId == 0)
                {
                    p.Kill();
                }
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.NPCHit4 with { Pitch = -0.20f, Volume = 0.65f }, Projectile.Center);
        }
    }

    private void EnforceMaxTrapPairs(int owner, int maxTraps)
    {
        var leaders = new List<DreadwireAnchorBolt>(12);
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == owner && p.type == Type
                && p.ModProjectile is DreadwireAnchorBolt b && b.IsEmbedded && b.IsPairLeader)
            {
                leaders.Add(b);
            }
        }

        if (leaders.Count <= maxTraps)
            return;

        leaders.Sort((x, y) => x.PairId.CompareTo(y.PairId));
        int toRemove = leaders.Count - maxTraps;
        for (int r = 0; r < toRemove; r++)
        {
            if (leaders[r].TryGetPartner(out DreadwireAnchorBolt? partner) && partner != null)
                partner.Projectile.Kill();
            leaders[r].Projectile.Kill();
        }
    }

    public static int CountOwnerActiveTrapPairs(int owner)
    {
        int type = ModContent.ProjectileType<DreadwireAnchorBolt>();
        int c = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == owner && p.type == type
                && p.ModProjectile is DreadwireAnchorBolt b && b.IsEmbedded && b.IsPairLeader)
                c++;
        }
        return c;
    }

    public static int CountOwnerAnyAnchors(int owner)
    {
        int type = ModContent.ProjectileType<DreadwireAnchorBolt>();
        int c = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == owner && p.type == type)
                c++;
        }
        return c;
    }

    public static void TrimTrapsToCap(int owner, int maxTraps)
    {
        int type = ModContent.ProjectileType<DreadwireAnchorBolt>();
        var leaders = new List<DreadwireAnchorBolt>(12);
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == owner && p.type == type
                && p.ModProjectile is DreadwireAnchorBolt b && b.IsEmbedded && b.IsPairLeader)
            {
                leaders.Add(b);
            }
        }

        if (leaders.Count <= maxTraps)
            return;

        leaders.Sort((x, y) => x.PairId.CompareTo(y.PairId));
        int toRemove = leaders.Count - maxTraps;
        for (int r = 0; r < toRemove; r++)
        {
            if (leaders[r].TryGetPartner(out DreadwireAnchorBolt? partner) && partner != null)
            {
                if (!Main.dedServ)
                    EffectDrawing.SpawnDreadwireSnapSpark(partner.Projectile.Center, 0f);
                partner.Projectile.Kill();
            }
            if (!Main.dedServ)
                EffectDrawing.SpawnDreadwireSnapSpark(leaders[r].Projectile.Center, 0f);
            leaders[r].Projectile.Kill();
        }
    }

    public static int ClearAllOwnerTraps(Player player)
    {
        int type = ModContent.ProjectileType<DreadwireAnchorBolt>();
        int removedPairs = 0;
        int removedAny = 0;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != player.whoAmI || p.type != type)
                continue;

            if (p.ModProjectile is DreadwireAnchorBolt b && b.IsPairLeader)
                removedPairs++;

            if (!Main.dedServ)
                EffectDrawing.SpawnDreadwireSnapSpark(p.Center, p.rotation);
            p.Kill();
            removedAny++;
        }

        if (removedAny > 0 && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item37 with { Pitch = -0.25f, Volume = 0.85f }, player.Center);
            EffectDrawing.SpawnDreadwireModeToggleRing(player.MountedCenter, toExplosive: false);
            if (player.whoAmI == Main.myPlayer)
            {
                string msg = removedPairs > 0 ? $"Traps Cleared ({removedPairs})" : "Anchors Cleared";
                CombatText.NewText(player.Hitbox, new Color(255, 118, 134), msg, dramatic: false);
            }
        }

        return removedAny;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawDreadwireAnchorBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _embedded,
            _pairId > 0,
            IsExplosiveModeForOwner,
            _tripPulse,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Холдаут арбалета Dreadwire (ЛКМ ставит якорные болты, ПКМ мгновенно переключает режим взрывных ловушек!):
/// Сохраняет поддержку скейлинга натяжения от Attack Speed (BowChargeSpeedSystem)!
/// </summary>
public sealed class DreadwireHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Dreadwire.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.noItems || owner.CCed || owner.HeldItem.type != SourceItemType)
        {
            Projectile.Kill();
            return;
        }

        BowWeaponProfile? prof = Profile;
        DreadwireProfile cfg = prof?.Dreadwire ?? new DreadwireProfile();

        if (_ticks == 0)
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();

        if (!_fired && owner.whoAmI == Main.myPlayer)
        {
            Vector2 toCursor = Main.MouseWorld - CustomBowWeapon.GetPlayerVisualAnchor(owner);
            if (toCursor.LengthSquared() > 4f)
                _aimAngle = toCursor.ToRotation();
        }

        Vector2 aimDir = _aimAngle.ToRotationVector2();
        owner.ChangeDir(aimDir.X >= 0f ? 1 : -1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.itemRotation = MathF.Atan2(aimDir.Y * owner.direction, aimDir.X * owner.direction);

        float armRot = _aimAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * owner.direction);

        Projectile.Center = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 14f;
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_fired)
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
                Projectile.Kill();
            return;
        }

        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
        _ticks++;

        if (_ticks >= reqTicks)
        {
            FireAnchor(owner, cfg, prof);
            _fired = true;
            _recoveryTicks = 6;
            return;
        }

        bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;
        if (!lmbHeld)
            Projectile.Kill();
    }

    private void FireAnchor(Player owner, DreadwireProfile cfg, BowWeaponProfile? prof)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (prof?.MuzzleForwardOffset ?? 28f);

        if (owner.whoAmI == Main.myPlayer)
        {
            int finalDamage = Projectile.damage;
            float finalKb = Projectile.knockBack;

            CrossbowPlayer cbPlayer = owner.GetModPlayer<CrossbowPlayer>();
            bool foundAmmo;
            cbPlayer.AllowBoltConsumptionNow = true;
            try
            {
                foundAmmo = owner.PickAmmo(
                    owner.HeldItem,
                    out _,
                    out _,
                    out int pickedDamage,
                    out float pickedKb,
                    out _,
                    dontConsume: false
                );
                if (foundAmmo)
                {
                    finalDamage = Math.Max(1, pickedDamage);
                    finalKb = pickedKb;
                }
            }
            finally
            {
                cbPlayer.AllowBoltConsumptionNow = false;
            }

            if (!foundAmmo)
                return;

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                aimDir * cfg.AnchorBoltSpeed,
                ModContent.ProjectileType<DreadwireAnchorBolt>(),
                finalDamage,
                finalKb,
                owner.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.10f, Volume = 0.85f }, muzzle);
            EffectDrawing.SpawnDreadwireSnapSpark(muzzle, _aimAngle);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        bool exp = owner.TryGetModPlayer(out DreadwirePlayer dp) && dp.IsExplosiveMode;
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Color tint = exp ? new Color(255, 198, 132) : Color.White;
            Main.EntitySpriteDraw(glowTex, screenPos, null, tint * 0.92f, _aimAngle, origin, scale, fx, 0);
        }

        return false;
    }
}
