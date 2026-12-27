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
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// ЛКМ-снаряд арбалета Nethermaw (Tendril Bolt):
/// 1) Медленный баллистический полёт с мясисто-багровым хвостом ScrollRibbon.fx;
/// 2) При попадании в тайл прорывает живую пасть-гнездо (DrawNethermawNestMaw + BurningShockwave);
/// 3) Выпускает объёмные 3D-щупальца (EldritchTentacleStrand + EldritchTentacle.fxb) с кобровым замахом,
///    хлёстким ударом-разрезом, дальностью 500px и Infernum-безопасным лайфстилом!
/// </summary>
public sealed class NethermawTendrilBoltProjectile : ModProjectile
{
    public override string Texture => TendrilBolt.AssetPath;

    private const int TrailCap = 14;
    private const int MaxTentacles = 7;

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private readonly EldritchTentacleStrand[] _strands = new EldritchTentacleStrand[MaxTentacles];
    private static int _globalNestCounter;
    private static readonly List<Projectile> _nestScratch = new(8);

    private bool _isNest;
    private int _nestOrder;
    private int _nestAge;
    private Vector2 _surfaceNormal = -Vector2.UnitY;
    private Vector2? _currentLookTarget;
    private float _nestPulse;
    private float _nestSeed;
    private int _activeTentacleCount = 2;
    private bool _isMarkedFrenzy;

