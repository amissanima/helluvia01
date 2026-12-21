#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTransientVfxProjectile : ModProjectile, IMinaDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => Mode == 1 ? 22 : 16;

    private int Mode => (int)Projectile.ai[0];
    private float Angle => Projectile.ai[1];
    private bool IsSuddenStrike => Projectile.ai[2] > 0.5f;
    private bool ConfirmedDashHit => Projectile.ai[2] < 0f;
    private int PierceVictim => Math.Abs((int)Projectile.ai[2]) - 1;
    private Vector2 _dashHitOrigin;

    private int MaxLife => Mode switch
    {
        0 => IsSuddenStrike ? 32 : 24,
        1 => ImpactCharge + 44,
        _ => 28
    };
    private int Age => MaxLife - Projectile.timeLeft;

    public static void SpawnDashLaunchPortal(IEntitySource source, Vector2 originWorld, float dashAngle, bool isSuddenStrike)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        Projectile.NewProjectile(
            source, originWorld, Vector2.Zero,
            ModContent.ProjectileType<MinaTransientVfxProjectile>(),
            0, 0f, Main.myPlayer,
            ai0: 0f, ai1: dashAngle, ai2: isSuddenStrike ? 1f : 0f
        );
    }

    public static void SpawnThroughPierceEruption(IEntitySource source, Vector2 exitWorldPos, float exitAngle, int victim = -1,
        bool confirmedDashHit = false)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && victim != Main.myPlayer) return;
        Projectile.NewProjectile(
            source, exitWorldPos, Vector2.Zero,
            ModContent.ProjectileType<MinaTransientVfxProjectile>(),
            0, 0f, Main.myPlayer,
            ai0: 1f, ai1: exitAngle, ai2: confirmedDashHit ? -(victim + 1) : victim + 1
        );
    }

    public static void SpawnRubyExplosion(IEntitySource source, Vector2 worldPos, float radiusPx)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        Projectile.NewProjectile(
            source, worldPos, Vector2.Zero,
            ModContent.ProjectileType<MinaTransientVfxProjectile>(),
            0, 0f, Main.myPlayer,
            ai0: 2f, ai1: radiusPx, ai2: 0f
        );
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2600;

    private void DrawPalmFracture(SpriteBatch sb, float progress)
    {
        Vector2 center = Projectile.Center - Main.screenPosition;
        Vector2 axis = Angle.ToRotationVector2();
        Vector2 normal = new(-axis.Y, axis.X);
        float fade = 1f - progress;
        float open = Math.Clamp(Age / 5f, 0f, 1f);
        Color gold = new Color(255, 159, 48, 0) * fade;
        Color white = new Color(255, 241, 202, 0) * fade;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        // Острые сужающиеся лучи разлома прямо из центральной точки (без блочного прямоугольника!)
        for (int i = -2; i <= 2; i++)
        {
            Vector2 root = center + normal * (i * 3.2f);
            Vector2 finger = center + axis * (30f - i * i * 3.5f) + normal * (i * 8.5f);
            Vector2 seg = finger - root;
            float segLen = seg.Length();
            if (segLen > 1f)
            {
                float segRot = seg.ToRotation();
                Vector2 mid = (root + finger) * 0.5f;
                sb.Draw(diamond, mid, null, gold * 0.85f, segRot, diamOrig,
                    new Vector2(segLen / diamond.Width, 4.6f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, mid, null, white * 0.92f, segRot, diamOrig,
                    new Vector2((segLen * 0.86f) / diamond.Width, 2.0f / diamond.Height), SpriteEffects.None, 0f);
            }

            Vector2 prev = finger;
            for (int j = 1; j <= 6; j++)
            {
                Vector2 next = finger + axis.RotatedBy(i * 0.46f) * (open * j * 22f)
                    + normal * (MathF.Sin(i * 17f + j * 9f) * 11f * open);
                MinaTheWitchBoss.Stroke(sb, prev, next, 3f - j * 0.38f, gold * fade);
                if (j == 3)
                    MinaTheWitchBoss.Stroke(sb, next, next + (next - prev).RotatedBy(0.8f) * 1.6f, 1f, white * fade);
                prev = next;
            }
        }
        for (int ring = 0; ring < 3; ring++)
        {
            float t = (Age - 3f - ring * 3f) / 15f;
            if (t < 0f || t > 1f) continue;
            Vector2 origin = center + axis * (t * 175f);
            Vector2 Point(float a) => origin + (axis * (MathF.Cos(a) * 0.24f) + normal * MathF.Sin(a)) * (12f + 94f * t);
            for (int k = 0; k < 40; k++)
                MinaTheWitchBoss.Stroke(sb, Point(k * MathHelper.TwoPi / 40f), Point((k + 1) * MathHelper.TwoPi / 40f),
                    3f * (1f - t), white * (1f - t));
        }
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 36;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.localAI[1] = Main.rand.NextFloat(100f);
            Projectile.timeLeft = MaxLife;
            if (Mode == 1 && ConfirmedDashHit)
                _dashHitOrigin = Projectile.Center - Angle.ToRotationVector2() * 32f;
        }

        if (Mode == 1)
        {
            TickPierce();
            return;
        }
        if (Main.dedServ)
            return;

        if (Mode == 0 && Age <= 6)
        {
            var pal = EffectDrawing.MinaBossPalette.Default;
            float backAngle = Angle + MathHelper.Pi;
            Vector2 backDir = backAngle.ToRotationVector2();

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: Projectile.Center + backDir * (Age * 6f),
                count: IsSuddenStrike ? 7 : 5,
                minSpeed: 10f,
                maxSpeed: IsSuddenStrike ? 32f : 24f,
                glowColor: IsSuddenStrike ? pal.AmuletRuby : pal.ArcaneViolet,
                coreColor: pal.AmuletGold,
                drag: 0.88f,
                minLife: 12,
                maxLife: 24,
                lengthScale: IsSuddenStrike ? 1.25f : 0.98f,
                coneAngle: backAngle,
                coneSpread: 0.90f
            );

            int dustBurst = IsSuddenStrike ? 6 : 4;
            for (int i = 0; i < dustBurst; i++)
            {
                Vector2 vel = backDir.RotatedByRandom(0.55f) * Main.rand.NextFloat(8f, 22f);
                Dust d = Dust.NewDustPerfect(
                    Projectile.Center + Main.rand.NextVector2Circular(22f, 22f),
                    i % 2 == 0 ? (IsSuddenStrike ? DustID.CrimsonTorch : DustID.PurpleTorch) : DustID.GoldFlame,
                    vel, Alpha: 25, Scale: Main.rand.NextFloat(1.3f, 2.2f)
                );
                d.noGravity = true;
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MinaScenePass.IsDeferredToColoredPass) return false;
        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform)
    {
        float progress = Math.Clamp(Age / (float)Math.Max(1, MaxLife), 0f, 1f);
        float seed = Projectile.localAI[1];

        if (Mode == 0)
        {
            EffectDrawing.DrawMinaDashLaunchPortal(
                sb: sb,
                worldOrigin: Projectile.Center,
                dashAngle: Angle,
                progress: progress,
                seed: seed,
                isSuddenStrike: IsSuddenStrike,
                transformMatrix: targetTransform
            );
        }
        else if (Mode == 1)
        {
            DrawPalmFracture(sb, progress);
            if (ConfirmedDashHit && Age < EffectDrawing.MinaDashHitRayTicks)
                EffectDrawing.DrawMinaDashHitRays(sb, _dashHitOrigin, Angle, Age);
            if (Age < ImpactCharge)
            {
                DrawCompression(sb);
                return;
            }
            float eruptionProgress = (Age - ImpactCharge) / (float)(MaxLife - ImpactCharge);
            EffectDrawing.DrawMinaThroughPierceEruption(
                sb: sb,
                exitWorldPos: Projectile.Center,
                exitAngle: Angle,
                progress: eruptionProgress,
                seed: seed,
                transformMatrix: targetTransform
            );
        }
        else
        {
            EffectDrawing.DrawNoitaExplosionBurst(
                sb, Projectile.Center, Math.Max(80f, Angle), progress,
                EffectDrawing.MinaBossPalette.Default.AmuletRuby
            );
        }
    }
}

