#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Items;

public abstract class CustomBowWeapon : CustomWeapon<BowWeaponProfile>, IHasScreenEffectScale
{
    protected override DamageClass DefaultDamageType => DamageClass.Ranged;
    public float ScreenEffectScale => Profile.ScreenEffectScale;

    public override void SetDefaults()
    {
        base.SetDefaults();

        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.useAmmo = Profile.ResolveAmmoType();
        Item.shoot = ProjectileID.WoodenArrowFriendly;
        Item.shootSpeed = Profile.ShootSpeed;
    }

    public override Vector2? HoldoutOffset() => Profile.HoldoutOffset;

    public override bool CanConsumeAmmo(Item ammo, Player player)
    {
        if (player.altFunctionUse == 2)
            return false;

        return Profile.AmmoSaveChance <= 0 || Main.rand.Next(100) >= Profile.AmmoSaveChance;
    }

    public static Vector2 GetPlayerVisualAnchor(Player player) =>
        player.RotatedRelativePoint(player.MountedCenter, reverseRotation: false, addGfxOffY: true);

    public Vector2 GetBowMuzzleWorld(Player player, Vector2 aimDir)
    {
        Vector2 anchor = GetPlayerVisualAnchor(player);
        Vector2 muzzle = anchor + aimDir * Profile.MuzzleForwardOffset;
        return Collision.CanHitLine(anchor, 1, 1, muzzle, 1, 1) ? muzzle : anchor;
    }

    public override void ModifyShootStats(
        Player player,
        ref Vector2 position,
        ref Vector2 velocity,
        ref int type,
        ref int damage,
        ref float knockback)
    {
        type = Profile.ResolveProjectileType(type);

        Vector2 dir = velocity.SafeNormalize(new Vector2(player.direction, 0f));
        float speed = Profile.IsInstantBeam ? 1f : MathF.Max(velocity.Length(), Profile.ShootSpeed);
        velocity = dir * speed;
        position = GetBowMuzzleWorld(player, dir);
    }

    protected virtual bool TryShootAlternate(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 muzzleWorld,
        Vector2 aimDir,
        int damage,
        float knockback)
    {
        return false;
    }

    protected virtual void OnBeforeSpawnArrow(
        Player player,
        ref Vector2 position,
        ref Vector2 velocity,
        ref int type,
        ref int damage,
        ref float knockback,
        ref float ai0,
        ref float ai1,
        out bool isEmpoweredShot)
    {
        isEmpoweredShot = false;
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        Vector2 baseAimDir = velocity.SafeNormalize(new Vector2(player.direction, 0f));
        Vector2 baseMuzzle = GetBowMuzzleWorld(player, baseAimDir);

        if (player.altFunctionUse == 2 && TryShootAlternate(player, source, baseMuzzle, baseAimDir, damage, knockback))
            return false;

        position = baseMuzzle;
        float ai0 = 0f;
        float ai1 = 0f;
        OnBeforeSpawnArrow(player, ref position, ref velocity, ref type, ref damage, ref knockback, ref ai0, ref ai1, out bool isEmpoweredShot);

        Vector2 recoilAimDir = Profile.DepthVolley != null
            ? baseAimDir
            : velocity.SafeNormalize(baseAimDir);
        Vector2 spawnVelocity = Profile.IsInstantBeam
            ? recoilAimDir
            : velocity;

        if (player.whoAmI == Main.myPlayer)
        {
            Projectile.NewProjectile(
                source,
                position,
                spawnVelocity,
                type,
                damage,
                knockback,
                player.whoAmI,
                ai0: ai0,
                ai1: ai1,
                ai2: Type
            );
        }

        Vector2 muzzleForRecoil = GetBowMuzzleWorld(player, recoilAimDir);
        ApplyBowRecoil(player, muzzleForRecoil, recoilAimDir, isEmpoweredShot);
        return false;
    }

