#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.StarVessel;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter;

/// <summary>
/// Базовый геометрический снаряд Аксиомы (обсидиан + алый контур, не парируется).
/// </summary>
public sealed class AxiomShardProjectile : ModProjectile
{
    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.ShadowBeamHostile;

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 240;
    }

    public override void AI()
    {
        if (Projectile.velocity.LengthSquared() > 0.05f)
            Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = Projectile.timeLeft < 18 ? Projectile.timeLeft / 18f : 1f;
        EffectDrawing.DrawAxiomHazardShard(
            Main.spriteBatch,
            Projectile.Center,
            Projectile.rotation,
            lengthPx: 30f,
            widthPx: 11f,
            alpha: fade
        );
        return false;
    }
}

/// <summary>
/// Особый золотой снаряд Аксиомы — реализует IStarParryable.
/// При успешном парировании Пробелом отражается обратно прямо в босса.
/// </summary>
public sealed class AxiomParryOrbProjectile : ModProjectile, IStarParryable
{
    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.ShadowBeamHostile;

    private int TargetBossIndex => (int)Projectile.ai[0];
    private bool IsReflected => Projectile.ai[1] > 0.5f;

    public bool CanBeParriedNow => Projectile.active && Projectile.hostile && !IsReflected;
    public Vector2 ParryCenterWorld => Projectile.Center;
    public float ParryCatchRadiusPx => 22f;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 260;
    }

    public StarParryResult OnStarParried(Player player, Vector2 starCenterWorld)
    {
        if (!CanBeParriedNow)
            return default;

        Projectile.ai[1] = 1f;
        Projectile.hostile = false;
        Projectile.friendly = false; // Прямой контр-урон уже наносится через IStarVesselEncounter.NotifySuccessfulParry
        Projectile.timeLeft = 45;

        Vector2 targetPos = (uint)TargetBossIndex < Main.maxNPCs && Main.npc[TargetBossIndex].active
            ? Main.npc[TargetBossIndex].Center
            : starCenterWorld - Projectile.velocity;

        Projectile.velocity = (targetPos - Projectile.Center).SafeNormalize(-Vector2.UnitY) * 34f;
        Projectile.netUpdate = true;

        return new StarParryResult(Consumed: true, ImpactWorldPos: Projectile.Center, GaugeGain: 1, DamageScale: 1f);
    }

    public override void AI()
    {
        if (!IsReflected)
            return;

        if ((uint)TargetBossIndex < Main.maxNPCs && Main.npc[TargetBossIndex] is { active: true } boss)
        {
            Vector2 toBoss = boss.Center - Projectile.Center;
            float dist = toBoss.Length();
            if (dist <= 36f)
            {
                Projectile.Kill();
                return;
            }
            Projectile.velocity = (toBoss / dist) * 36f;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = Projectile.timeLeft < 14 ? Projectile.timeLeft / 14f : 1f;
        EffectDrawing.DrawAxiomParryOrb(
            Main.spriteBatch,
            Projectile.Center,
            radiusPx: IsReflected ? 18f : 15f,
            reflected: IsReflected,
            alpha: fade
        );
        return false;
    }
}
