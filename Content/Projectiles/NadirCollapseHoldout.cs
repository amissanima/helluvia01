#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// ПКМ NadirBlade — залп пространственных X-рифтов из дуги над врагом.
/// Поглощает стаки метки Надира (до 15): спавнит (1 + стаки) X-рифтов в дуге над врагом,
/// они зависают там ровно на 1 секунду, а затем последовательно и очень быстро врезаются во врага.
/// ai[0] = itemType, ai[1] = targetNpcIndex (-1 если без цели), ai[2] = totalRiftCount.
/// </summary>
public sealed class NadirCollapseHoldout : ModProjectile
{
    public override string Texture => NadirBlade.AssetPath;

    private const int BaseHoverGameTicks = 60; // 1.0 сек зависания перед ударом

    private static readonly Color EdgeColor = new(46, 216, 255);
    private static readonly Color CoreColor = new(242, 252, 255);

    private int _age;
    private float _aimAngle;
    private int _spawnedCount;
    private int _spawnTimer;
    private Vector2 _fallbackFocusWorld;

    private int ItemType => (int)Projectile.ai[0];
    private int TargetNpcIndex => (int)Projectile.ai[1];
    private int TotalRifts => Math.Clamp((int)Projectile.ai[2], 1, NadirMarkGlobalNPC.MaxMarks + 1);

    // Быстрое последовательное раскрытие X-рифтов по дуге (2 тика при 9+, 3 тика на малых стаках)
    private int SpawnIntervalTicks => TotalRifts >= 9 ? 2 : 3;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 120;
    }

    private Vector2 ResolveFocusWorld(Player owner)
    {
        int idx = TargetNpcIndex;
        if (idx >= 0 && idx < Main.maxNPCs)
        {
            NPC npc = Main.npc[idx];
            if (npc.active && !npc.friendly && !npc.dontTakeDamage && npc.life > 0
                && (npc.CanBeChasedBy() || npc.type == NPCID.TargetDummy))
            {
                _fallbackFocusWorld = npc.Center;
                return npc.Center;
            }
        }

        return _fallbackFocusWorld;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
            owner.ChangeDir(MathF.Cos(_aimAngle) >= 0f ? 1 : -1);

            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 delta = Main.MouseWorld - owner.MountedCenter;
                _fallbackFocusWorld = owner.MountedCenter + delta.SafeNormalize(Vector2.UnitX * owner.direction) * Math.Min(delta.Length(), 480f);
            }
            else
            {
                _fallbackFocusWorld = owner.MountedCenter + _aimAngle.ToRotationVector2() * 240f;
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item105 with { Pitch = -0.15f, Volume = 0.78f }, owner.MountedCenter);
        }

        _age++;
        Projectile.timeLeft = 6;

        int poseTicks = Math.Max(16, TotalRifts * SpawnIntervalTicks + 6);
        float poseProgress = MathHelper.Clamp(_age / (float)poseTicks, 0f, 1f);
        float poseAngle = _aimAngle + MathHelper.Lerp(-1.10f, 0.25f, MathHelper.SmoothStep(0f, 1f, poseProgress)) * owner.direction;

        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        Projectile.rotation = poseAngle;
        Projectile.Center = owner.MountedCenter + poseAngle.ToRotationVector2() * 14f;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, poseAngle - MathHelper.PiOver2);

        // Последовательно раскрываем X-рифты в небе над врагом;
        // каждый висит ровно 1 сек, поэтому они одновременно выстраиваются в дугу, а затем стремительно падают один за другим!
        if (_spawnedCount < TotalRifts)
        {
            if (_spawnTimer <= 0)
            {
                SpawnNextSkyRift(owner, _spawnedCount, TotalRifts);
                _spawnedCount++;
                _spawnTimer = SpawnIntervalTicks;
            }
            else
            {
                _spawnTimer--;
            }
        }
        else if (_age >= poseTicks)
        {
            Projectile.Kill();
        }
    }

    private void SpawnNextSkyRift(Player owner, int index, int total)
    {
        if (Projectile.owner != Main.myPlayer)
            return;

        Vector2 focus = ResolveFocusWorld(owner);
        Vector2 skyOffset;

        if (total <= 1)
        {
            skyOffset = new Vector2(0f, -205f);
        }
        else if (total <= 7)
        {
            // Одиночная широкая дуга строго над врагом (как на схеме со скриншота)
            float t = index / (float)(total - 1);
            float arcAngle = MathHelper.Lerp(-2.55f, -0.59f, t) + Main.rand.NextFloat(-0.04f, 0.04f);
            skyOffset = new Vector2(
                MathF.Cos(arcAngle) * 245f,
                MathF.Sin(arcAngle) * 205f - 18f
            );
        }
        else
        {
            // Двухъярусная корона X-рифтов при 8..16 стаках (чтобы рифты не слипались в кучу)
            int lowerCount = (total + 1) / 2;
            bool isUpperRow = index >= lowerCount;
            int rowIdx = isUpperRow ? (index - lowerCount) : index;
            int rowTotal = isUpperRow ? (total - lowerCount) : lowerCount;

            float t = rowTotal <= 1 ? 0.5f : (rowIdx / (float)(rowTotal - 1));
            float arcAngle = isUpperRow
                ? MathHelper.Lerp(-2.42f, -0.72f, t)
                : MathHelper.Lerp(-2.65f, -0.49f, t);

            float rx = isUpperRow ? 300f : 225f;
            float ry = isUpperRow ? 265f : 185f;
            skyOffset = new Vector2(
                MathF.Cos(arcAngle) * rx,
                MathF.Sin(arcAngle) * ry - (isUpperRow ? 45f : 12f)
            );
        }

        Vector2 spawnPos = focus + skyOffset;
        Vector2 diveDir = (focus - spawnPos).SafeNormalize(Vector2.UnitY);

        bool isLast = index == total - 1 && total >= 3;
        float scale = isLast ? 1.32f : Main.rand.NextFloat(0.95f, 1.12f);
        int riftDmg = (int)MathF.Round(Projectile.damage * (isLast ? 1.35f : 0.85f));

        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            spawnPos,
            diveDir,
            ModContent.ProjectileType<NadirSpatialRift>(),
            riftDmg,
            Projectile.knockBack * 0.6f,
            Projectile.owner,
            ai0: TargetNpcIndex,
            ai1: scale,
            ai2: BaseHoverGameTicks
        );
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(NadirBlade.GlowAssetPath).Value;

        bool flip = owner.direction < 0;
        Vector2 origin = new(59f, flip ? (tex.Height - 196f) : 196f);
        float rot = Projectile.rotation + (flip ? 0.7938f : -0.7938f);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, rot, origin, 0.56f, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(EdgeColor, 1.55f), rot, origin, 0.56f, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(CoreColor, 0.95f), rot, origin, 0.56f, fx);

        return false;
    }
}
