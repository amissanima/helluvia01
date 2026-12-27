#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// ПКМ-портал лука Nullweaver (8 сек жизни, 150 маны, КД 11 сек СТРОГО с момента закрытия портала!):
/// Поглощает влетающие ЛКМ-стрелы, открывает мини-порталы рядом со всеми врагами на экране
/// (исключая сегменты червей) и выпускает из них наводящиеся без промаха иглы!
/// </summary>
public sealed class NullweaverPortalProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private static readonly List<NPC> _screenTargetsScratch = new(32);

    private int _age;
    private int _maxDuration = 480;
    private float _absorbPulse;
    private float _seed;
    private bool _cooldownStarted;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 480;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (_age == 0)
        {
            NullweaverProfile cfg = Profile?.Nullweaver ?? new NullweaverProfile();
            _maxDuration = Math.Max(60, cfg.PortalDurationTicks); // 480 тиков = 8.0 сек!
            Projectile.timeLeft = _maxDuration;
            _seed = Projectile.identity * 29.3f + 5.7f;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.35f, Volume = 0.92f }, Projectile.Center);
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.25f, Volume = 0.85f }, Projectile.Center);
                EffectDrawing.SpawnParallaxNeedleWave(
                    Projectile.Center, 18, 10f, 30f,
                    new Color(176, 56, 255), new Color(255, 224, 248), 0.90f, 10, 18, 1.15f
                );
            }
        }

        _age++;
        if (_absorbPulse > 0f)
            _absorbPulse = MathF.Max(0f, _absorbPulse - 0.085f);

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.85f, 0.20f, 1.15f));
            if (_age % 4 == 0)
            {
                Vector2 off = Main.rand.NextVector2CircularEdge(66f, 66f);
                ParticleSystem.Spawn(
                    EffectDrawing.NullweaverVoidNeedleParticle,
                    Projectile.Center + off,
                    -off * 0.11f,
                    scaleMult: Main.rand.NextFloat(0.65f, 1.15f),
                    lifetimeOverride: 10
                );
            }
        }
    }

    public void AbsorbArrowAndRefract(bool isCrit10, int arrowDamage, float knockback)
    {
        _absorbPulse = 1.0f;
        NullweaverProfile cfg = Profile?.Nullweaver ?? new NullweaverProfile();

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = isCrit10 ? 0.35f : 0.15f, Volume = 0.65f }, Projectile.Center);

        if (Projectile.owner != Main.myPlayer)
            return;

        // Собираем ВСЕХ живых врагов на экране, исключая сегменты червей (оставляя только голову червя!)
        _screenTargetsScratch.Clear();
        Rectangle screenRect = new(
            (int)Main.screenPosition.X - 96,
            (int)Main.screenPosition.Y - 96,
            Main.screenWidth + 192,
            Main.screenHeight + 192
        );

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (IsWormBodyOrTailSegment(npc))
                continue;
            if (!screenRect.Intersects(npc.Hitbox))
                continue;

            _screenTargetsScratch.Add(npc);
        }

        if (_screenTargetsScratch.Count == 0)
            return;

        // Сортируем по близости к порталу и ограничиваем безопасным потолком (до 12 врагов за 1 стрелу)
        Vector2 pCenter = Projectile.Center;
        _screenTargetsScratch.Sort((a, b) => Vector2.DistanceSquared(pCenter, a.Center).CompareTo(Vector2.DistanceSquared(pCenter, b.Center)));

        int maxTargets = Math.Min(_screenTargetsScratch.Count, Math.Max(1, cfg.MaxRefractedTargetsPerArrow));
        int refractedProjType = ModContent.ProjectileType<NullweaverRefractedNeedle>();
        int refractedDmg = Math.Max(1, (int)MathF.Round(arrowDamage * cfg.RefractedDamageMult));

        for (int i = 0; i < maxTargets; i++)
        {
            NPC target = _screenTargetsScratch[i];
            float spawnAngle = Main.rand.NextFloat(MathHelper.TwoPi);
            float offsetDist = MathF.Max(target.width, target.height) * 0.55f + Main.rand.NextFloat(95f, 145f);
            Vector2 miniPortalWorld = target.Center + spawnAngle.ToRotationVector2() * offsetDist;
            Vector2 dirToTarget = (target.Center - miniPortalWorld).SafeNormalize(Vector2.UnitX);

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                miniPortalWorld,
                dirToTarget * 22f,
                refractedProjType,
                refractedDmg,
                knockback * 0.7f,
                Projectile.owner,
                ai0: target.whoAmI,
                ai1: isCrit10 ? 1f : 0f,
                ai2: SourceItemType
            );

            if (!Main.dedServ)
                EffectDrawing.SpawnNullweaverMiniPortal(miniPortalWorld, dirToTarget.ToRotation(), isCrit10);
        }
    }

    private static bool IsWormBodyOrTailSegment(NPC npc)
    {
        if (npc.realLife >= 0 && npc.realLife != npc.whoAmI)
            return true;
        if (npc.type is NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail)
            return true;
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (!_cooldownStarted)
        {
            _cooldownStarted = true;
            Player owner = Main.player[Projectile.owner];
            if (owner.active && Projectile.owner == Main.myPlayer)
            {
                NullweaverProfile cfg = Profile?.Nullweaver ?? new NullweaverProfile();
                Item? itemRef = owner.HeldItem;
                int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
                    owner,
                    itemRef,
                    cfg.PortalCooldownAfterCloseTicks, // 11.0 сек с момента закрытия портала!
                    cfg.PortalCooldownKey
                );
                owner.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                    cfg.PortalCooldownKey,
                    resolvedCd,
                    readyLabel: cfg.PortalReadyLabel,
                    readyColor: new Color(214, 132, 255),
                    readySound: SoundID.Item8 with { Pitch = 0.25f, Volume = 0.78f }
                );
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.50f, Volume = 0.78f }, Projectile.Center);
            EffectDrawing.SpawnNullweaverPortalClose(Projectile.Center);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float open01 = MathHelper.SmoothStep(0f, 1f, Math.Clamp(_age / 14f, 0f, 1f))
            * MathHelper.SmoothStep(0f, 1f, Math.Clamp(Projectile.timeLeft / 18f, 0f, 1f));
        float remRatio = Math.Clamp(Projectile.timeLeft / (float)Math.Max(1, _maxDuration), 0f, 1f);

        EffectDrawing.DrawNullweaverMainPortal(
            Main.spriteBatch,
            Projectile.Center,
            open01,
            remRatio,
            _absorbPulse,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}
