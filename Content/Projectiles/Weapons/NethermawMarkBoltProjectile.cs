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
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// ПКМ-стрела метка арбалета Nethermaw (после 2.0с заряда, КД 15с):
/// Быстрый пробивающий снаряд со ScrollRibbon-хвостом, взрывающийся при попадании
/// разломом плоти (AbyssWindow + BurningShockwave + 3D DemonicRuneRing) и навешивающий метку на 18с!
/// </summary>
public sealed class NethermawMarkBoltProjectile : ModProjectile
{
    public override string Texture => TendrilBolt.AssetPath;

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
    }

    public override void AI()
    {
        _age++;

        if (_age > 4)
        {
            Vector2 fwd = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            float speed = Projectile.velocity.Length();
            NPC? best = null;
            float bestDistSq = 320f * 320f;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                Vector2 to = npc.Center - Projectile.Center;
                float dSq = to.LengthSquared();
                if (dSq < bestDistSq && Vector2.Dot(to.SafeNormalize(Vector2.Zero), fwd) > 0.65f)
                {
                    bestDistSq = dSq;
                    best = npc;
                }
            }
            if (best != null)
            {
                Vector2 desired = (best.Center - Projectile.Center).SafeNormalize(fwd) * speed;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.09f);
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
            Lighting.AddLight(Projectile.Center, new Vector3(1.15f, 0.16f, 0.30f));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        NethermawProfile cfg = Profile?.Nethermaw ?? new NethermawProfile();

        if (target.TryGetGlobalNPC(out NethermawMarkGlobalNPC mark))
            mark.ApplyMark(Projectile.owner, cfg.MarkDurationTicks, cfg.MarkMaxStacks);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.25f, Volume = 0.95f }, target.Center);
            SoundEngine.PlaySound(SoundID.NPCHit13 with { Pitch = -0.20f, Volume = 0.85f }, target.Center);

            EffectDrawing.SpawnNethermawBrandImpact(target.Center, Projectile.rotation);
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 22, 11f, 36f,
                new Color(242, 18, 48), new Color(255, 212, 216), 0.89f, 9, 18, 1.32f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.NethermawIchorParticle, target.Center, 16, 3.5f, 14f, 1.0f, 1.85f);

            Player owner = Main.player[Projectile.owner];
            if (Projectile.owner == Main.myPlayer && owner.active)
            {
                float sScale = Profile?.ScreenEffectScale ?? 1f;
                WeaponScreenEffectSystem.TriggerFisheye(owner, target.Center, -0.28f, 0.72f, 0.17f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.TriggerPixelSort(owner, target.Center, 0.45f, Projectile.rotation, 0.12f, 0.20f, 0.18f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, target.Center, Projectile.rotation.ToRotationVector2(), 6.2f, 11f, 8, 1100f, "NethermawBrandHit", owner.HeldItem, sScale);
                int stacks = target.TryGetGlobalNPC(out NethermawMarkGlobalNPC m) ? m.GetStacksFor(Projectile.owner) : 1;
                CombatText.NewText(target.Hitbox, new Color(255, 86, 104), $"BRANDED x{stacks}!", dramatic: true);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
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
            isMarkBolt: true,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}