// ============================================================================
// 1. ТРИАДА СФЕР АМУЛЕТА: Красная (0), Чёрная (1), Белая (2)
// ============================================================================
public sealed partial class MinaAmuletWardOrbProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private int BossIndex => (int)Projectile.ai[0];
    private int SlotIndex => (int)Projectile.ai[1];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 16000;

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.netImportant = true;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 600;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => SlotIndex switch
    {
        0 => (Firing || StarsArmed) ? null : false,
        1 => BlackCanDamage ? null : false,
        2 => false,
        _ => false
    };

    public override void ModifyHitPlayer(Player target, ref Player.HurtModifiers modifiers)
    {
        if (SlotIndex == 0 && StarsArmed)
        {
            modifiers.SetMaxDamage(7);
            modifiers.Knockback *= 0.10f;
        }
        else if (SlotIndex == 1 && BlackCanDamage)
        {
            modifiers.Knockback *= 0.25f;
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (SlotIndex == 1) return BlackColliding(targetHitbox);
        if (SlotIndex == 2) return false;

        if (StarsArmed) return TouchesStar(targetHitbox);
        if (!Firing) return false;
        float cp = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center, Projectile.Center + _aim.ToRotationVector2() * 2650f, 14f, ref cp);
    }

    public override void AI()
    {
        int bi = BossIndex;
        if (bi < 0 || bi >= Main.maxNPCs || !Main.npc[bi].active || Main.npc[bi].ModNPC is not MinaTheWitchBoss boss)
        {
            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 600;
        Projectile.hostile = true;
        if (Projectile.damage <= 0) Projectile.damage = boss.GetWardBaseDamage();
        if (SlotIndex == 0) boss.TickTriadWardCoordinator();
        float ang = (Main.GameUpdateCount % 36000) * (MathHelper.TwoPi * 183f / 36000f) + SlotIndex * MathHelper.TwoPi / 3f;
        Vector2 orbit = boss.NPC.Center + new Vector2(MathF.Cos(ang) * 145f, MathF.Sin(ang) * 102f);

        if (SlotIndex == 0) TickRuby(boss, orbit);
        else if (SlotIndex == 1) TickBlack(boss, orbit);
        else if (SlotIndex == 2) TickWhite(boss, orbit);
        else Projectile.Center = orbit;

        if (!Main.dedServ && (WardCasting || Age > 0))
            boss.ObserveWardResonance(SlotIndex, WardCasting ? 0.65f : 1f);

        if (!WardCasting && Age > 0 && Age <= 9)
            boss.PublishWardGesture(SlotIndex, 1, (Age - 1f) / 9f);

        bool whiteArenaOpen = boss.WhiteWard is { WhiteFieldActive: true };
        if (!Scattered && !BlackFieldActive && !WhiteFieldActive && !whiteArenaOpen)
            Lighting.AddLight(Projectile.Center, SlotIndex switch
            {
                0 => new Vector3(1.1f, 0.03f, 0.07f),
                1 => new Vector3(0.14f, 0.07f, 0.19f),
                _ => new Vector3(0.85f, 0.88f, 1f)
            });
    }

    public override bool PreDraw(ref Color lightColor)
    {
        int bi = BossIndex;
        if (bi >= 0 && bi < Main.maxNPCs && Main.npc[bi].active &&
            Main.npc[bi].ModNPC is MinaTheWitchBoss boss && boss.WhiteWard is { WhiteFieldActive: true })
            return false;

        DrawWard(Main.spriteBatch);
        return false;
    }
}

