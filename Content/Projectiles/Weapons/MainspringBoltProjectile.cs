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
/// Точный механический болт арбалета Mainspring:
/// - ai[0] == 0: быстрый бронебойный болт (пробитие брони +10);
/// - ai[0] > 0.5f: Перегруженный болт Идеального Взвода (2.18x урона, 100% КРИТ, ПРОНЗАЕТ ВСЕ ЦЕЛИ, +18 пробития брони)!
/// </summary>
public sealed class MainspringBoltProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private bool _configured;

    private bool IsOverclocked => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 200;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.ArmorPenetration = 10;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override void AI()
    {
        if (!_configured)
        {
            _configured = true;
            if (IsOverclocked)
            {
                MainspringProfile cfg = Profile?.Mainspring ?? new MainspringProfile();
                Projectile.penetrate = cfg.OverclockedPenetrate <= 0 ? -1 : cfg.OverclockedPenetrate; // -1 = пронзает ВСЕ цели!
                Projectile.ArmorPenetration = 18;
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
            Lighting.AddLight(Projectile.Center, IsOverclocked ? new Vector3(0.95f, 0.85f, 0.45f) : new Vector3(0.28f, 0.85f, 1.05f));
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsOverclocked)
            modifiers.SetCrit();
        else
            modifiers.DisableCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.dedServ)
            return;

        if (IsOverclocked)
        {
            SoundEngine.PlaySound(SoundID.Item94 with { Pitch = 0.25f, Volume = 0.55f }, target.Center);
            EffectDrawing.SpawnMainspringPerfectFlash(target.Center, Projectile.rotation, isPerfect: true);
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 12, 10f, 30f,
                new Color(68, 224, 255), new Color(255, 224, 128), 0.89f, 7, 14, 1.15f,
                coneAngle: Projectile.rotation, coneSpread: 1.05f
            );
        }
        else
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 5, 7f, 18f,
                new Color(68, 224, 255), Color.White, 0.88f, 5, 10, 0.70f,
                coneAngle: Projectile.rotation + MathHelper.Pi, coneSpread: 1.0f
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawMainspringBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            IsOverclocked,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}
