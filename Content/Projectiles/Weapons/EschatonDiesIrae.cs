#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// ПКМ ультимативного арбалета Eschaton — "DIES IRAE: Judgment of the Final Horizon":
/// 5.5-секундный 3-актовый кинематограф-апокалипсис:
/// - Акт I   (0.0–1.2с, тики 0..72):   Затмение + Рождение Гаргантюа + гравитационная воронка;
/// - Акт II  (1.2–3.4с, тики 72..204): 7 небесных разломов бьют сходящимися лучами Судного Дня;
/// - Акт III (3.4–5.5с, тики 204..330): Коллапс Вселенной -> 10-тиковый BW ImpactFrame -> СВЕРХНОВАЯ СУДНОГО ДНЯ!
/// </summary>
public sealed class EschatonDiesIrae : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private int _age;
    private float _seed;
    private float _surge;
    private int _riftsFiredMask;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 335;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        BowWeaponProfile? prof = Profile;
        EschatonProfile cfg = prof?.Eschaton ?? new EschatonProfile();
        Player owner = Main.player[Projectile.owner];
        float sScale = prof?.ScreenEffectScale ?? 1f;
        int totalTicks = Math.Max(300, cfg.DiesIraeTotalTicks);

        if (_age == 0)
        {
            _seed = Projectile.identity * 31.7f + 7.3f;
            Projectile.timeLeft = totalTicks;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.55f, Volume = 1.0f }, Projectile.Center);
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = -0.45f, Volume = 0.85f }, Projectile.Center);

                if (Projectile.owner == Main.myPlayer && owner.active)
                {
                    WeaponScreenEffectSystem.TriggerFisheye(owner, Projectile.Center, -0.42f, 0.95f, 0.08f, owner.HeldItem, sScale);
                    WeaponScreenEffectSystem.RequestSoftScreenFlash(owner, new Color(185, 16, 42), 0.28f, 2, 22, Projectile.Center, owner.HeldItem, sScale);
                    WeaponScreenEffectSystem.AddCameraPunch(owner, Projectile.Center, Vector2.UnitY, 9.5f, 10f, 18, 2400f, "DiesIraeOpen", owner.HeldItem, sScale);
                }
            }
        }

        _age++;
        _surge = MathF.Max(0f, _surge - 0.065f);

        // Подаём живой кадр в EschatonVfxSystem (отрисовка затмения, туннеля, Гаргантюа и Сверхновой!)
        if (!Main.dedServ)
        {
            EffectDrawing.SubmitActiveDiesIrae(Projectile.Center, _age, totalTicks, _seed, _surge);
            Lighting.AddLight(Projectile.Center, new Vector3(1.6f, 0.45f, 0.32f));
        }

        // ---------------------------------------------------------------------
        // АКТ I & II (тики 1..204): Гравитационное втягивание и дробящий урон горизонта событий!
        // ---------------------------------------------------------------------
        if (_age < 228)
        {
            ApplyHorizonPullAndCrush(owner, cfg);

            if (!Main.dedServ && _age % 3 == 0)
            {
                Vector2 ringOff = Main.rand.NextVector2CircularEdge(Main.rand.NextFloat(260f, 520f), Main.rand.NextFloat(260f, 520f));
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.TartarusEmberParticle : EffectDrawing.UmbralDarkWispParticle,
                    Projectile.Center + ringOff,
                    -ringOff * 0.075f,
                    scaleMult: Main.rand.NextFloat(1.0f, 1.85f),
                    lifetimeOverride: 16
                );
            }
        }

        // ---------------------------------------------------------------------
        // АКТ II (тики 84..192): КАНОНАДА 7 НЕБЕСНЫХ РАЗЛОМОВ СУДНОГО ДНЯ!
        // ---------------------------------------------------------------------
        for (int k = 0; k < 7; k++)
        {
            int strikeTick = 84 + k * 18;
            if (_age == strikeTick && (_riftsFiredMask & (1 << k)) == 0)
            {
                _riftsFiredMask |= 1 << k;
                _surge = 1.0f;
                ExecuteRiftStrike(owner, cfg, k, sScale);
            }
        }

        // ---------------------------------------------------------------------
        // АКТ III (тики 204..228): Нарастающий коллапс Вселенной -> Тик 228: ФИНАЛЬНАЯ ДЕТОНАЦИЯ!
        // ---------------------------------------------------------------------
        if (_age >= 204 && _age < 228)
        {
            float imp = (_age - 204) / 24f;
            if (!Main.dedServ && Projectile.owner == Main.myPlayer && owner.active && _age % 4 == 0)
            {
                WeaponScreenEffectSystem.TriggerFisheye(owner, Projectile.Center, -0.25f - 0.55f * imp, 0.98f, 0.14f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, Projectile.Center, Main.rand.NextVector2Unit(), 4.5f + 7.5f * imp, 12f, 6, 2600f, "DiesIraeCollapse", owner.HeldItem, sScale);
            }
        }
        else if (_age == 228)
        {
            _surge = 1.0f;
            ExecuteDoomsdaySupernovaFinale(owner, cfg, sScale);
        }
    }

    private void ApplyHorizonPullAndCrush(Player owner, EschatonProfile cfg)
    {
        float pullR = cfg.DiesIraePullRadiusPx;
        float pullRSq = pullR * pullR;
        bool dealTick = Projectile.owner == Main.myPlayer && owner.active && _age % 12 == 0;
        int crushDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.42f));
        int critChance = dealTick ? (int)owner.GetTotalCritChance(DamageClass.Ranged) : 0;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            Vector2 toCenter = Projectile.Center - npc.Center;
            float dSq = toCenter.LengthSquared();
            if (dSq > pullRSq)
                continue;

            // Аккуратно втягиваем обычных мобов к горизонту событий (боссов не ломаем!)
            if (!npc.boss && npc.knockBackResist > 0.02f && dSq > 42f * 42f)
            {
                Vector2 pullDir = toCenter / MathF.Sqrt(dSq);
                npc.velocity = Vector2.Lerp(npc.velocity, pullDir * 11.5f, 0.16f);
            }

            if (dealTick)
            {
                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= Projectile.Center.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, crushDmg, 0.5f, hitDir, crit, DamageClass.Ranged);
            }
        }
    }

    private void ExecuteRiftStrike(Player owner, EschatonProfile cfg, int riftIndex, float sScale)
    {
        Vector2 riftWorld = EffectDrawing.GetDiesIraeRiftPosition(Projectile.Center, riftIndex, _seed);
        float angle = (Projectile.Center - riftWorld).ToRotation();

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);
            int strikeDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.DiesIraeRiftDamageMult));
            float hitRSq = cfg.DiesIraeRiftStrikeRadiusPx * cfg.DiesIraeRiftStrikeRadiusPx;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(Projectile.Center, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                float col = 0f;
                bool inZone = Vector2.DistanceSquared(Projectile.Center, closest) <= hitRSq
                    || Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), riftWorld, Projectile.Center, 72f, ref col);
                if (!inZone)
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = MathF.Cos(angle) >= 0f ? 1 : -1;
                owner.ApplyDamageToNPC(npc, strikeDmg, 5f, hitDir, crit, DamageClass.Ranged);
            }
        }

        if (Main.dedServ)
            return;

        EffectDrawing.SpawnEschatonRiftStrikeBeam(riftWorld, Projectile.Center);
        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f + riftIndex * 0.08f, Volume = 0.95f }, Projectile.Center);
        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.20f + riftIndex * 0.06f, Volume = 0.85f }, riftWorld);

        EffectDrawing.SpawnParallaxNeedleWave(
            Projectile.Center, count: 22, minSpeed: 16f, maxSpeed: 54f,
            glowColor: riftIndex % 2 == 0 ? new Color(245, 22, 52) : new Color(255, 206, 98),
            coreColor: Color.White, drag: 0.90f, minLife: 10, maxLife: 22, lengthScale: 1.65f
        );

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            WeaponScreenEffectSystem.TriggerPixelSort(owner, Projectile.Center, 0.58f + riftIndex * 0.05f, angle, 0.10f, 0.24f, 0.20f, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.TriggerFisheye(owner, Projectile.Center, -0.24f, 0.78f, 0.18f, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, Projectile.Center, angle.ToRotationVector2(), 8.5f, 12f, 9, 2200f, "DiesIraeRiftHit", owner.HeldItem, sScale);
        }
    }

    private void ExecuteDoomsdaySupernovaFinale(Player owner, EschatonProfile cfg, float sScale)
    {
        Vector2 epic = Projectile.Center;
        float radius = cfg.DiesIraeFinaleRadiusPx; // 960px!
        float radiusSq = radius * radius;

        // КОЛОССАЛЬНЫЙ УРОН СУДНОГО ДНЯ ПО ВСЕМУ ЭКРАНУ (100% КРИТ В ЭПИЦЕНТРЕ!)
        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int finaleDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.DiesIraeFinaleDamageMult));
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(epic, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epic, closest) > radiusSq)
                    continue;

                int hitDir = npc.Center.X >= epic.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, finaleDmg, 14f, hitDir, crit: true, DamageClass.Ranged);
            }
        }

        if (Main.dedServ)
            return;

        // Канонада звуков коллапса звезды
        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.55f, Volume = 1.0f }, epic);
        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.45f, Volume = 1.0f }, epic);
        SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = -0.35f, Volume = 1.0f }, epic);
        SoundEngine.PlaySound(SoundID.Roar with { Pitch = -0.50f, Volume = 0.95f }, epic);

        // 18 схлопывающихся лазеров чёрной дыры + 90 3D ParallaxNeedle прямо в камеру!
        EffectDrawing.SpawnHoleCollapseLasers(epic, count: 18, minLengthPx: 280f, maxLengthPx: 680f, minLife: 28, maxLife: 44);

        EffectDrawing.SpawnParallaxNeedleWave(
            epic, count: 60, minSpeed: 18f, maxSpeed: 68f,
            glowColor: new Color(245, 22, 52), coreColor: Color.White,
            drag: 0.91f, minLife: 18, maxLife: 38, lengthScale: 2.15f
        );
        EffectDrawing.SpawnParallaxNeedleWave(
            epic, count: 30, minSpeed: 22f, maxSpeed: 74f,
            glowColor: new Color(6, 0, 5), coreColor: new Color(255, 212, 108),
            drag: 0.92f, minLife: 16, maxLife: 32, lengthScale: 2.35f
        );

        ParticleSystem.SpawnBurst(EffectDrawing.TartarusEmberParticle, epic, 48, 6f, 26f, 1.4f, 2.8f);
        ParticleSystem.SpawnBurst(EffectDrawing.UmbralDarkWispParticle, epic, 34, 6f, 22f, 1.5f, 2.6f);

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            // 10-ТИКОВЫЙ ЧЁРНО-БЕЛЫЙ УДАРНЫЙ КАДР + МАКСИМАЛЬНЫЙ PIXELSORT + FISHEYE + ВСПЫШКА!
            WeaponScreenEffectSystem.TriggerImpactFrame(owner, epic, ticks: 10, withDesaturate: true, item: owner.HeldItem, weaponBaseScale: sScale);
            WeaponScreenEffectSystem.TriggerPixelSort(owner, epic, strength: 1.0f, angle: -0.35f, threshold: 0.06f, streakLength: 0.42f, decay: 0.08f, item: owner.HeldItem, weaponBaseScale: sScale);
            WeaponScreenEffectSystem.TriggerFisheye(owner, epic, strength: -0.68f, radius: 1.0f, decay: 0.09f, item: owner.HeldItem, weaponBaseScale: sScale);
            WeaponScreenEffectSystem.RequestSoftScreenFlash(owner, new Color(255, 218, 148), peakAlpha: 0.48f, fadeInTicks: 1, fadeOutTicks: 26, worldCenter: epic, item: owner.HeldItem, weaponBaseScale: sScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, epic, Vector2.UnitY, strength: 18f, vibrationCycles: 14f, frames: 24, distanceFalloff: 3200f, uniqueId: "DiesIraeSupernova", item: owner.HeldItem, weaponBaseScale: sScale);
        }
    }

    public override bool PreDraw(ref Color lightColor) => false;
}
