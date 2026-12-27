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
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// ПКМ-меч Umbral Eclipse:
/// - Заряд ускоряется от Attack Speed (BowChargeSpeedSystem);
/// - Дистанционный скейлинг ДПС вдоль клинка: +20% урона в упор (у гарды) -> -15% урона на максимальной дистанции (у кончика)!
/// </summary>
public sealed class UmbralEclipseHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.UmbralEclipse.AssetPath;

    private int _holdTicks;
    private bool _announcedFullCharge;
    private int _fullChargeBwTicksLeft;
    private bool _released;
    private float _aimAngle;
    private float _seed;
    private float _currentBladeLength;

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
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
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
        UmbralEclipseProfile cfg = prof?.UmbralEclipse ?? new UmbralEclipseProfile();

        if (_holdTicks == 0)
        {
            _seed = Projectile.identity * 29.3f + 5.7f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            _currentBladeLength = cfg.BladeMinLengthPx;
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.45f, Volume = 0.85f }, owner.Center);
        }

        if (owner.whoAmI == Main.myPlayer)
        {
            Vector2 anchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
            Vector2 toCursor = Main.MouseWorld - anchor;
            if (toCursor.LengthSquared() > 4f)
            {
                float targetAng = toCursor.ToRotation();
                _aimAngle = _aimAngle.AngleLerp(targetAng, 0.24f);
            }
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

        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Projectile.Center = playerAnchor + aimDir * 16f;
        Projectile.rotation = _aimAngle;

        bool rmbHeld = owner.whoAmI == Main.myPlayer && Main.mouseRight && !owner.noItems && !owner.CCed;
        int fullTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, Math.Max(60, cfg.BladeFullChargeTicks), prof, isRmb: true, minTicksOverride: 40);

        if (rmbHeld && !_released)
        {
            Projectile.timeLeft = 2;
            _holdTicks++;

            float charge01 = Math.Clamp(_holdTicks / (float)fullTicks, 0f, 1f);
            bool isFull = _holdTicks >= fullTicks;
            _currentBladeLength = MathHelper.Lerp(cfg.BladeMinLengthPx, cfg.BladeMaxLengthPx, MathF.Pow(charge01, 0.82f));

            float vuln = MathHelper.Lerp(0.05f, cfg.MaxIncomingDamageVulnerability, charge01);
            owner.GetModPlayer<UmbralEclipsePlayer>().ApplyChannelVulnerability(vuln);

            Vector2 guardWorld = Projectile.Center + aimDir * 14f;
            Vector2 bladeTipWorld = guardWorld + aimDir * _currentBladeLength;

            if (owner.whoAmI == Main.myPlayer && _holdTicks % Math.Max(3, cfg.BladeTickInterval) == 0)
                DealTickingBladeDamage(owner, cfg, guardWorld, bladeTipWorld, charge01);

            if (!Main.dedServ)
                UpdateDarkBladeVfxAndScreenFx(owner, cfg, guardWorld, bladeTipWorld, aimDir, charge01, isFull, prof?.ScreenEffectScale ?? 1f);
        }
        else if (!_released)
        {
            _released = true;
            float charge01 = Math.Clamp(_holdTicks / (float)fullTicks, 0f, 1f);
            TriggerReleaseDarkExplosion(owner, charge01, prof?.ScreenEffectScale ?? 1f);
            Projectile.Kill();
        }
    }

    private void DealTickingBladeDamage(Player owner, UmbralEclipseProfile cfg, Vector2 start, Vector2 end, float charge01)
    {
        DamageClass occult = ModContent.GetInstance<OccultDamageClass>();
        int critChance = (int)owner.GetTotalCritChance(occult);
        float dmgMult = MathHelper.Lerp(cfg.BladeMinDamageMult, cfg.BladeMaxDamageMult, MathF.Pow(charge01, 1.15f));
        float baseTickDmg = Projectile.damage * dmgMult;
        float hitW = cfg.BladeHitWidthPx * MathHelper.Lerp(0.8f, 1.3f, charge01);
        float maxBladeDist = MathF.Max(64f, _currentBladeLength);

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            float colPoint = 0f;
            if (!Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), start, end, hitW, ref colPoint))
                continue;

            // Дистанционный скейл: +20% ДПС в упор (у гарды) -> -15% ДПС на максимальной дистанции клинка!
            Vector2 closestToGuard = Vector2.Clamp(start, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
            float dist = Vector2.Distance(start, closestToGuard);
            float distMult = cfg.EvaluateDistanceDamageMult(dist, 24f, maxBladeDist);
            int tickDamage = Math.Max(1, (int)MathF.Round(baseTickDmg * distMult));

            bool crit = Main.rand.Next(100) < critChance;
            int hitDir = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            owner.ApplyDamageToNPC(npc, tickDamage, Projectile.knockBack * 0.45f, hitDir, crit, occult);

            if (!Main.dedServ)
            {
                ParticleSystem.SpawnBurst(EffectDrawing.UmbralDarkWispParticle, npc.Center, 5, 2.5f, 9f, 0.85f, 1.45f);
                EffectDrawing.SpawnParallaxNeedleWave(
                    npc.Center, 7, 10f, 26f,
                    new Color(5, 0, 8), new Color(238, 20, 52), 0.90f, 7, 13, 1.0f,
                    coneAngle: _aimAngle, coneSpread: 0.95f
                );
            }
        }
    }

    private void UpdateDarkBladeVfxAndScreenFx(
        Player owner,
        UmbralEclipseProfile cfg,
        Vector2 guardWorld,
        Vector2 tipWorld,
        Vector2 aimDir,
        float charge01,
        bool isFull,
        float screenScale)
    {
        Vector2 backDir = -aimDir;
        float backAngle = backDir.ToRotation();
        Vector2 midBladeWorld = Vector2.Lerp(guardWorld, tipWorld, 0.45f);

        for (int i = 0; i <= 4; i++)
            Lighting.AddLight(Vector2.Lerp(guardWorld, tipWorld, i / 4f), new Vector3(0.95f, 0.14f, 0.36f) * (0.55f + 0.75f * charge01));

        if (_holdTicks % (isFull ? 4 : 7) == 0)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                guardWorld,
                count: isFull ? 5 : 3,
                minSpeed: 12f,
                maxSpeed: isFull ? 34f : 22f,
                glowColor: new Color(4, 0, 6),
                coreColor: new Color(228, 16, 44),
                drag: 0.90f,
                minLife: 8,
                maxLife: 15,
                lengthScale: isFull ? 1.32f : 0.98f,
                coneAngle: backAngle,
                coneSpread: 1.20f
            );
        }

        if (_holdTicks % (isFull ? 2 : 3) == 0)
        {
            Vector2 perp = new(-aimDir.Y, aimDir.X);
            int bladeSpawns = isFull ? 2 : 1;
            for (int s = 0; s < bladeSpawns; s++)
            {
                float u = Main.rand.NextFloat(0.18f, 0.96f);
                float sideSign = Main.rand.NextBool() ? 1f : -1f;
                Vector2 spawnPt = Vector2.Lerp(guardWorld, tipWorld, u)
                    + perp * (sideSign * Main.rand.NextFloat(6f, 22f));

                float fanAngle = backAngle + sideSign * Main.rand.NextFloat(0.18f, 0.78f);

                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: spawnPt,
                    count: isFull ? 3 : 2,
                    minSpeed: 9f,
                    maxSpeed: isFull ? 24f : 18f,
                    glowColor: new Color(3, 0, 5),
                    coreColor: Main.rand.NextBool(3) ? new Color(235, 20, 48) : new Color(18, 2, 10),
                    drag: 0.89f,
                    minLife: 7,
                    maxLife: 14,
                    lengthScale: Main.rand.NextFloat(0.62f, 0.96f),
                    coneAngle: fanAngle,
                    coneSpread: 0.65f
                );
            }
        }

        int pCount = isFull ? 3 : 2;
        for (int k = 0; k < pCount; k++)
        {
            float u = Main.rand.NextFloat(0.05f, 0.98f);
            Vector2 pPos = Vector2.Lerp(guardWorld, tipWorld, u) + Main.rand.NextVector2Circular(18f, 18f);
            ParticleSystem.Spawn(
                Main.rand.NextBool(3) ? EffectDrawing.UmbralIndigoNeedleParticle : EffectDrawing.UmbralDarkWispParticle,
                pPos,
                backDir * Main.rand.NextFloat(3f, 10f) + Main.rand.NextVector2Circular(2.5f, 2.5f),
                scaleMult: Main.rand.NextFloat(0.85f, 1.55f),
                lifetimeOverride: Main.rand.Next(12, 22)
            );
        }

        if (_holdTicks % 22 == 0)
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = MathHelper.Lerp(-0.55f, -0.15f, charge01), Volume = 0.42f + 0.35f * charge01 }, midBladeWorld);

        if (owner.whoAmI != Main.myPlayer)
            return;

        int psInterval = isFull ? 7 : Math.Max(8, (int)MathHelper.Lerp(15f, 8f, charge01));
        if (_holdTicks >= 6 && _holdTicks % psInterval == 0)
        {
            WeaponScreenEffectSystem.TriggerPixelSort(
                owner,
                midBladeWorld,
                strength: MathHelper.Lerp(0.16f, isFull ? 0.42f : 0.30f, charge01),
                angle: _aimAngle + Main.rand.NextFloat(-0.24f, 0.24f),
                threshold: 0.14f,
                streakLength: MathHelper.Lerp(0.08f, isFull ? 0.17f : 0.13f, charge01),
                decay: 0.36f,
                item: owner.HeldItem,
                weaponBaseScale: screenScale
            );
        }

        if (_holdTicks % 5 == 0 && charge01 > 0.15f)
        {
            WeaponScreenEffectSystem.AddCameraPunch(
                owner,
                guardWorld,
                backDir + Main.rand.NextVector2Circular(0.4f, 0.4f),
                strength: MathHelper.Lerp(1.1f, isFull ? 3.8f : 2.6f, charge01),
                vibrationCycles: 12f,
                frames: 5,
                distanceFalloff: 900f,
                uniqueId: "UmbralBladeRumble",
                item: owner.HeldItem,
                weaponBaseScale: screenScale
            );
        }

        if (isFull && !_announcedFullCharge)
        {
            _announcedFullCharge = true;
            _fullChargeBwTicksLeft = 16;

            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.35f, Volume = 1.0f }, guardWorld);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = -0.30f, Volume = 0.85f }, guardWorld);

            WeaponScreenEffectSystem.TriggerImpactFrame(owner, guardWorld, ticks: 16, withDesaturate: true, item: owner.HeldItem, weaponBaseScale: screenScale);
            WeaponScreenEffectSystem.TriggerFisheye(owner, guardWorld, strength: -0.52f, radius: 0.92f, decay: 0.12f, item: owner.HeldItem, weaponBaseScale: screenScale);
            WeaponScreenEffectSystem.TriggerPixelSort(owner, midBladeWorld, strength: 1.0f, angle: _aimAngle, threshold: 0.06f, streakLength: 0.38f, decay: 0.10f, item: owner.HeldItem, weaponBaseScale: screenScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, guardWorld, backDir, strength: 11.5f, vibrationCycles: 12f, frames: 15, distanceFalloff: 1400f, uniqueId: "UmbralBladeFullBW", item: owner.HeldItem, weaponBaseScale: screenScale);

            EffectDrawing.SpawnParallaxNeedleWave(guardWorld, 42, 14f, 48f, new Color(4, 0, 8), new Color(238, 20, 52), 0.90f, 12, 24, 1.75f);
        }

        if (_fullChargeBwTicksLeft > 0)
        {
            _fullChargeBwTicksLeft--;
            if (_fullChargeBwTicksLeft % 3 == 0)
            {
                WeaponScreenEffectSystem.TriggerPixelSort(
                    owner,
                    midBladeWorld,
                    strength: 0.96f,
                    angle: _aimAngle + Main.rand.NextFloat(-0.14f, 0.14f),
                    threshold: 0.06f,
                    streakLength: 0.34f,
                    decay: 0.12f,
                    item: owner.HeldItem,
                    weaponBaseScale: screenScale
                );
            }
        }
    }

    private void TriggerReleaseDarkExplosion(Player owner, float charge01, float screenScale)
    {
        if (Main.dedServ || _holdTicks < 8)
            return;

        Vector2 pCenter = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        EffectDrawing.SpawnUmbralReleaseBurst(pCenter, _aimAngle, charge01);

        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f, Volume = 0.85f + 0.15f * charge01 }, pCenter);
        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.40f, Volume = 0.85f }, pCenter);

        int needleCount = (int)MathHelper.Lerp(20f, 54f, charge01);
        EffectDrawing.SpawnParallaxNeedleWave(
            pCenter,
            count: needleCount,
            minSpeed: 12f,
            maxSpeed: MathHelper.Lerp(32f, 54f, charge01),
            glowColor: new Color(10, 2, 16),
            coreColor: new Color(238, 20, 52),
            drag: 0.90f,
            minLife: 12,
            maxLife: 26,
            lengthScale: MathHelper.Lerp(1.25f, 1.85f, charge01)
        );
        EffectDrawing.SpawnParallaxNeedleWave(
            pCenter,
            count: needleCount / 2,
            minSpeed: 14f,
            maxSpeed: MathHelper.Lerp(36f, 58f, charge01),
            glowColor: new Color(6, 0, 10),
            coreColor: new Color(255, 130, 152),
            drag: 0.91f,
            minLife: 10,
            maxLife: 20,
            lengthScale: 1.50f
        );

        ParticleSystem.SpawnBurst(EffectDrawing.UmbralDarkWispParticle, pCenter, (int)MathHelper.Lerp(14f, 32f, charge01), 4f, 16f, 1.2f, 2.3f);
        ParticleSystem.SpawnBurst(EffectDrawing.UmbralIndigoNeedleParticle, pCenter, (int)MathHelper.Lerp(10f, 24f, charge01), 6f, 22f, 1.1f, 1.9f);

        if (owner.whoAmI == Main.myPlayer)
        {
            WeaponScreenEffectSystem.RequestSoftScreenFlash(owner, new Color(168, 14, 46), MathHelper.Lerp(0.10f, 0.24f, charge01), 1, 12, pCenter, owner.HeldItem, screenScale);
            WeaponScreenEffectSystem.TriggerFisheye(owner, pCenter, MathHelper.Lerp(-0.22f, -0.52f, charge01), 0.86f, 0.14f, owner.HeldItem, screenScale);
            WeaponScreenEffectSystem.TriggerPixelSort(owner, pCenter, MathHelper.Lerp(0.32f, 0.78f, charge01), _aimAngle, 0.11f, 0.25f, 0.16f, owner.HeldItem, screenScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, pCenter, -_aimAngle.ToRotationVector2(), MathHelper.Lerp(5.5f, 11.5f, charge01), 11f, 13, 1300f, "UmbralReleaseBurst", owner.HeldItem, screenScale);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        UmbralEclipseProfile cfg = prof?.UmbralEclipse ?? new UmbralEclipseProfile();
        int fullTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, Math.Max(60, cfg.BladeFullChargeTicks), prof, isRmb: true, minTicksOverride: 40);
        float charge01 = Math.Clamp(_holdTicks / (float)Math.Max(1, fullTicks), 0f, 1f);
        bool isFull = _holdTicks >= fullTicks;

        Texture2D bowTex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.39f;
        Vector2 origin = bowTex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(bowTex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 11f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        Vector2 guardWorld = Projectile.Center + _aimAngle.ToRotationVector2() * 14f;
        EffectDrawing.DrawUmbralEclipseDarkBlade(
            Main.spriteBatch,
            guardWorld,
            _aimAngle,
            _currentBladeLength,
            charge01,
            isFull,
            _seed,
            _holdTicks,
            Main.GameViewMatrix.TransformationMatrix
        );

        return false;
    }
}