    protected virtual void ApplyBowRecoil(Player player, Vector2 muzzleWorld, Vector2 aimDir, bool isEmpoweredShot)
    {
        BowRecoilProfile? recoil = Profile.Recoil;
        if (recoil == null)
            return;

        Vector2 backDir = -aimDir;
        Vector2 emitDir = recoil.EmitForward ? aimDir : backDir;
        float emitAngle = emitDir.ToRotation();
        float powerMult = isEmpoweredShot ? 1.32f : 1.0f;

        Vector2 playerAnchor = GetPlayerVisualAnchor(player);
        Vector2 localOffset = recoil.EmitFromMuzzle
            ? (muzzleWorld - playerAnchor)
            : (backDir * 6f);
        Vector2 emitOrigin = recoil.EmitFromMuzzle ? muzzleWorld : (playerAnchor + localOffset);

        if (!Main.dedServ)
        {
            if (isEmpoweredShot && Profile.EmpoweredShootSound is { } empSound)
                SoundEngine.PlaySound(empSound, playerAnchor);

            Color primaryNeedleGlow = recoil.DarkNeedles ? new Color(18, 2, 10) : Profile.PrimaryColor;
            Color primaryNeedleCore = recoil.DarkNeedles ? Profile.PrimaryColor : Profile.CoreColor;

            if (recoil.BackwardNeedleCount > 0)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: emitOrigin,
                    count: (int)MathF.Round(recoil.BackwardNeedleCount * powerMult),
                    minSpeed: recoil.NeedleMinSpeed,
                    maxSpeed: recoil.NeedleMaxSpeed * powerMult,
                    glowColor: primaryNeedleGlow,
                    coreColor: primaryNeedleCore,
                    drag: recoil.NeedleDrag,
                    minLife: recoil.NeedleMinLife,
                    maxLife: recoil.NeedleMaxLife,
                    lengthScale: recoil.NeedleLengthScale * (isEmpoweredShot ? 1.22f : 1f),
                    coneAngle: emitAngle,
                    coneSpread: recoil.NeedleConeSpread
                );
            }

