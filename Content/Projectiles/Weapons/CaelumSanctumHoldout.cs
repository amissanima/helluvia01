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
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

public sealed class CaelumSanctumHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.CaelumSanctum.AssetPath;

    private int _holdTicks;
    private int _summonedCount;
    private bool _announcedGrandPeak;
    private bool _released;
    private float _aimAngle;
    private float _seed;

    private bool IsGrandCrossMode => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<FaithDamageClass>();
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
            if (!IsGrandCrossMode)
                ReleaseAllHoveringCrosses(owner, Profile?.CaelumSanctum ?? new CaelumSanctumProfile());
            Projectile.Kill();
            return;
        }

        if (_holdTicks == 0)
        {
            _seed = Projectile.identity * 17.9f + 1.9f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = IsGrandCrossMode ? -0.15f : 0.45f, Volume = 0.65f }, owner.Center);
        }

        BowWeaponProfile? prof = Profile;
        CaelumSanctumProfile cfg = prof?.CaelumSanctum ?? new CaelumSanctumProfile();

        if (owner.whoAmI == Main.myPlayer)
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

        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Projectile.Center = playerAnchor + aimDir * 14f;
        Projectile.rotation = _aimAngle;

        bool buttonHeld = IsGrandCrossMode
            ? (owner.whoAmI == Main.myPlayer && Main.mouseRight)
            : (owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel);

        if (buttonHeld && !_released)
        {
            Projectile.timeLeft = 2;
            _holdTicks++;

            if (IsGrandCrossMode)
                UpdateGrandCrossCharge(owner, cfg, prof?.ScreenEffectScale ?? 1f);
            else
                UpdateNeedleSummoning(owner, cfg);
        }
        else if (!_released)
        {
            _released = true;
            if (IsGrandCrossMode)
                ReleaseGrandCross(owner, cfg);
            else
                ReleaseAllHoveringCrosses(owner, cfg);

            Projectile.Kill();
        }
    }

    private void UpdateNeedleSummoning(Player owner, CaelumSanctumProfile cfg)
    {
        if (owner.whoAmI != Main.myPlayer)
            return;

        if (_summonedCount < cfg.MaxNeedleCrosses
            && (_summonedCount == 0 || _holdTicks % BowChargeSpeedSystem.ResolveChargeTicks(owner, Math.Max(3, cfg.NeedleSpawnIntervalTicks), Profile, isRmb: false, minTicksOverride: 2) == 0))
        {
            if (_summonedCount > 0 && !owner.CheckMana(cfg.ManaPerExtraNeedle, pay: true))
                return;

            int slot = _summonedCount;
            _summonedCount++;

            Vector2 spawnPos = CustomBowWeapon.GetPlayerVisualAnchor(owner)
                + new Vector2(-32f * owner.direction, (slot - 2.5f) * 20f);

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                spawnPos,
                Vector2.Zero,
                ModContent.ProjectileType<CaelumSanctumNeedleCross>(),
                Projectile.damage,
                Projectile.knockBack,
                owner.whoAmI,
                ai0: 0f,
                ai1: slot,
                ai2: SourceItemType
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.30f + slot * 0.10f, Volume = 0.56f }, spawnPos);
                ParticleSystem.SpawnBurst(EffectDrawing.SanctumMoteParticle, spawnPos, 6, 1.5f, 6f, 0.75f, 1.3f);
            }
        }
    }

    private void ReleaseAllHoveringCrosses(Player owner, CaelumSanctumProfile cfg)
    {
        if (owner.whoAmI != Main.myPlayer)
            return;

        Vector2 cursorWorld = Main.MouseWorld;
        int needleType = ModContent.ProjectileType<CaelumSanctumNeedleCross>();

        var candidates = new List<(NPC Npc, float DistSq)>(16);
        float maxSq = cfg.NeedleHomingRangePx * cfg.NeedleHomingRangePx;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0 || !npc.CanBeChasedBy())
                continue;

            float dSq = Vector2.DistanceSquared(cursorWorld, npc.Center);
            if (dSq <= maxSq)
                candidates.Add((npc, dSq));
        }
        candidates.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));

        int launchedCount = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != owner.whoAmI || p.type != needleType)
                continue;
            if (p.ModProjectile is not CaelumSanctumNeedleCross cross || !cross.IsHoveringForOwner(owner.whoAmI))
                continue;

            if (candidates.Count > 0)
            {
                NPC chosen = candidates[launchedCount % Math.Min(candidates.Count, cfg.MaxLinkedEnemies)].Npc;
                cross.LaunchToward(chosen.Center, chosen.whoAmI, cfg.NeedleLaunchSpeed);
            }
            else
            {
                Vector2 aimPoint = cursorWorld + Main.rand.NextVector2Circular(18f, 18f);
                cross.LaunchToward(aimPoint, -1, cfg.NeedleLaunchSpeed);
            }
            launchedCount++;
        }

        if (!Main.dedServ && launchedCount > 0)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.52f, Volume = 0.85f }, owner.Center);
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.65f, Volume = 0.88f }, owner.Center);

            float sScale = Profile?.ScreenEffectScale ?? 1f;
            WeaponScreenEffectSystem.AddCameraPunch(
                owner, owner.Center, -_aimAngle.ToRotationVector2(),
                2.8f + launchedCount * 0.4f, 10f, 7, 900f,
                "CaelumNeedleVolleyLaunch", owner.HeldItem, sScale
            );
        }
    }

    private void UpdateGrandCrossCharge(Player owner, CaelumSanctumProfile cfg, float screenScale)
    {
        int fullTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, Math.Max(60, cfg.GrandCrossChargeTicks), Profile, isRmb: true, minTicksOverride: 30);
        float charge01 = Math.Clamp(_holdTicks / (float)fullTicks, 0f, 1f);
        bool overcharged = _holdTicks >= fullTicks;
        Vector2 crossWorld = Projectile.Center + _aimAngle.ToRotationVector2() * 20f;

        if (Main.dedServ)
            return;

        Lighting.AddLight(crossWorld, new Vector3(1.1f, 1.15f, 1.28f) * (0.5f + 1.2f * charge01));

        if (_holdTicks % (overcharged ? 1 : 3) == 0)
        {
            float r = MathHelper.Lerp(58f, overcharged ? 145f : 110f, charge01);
            Vector2 off = Main.rand.NextVector2CircularEdge(r, r);
            ParticleSystem.Spawn(
                EffectDrawing.SanctumMoteParticle,
                crossWorld + off,
                -off * 0.12f,
                scaleMult: MathHelper.Lerp(0.75f, 1.55f, charge01),
                lifetimeOverride: 12
            );
        }

        if (overcharged)
        {
            if (!_announcedGrandPeak)
            {
                _announcedGrandPeak = true;
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 1.0f }, crossWorld);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.35f, Volume = 0.88f }, crossWorld);
                EffectDrawing.SpawnParallaxNeedleWave(crossWorld, 28, 12f, 34f, new Color(195, 202, 218), Color.White, 0.90f, 10, 18, 1.45f);
                WeaponScreenEffectSystem.RequestSoftScreenFlash(owner, new Color(240, 244, 255), 0.16f, 1, 10, crossWorld, owner.HeldItem, screenScale);
            }

            if (owner.whoAmI == Main.myPlayer)
            {
                if (_holdTicks % 4 == 0)
                {
                    WeaponScreenEffectSystem.AddCameraPunch(
                        owner, crossWorld, Main.rand.NextVector2CircularEdge(1f, 1f),
                        strength: 3.4f, vibrationCycles: 13f, frames: 5, distanceFalloff: 900f,
                        uniqueId: "CaelumGrandCrossTremble", item: owner.HeldItem, weaponBaseScale: screenScale
                    );
                }

                if (_holdTicks % 14 == 0)
                {
                    WeaponScreenEffectSystem.TriggerPixelSort(
                        owner, crossWorld,
                        strength: 0.48f, angle: _aimAngle + Main.rand.NextFloat(-0.35f, 0.35f),
                        threshold: 0.13f, streakLength: 0.20f, decay: 0.28f,
                        item: owner.HeldItem, weaponBaseScale: screenScale
                    );
                    WeaponScreenEffectSystem.TriggerFisheye(
                        owner, crossWorld, strength: 0.16f, radius: 0.52f, decay: 0.22f,
                        item: owner.HeldItem, weaponBaseScale: screenScale
                    );
                }
            }
        }
        else if (owner.whoAmI == Main.myPlayer && _holdTicks % 12 == 0 && charge01 > 0.45f)
        {
            WeaponScreenEffectSystem.AddCameraPunch(
                owner, crossWorld, Main.rand.NextVector2CircularEdge(1f, 1f),
                strength: 1.4f * charge01, vibrationCycles: 10f, frames: 5, distanceFalloff: 800f,
                uniqueId: "CaelumGrandCrossCharge", item: owner.HeldItem, weaponBaseScale: screenScale
            );
        }
    }

    private void ReleaseGrandCross(Player owner, CaelumSanctumProfile cfg)
    {
        int fullTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, Math.Max(60, cfg.GrandCrossChargeTicks), Profile, isRmb: true, minTicksOverride: 30);
        bool full = _holdTicks >= fullTicks;

        // Строгое правило: ПКМ нельзя недозарядить — отпустил раньше 3 секунд => выстрела нет (и КД не тратится)!
        if (cfg.RequireFullChargeToFire && !full)
        {
            if (!Main.dedServ)
            {
                Vector2 fizzlePos = Projectile.Center + _aimAngle.ToRotationVector2() * 18f;
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.45f, Volume = 0.42f }, fizzlePos);
                ParticleSystem.SpawnBurst(EffectDrawing.SanctumMoteParticle, fizzlePos, 8, 1.5f, 5.5f, 0.65f, 1.15f);
            }
            return;
        }

        // Запускаем 20-секундный КД на ПКМ!
        int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
            owner,
            owner.HeldItem,
            cfg.GrandCrossCooldownTicks,
            cfg.GrandCrossCooldownKey
        );
        owner.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
            cfg.GrandCrossCooldownKey,
            resolvedCd,
            readyLabel: cfg.GrandCrossReadyLabel,
            readyColor: new Color(235, 242, 255),
            readySound: SoundID.Item29 with { Pitch = 0.45f, Volume = 0.65f }
        );

        int finalDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 3.2f));

        if (owner.whoAmI == Main.myPlayer)
        {
            Vector2 dir = _aimAngle.ToRotationVector2();
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                Projectile.Center + dir * 20f,
                dir * 28f,
                ModContent.ProjectileType<CaelumSanctumGrandCross>(),
                finalDmg,
                Projectile.knockBack * 1.4f,
                owner.whoAmI,
                ai0: 1f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 0.95f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.35f, Volume = 0.95f }, Projectile.Center);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        Texture2D bowTex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = bowTex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        // 0. Красивые расходящиеся белые лучи (RadialRays / EdgeRays) ИЗ-ПОД лука!
        EffectDrawing.DrawCaelumBowUnderRays(
            Main.spriteBatch,
            Projectile.Center,
            _aimAngle,
            scale: IsGrandCrossMode ? 1.15f : 1.0f,
            opacity: 0.96f,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        // 1. Спрайт лука
        Main.EntitySpriteDraw(bowTex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        // 2. Усиленный нежный GlowMask (мягкий рассеянный bloom-слой + чёткий слой свечения!)
        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.86f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 7.5f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(new Color(235, 242, 255), 0.34f * pulse), _aimAngle, origin, scale * 1.035f, fx, 0);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (IsGrandCrossMode)
        {
            CaelumSanctumProfile cfg = prof?.CaelumSanctum ?? new CaelumSanctumProfile();
            int fullTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, Math.Max(60, cfg.GrandCrossChargeTicks), prof, isRmb: true, minTicksOverride: 30);
            float c01 = Math.Clamp(_holdTicks / (float)Math.Max(1, fullTicks), 0f, 1f);
            EffectDrawing.DrawCaelumGrandCrossCharge(
                Main.spriteBatch,
                Projectile.Center,
                _aimAngle,
                c01,
                _holdTicks >= fullTicks,
                _seed,
                _holdTicks,
                Main.GameViewMatrix.TransformationMatrix
            );
        }

        return false;
    }
}
