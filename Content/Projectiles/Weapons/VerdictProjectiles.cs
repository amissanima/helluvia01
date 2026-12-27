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
/// Обычный ЛКМ-болт арбалета Verdict (когда за спиной 0–4 святых болтов).
/// </summary>
public sealed class VerdictHolyBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override void AI()
    {
        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(1.0f, 0.86f, 0.44f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawVerdictStandardBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Почти-хитскан луч святого света Verdict (при 5/5 святых болтах за спиной):
/// наносит ровно 2 быстрых тика урона по всей линии выстрела, НЕ тратя святые болты!
/// </summary>
public sealed class VerdictJudgmentBeam : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private int _age;
    private Vector2 _startWorld;
    private Vector2 _endWorld;
    private float _aimAngle;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 10;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        VerdictProfile cfg = Profile?.Verdict ?? new VerdictProfile();
        int secondTick = Math.Max(3, cfg.BeamSecondTickDelay);

        if (_age == 0)
        {
            _startWorld = Projectile.Center;
            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();
            Vector2 dir = _aimAngle.ToRotationVector2();
            _endWorld = ResolveBeamEnd(_startWorld, dir, cfg.BeamRangePx);
            Projectile.timeLeft = secondTick + 3;

            DealBeamTickDamage(cfg, tickIndex: 1);

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnVerdictJudgmentBeam(_startWorld, _endWorld, _aimAngle);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.45f, Volume = 0.85f }, _startWorld);
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.35f, Volume = 0.72f }, _startWorld);
            }
        }
        else if (_age == secondTick)
        {
            DealBeamTickDamage(cfg, tickIndex: 2);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.55f, Volume = 0.60f }, _startWorld);
        }

        _age++;
    }

    private static Vector2 ResolveBeamEnd(Vector2 start, Vector2 dir, float maxLenPx)
    {
        const float step = 16f;
        int steps = (int)(maxLenPx / step);
        Vector2 cur = start;
        for (int i = 1; i <= steps; i++)
        {
            Vector2 next = start + dir * (i * step);
            Point tile = next.ToTileCoordinates();
            if (WorldGen.InWorld(tile.X, tile.Y, 2) && WorldGen.SolidTile(tile.X, tile.Y))
                return next;
            cur = next;
        }
        return cur;
    }

    private void DealBeamTickDamage(VerdictProfile cfg, int tickIndex)
    {
        if (Projectile.owner != Main.myPlayer)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * (tickIndex == 1 ? 0.82f : 0.88f)));
        int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);
        float dummy = 0f;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!Collision.CheckAABBvLineCollision(npc.position, npc.Size, _startWorld, _endWorld, cfg.BeamHitWidthPx, ref dummy))
                continue;

            bool crit = Main.rand.Next(100) < critChance;
            int hitDir = npc.Center.X >= _startWorld.X ? 1 : -1;
            owner.ApplyDamageToNPC(npc, dmg, Projectile.knockBack * 0.65f, hitDir, crit, DamageClass.Ranged);

            if (!Main.dedServ)
                ParticleSystem.SpawnBurst(EffectDrawing.VerdictGoldSparkParticle, npc.Center, 5, 2.5f, 10f, 0.55f, 1.05f);
        }
    }

    public override bool PreDraw(ref Color lightColor) => false;
}

/// <summary>
/// ЛКМ-холдаут святого арбалета Verdict.
/// </summary>
public sealed class VerdictHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Verdict.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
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
        VerdictProfile cfg = prof?.Verdict ?? new VerdictProfile();
        bool isFullBeamMode = owner.GetModPlayer<VerdictPlayer>().IsFull5Bolts;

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
        if (!Main.dedServ && _ticks % 4 == 0)
        {
            Vector2 mz = Projectile.Center + aimDir * 28f;
            Vector2 off = Main.rand.NextVector2CircularEdge(46f, 46f);
            ParticleSystem.Spawn(
                EffectDrawing.VerdictGoldSparkParticle,
                mz + off,
                -off * 0.14f,
                scaleMult: Main.rand.NextFloat(0.55f, isFullBeamMode ? 1.25f : 0.95f),
                lifetimeOverride: 10
            );
        }
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
        if (_ticks >= reqTicks)
        {
            Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 28f;
            if (owner.whoAmI == Main.myPlayer)
            {
                if (isFullBeamMode)
                {
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        muzzle,
                        aimDir,
                        ModContent.ProjectileType<VerdictJudgmentBeam>(),
                        Projectile.damage,
                        Projectile.knockBack,
                        owner.whoAmI,
                        ai0: 0f,
                        ai1: 0f,
                        ai2: SourceItemType
                    );
                }
                else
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
                            aimDir * cfg.BoltSpeed,
                            ModContent.ProjectileType<VerdictHolyBolt>(),
                            finalDmg,
                            finalKb,
                            owner.whoAmI,
                            ai0: 0f,
                            ai1: 0f,
                            ai2: SourceItemType
                        );
                    }
                }
            }

            if (!owner.mount.Active)
            {
                Vector2 kick = -aimDir * (isFullBeamMode ? 2.8f : 1.6f);
                if (owner.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
                owner.velocity += kick;
            }

            if (!Main.dedServ)
            {
                if (!isFullBeamMode)
                {
                    SoundEngine.PlaySound(SoundID.Item5 with { Pitch = 0.25f, Volume = 0.85f }, muzzle);
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 0.55f }, muzzle);
                    EffectDrawing.SpawnVerdictLmbMuzzle(muzzle, _aimAngle);
                }
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, isFullBeamMode ? 5.6f : 3.4f, 10f, 7, 1050f, "VerdictShot", owner.HeldItem, prof?.ScreenEffectScale ?? 0.92f);
            }

            _fired = true;
            _recoveryTicks = 6;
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
        VerdictProfile cfg = prof?.Verdict ?? new VerdictProfile();
        bool isFullBeamMode = owner.GetModPlayer<VerdictPlayer>().IsFull5Bolts;
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);
        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * 0.95f, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            EffectDrawing.DrawVerdictChargeVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, isFullBeamMode, Projectile.identity * 19.3f, Main.GameViewMatrix.TransformationMatrix);
        }

        return false;
    }
}