    public bool IsNest => _isNest;
    public int NestOrder => _nestOrder;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 240;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 18;
    }

    public override bool? CanDamage() => !_isNest;

    public override void AI()
    {
        NethermawProfile cfg = Profile?.Nethermaw ?? new NethermawProfile();

        if (!_isNest)
        {
            Projectile.velocity.Y = MathF.Min(20f, Projectile.velocity.Y + cfg.LmbGravityPerTick);
            if (Projectile.velocity.LengthSquared() > 0.25f)
                Projectile.rotation = Projectile.velocity.ToRotation();

            int keep = Math.Min(_trailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _trail[i] = _trail[i - 1];
            _trail[0] = Projectile.Center;
            _trailCount = keep + 1;

            if (!Main.dedServ)
            {
                Lighting.AddLight(Projectile.Center, new Vector3(0.85f, 0.12f, 0.22f));
                if (Main.GameUpdateCount % 2 == 0)
                {
                    ParticleSystem.Spawn(
                        EffectDrawing.NethermawIchorParticle,
                        Projectile.Center + Main.rand.NextVector2Circular(5f, 5f),
                        -Projectile.velocity * 0.12f + Main.rand.NextVector2Circular(1.2f, 1.2f),
                        scaleMult: Main.rand.NextFloat(0.75f, 1.30f),
                        lifetimeOverride: 16
                    );
                }
            }
            return;
        }

        _nestAge++;
        Projectile.velocity = Vector2.Zero;
        if (_nestPulse > 0f)
            _nestPulse = MathF.Max(0f, _nestPulse - 0.065f);

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.82f, 0.10f, 0.20f) * (0.85f + 0.35f * _nestPulse));

        UpdateNestTentacles(cfg);
    }

    private void UpdateNestTentacles(NethermawProfile cfg)
    {
        float reach = cfg.TentacleMaxReachPx;
        Player owner = Main.player[Projectile.owner];

        NPC? target = NethermawMarkGlobalNPC.FindMarkedTargetInRange(Projectile.owner, Projectile.Center, reach, out int markStacks);
        _isMarkedFrenzy = target != null && markStacks > 0;

        if (target == null)
        {
            float bestDistSq = reach * reach;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                float dSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    target = npc;
                }
            }
        }

        _currentLookTarget = target?.Center;
        _activeTentacleCount = Math.Clamp(cfg.BaseTentaclesPerNest + (_isMarkedFrenzy ? markStacks : 0), 1, MaxTentacles);
        int strikeInterval = _isMarkedFrenzy ? cfg.TentacleMarkedIntervalTicks : cfg.TentacleBaseIntervalTicks;

        for (int t = 0; t < _activeTentacleCount; t++)
        {
            _strands[t] ??= new EldritchTentacleStrand();
            EldritchTentacleStrand strand = _strands[t];
            strand.EnsureInitialized(Projectile.Center, _surfaceNormal, _nestSeed + t * 37.3f, initialDelay: 8 + t * 8);

            bool lashed = strand.Update(
                Projectile.Center,
                _surfaceNormal,
                target,
                t,
                _activeTentacleCount,
                strikeInterval,
                _isMarkedFrenzy
            );

            if (lashed && target != null)
            {
                _nestPulse = 0.95f;
                float strikeAng = (target.Center - Projectile.Center).ToRotation();
                ExecuteTentacleStrike(owner, target, cfg, _isMarkedFrenzy, strikeAng);
            }
        }
    }

    private void ExecuteTentacleStrike(Player owner, NPC target, NethermawProfile cfg, bool markedTarget, float strikeAngle)
    {
        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.TentacleDamageMult));
            int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();
            bool crit = Main.rand.Next(100) < critChance;
            int hitDir = target.Center.X >= Projectile.Center.X ? 1 : -1;

            owner.ApplyDamageToNPC(target, dmg, 1.8f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());

            int healRoll = markedTarget ? 2 : 1;
            if (owner.TryGetModPlayer(out NethermawPlayer nmp))
                nmp.TryApplyInfernumLifesteal(healRoll, target.Center);
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.NPCHit13 with { Pitch = markedTarget ? 0.15f : -0.15f, Volume = 0.48f }, target.Center);
            EffectDrawing.SpawnNethermawTentacleSlash(target.Center, strikeAngle, markedTarget);
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, markedTarget ? 9 : 6, 8f, 24f,
                new Color(238, 18, 48), new Color(255, 206, 212), 0.89f, 6, 13, markedTarget ? 0.95f : 0.78f,
                coneAngle: strikeAngle, coneSpread: 1.05f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.NethermawIchorParticle, target.Center, 6, 2.5f, 10f, 0.75f, 1.45f);
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_isNest)
            return false;

        Vector2 normal = -oldVelocity.SafeNormalize(Vector2.UnitY);
        if (MathF.Abs(Projectile.velocity.X - oldVelocity.X) > 0.1f)
            normal = new Vector2(-MathF.Sign(oldVelocity.X), 0f);
        else if (MathF.Abs(Projectile.velocity.Y - oldVelocity.Y) > 0.1f)
            normal = new Vector2(0f, -MathF.Sign(oldVelocity.Y));

        _surfaceNormal = normal.SafeNormalize(-Vector2.UnitY);
        SproutNest();
        return false;
    }

    private void SproutNest()
    {
        NethermawProfile cfg = Profile?.Nethermaw ?? new NethermawProfile();
        _isNest = true;
        _nestOrder = ++_globalNestCounter;
        _nestSeed = Projectile.identity * 19.7f + 3.1f;
        _nestPulse = 1.0f;

        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.timeLeft = Math.Max(180, cfg.NestDurationTicks);
        Projectile.netUpdate = true;

        _nestScratch.Clear();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Projectile.owner && p.type == Type
                && p.ModProjectile is NethermawTendrilBoltProjectile nb && nb.IsNest)
                _nestScratch.Add(p);
        }
        _nestScratch.Sort((a, b) => ((NethermawTendrilBoltProjectile)a.ModProjectile).NestOrder.CompareTo(((NethermawTendrilBoltProjectile)b.ModProjectile).NestOrder));
        int cap = Math.Max(1, cfg.MaxActiveNests);
        while (_nestScratch.Count > cap)
        {
            _nestScratch[0].Kill();
            _nestScratch.RemoveAt(0);
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.NPCDeath1 with { Pitch = -0.35f, Volume = 0.88f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.45f, Volume = 0.72f }, Projectile.Center);
            EffectDrawing.SpawnNethermawNestBreach(Projectile.Center, _surfaceNormal.ToRotation());
            ParticleSystem.SpawnBurst(EffectDrawing.NethermawIchorParticle, Projectile.Center, 18, 3.5f, 13f, 0.90f, 1.75f);
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 14, 7f, 22f,
                new Color(224, 18, 44), new Color(6, 0, 5), 0.88f, 8, 16, 0.95f,
                coneAngle: _surfaceNormal.ToRotation(), coneSpread: 1.65f
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        if (!_isNest)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Texture2D? glowTex = ModContent.HasAsset(TendrilBolt.GlowAssetPath)
                ? ModContent.Request<Texture2D>(TendrilBolt.GlowAssetPath, AssetRequestMode.ImmediateLoad).Value
                : null;

            EffectDrawing.DrawNethermawTendrilBoltFlight(
                Main.spriteBatch,
                tex,
                glowTex,
                _trail.AsSpan(0, _trailCount),
                Projectile.Center,
                Projectile.rotation,
                lightColor,
                isMarkBolt: false,
                transformMatrix: view
            );
            return false;
        }

        float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(_nestAge / 12f, 0f, 1f));
        float fadeOut = Math.Clamp(Projectile.timeLeft / 30f, 0f, 1f);
        float fade = fadeIn * fadeOut;
        EldritchTentacleStyle style = _isMarkedFrenzy
            ? EldritchTentacleStyle.NethermawFrenzy
            : EldritchTentacleStyle.NethermawFlesh;

        for (int t = 0; t < _activeTentacleCount; t++)
        {
            EldritchTentacleStrand? strand = _strands[t];
            if (strand == null || !strand.Initialized)
                continue;

            EffectDrawing.DrawEldritchTentacle(
                Main.spriteBatch,
                Projectile.Center,
                strand.CurrentTipWorld,
                _surfaceNormal,
                in style,
                strand.LashFlash,
                strand.CoilAmount,
                strand.WhipWavePhase,
                frenzy01: _isMarkedFrenzy ? 1f : 0f,
                strand.Seed,
                fade,
                view
            );
        }

        EffectDrawing.DrawNethermawNestMaw(
            Main.spriteBatch,
            Projectile.Center,
            _surfaceNormal,
            _currentLookTarget,
            fade,
            _nestPulse,
            _isMarkedFrenzy,
            _nestSeed,
            view
        );
        return false;
    }
}
