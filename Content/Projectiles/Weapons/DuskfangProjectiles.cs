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
/// Тёмная стрела лука Duskfang (ЛКМ):
/// слегка доворачивает к ближайшим врагам, рисуется с бесшовным теневым GPU-шлейфом.
/// </summary>
public sealed class DuskfangShadowArrow : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 10;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;

    private bool IsSideBonus => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.arrow = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 220;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = false;
    }

    public override void AI()
    {
        _age++;
        DuskfangProfile cfg = Profile?.Duskfang ?? new DuskfangProfile();

        if (_age >= 4 && Projectile.velocity.LengthSquared() > 4f)
        {
            float maxRangeSq = cfg.LmbHomingRangePx * cfg.LmbHomingRangePx;
            NPC? best = null;
            float bestSq = maxRangeSq;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                if (NPCID.Sets.CountsAsCritter[npc.type])
                    continue;

                float dSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
                if (dSq < bestSq && Collision.CanHitLine(Projectile.Center, 4, 4, npc.Center, 4, 4))
                {
                    bestSq = dSq;
                    best = npc;
                }
            }

            if (best != null)
            {
                float speed = Projectile.velocity.Length();
                Vector2 desiredDir = (best.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                Vector2 curDir = Projectile.velocity / speed;
                Vector2 nextDir = Vector2.Lerp(curDir, desiredDir, cfg.LmbHomingLerp).SafeNormalize(curDir);
                Projectile.velocity = nextDir * speed;
            }
        }

        if (_age > 24)
            Projectile.velocity.Y = MathF.Min(18f, Projectile.velocity.Y + 0.08f);

        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.22f, 0.58f, 0.72f));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 5, 6f, 16f,
                new Color(68, 198, 224), Color.White, 0.88f, 5, 10, 0.68f,
                coneAngle: Projectile.rotation + MathHelper.Pi, coneSpread: 0.95f
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawDuskfangShadowArrow(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            IsSideBonus,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Теневой гарпун-клык, выпускаемый в конце ПКМ-рывка Duskfang.
/// </summary>
public sealed class DuskfangHarpoonBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 4;
        Projectile.timeLeft = 64;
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
            Lighting.AddLight(Projectile.Center, new Vector3(0.30f, 0.80f, 0.95f));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.20f, Volume = 0.65f }, target.Center);
            EffectDrawing.SpawnDuskfangDashBurst(target.Center, Projectile.rotation);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawDuskfangHarpoonBolt(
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
/// ПКМ-холдаут лука Duskfang.
/// </summary>
public sealed class DuskfangRmbHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Duskfang.AssetPath;

    private int _holdTicks;
    private bool _released;
    private Vector2 _pressAnchorWorld;
    private float _aimAngle;
    private float _seed;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;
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
        DuskfangProfile cfg = prof?.Duskfang ?? new DuskfangProfile();
        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);

        if (_holdTicks == 0)
        {
            _seed = Projectile.identity * 19.7f + 2.3f;
            Vector2 rawAnchor = new(Projectile.ai[0], Projectile.ai[1]);
            _pressAnchorWorld = ClampToRange(owner.Center, rawAnchor, cfg.MaxDashDistancePx);
            _aimAngle = (_pressAnchorWorld - playerAnchor).SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.05f, Volume = 0.60f }, _pressAnchorWorld);
        }

        _pressAnchorWorld = ClampToRange(owner.Center, _pressAnchorWorld, cfg.MaxDashDistancePx);

        if (owner.whoAmI == Main.myPlayer)
        {
            Vector2 anchorToCursor = Main.MouseWorld - _pressAnchorWorld;
            if (anchorToCursor.LengthSquared() > 14f * 14f)
                _aimAngle = anchorToCursor.ToRotation();
            else
            {
                Vector2 pToC = Main.MouseWorld - playerAnchor;
                if (pToC.LengthSquared() > 4f)
                    _aimAngle = pToC.ToRotation();
            }
        }

        float handAngle = (_pressAnchorWorld - playerAnchor).SafeNormalize(_aimAngle.ToRotationVector2()).ToRotation();
        Vector2 handDir = handAngle.ToRotationVector2();
        owner.ChangeDir(handDir.X >= 0f ? 1 : -1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.itemRotation = MathF.Atan2(handDir.Y * owner.direction, handDir.X * owner.direction);

        float armRot = handAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * owner.direction);

        Projectile.Center = playerAnchor + handDir * 14f;
        Projectile.rotation = handAngle;

        bool rmbHeld = owner.whoAmI == Main.myPlayer && Main.mouseRight;
        if (rmbHeld && !_released)
        {
            Projectile.timeLeft = 2;
            _holdTicks++;
            if (!Main.dedServ)
                Lighting.AddLight(_pressAnchorWorld, new Vector3(0.24f, 0.72f, 0.90f));
        }
        else if (!_released)
        {
            _released = true;
            ExecuteDashAndHarpoon(owner, cfg, prof?.ScreenEffectScale ?? 0.75f);
            Projectile.Kill();
        }
    }

    private static Vector2 ClampToRange(Vector2 origin, Vector2 target, float maxDistPx)
    {
        Vector2 delta = target - origin;
        float lenSq = delta.LengthSquared();
        if (lenSq > maxDistPx * maxDistPx && lenSq > 1f)
            return origin + delta * (maxDistPx / MathF.Sqrt(lenSq));
        return target;
    }

    private void ExecuteDashAndHarpoon(Player owner, DuskfangProfile cfg, float screenScale)
    {
        if (owner.whoAmI == Main.myPlayer)
        {
            if (!owner.CheckMana(cfg.RmbManaCost, pay: true))
                return;
            owner.manaRegenDelay = (int)owner.maxRegenDelay;

            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
                owner,
                owner.HeldItem,
                cfg.RmbCooldownTicks,
                cfg.DashCooldownKey
            );
            owner.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.DashCooldownKey,
                resolvedCd,
                readyLabel: cfg.DashReadyLabel,
                readyColor: new Color(110, 232, 240),
                readySound: SoundID.Item122 with { Pitch = 0.45f, Volume = 0.55f }
            );
        }

        int harpoonDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.HarpoonDamageMultiplier));
        owner.GetModPlayer<TenebrisHarpoonDashPlayer>().TriggerMinaDashToAnchorAndFire(
            targetAnchorWorld: _pressAnchorWorld,
            harpoonFireAngle: _aimAngle,
            maxDashDistancePx: cfg.MaxDashDistancePx,
            avgDashSpeedPxPerTick: cfg.DashAvgSpeedPxPerTick,
            easeInPower: cfg.DashEaseInPower,
            harpoonDamage: harpoonDmg,
            harpoonKnockback: Projectile.knockBack * 1.4f,
            harpoonSpeed: cfg.HarpoonSpeed,
            sourceItemType: SourceItemType,
            weaponScreenScale: screenScale,
            harpoonProjectileType: ModContent.ProjectileType<DuskfangHarpoonBolt>(),
            fxScale: 0.55f
        );
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        DuskfangProfile cfg = prof?.Duskfang ?? new DuskfangProfile();
        Texture2D bowTex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.37f;
        Vector2 origin = bowTex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        EffectDrawing.DrawDuskfangRangeBoundaryRing(Main.spriteBatch, owner.Center, cfg.MaxDashDistancePx);
        EffectDrawing.DrawTenebrisLaserTelegraph(
            Main.spriteBatch,
            CustomBowWeapon.GetPlayerVisualAnchor(owner),
            _pressAnchorWorld,
            _aimAngle,
            _holdTicks,
            _seed
        );

        Main.EntitySpriteDraw(bowTex, screenPos, null, lightColor, Projectile.rotation, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, Projectile.rotation, origin, scale, fx, 0);
        }

        return false;
    }
}
