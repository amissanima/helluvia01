#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class SeraphicSpearHoldout : ModProjectile
{
    public override string Texture => SeraphicWingedSpear.AssetPath;

    // === НАСТРАИВАЕМЫЕ ПАРАМЕТРЫ КОМБО КОПЬЯ ===
    private const int ThrustDurationTicks = 16;         // Длительность колющего выпада (удары 0 и 1)
    private const int HorizontalSlashDurationTicks = 22;// Длительность горизонтального удара (удар 2)
    private const float ThrustReachPx = 155f;           // Вылет копья вперёд при уколе
    private const float HorizontalSweepRadians = 2.35f; // Угол горизонтального рассечения
    private const float HorizontalDamageMult = 1.35f;   // Бонус урона горизонтального финишера

    private int ComboStep => (int)Projectile.ai[0];     // 0 = выпад, 1 = быстрый выпад, 2 = горизонтальный удар
    private bool IsHorizontalSlash => ComboStep == 2;

    private float _aimAngle;
    private float _currentAngle;
    private float _thrustExtension;
    private int _age;
    private int _duration;
    private bool _angelSpawnedThisSwing;

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player player = Main.player[Projectile.owner];
        Vector2 dir = _currentAngle.ToRotationVector2();
        Vector2 start = player.MountedCenter + dir * 16f;
        Vector2 end = player.MountedCenter + dir * (120f + _thrustExtension);
        float contact = 0f;

        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            start,
            end,
            IsHorizontalSlash ? 44f : 28f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsHorizontalSlash)
            modifiers.SourceDamage *= HorizontalDamageMult;
    }

    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead || player.noItems || player.CCed)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            Projectile.scale = MeleeWeaponProfile.For((int)Projectile.ai[1])?.Scale ?? 0.42f;
            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * player.direction).ToRotation();
            _duration = IsHorizontalSlash ? HorizontalSlashDurationTicks : ThrustDurationTicks;
            Projectile.timeLeft = _duration;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(
                    (IsHorizontalSlash ? SoundID.Item71 : SoundID.Item1) with { Pitch = IsHorizontalSlash ? 0.15f : 0.35f },
                    player.MountedCenter
                );
            }
        }

        _age++;
        float progress = Math.Clamp(_age / (float)_duration, 0f, 1f);

        // В начале выпада автоматически ищем врага в радиусе и выпускаем свободного ангела (без требования попасть копьём)
        if (!_angelSpawnedThisSwing && progress >= 0.2f)
        {
            _angelSpawnedThisSwing = true;
            TrySummonNormalPhantomAngel(player);
        }

        if (IsHorizontalSlash)
        {
            // Горизонтальный рубящий размах копьём
            float ease = MathHelper.SmoothStep(0f, 1f, progress);
            float sweepOffset = MathHelper.Lerp(-HorizontalSweepRadians * 0.5f, HorizontalSweepRadians * 0.5f, ease) * player.direction;
            _currentAngle = _aimAngle + sweepOffset;
            _thrustExtension = MathF.Sin(progress * MathHelper.Pi) * (ThrustReachPx * 0.65f);
        }
        else
        {
            // Колющий выпад строго по направлению прицела
            float thrustCurve = MathF.Sin(progress * MathHelper.Pi);
            float slightAngleOffset = (ComboStep == 1 ? 0.08f : -0.05f) * (1f - thrustCurve) * player.direction;
            _currentAngle = _aimAngle + slightAngleOffset;
            _thrustExtension = thrustCurve * ThrustReachPx;
        }

        player.heldProj = Projectile.whoAmI;
        player.itemTime = 2;
        player.itemAnimation = 2;
        player.direction = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
        player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _currentAngle - MathHelper.PiOver2);

        Projectile.rotation = _currentAngle;
        Projectile.Center = player.MountedCenter + _currentAngle.ToRotationVector2() * (42f + _thrustExtension);
    }

    private void TrySummonNormalPhantomAngel(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return;

        var spearPlayer = player.GetModPlayer<SeraphicSpearPlayer>();
        if (spearPlayer.IsUnleashed)
            return; // В стойке ПКМ ангелы уже высвобождены и бьют сами

        if (spearPlayer.CountActiveNormalAngels() >= SeraphicSpearPlayer.MaxPhantomAngels)
            return;

        HashSet<int> lockedTargets = spearPlayer.GetLockedTargetsByNormalAngels();
        int chosenNpc = FindUnlockedEnemyInRange(player, lockedTargets);
        if (chosenNpc == -1)
            return;

        // Появляется сбоку от выбранного врага и влетает в него
        Vector2 spawnOffset = Main.rand.NextVector2CircularEdge(240f, 190f);
        Vector2 spawnPos = Main.npc[chosenNpc].Center + spawnOffset;

        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            spawnPos,
            Vector2.Zero,
            ModContent.ProjectileType<SeraphicPhantomAngel>(),
            Projectile.damage,
            Projectile.knockBack * 0.6f,
            player.whoAmI,
            ai0: 0f,        // 0f = обычный режим (1 ангел на 1 цель)
            ai1: chosenNpc  // Уникальный индекс цели
        );
    }

    private static int FindUnlockedEnemyInRange(Player player, HashSet<int> lockedTargets)
    {
        int bestId = -1;
        float bestDistSq = SeraphicSpearPlayer.AngelSearchRange * SeraphicSpearPlayer.AngelSearchRange;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || !npc.CanBeChasedBy() || lockedTargets.Contains(i))
                continue;

            float distSq = Vector2.DistanceSquared(player.Center, npc.Center);
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestId = i;
            }
        }

        return bestId;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player player = Main.player[Projectile.owner];
        var spearPlayer = player.GetModPlayer<SeraphicSpearPlayer>();
        Texture2D tex = TextureAssets.Projectile[Type].Value;

        // Если копьё раскрыто в стойке ПКМ — добавляем золотое энергетическое свечение
        float scale = Projectile.scale * (spearPlayer.IsUnleashed ? 1.12f : 1.0f);
        float drawRot = _currentAngle + MathHelper.PiOver4;
        Vector2 drawPos = player.MountedCenter + _currentAngle.ToRotationVector2() * (28f + _thrustExtension) - Main.screenPosition;

        // В 2.5D при горизонтальном ударе слегка сжимаем по вертикали
        Vector2 scale2D = IsHorizontalSlash
            ? new Vector2(scale * 1.15f, scale * 0.68f)
            : new Vector2(scale, scale);

        if (spearPlayer.IsUnleashed || IsHorizontalSlash)
        {
            Main.EntitySpriteDraw(
                tex, drawPos, null,
                EffectDrawing.Emission(new Color(255, 220, 110), spearPlayer.IsUnleashed ? 0.85f : 0.55f),
                drawRot, tex.Size() * 0.5f, scale2D * 1.07f, SpriteEffects.None, 0f
            );
        }

        Main.EntitySpriteDraw(
            tex, drawPos, null,
            lightColor,
            drawRot, tex.Size() * 0.5f, scale2D, SpriteEffects.None, 0f
        );

        return false;
    }
}