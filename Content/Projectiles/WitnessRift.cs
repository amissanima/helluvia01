using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles;

public sealed class WitnessRift : ModProjectile
{
    private static WitnessFireProfile Cfg => TheLastWitness.Settings;
    public override string Texture => WitnessArt.Root + "combat/impacts/impact_01";
    internal int Age => (int)Projectile.ai[0];
    internal bool Charging => Age < Cfg.ChargeTicks && Projectile.ai[1] == 0;
    internal bool Open => Age >= Cfg.ChargeTicks;
    private static int CloseStart => Cfg.ChargeTicks + Cfg.DomainTicks;
    internal bool Closing => Age >= CloseStart;
    internal float CloseProgress => MathHelper.Clamp((Age-CloseStart)/(float)Cfg.EdgeFadeOutTicks,0,1);
    internal bool Contains(Vector2 pos) => Open && !Closing && Vector2.DistanceSquared(Projectile.Center,pos) <= Cfg.Radius * Cfg.Radius;
    private bool opened;

    internal void BeginClosing(bool restart = false)
    {
        if (!Open) { Projectile.Kill(); return; }
        if (Closing && !restart) return;
        Projectile.ai[0] = CloseStart;
        Projectile.netUpdate = true;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = Cfg.RiftPulseInterval-1;
    }

    public override void AI()
    {
        var owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || Age >= CloseStart + Cfg.EdgeFadeOutTicks)
        {
            Projectile.Kill();
            return;
        }
        var state = owner.GetModPlayer<WitnessPlayer>();
        if (!Closing || state.Rift == null)
            state.RiftIndex = Projectile.whoAmI;
        Projectile.timeLeft = 2;
        Projectile.ai[0]++;
        if (Open && !opened)
        {
            opened = true;
            if (!Main.dedServ && Age < Cfg.ChargeTicks + Cfg.TelegraphTicks)
            {
                SoundEngine.PlaySound(SoundID.Item122, Projectile.Center);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(Projectile.Center, -Vector2.UnitY,
                    Cfg.ScreenShakeStrength, 5, Cfg.ScreenShakeFrames, Cfg.Radius * 2));
                for (int i = 0; i < 32; i++)
                    Dust.NewDustPerfect(Projectile.Center, DustID.TintableDustLighted,
                        Main.rand.NextVector2CircularEdge(8,8) * Main.rand.NextFloat(.3f,1f),
                        0, i % 2 == 0 ? Color.White : Color.Black, 1.4f).noGravity = true;
            }
        }
        if (Open && !Main.dedServ && Contains(owner.Center) && Age % 5 == 0)
            Dust.NewDustPerfect(owner.Center + Main.rand.NextVector2CircularEdge(15,24), DustID.TintableDustLighted,
                -Vector2.UnitY, 0, Color.White).noGravity = true;
    }

    public override bool? CanDamage() => Open && !Closing && (Age-Cfg.ChargeTicks)%Cfg.RiftPulseInterval == 0 && !Main.player[Projectile.owner].GetModPlayer<WitnessPlayer>().IsInPaintedWorld ? null : false;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Vector2.DistanceSquared(Projectile.Center, Vector2.Clamp(Projectile.Center,targetHitbox.TopLeft(),targetHitbox.BottomRight())) <= Cfg.Radius * Cfg.Radius;
    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawWitnessRift(Projectile.Center,Age,Projectile.ai[1] != 0,Cfg);
        return false;
    }
}
