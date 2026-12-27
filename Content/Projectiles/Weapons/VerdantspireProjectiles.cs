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
/// Травяная длинная быстрая природная стрела (ai[0] == 0) и мощнейший Powershot (ai[0] > 0.5f) лука Verdantspire!
/// </summary>
public sealed class VerdantspireArrow : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private bool _configured;
    private bool _detonated;

    private bool IsPowershot => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 10;
        Projectile.height = 10;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.arrow = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 200;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = false;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override void AI()
    {
        if (!_configured)
        {
            _configured = true;
            if (IsPowershot)
            {
                Vector2 oldCenter = Projectile.Center;
                Projectile.width = 16;
                Projectile.height = 16;
                Projectile.Center = oldCenter;
                Projectile.penetrate = 4;
                Projectile.extraUpdates = 2;
                Projectile.ignoreWater = true;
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
            Lighting.AddLight(Projectile.Center, IsPowershot ? new Vector3(0.45f, 1.30f, 0.58f) : new Vector3(0.24f, 0.85f, 0.42f));
            if (Main.rand.NextBool(IsPowershot ? 1 : 4))
            {
                ParticleSystem.Spawn(
                    IsPowershot && Main.rand.NextBool(3) ? EffectDrawing.VerdantGoldPollenParticle : EffectDrawing.VerdantLeafParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(IsPowershot ? 12f : 5f, IsPowershot ? 12f : 5f),
                    -Projectile.velocity * 0.12f + Main.rand.NextVector2Circular(1.8f, 1.8f),
                    scaleMult: Main.rand.NextFloat(0.55f, IsPowershot ? 1.25f : 0.85f),
                    lifetimeOverride: 14
                );
            }
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsPowershot)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Poisoned, IsPowershot ? 360 : 120);
        if (IsPowershot)
            DetonatePowershot(target.Center, target.whoAmI);
        else if (!Main.dedServ)
            ParticleSystem.SpawnBurst(EffectDrawing.VerdantLeafParticle, target.Center, 5, 2.5f, 9f, 0.55f, 1.0f);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (IsPowershot)
            DetonatePowershot(Projectile.Center, -1);
        return true;
    }

    private void DetonatePowershot(Vector2 epicenter, int directHitNpc)
    {
        if (_detonated)
            return;
        _detonated = true;

        VerdantspireProfile cfg = Profile?.Verdantspire ?? new VerdantspireProfile();
        float radius = cfg.PowershotBlastRadiusPx;
        float rSq = radius * radius;
        Player owner = Main.player[Projectile.owner];

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int blastDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.72f));
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == directHitNpc) continue;
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epicenter, closest) <= rSq)
                {
                    int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
                    owner.ApplyDamageToNPC(npc, blastDmg, Projectile.knockBack * 1.2f, hitDir, crit: true, DamageClass.Ranged);
                    npc.AddBuff(BuffID.Poisoned, 300);
                }
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.25f, Volume = 0.85f }, epicenter);
            EffectDrawing.SpawnVerdantPowershotBlast(epicenter, radius);
            if (Projectile.owner == Main.myPlayer && owner.active)
            {
                float sScale = Profile?.ScreenEffectScale ?? 0.90f;
                WeaponScreenEffectSystem.TriggerFisheye(owner, epicenter, -0.24f, 0.68f, 0.18f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, epicenter, Vector2.Zero, 6.5f, 10f, 8, 1200f, "VerdantBlast", owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawVerdantArrow(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            IsPowershot,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// ПКМ-холдаут природного лука Verdantspire (с +25% скорости бега во время зарядки и поддержкой Attack Speed!):
/// - ai[0] == 0: 5.0 сек (300 тиков) зарядки Powershot -> сохраняет заряд СТРОГО В ЭТОМ ЭКЗЕМПЛЯРЕ ЛУКА!
/// - ai[0] == 1: 1.0 сек (60 тиков) доводка уже заряженного лука -> выпускает мощнейший природный Powershot!
/// </summary>
public sealed class VerdantspireRmbHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Verdantspire.AssetPath;

    private int _ticks;
    private bool _finished;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _seed;
    private Item? _boundItem;

    private bool IsFiringLoaded => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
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
        VerdantspireProfile cfg = prof?.Verdantspire ?? new VerdantspireProfile();

        if (_ticks == 0 && _boundItem == null)
        {
            _boundItem = owner.HeldItem;
            _seed = Projectile.identity * 21.3f + 3.1f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = IsFiringLoaded ? 0.25f : -0.25f, Volume = 0.65f }, owner.Center);
        }

        if (_boundItem != null && !ReferenceEquals(owner.HeldItem, _boundItem))
        {
            Projectile.Kill();
            return;
        }

        if (!_finished && owner.whoAmI == Main.myPlayer)
        {
            Vector2 anchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
            Vector2 toCursor = Main.MouseWorld - anchor;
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
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * owner.direction);

        Projectile.Center = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 14f;
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_finished)
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
                Projectile.Kill();
            return;
        }

        // +25% скорости передвижения во время зарядки Powershot!
        owner.GetModPlayer<VerdantspireChargePlayer>().NotifyChargingPowershot();

        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, IsFiringLoaded ? cfg.RmbReleaseTicks : cfg.RmbChargeTicks, prof, isRmb: true);
        bool rmbHeld = owner.whoAmI == Main.myPlayer && Main.mouseRight;

        _ticks++;
        if (!Main.dedServ && _ticks % 4 == 0)
        {
            Vector2 muzzle = Projectile.Center + aimDir * 24f;
            Vector2 off = Main.rand.NextVector2CircularEdge(56f, 56f);
            ParticleSystem.Spawn(
                IsFiringLoaded && Main.rand.NextBool(2) ? EffectDrawing.VerdantGoldPollenParticle : EffectDrawing.VerdantLeafParticle,
                muzzle + off,
                -off * 0.13f,
                scaleMult: Main.rand.NextFloat(0.60f, 1.15f),
                lifetimeOverride: 11
            );
        }

        if (_ticks >= reqTicks)
        {
            if (IsFiringLoaded)
            {
                if (_boundItem?.ModItem is Items.Weapons.Verdantspire vs)
                    vs.IsPowershotStored = false;

                Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 26f;
                if (owner.whoAmI == Main.myPlayer)
                {
                    int powerDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.PowershotDamageMult));
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        muzzle,
                        aimDir * cfg.PowershotSpeed,
                        ModContent.ProjectileType<VerdantspireArrow>(),
                        powerDmg,
                        Projectile.knockBack * 1.8f,
                        owner.whoAmI,
                        ai0: 1f,
                        ai1: 0f,
                        ai2: SourceItemType
                    );
                }

                if (!owner.mount.Active)
                    owner.velocity += -aimDir * 4.2f;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.30f, Volume = 1.0f }, muzzle);
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.25f, Volume = 0.85f }, muzzle);
                    EffectDrawing.SpawnVerdantPowershotRelease(muzzle, _aimAngle);
                    if (owner.whoAmI == Main.myPlayer)
                        WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 7.2f, 11f, 9, 1200f, "VerdantPowershot", owner.HeldItem, prof?.ScreenEffectScale ?? 0.90f);
                }
            }
            else
            {
                if (owner.whoAmI == Main.myPlayer && _boundItem?.ModItem is Items.Weapons.Verdantspire vs)
                {
                    if (!owner.CheckMana(cfg.RmbChargeManaCost, pay: true))
                    {
                        Projectile.Kill();
                        return;
                    }
                    owner.manaRegenDelay = (int)owner.maxRegenDelay;
                    vs.IsPowershotStored = true;
                    owner.GetModPlayer<CrossbowPlayer>().RequireRmbReleaseBeforeVolley = true;
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = 0.30f, Volume = 0.85f }, owner.Center);
                    if (owner.whoAmI == Main.myPlayer)
                        CombatText.NewText(owner.Hitbox, new Color(118, 255, 148), "POWERSHOT STORED!", dramatic: true);
                }
            }

            _finished = true;
            _recoveryTicks = IsFiringLoaded ? 8 : 4;
            return;
        }

        if (!IsFiringLoaded && !rmbHeld)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        VerdantspireProfile cfg = prof?.Verdantspire ?? new VerdantspireProfile();
        int req = BowChargeSpeedSystem.ResolveChargeTicks(owner, IsFiringLoaded ? cfg.RmbReleaseTicks : cfg.RmbChargeTicks, prof, isRmb: true);

        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.39f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.86f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 11f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_finished)
        {
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, req), 0f, 1f);
            EffectDrawing.DrawVerdantRmbChargeVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, IsFiringLoaded, _seed, Main.GameViewMatrix.TransformationMatrix);
        }

        return false;
    }
}