// ============================================================================
// 2. АРКАНОВАЯ ИСКРА
// ============================================================================
public sealed class MinaArcaneSparkProjectile : ModProjectile, IMinaDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.AmethystBolt}";
    public int ColoredDrawOrder => 18;

    private bool IsRubyVariant => Projectile.ai[0] > 0.5f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 10;
        ProjectileID.Sets.TrailingMode[Type] = 0;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 260;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Lighting.AddLight(Projectile.Center, IsRubyVariant ? new Vector3(0.9f, 0.14f, 0.25f) : new Vector3(0.65f, 0.2f, 1f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MinaScenePass.IsDeferredToColoredPass) return false;
        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform)
    {
        var p = EffectDrawing.MinaBossPalette.Default;
        Color primary = IsRubyVariant ? p.AmuletRuby : p.ArcaneViolet;
        Color core = IsRubyVariant ? p.AmuletGold : p.HotCore;

        Span<Vector2> trail = stackalloc Vector2[11];
        int count = 0;
        for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
        {
            if (Projectile.oldPos[i] != Vector2.Zero)
                trail[count++] = Projectile.oldPos[i] + Projectile.Size * 0.5f;
        }
        trail[count++] = Projectile.Center;

        if (count >= 2)
        {
            EffectDrawing.DrawCurvedRibbonMesh(
                trail[..count], maxWidthPx: 14f,
                darkColor: p.ObsidianVoid, primaryColor: primary, coreColor: core,
                scrollSpeed: 5.5f, turbulence: 0.9f, opacity: 0.92f,
                taperStart: true, taperEnd: false, transformMatrix: targetTransform
            );
        }

        Vector2 sc = Projectile.Center - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D star = EffectDrawing.PointedStarRay;

        sb.Draw(bloom, sc, null, EffectDrawing.Emission(primary, 0.85f), 0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(star, sc, null, EffectDrawing.Emission(primary, 0.98f), Projectile.rotation, star.Size() * 0.5f, new Vector2(46f / star.Width, 12f / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc, null, EffectDrawing.Emission(core, 1f), Projectile.rotation, star.Size() * 0.5f, new Vector2(30f / star.Width, 5.5f / star.Height), SpriteEffects.None, 0f);
    }
}

// ============================================================================
// 3. NOITA BLACK HOLE
// ============================================================================
public sealed class MinaBlackHoleProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const int TotalTicks = 210;
    private int Age => TotalTicks - Projectile.timeLeft;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

    public override void SetDefaults()
    {
        Projectile.width = 58;
        Projectile.height = 58;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalTicks;
    }

    public override void AI()
    {
        Projectile.velocity *= 0.985f;

        int targetIdx = (int)Projectile.ai[0];
        if (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active && !Main.player[targetIdx].dead)
        {
            Player pl = Main.player[targetIdx];
            Vector2 toHole = Projectile.Center - pl.Center;
            float dist = toHole.Length();
            if (dist > 48f && dist < 440f)
                pl.velocity += (toHole / dist) * MathHelper.Lerp(0.38f, 0.05f, dist / 440f);
        }

        if (Projectile.timeLeft == 1)
        {
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 26, 9f, 24f, new Color(172, 58, 255), Color.White);
            if (Main.netMode != NetmodeID.MultiplayerClient)
                MinaTransientVfxProjectile.SpawnRubyExplosion(Projectile.GetSource_FromAI(), Projectile.Center, 140f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawNoitaBlackHole(
            Main.spriteBatch, Projectile.Center, Projectile.velocity,
            ageTicks: Age, progressRatio: Age / (float)TotalTicks, isAccelerating: Age > 90
        );
        return false;
    }
}

// ============================================================================
// 4. УЗЛЫ AXIOM
// ============================================================================
public sealed class MinaAxiomPrismNodeProjectile : ModProjectile, IMinaDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 13;

    private const int TelegraphTicks = 48;
    private const int ActiveTicks = 26;
    private const int TotalTicks = TelegraphTicks + ActiveTicks + 14;
    private int Age => TotalTicks - Projectile.timeLeft;

    private Vector2 NextNodeWorld => new(Projectile.ai[0], Projectile.ai[1]);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool CanHitPlayer(Player target) => Age >= TelegraphTicks && Age < TelegraphTicks + ActiveTicks;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Age < TelegraphTicks || Age >= TelegraphTicks + ActiveTicks)
            return false;

        float cp = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center, NextNodeWorld, 16f, ref cp
        );
    }

    public override void AI()
    {
        if (Age == TelegraphTicks && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.15f, Volume = 0.90f }, Projectile.Center);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 14, 8f, 22f, new Color(255, 204, 68), Color.White);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MinaScenePass.IsDeferredToColoredPass) return false;
        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform)
    {
        var p = EffectDrawing.MinaBossPalette.Default;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 startSc = Projectile.Center - Main.screenPosition;
        Vector2 endWorld = NextNodeWorld;
        Vector2 delta = endWorld - Projectile.Center;
        float len = delta.Length();
        float ang = delta.ToRotation();
        bool firing = Age >= TelegraphTicks;
        float fade = Age >= TelegraphTicks + ActiveTicks
            ? Math.Clamp(1f - (Age - TelegraphTicks - ActiveTicks) / 14f, 0f, 1f)
            : Math.Clamp(Age / 10f, 0f, 1f);

        if (!firing)
        {
            float charge = Age / (float)TelegraphTicks;
            Texture2D ray = EffectDrawing.ElongatedNeedleRay;
            sb.Draw(ray, startSc, null, EffectDrawing.Emission(p.AmuletGold, (0.35f + 0.55f * charge) * fade),
                ang, new Vector2(0f, ray.Height * 0.5f), new Vector2(len / ray.Width, MathHelper.Lerp(3f, 9f, charge) / ray.Height), SpriteEffects.None, 0f);
        }
        else
        {
            EffectDrawing.DrawAlchemicalBeam(
                sb, Projectile.Center, ang, len, 24f * fade, time, Projectile.whoAmI * 2.1f,
                p.ObsidianVoid, p.AmuletGold, p.HotCore, fade, scrollSpeed: 9.5f, drawNozzleBloom: false, transformMatrix: targetTransform
            );
            EffectDrawing.DrawUltraHDLightningCluster(sb, startSc, endWorld - Main.screenPosition, time * 1.8f, fade * 0.85f, p.ObsidianVoid, p.AmuletRuby, p.HotCore, sagPx: 0f);
        }

        EffectDrawing.DrawOccultWatcherEye(
            sb, startSc, sizePx: firing ? 54f : 44f, lookAngle: ang,
            openProgress: fade, chargeProgress: firing ? 1f : Age / (float)TelegraphTicks, opacity: fade,
            darkColor: p.ObsidianVoid, crimsonColor: p.ArcaneViolet, goldColor: p.AmuletGold, coreColor: p.HotCore
        );
    }
}