            if (recoil.CoreNeedleCount > 0)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: emitOrigin,
                    count: (int)MathF.Round(recoil.CoreNeedleCount * powerMult),
                    minSpeed: recoil.NeedleMinSpeed * 1.35f,
                    maxSpeed: recoil.NeedleMaxSpeed * 1.35f * powerMult,
                    glowColor: isEmpoweredShot ? Profile.AccentColor : Profile.PrimaryColor,
                    coreColor: recoil.DarkNeedles ? Profile.CoreColor : Color.White,
                    drag: Math.Min(0.95f, recoil.NeedleDrag + 0.02f),
                    minLife: Math.Max(6, recoil.NeedleMinLife - 2),
                    maxLife: Math.Max(10, recoil.NeedleMaxLife - 3),
                    lengthScale: recoil.NeedleLengthScale * 1.32f,
                    coneAngle: emitAngle,
                    coneSpread: recoil.NeedleConeSpread * 0.45f
                );
            }

            if (recoil.ShockwaveRadiusPx > 2f)
            {
                EffectDrawing.SpawnBowRecoilShockwave(
                    worldOrigin: emitOrigin,
                    backAngle: emitAngle,
                    maxRadiusPx: recoil.ShockwaveRadiusPx * powerMult,
                    durationTicks: recoil.ShockwaveDurationTicks,
                    darkColor: Profile.DarkColor,
                    primaryColor: Profile.PrimaryColor,
                    coreColor: isEmpoweredShot ? Profile.AccentColor : Profile.CoreColor,
                    empowered: isEmpoweredShot,
                    ownerPlayerIndex: player.whoAmI,
                    ownerLocalOffset: localOffset
                );
            }

            int particleCount = (int)MathF.Round(recoil.BackwardParticleCount * powerMult);
            for (int i = 0; i < particleCount; i++)
            {
                float spread = Main.rand.NextFloat(-recoil.NeedleConeSpread * 0.62f, recoil.NeedleConeSpread * 0.62f);
                Vector2 pDir = (emitAngle + spread).ToRotationVector2();
                float pSpeed = Main.rand.NextFloat(5.5f, 17.5f) * powerMult;
                Vector2 spawnPos = emitOrigin + Main.rand.NextVector2Circular(5f, 5f);

                ParticleSystemStyle style = (i % 4) switch
                {
                    0 or 2 when recoil.DarkNeedles => ParticlePresets.AbyssAsh,
                    0 => ParticlePresets.AbyssAsh,
                    1 => ParticlePresets.CrimsonStar,
                    _ => ParticlePresets.CrimsonNeedle
                };

                ParticleSystem.Spawn(
                    style,
                    spawnPos,
                    pDir * pSpeed,
                    scaleMult: Main.rand.NextFloat(0.9f, 1.55f) * (isEmpoweredShot ? 1.18f : 1f),
                    lifetimeOverride: Main.rand.Next(12, 24)
                );
            }

            if (player.whoAmI == Main.myPlayer)
            {
                if (recoil.CameraPunchStrength > 0f)
                {
                    WeaponScreenEffectSystem.AddCameraPunch(
                        player,
                        playerAnchor,
                        backDir,
                        recoil.CameraPunchStrength * powerMult,
                        vibrationCycles: 11f,
                        frames: recoil.CameraPunchFrames,
                        distanceFalloff: 950f,
                        uniqueId: "HelluviaBowRecoil",
                        item: Item,
                        weaponBaseScale: Profile.ScreenEffectScale
                    );
                }

                if (recoil.FisheyeStrength > 0.005f)
                {
                    WeaponScreenEffectSystem.TriggerFisheye(
                        player,
                        muzzleWorld,
                        strength: recoil.FisheyeStrength * powerMult,
                        radius: isEmpoweredShot ? 0.68f : 0.46f,
                        decay: 0.20f,
                        item: Item,
                        weaponBaseScale: Profile.ScreenEffectScale
                    );
                }

                if (recoil.PixelSortStrength > 0.01f)
                {
                    WeaponScreenEffectSystem.TriggerPixelSort(
                        player,
                        emitOrigin,
                        strength: isEmpoweredShot ? recoil.PixelSortStrength : recoil.PixelSortStrength * 0.55f,
                        angle: aimDir.ToRotation(),
                        threshold: 0.14f,
                        streakLength: isEmpoweredShot ? 0.22f : 0.12f,
                        decay: 0.22f,
                        item: Item,
                        weaponBaseScale: Profile.ScreenEffectScale
                    );
                }
            }
        }

        if (recoil.PlayerVelocityKick > 0f && !player.mount.Active)
        {
            Vector2 kick = backDir * (recoil.PlayerVelocityKick * powerMult);
            if (player.velocity.Y == 0f && kick.Y > 0f)
                kick.Y = 0f;

            Vector2 nextVel = player.velocity + kick;
            if (nextVel.LengthSquared() < 24f * 24f || nextVel.LengthSquared() < player.velocity.LengthSquared())
                player.velocity = nextVel;
        }
    }

    public override void PostDrawInWorld(
        SpriteBatch spriteBatch,
        Color lightColor,
        Color alphaColor,
        float rotation,
        float scale,
        int whoAmI)
    {
        if (string.IsNullOrEmpty(Profile.BladeGlowTexture) || !ModContent.HasAsset(Profile.BladeGlowTexture))
            return;

        Texture2D glowTex = ModContent.Request<Texture2D>(Profile.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
        float worldScale = Profile.Scale ?? scale;
        float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.5f);

        spriteBatch.Draw(
            glowTex,
            Item.Center - Main.screenPosition,
            null,
            Color.White * pulse,
            rotation,
            glowTex.Size() * 0.5f,
            worldScale,
            SpriteEffects.None,
            0f
        );
    }

    public override void PostDrawInInventory(
        SpriteBatch spriteBatch,
        Vector2 position,
        Rectangle frame,
        Color drawColor,
        Color itemColor,
        Vector2 origin,
        float scale)
    {
        if (string.IsNullOrEmpty(Profile.BladeGlowTexture) || !ModContent.HasAsset(Profile.BladeGlowTexture))
            return;

        Texture2D glowTex = ModContent.Request<Texture2D>(Profile.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
        float pulse = 0.82f + 0.18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.5f);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        spriteBatch.Draw(
            bloom,
            position,
            null,
            EffectDrawing.Emission(Profile.PrimaryColor, 0.22f * pulse),
            0f,
            bloom.Size() * 0.5f,
            (38f * scale) / bloom.Width,
            SpriteEffects.None,
            0f
        );

        spriteBatch.Draw(
            glowTex,
            position,
            frame,
            Color.White * pulse,
            0f,
            origin,
            scale,
            SpriteEffects.None,
            0f
        );
    }
}

public sealed class CustomBowHeldGlowLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (drawInfo.shadow != 0f || p.dead || p.invis || p.itemAnimation <= 0)
            return false;

        return p.HeldItem?.ModItem is CustomBowWeapon { Profile.BladeGlowTexture: { Length: > 0 } };
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (p.HeldItem?.ModItem is not CustomBowWeapon bow)
            return;

        string? glowPath = bow.Profile.BladeGlowTexture;
        if (string.IsNullOrEmpty(glowPath) || !ModContent.HasAsset(glowPath))
            return;

        Texture2D itemTex = TextureAssets.Item[bow.Type].Value;
        Texture2D glowTex = ModContent.Request<Texture2D>(glowPath, AssetRequestMode.ImmediateLoad).Value;
        float pulse = 0.86f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 6f);

        for (int i = drawInfo.DrawDataCache.Count - 1; i >= 0; i--)
        {
            DrawData baseData = drawInfo.DrawDataCache[i];
            if (baseData.texture != itemTex)
                continue;

            DrawData glowData = baseData;
            glowData.texture = glowTex;
            glowData.color = Color.White * pulse;
            drawInfo.DrawDataCache.Add(glowData);
            break;
        }
    }
}
