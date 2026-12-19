#nullable enable
using helluvia01.Content.Graphics;
using helluvia01.Content.NPCs.Bosses.MestarienMestari;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class BlackApertureLance : ModProjectile, IDeferredColoredVisual
{
    private const int LaunchTick = 6;
    private const int FlightTicks = 42;
    private const int ImpactTicks = 22;
    private int Age => (int)Projectile.ai[0];
    private int ImpactAge => (int)Projectile.ai[1];
    private bool HitTile => Projectile.ai[2] == 1f;
    private bool InFlight => Age >= LaunchTick && ImpactAge == 0;
    private bool playedImpact;
    private bool compact;

    public override string Texture => "Terraria/Images/MagicPixel";
    public int ColoredDrawOrder => 8;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 260;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = LaunchTick + FlightTicks + ImpactTicks;
    }

    public override bool ShouldUpdatePosition() => InFlight;
    public override bool? CanDamage() => InFlight ? null : false;
    public override bool? CanHitNPC(NPC target) => CanDamage();
    public override bool? CanCutTiles() => false;

    public override void AI()
    {
        Projectile.ai[0]++;
        Projectile.tileCollide = InFlight;

        bool finished = ImpactAge > 0 ? ++Projectile.ai[1] > ImpactTicks : Age >= LaunchTick + FlightTicks;
        if (finished)
        {
            Projectile.Kill();
            return;
        }

        if (Main.dedServ)
            return;

        if (Age == 1 || Age % 8 == 0)
            compact = BlackApertureRift.HasActiveBoss();

        if (Age == LaunchTick)
            SoundEngine.PlaySound(SoundID.Item91 with { Pitch = -0.16f, Volume = 0.56f }, Projectile.Center);
        if (ImpactAge > 0 && !playedImpact)
        {
            playedImpact = true;
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = HitTile ? 0.22f : -0.2f, Volume = 0.45f }, Projectile.Center);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => OpenImpact(false);

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        // Keep the shot axis for the impact art even if tile collision zeroed a component.
        Projectile.velocity = oldVelocity;
        OpenImpact(true);
        return false;
    }

    private void OpenImpact(bool hitTile)
    {
        if (!InFlight)
            return;
        // One synced projectile owns both phases. The bloom is never a damaging projectile.
        Projectile.ai[1] = 1f;
        Projectile.ai[2] = hitTile ? 1f : 0f;
        Projectile.tileCollide = false;
        Projectile.netUpdate = true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!MestarienScenePass.IsDeferredToColoredPass)
            DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop) =>
        EffectDrawing.DrawBlackApertureLance(sb, Projectile.Center, Projectile.velocity, Age, LaunchTick, FlightTicks,
            ImpactAge, ImpactTicks, HitTile, onWhiteBackdrop || MestarienScenePass.IsWhiteBackdropActive, compact);
}