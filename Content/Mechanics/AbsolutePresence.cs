using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;

namespace helluvia01.Content.Mechanics;

public sealed class AbsolutePresence : ModPlayer
{
    internal int Clock, Still;
    internal float Wings;
    private int poseTicks;
    private float lastAngle, lastScale;
    internal float IdleAngle => new Vector2(.68f * Player.direction, -.78f * Player.gravDir).ToRotation();
    private float PoseWeight => AbsoluteArt.Ramp(poseTicks, 0, 14);
    internal float BladeAngle => IdleAngle + MathHelper.WrapAngle(lastAngle - IdleAngle) * PoseWeight;
    internal float BladeScale => MathHelper.Lerp(.76f, lastScale, PoseWeight);
    internal float ArmAngle => MathHelper.Lerp(-1.08f * Player.direction * Player.gravDir,
        (BladeAngle - Player.fullRotation) * Player.gravDir - MathHelper.PiOver2, PoseWeight);
    internal void RememberSwing(float angle, float scale, int window)
    {
        lastAngle = angle;
        lastScale = scale;
        poseTicks = window + 14;
    }
    internal static bool Held(Player p) => p.active && !p.dead && !p.invis && p.HeldItem.ModItem is Absolute;
    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Player.whoAmI != Main.myPlayer || target.life > 0 || target.friendly || target.lifeMax <= 1 ||
            proj.ModProjectile is not (AbsoluteSwing or AbsoluteAfterstroke or AbsoluteThrone or AbsoluteShard or AbsoluteDeathBurst)) return;
        Projectile.NewProjectile(proj.GetSource_FromThis(), target.Center, Vector2.Zero,
            ModContent.ProjectileType<AbsoluteDeathBurst>(), Math.Max(1, proj.damage / 2), 2,
            Player.whoAmI, Main.rand.NextFloat(MathHelper.TwoPi));
    }
    public override void PostUpdate()
    {
        if (!Held(Player)) { Still = poseTicks = 0; Wings = 0; return; }
        Wings = Math.Max(0, Wings - 1f / 22);
        if (Player.ownedProjectileCounts[ModContent.ProjectileType<AbsoluteThrone>()] > 0) poseTicks = 0;
        else if (poseTicks > 0) poseTicks--;
        if (Main.dedServ) return;
        if (AbsoluteAtmosphere.AgeFor(Player) is not (>= 0 and < 30)) Clock++;
        Still = Player.velocity.LengthSquared() < .04f && !Player.ItemAnimationActive ? Still + 1 : 0;
    }
}

public sealed class AbsolutePresenceLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Torso);
    public override bool GetDefaultVisibility(PlayerDrawSet info) => info.shadow == 0 && AbsolutePresence.Held(info.drawPlayer);
    protected override void Draw(ref PlayerDrawSet info)
    {
        var p = info.drawPlayer;
        var state = p.GetModPlayer<AbsolutePresence>();
        Vector2 center = info.Position + p.Size * .5f;
        if (state.Wings > 0)
        {
            Vector2 back = center + new Vector2(-4 * p.direction, -8 * p.gravDir);
            for (int side = -1; side <= 1; side += 2)
            {
                // Use just the upper wing on either side of the original seraph sheet.
                Rectangle wing = new(side < 0 ? 45 : 410, 33, 313, 125);
                Vector2 size = new(43 + 20 * state.Wings, 18 + 8 * state.Wings);
                float angle = side * (.42f - .66f * state.Wings) * p.gravDir;
                Vector2 at = back + new Vector2(side * size.X * .48f, -size.Y * .24f * p.gravDir).RotatedBy(angle);
                AbsoluteArt.Glow(at, size * 1.4f, angle, .4f * state.Wings, info.DrawDataCache);
                AbsoluteArt.Draw("Seraph/Presence_Full", at, size, angle, AbsoluteArt.Ivory,
                    .85f * state.Wings, info.DrawDataCache, wing);
            }
        }
        float still = AbsoluteArt.Ramp(state.Still, 60, 100);
        float apparition = still * MathF.Pow(.5f + .5f * MathF.Cos((state.Still - 120) * .023f), 10);
        AbsoluteArt.Draw("Seraph/Presence_Faint", center - Vector2.UnitY * 82, new(370, 245), 0,
            Color.White, apparition, info.DrawDataCache);
        for (int i = 0; i < 13; i++)
        {
            float phase = ((state.Clock + i * 43) % 119) / 118f;
            float rise = Math.Min(phase, .78f);
            float x = MathF.Sin(i * 9.1f + rise * 3.1f) * (26 + i % 4 * 6);
            Vector2 at = center + new Vector2(x, (30 - rise * 124) * p.gravDir);
            float fade = AbsoluteArt.Ramp(phase, 0,.17f) * (1 - AbsoluteArt.Ramp(phase,.83f,1));
            AbsoluteArt.Draw(AbsoluteArt.Feathers[i % 3], at, new(9,14), i + rise,
                i % 3 == 2 ? AbsoluteArt.Lilac : AbsoluteArt.Ivory, fade * .8f, info.DrawDataCache);
            if (phase > .78f)
                AbsoluteArt.Draw("Particles/Star", at, new(15), 0, AbsoluteArt.Ivory,
                    fade * AbsoluteArt.Ramp(phase,.78f,.84f), info.DrawDataCache);
        }
    }
}

public sealed class AbsoluteIdleBlade : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);
    public override bool GetDefaultVisibility(PlayerDrawSet info) => info.shadow == 0 && AbsolutePresence.Held(info.drawPlayer)
        && info.drawPlayer.ownedProjectileCounts[ModContent.ProjectileType<AbsoluteSwing>()] == 0
        && info.drawPlayer.ownedProjectileCounts[ModContent.ProjectileType<AbsoluteThrone>()] == 0;
    protected override void Draw(ref PlayerDrawSet info)
    {
        var p = info.drawPlayer;
        var pose = p.GetModPlayer<AbsolutePresence>();
        Vector2 grip = p.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, pose.ArmAngle);
        if (p.gravDir < 0) grip.Y = 2 * p.Center.Y - grip.Y;
        grip = p.RotatedRelativePoint(grip) + info.Position - p.position;
        AbsoluteArt.Blade(grip, pose.BladeAngle, pose.BladeScale, pose.Clock, .06f, info.DrawDataCache);
    }
}