// ============================================================================
// 5. КОЛЬЦА ОПАСНОСТИ ДЛЯ МЕДИТАЦИИ
// ============================================================================
public sealed class MinaHazardRingProjectile : ModProjectile, IMinaDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 6;

    private const int TelegraphTicks = 50;
    private const float HalfThickness = 14f;

    private int BossIndex => (int)Projectile.ai[0];
    private float Radius => Projectile.ai[1] > 10f ? Projectile.ai[1] : 220f;
    private int RingIdx => (int)Projectile.ai[2];
    private int _age;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 420;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool CanHitPlayer(Player target) => _age >= TelegraphTicks;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_age < TelegraphTicks) return false;
        float dist = Vector2.Distance(targetHitbox.Center.ToVector2(), Projectile.Center);
        return MathF.Abs(dist - Radius) <= HalfThickness + 10f;
    }

    public override void AI()
    {
        _age++;
        int bi = BossIndex;
        if (bi >= 0 && bi < Main.maxNPCs && Main.npc[bi].active)
            Projectile.Center = Main.npc[bi].Center;
        else
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MinaScenePass.IsDeferredToColoredPass) return false;
        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform)
    {
        var p = EffectDrawing.MinaBossPalette.Default;
        bool armed = _age >= TelegraphTicks;
        float alpha = Math.Clamp(_age / 14f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        float rot = Main.GlobalTimeWrappedHourly * (RingIdx % 2 == 0 ? 1.2f : -1.4f);

        EffectDrawing.DrawExactHazardRing(
            sb, Projectile.Center, Radius, HalfThickness, rot, alpha, armed,
            p.ObsidianVoid, RingIdx == 1 ? p.AmuletRuby : p.ArcaneViolet, p.AmuletGold, targetTransform
        );
    }
}

