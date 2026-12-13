using System;
using helluvia01.Content.Particles;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.ID;
using Terraria.DataStructures;

namespace helluvia01.Content.Pets.Core;

public abstract class BasePetItem<TPet,TBuff> : ModItem where TPet : BaseCompanionPet where TBuff : ModBuff
{
    protected abstract PetProfile Profile { get; }
    public override string Texture => Profile.Path(Mod.Name, Pose.Item);
    public override void SetDefaults()
    {
        Item.DefaultToVanitypet(ModContent.ProjectileType<TPet>(), ModContent.BuffType<TBuff>());
        var icon = Profile.Clips[Pose.Item];
        Item.width = icon.Width;
        Item.height = icon.Height;
        Item.rare = ItemRarityID.Blue;
    }
    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity,
        int type, int damage, float knockback)
    {
        player.AddBuff(Item.buffType, 2);
        return false;
    }
}
public abstract class BasePetBuff<TPet> : ModBuff where TPet : BaseCompanionPet
{
    protected abstract PetProfile Profile { get; }
    public override string Texture => Profile.Path(Mod.Name, Pose.Buff);
    public override void SetStaticDefaults() { Main.vanityPet[Type] = true; Main.buffNoTimeDisplay[Type] = true; }
    public override void Update(Player player, ref int buffIndex)
    {
        player.buffTime[buffIndex] = 18000;
        int type = ModContent.ProjectileType<TPet>();
        if (player.whoAmI == Main.myPlayer && !player.dead && player.ownedProjectileCounts[type] == 0)
            Projectile.NewProjectile(player.GetSource_Buff(buffIndex), player.Center, Vector2.Zero, type, 0, 0, player.whoAmI);
    }
}
public abstract class BaseCompanionPet : ModProjectile
{
    public abstract PetProfile Profile { get; }
    public abstract int BuffType { get; }
    public override string Texture => Profile.Path(Mod.Name, Pose.Fallback);
    private Dictionary<Pose, Asset<Texture2D>> sheets;
    private PetStateMachine state;
    protected virtual IPetMovement Ground { get; } = new GroundHopMovement();
    protected virtual IPetMovement Swim { get; } = new SwimMovement();
    protected virtual IPetMovement Flight { get; } = new BubbleFlightMovement();
    private readonly IdleBehaviors behaviors = new();
    private readonly PetRenderer renderer = new();
    private int airborne, settled, wet, stuck;
    private bool preparingFlight;
    private int travelDirection, reverseTicks, scratchCooldown, starCooldown;
    private ushort warmthTicks;
    private byte heartTicks, starTicks;
    internal void CelebrateKill()
    {
        if (starCooldown > 0 || !Main.rand.NextBool(Profile.Behavior.CelebrationChance)) return;
        starCooldown = Profile.Behavior.CelebrationCooldown;
        starTicks = Profile.Visual.Sprites.StarTicks;
        Projectile.netUpdate = true;
    }
    public override void SendExtraAI(System.IO.BinaryWriter writer)
    {
        writer.Write(heartTicks);
        writer.Write(starTicks);
        writer.Write(warmthTicks);
    }
    public override void ReceiveExtraAI(System.IO.BinaryReader reader)
    {
        heartTicks = reader.ReadByte();
        starTicks = reader.ReadByte();
        warmthTicks = reader.ReadUInt16();
    }
    internal bool Sleeping => state?.State == Pose.Sleep;
    public override void SetStaticDefaults()
    {
        Main.projPet[Type] = true;
        if (Main.dedServ) return;
        sheets = new(Profile.Clips.Count);
        foreach (var (pose, clip) in Profile.Clips)
        {
            var asset = ModContent.Request<Texture2D>(Profile.Path(Mod.Name, pose), AssetRequestMode.ImmediateLoad);
            if (asset.Width() != clip.Width || asset.Height() != clip.Height * clip.Frames)
                throw new InvalidOperationException("Invalid companion sprite sheet: " + clip.Name);
            sheets[pose] = asset;
        }
    }
    public override void SetDefaults()
    {
        Projectile.width = Profile.Hitbox.X;
        Projectile.height = Profile.Hitbox.Y;
        Projectile.netImportant = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180;
    }
    public override bool? CanDamage() => false;
    public override bool OnTileCollide(Vector2 oldVelocity) => false;
    public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac)
    {
        fallThrough = Main.player[Projectile.owner].Top.Y > Projectile.Bottom.Y;
        return true;
    }
    public override void AI()
    {
        var p = Projectile;
        var owner = Main.player[p.owner];
        if (!owner.active || owner.dead || !owner.HasBuff(BuffType))
        {
            if (p.owner == Main.myPlayer || !owner.active) p.Kill();
            return;
        }
        owner.GetModPlayer<CompanionPlayer>().Companion = p.whoAmI;
        p.timeLeft = 2;
        state ??= new(p);
        state.Tick();
        if (travelDirection == 0) travelDirection = owner.direction;
        int direction = Math.Sign(owner.velocity.X);
        reverseTicks = direction != travelDirection && Math.Abs(owner.velocity.X) > Profile.Behavior.MovingSpeed ? reverseTicks + 1 : 0;
        if (reverseTicks >= Profile.Follow.DirectionTicks) travelDirection = direction;
        var c = new PetContext(p, owner, Profile, travelDirection);
        if (heartTicks > 0) heartTicks--;
        if (starTicks > 0) starTicks--;
        if (starCooldown > 0) starCooldown--;
        if (scratchCooldown > 0) scratchCooldown--;
        if (c.Authority && scratchCooldown == 0 && (p.Hitbox.Contains(Main.MouseWorld.ToPoint()) || owner.Distance(p.Center) <= Profile.Behavior.ScratchRange) &&
            owner.GetModPlayer<CompanionPlayer>().ConsumeScratch())
        {
            scratchCooldown = Profile.Behavior.PetCooldown;
            heartTicks = Profile.Visual.Sprites.HeartTicks;
            warmthTicks = EffectDrawing.PetWarmth.Duration;
            if (!c.Moving && PetContext.Supported(p) && state.State is not (Pose.Fly or Pose.Swim))
                state.Enter(Pose.Petted);
            p.netUpdate = true;
        }
        if (warmthTicks > 0)
        {
            var warmth = EffectDrawing.PetWarmth;
            if (!Main.dedServ) Lighting.AddLight(p.Center, warmth.Amber.ToVector3() * warmth.Strength(warmthTicks));
            warmthTicks--;
        }
        var anim = new PetAnimator(Profile, state);
        var f = Profile.Follow;
        bool water = p.wet && !p.lavaWet && !p.honeyWet && !p.shimmerWet;
        bool supported = PetContext.Supported(owner);
        airborne = supported ? 0 : airborne + 1;
        settled = supported ? settled + 1 : 0;
        wet = Math.Clamp(wet + (water ? 1 : -1), 0, f.WaterDelay);
        float distance = p.Distance(owner.Center);
        bool obstructed = c.NeedsGroundHop && Math.Abs(p.velocity.X) < Profile.Behavior.MovingSpeed;
        stuck = obstructed ? stuck + 1 : 0;
        if (c.Authority && distance > f.RescueDistance)
        {
            var rescue = owner.Center - Vector2.UnitY * owner.height;
            if (c.Free(rescue) || c.Free(rescue = owner.Center))
            {
                p.Center = rescue;
                p.velocity = Vector2.Zero;
                p.netUpdate = true;
                state.Enter(Pose.Fly);
            }
        }
        if (p.lavaWet) state.Enter(Pose.Fly);
        else if (wet == f.WaterDelay) state.Enter(Pose.Swim);
        else if (state.State == Pose.Swim && wet == 0) state.Enter(Pose.Fly);
        else if (state.State is not (Pose.Swim or Pose.Fly) &&
            (airborne >= f.Takeoff || distance > f.FlightDistance || stuck >= f.StuckTicks || preparingFlight))
        {
            if (c.Authority && PetContext.Supported(p) && !preparingFlight)
            {
                state.Enter(Pose.HopPrepare);
                preparingFlight = true;
            }
            if (!preparingFlight || anim.Finished) state.Enter(Pose.Fly);
        }
        if (state.State != Pose.HopPrepare) preparingFlight = false;
        if (state.State == Pose.Fly)
        {
            p.tileCollide = false;
            if (settled >= f.Settle && distance < f.RunDistance && !p.lavaWet &&
                BubbleFlightMovement.LandingSite(c, out var surface))
            {
                var approach = surface - Vector2.UnitY * 2;
                FluidMovement.Steer(p, approach, Profile.Flight);
                if (p.Distance(approach) < 4 && c.Free(p.Center))
                {
                    p.velocity *= Profile.Hop.Drag;
                    state.Enter(Pose.Land);
                    stuck = 0;
                }
            }
            else Flight.Step(c, state, anim);
        }
        else if (state.State == Pose.Swim)
        {
            p.tileCollide = true;
            Swim.Step(c, state, anim);
        }
        else if (!preparingFlight)
        {
            behaviors.Step(c, state, anim);
            Ground.Step(c, state, anim);
        }
        p.spriteDirection = state.Facing;
        if (!Main.dedServ) renderer.Update(c, state);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        if (state == null) return true; // Use the registered fallback until the first AI update.
        if (warmthTicks > 0) EffectDrawing.DrawPetWarmth(Projectile.Center, warmthTicks);
        renderer.Draw(Projectile, Profile, state, ((BaseCompanionPet)ModContent.GetModProjectile(Type)).sheets, lightColor, heartTicks, starTicks);
        return false;
    }
}

