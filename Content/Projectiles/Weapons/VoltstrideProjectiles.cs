#nullable enable
using System;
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
/// Болты арбалета Voltstride:
/// - ai[0] == 0: ЛКМ-болт с хорошим, плавным хомингом (620px);
/// - ai[0] > 0.5f: ПКМ-молниевый болт БЕЗ хоминга (+50% урона, пробивает 3 цели, взрывная электрическая волна)!
/// </summary>
public sealed class VoltstrideBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private bool _configured;
    private float _seed;

    private bool IsStormBolt => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override void AI()
    {
        if (!_configured)
        {
            _configured = true;
            _seed = Projectile.identity * 17.3f + 2.1f;
            if (IsStormBolt)
            {
                Vector2 oldC = Projectile.Center;
                Projectile.width = 18;
                Projectile.height = 18;
                Projectile.Center = oldC;
                Projectile.penetrate = 3;
                Projectile.extraUpdates = 2;
                Projectile.timeLeft = 150;
            }
        }

        _age++;

        // ЛКМ-болт имеет хороший хоминг; ПКМ-молниевый болт СТРОГО БЕЗ хоминга!
        if (!IsStormBolt && _age >= 3 && Projectile.velocity.LengthSquared() > 4f)
        {
            VoltstrideProfile cfg = Profile?.Voltstride ?? new VoltstrideProfile();
            float maxRSq = cfg.LmbHomingRangePx * cfg.LmbHomingRangePx;
            NPC? best = null;
            float bestSq = maxRSq;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                if (NPCID.Sets.CountsAsCritter[npc.type])
                    continue;

                float dSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = npc;
                }
            }

            if (best != null)
            {
                float spd = Projectile.velocity.Length();
                Vector2 desired = (best.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                Vector2 cur = Projectile.velocity / spd;
                Projectile.velocity = Vector2.Lerp(cur, desired, cfg.LmbHomingLerp).SafeNormalize(cur) * spd;
            }
        }

        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, IsStormBolt ? new Vector3(0.45f, 1.25f, 1.55f) : new Vector3(0.24f, 0.85f, 1.10f));
            if (IsStormBolt && Main.rand.NextBool(2))
            {
                ParticleSystem.Spawn(
                    EffectDrawing.StormNeedleParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
                    -Projectile.velocity * 0.14f + Main.rand.NextVector2Circular(3f, 3f),
                    scaleMult: Main.rand.NextFloat(0.60f, 1.15f),
                    lifetimeOverride: 11
                );
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (IsStormBolt)
        {
            VoltstrideProfile cfg = Profile?.Voltstride ?? new VoltstrideProfile();
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item94 with { Pitch = 0.25f, Volume = 0.78f }, target.Center);
                EffectDrawing.SpawnVoltstrideStormImpact(target.Center, cfg.StormBoltShockRadiusPx);
            }
        }
        else if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 5, 7f, 18f, new Color(78, 224, 255), Color.White, 0.88f, 5, 11, 0.72f);
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (IsStormBolt && !Main.dedServ)
        {
            VoltstrideProfile cfg = Profile?.Voltstride ?? new VoltstrideProfile();
            EffectDrawing.SpawnVoltstrideStormImpact(Projectile.Center, cfg.StormBoltShockRadiusPx * 0.75f);
        }
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawVoltstrideBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            IsStormBolt,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// ЛКМ-холдаут тактического арбалета Voltstride (0.40с натяжение -> хоминг-болт).
/// </summary>
public sealed class VoltstrideHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Voltstride.AssetPath;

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
        VoltstrideProfile cfg = prof?.Voltstride ?? new VoltstrideProfile();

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

        _ticks++;
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
        if (_ticks >= reqTicks)
        {
            Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 28f;
            if (owner.whoAmI == Main.myPlayer)
            {
                int finalDmg = Projectile.damage;
                float finalKb = Projectile.knockBack;

                CrossbowPlayer cb = owner.GetModPlayer<CrossbowPlayer>();
                bool foundAmmo;
                cb.AllowBoltConsumptionNow = true;
                try
                {
                    foundAmmo = owner.PickAmmo(owner.HeldItem, out _, out _, out int pDmg, out float pKb, out _, dontConsume: false);
                    if (foundAmmo) { finalDmg = Math.Max(1, pDmg); finalKb = pKb; }
                }
                finally { cb.AllowBoltConsumptionNow = false; }

                if (foundAmmo)
                {
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        muzzle,
                        aimDir * cfg.LmbBoltSpeed,
                        ModContent.ProjectileType<VoltstrideBolt>(),
                        finalDmg,
                        finalKb,
                        owner.whoAmI,
                        ai0: 0f,
                        ai1: 0f,
                        ai2: SourceItemType
                    );
                }
            }

            if (!owner.mount.Active)
            {
                Vector2 kick = -aimDir * 1.8f;
                if (owner.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
                owner.velocity += kick;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = 0.25f, Volume = 0.85f }, muzzle);
                SoundEngine.PlaySound(SoundID.Item94 with { Pitch = 0.45f, Volume = 0.48f }, muzzle);
                EffectDrawing.SpawnVoltstrideLmbMuzzle(muzzle, _aimAngle);
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 3.8f, 9f, 6, 950f, "VoltstrideLmb", owner.HeldItem, prof?.ScreenEffectScale ?? 0.92f);
            }

            _fired = true;
            _recoveryTicks = 5;
            return;
        }

        bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;
        if (!lmbHeld)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        VoltstrideProfile cfg = prof?.Voltstride ?? new VoltstrideProfile();
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);
        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * 0.94f, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            EffectDrawing.DrawVoltstrideChargeVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, Projectile.identity * 13.1f);
        }

        return false;
    }
}