// ============================================================================
// 6. ВРАЩАЮЩИЕСЯ ЛУЧИ МЕДИТАЦИИ
// ============================================================================
public sealed class MinaMeditationBeamProjectile : ModProjectile, IMinaDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 15;

    private const int TelegraphTicks = 44;
    private const int ActiveTicks = 290;
    private const float BeamLength = 1650f;
    private const float BeamWidth = 28f;

    private int BossIndex => (int)Projectile.ai[0];
    private float _angle;
    private int _age;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3200;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TelegraphTicks + ActiveTicks + 16;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool CanHitPlayer(Player target) => _age >= TelegraphTicks && _age < TelegraphTicks + ActiveTicks;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_age < TelegraphTicks || _age >= TelegraphTicks + ActiveTicks)
            return false;

        Vector2 end = Projectile.Center + _angle.ToRotationVector2() * BeamLength;
        float cp = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center, end, 18f, ref cp);
    }

    public override void AI()
    {
        if (_age == 0)
            _angle = Projectile.ai[1];
        _age++;

        int bi = BossIndex;
        if (bi < 0 || bi >= Main.maxNPCs || !Main.npc[bi].active)
        {
            Projectile.Kill();
            return;
        }
        Projectile.Center = Main.npc[bi].Center;

        if (_age >= TelegraphTicks)
            _angle += 0.0115f;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MinaScenePass.IsDeferredToColoredPass) return false;
        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform)
    {
        var p = EffectDrawing.MinaBossPalette.Default;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 startSc = Projectile.Center - Main.screenPosition;
        bool firing = _age >= TelegraphTicks;
        float fade = _age >= TelegraphTicks + ActiveTicks
            ? Math.Clamp(1f - (_age - TelegraphTicks - ActiveTicks) / 16f, 0f, 1f)
            : Math.Clamp(_age / 12f, 0f, 1f);

        if (!firing)
        {
            float charge = _age / (float)TelegraphTicks;
            Texture2D ray = EffectDrawing.ElongatedNeedleRay;
            sb.Draw(ray, startSc, null, EffectDrawing.Emission(p.AmuletRuby, (0.3f + 0.6f * charge) * fade),
                _angle, new Vector2(0f, ray.Height * 0.5f), new Vector2(BeamLength / ray.Width, MathHelper.Lerp(3f, 12f, charge) / ray.Height), SpriteEffects.None, 0f);
            return;
        }

        EffectDrawing.DrawAlchemicalBeam(
            sb, Projectile.Center, _angle, BeamLength, BeamWidth * fade, time, Projectile.whoAmI * 1.7f,
            p.ObsidianVoid, p.ArcaneViolet, p.HotCore, fade, scrollSpeed: 10.5f, drawNozzleBloom: true, transformMatrix: targetTransform
        );
        EffectDrawing.DrawCrimsonLightning(
            Projectile.Center, Projectile.Center + _angle.ToRotationVector2() * BeamLength,
            (_age - TelegraphTicks) / (float)ActiveTicks, Projectile.whoAmI * 3.3f,
            intensity: 0.9f * fade, blackMode: false, tint: p.AmuletGold, transformMatrix: targetTransform
        );
    }
}

// ============================================================================
// 7. OMEGA SAWBLADE
// ============================================================================
public sealed class MinaOmegaSawProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private int BossIndex => (int)Projectile.ai[0];
    private int _age;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;

    public override void SetDefaults()
    {
        Projectile.width = 68;
        Projectile.height = 68;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 170;
    }

    public override void AI()
    {
        _age++;
        Projectile.rotation += _age > 65 ? 0.42f : 0.28f;

        if (_age > 55 && _age <= 85 && BossIndex >= 0 && BossIndex < Main.maxNPCs && Main.npc[BossIndex].active)
        {
            Vector2 toBoss = (Main.npc[BossIndex].Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, toBoss * 18f, 0.08f);
        }
        else if (_age > 85)
        {
            Projectile.velocity *= 0.99f;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 ownerPos = (BossIndex >= 0 && BossIndex < Main.maxNPCs && Main.npc[BossIndex].active)
            ? Main.npc[BossIndex].Center
            : Projectile.Center;
        int state = _age < 40 ? 0 : (_age < 65 ? 1 : 2);
        EffectDrawing.DrawNoitaOmegaSawblade(
            Main.spriteBatch, Projectile.Center, Projectile.velocity,
            Projectile.rotation, state, _age - 65f, ownerPos, isHeavy: true, isBloodlust: state == 2
        );
        return false;
    }
}
