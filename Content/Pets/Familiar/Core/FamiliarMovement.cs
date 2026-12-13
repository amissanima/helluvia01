using System;
using Microsoft.Xna.Framework;
using Terraria;
using helluvia01.Content.Pets.Core;

namespace helluvia01.Content.Pets.Familiar;

internal sealed class FamiliarMovement
{
    private int stuck, idle, airborne;
    private int direction=1, bobberIndex=-1;
    public int IdleTicks=>idle;
    public int StretchTicks {get;private set;}
    private bool slept;
    private static bool WaterAt(Vector2 position,int width,int height)=>Collision.WetCollision(position,width,height) && !Collision.LavaCollision(position,width,height);
    internal static bool InWater(Projectile p)=>WaterAt(p.position,p.width,p.height);
    public void Step(FamiliarPet pet,Player owner,PetStateMachine state,FamiliarBrain brain)
    {
        Projectile p=pet.Projectile;PetProfile profile=pet.Profile;
        var motion=profile.Hop; var follow=profile.Follow;
        var data=owner.GetModPlayer<FamiliarPlayer>();
        if(StretchTicks>0)StretchTicks--;
        if(state.State==Pose.Sleep)slept=true;
        else if(slept){slept=false;if(data.Care.Habits&&!data.Quiet&&!brain.BossActive&&(brain.Task is FamiliarTask.Follow or FamiliarTask.Rest)){StretchTicks=25;pet.Say(pet.IsManul?FamiliarSpeech.ManulWake:FamiliarSpeech.Stretch,pet.IsManul);}}
        if(Math.Abs(owner.velocity.X)>.5f)direction=Math.Sign(owner.velocity.X);
        var context=new PetContext(p,owner,profile,direction);
        bool grounded=p.velocity.Y>=0 && PetContext.Supported(p);
        bool onGround=PetContext.Supported(owner);
        if(onGround)airborne=0;
        float dist=p.Distance(owner.Center);
        if(dist>follow.RescueDistance)
        {
            Vector2 safe=owner.Center-new Vector2(0,owner.height);
            if(context.Free(safe)||context.Free(safe=owner.Center))p.Center=safe;
            else p.Center=owner.Center;
            p.velocity=Vector2.Zero;stuck=idle=airborne=StretchTicks=0;state.Enter(Pose.Fly);p.netUpdate=true;
        }
        bool job=brain.Task is FamiliarTask.Sort or FamiliarTask.Deposit or FamiliarTask.Light or FamiliarTask.Investigate or FamiliarTask.Collect or FamiliarTask.Deliver or FamiliarTask.Work;
        bool rest=brain.Task==FamiliarTask.Rest;
        bool wait=brain.Task==FamiliarTask.Wait || rest;
        Vector2 target=job||wait?brain.Target:owner.Center+new Vector2(-direction*follow.Trail,-12);
        bool followSwimmer=pet.IsManul && !job && !wait && owner.wet && !owner.lavaWet;
        if(followSwimmer)
        {
            // Pick a submerged follow point rather than the usual point above the player.
            target=owner.Center-new Vector2(direction*follow.Trail,0);
            if(!WaterAt(target-p.Size/2,p.width,p.height))target=owner.Center-new Vector2(direction*follow.Trail*.5f,0);
            if(!WaterAt(target-p.Size/2,p.width,p.height))target=owner.Center;
        }
        // ignoreWater deliberately keeps vanilla drag disabled, so use actual liquid geometry.
        // Swimming takes precedence over EVERY flight/job pose (including investigate and wait).
        if(pet.IsManul && InWater(p))
        {
            p.tileCollide=false;idle=0;stuck=0;airborne=0;state.Enter(Pose.Swim);
            FluidMovement.Steer(p,target,profile.Swim);
            FaceTarget(state,p,target.X-p.Center.X);return;
        }
        if(pet.IsManul && state.State==Pose.Swim)state.Enter(Pose.Fly);
        // An airborne wait point must remain airborne. Landing logic previously
        // let the pet fall, then fly back up, producing a repeated bounce.
        // The marked rest site is a grounded center. Switch back to gravity on arrival.
        if(rest && !grounded && p.Distance(target)<=8 && context.Free(target))
        {p.Center=target;p.tileCollide=true;p.velocity=new Vector2(0,motion.Gravity);grounded=PetContext.Supported(p);if(state.State==Pose.Fly)state.Enter(FamiliarPose.Sit);}
        if(wait && (!grounded || p.Distance(target)>(rest?8:24)))
        {
            p.tileCollide=false;idle=0;state.Enter(Pose.Fly);
            FluidMovement.Steer(p,target,profile.Flight);
            FaceTarget(state,p,target.X-p.Center.X);return;
        }
        if(job || followSwimmer || p.lavaWet || p.wet || dist>follow.FlightDistance || stuck>45 || (!onGround && ++airborne>45))
        {
            p.tileCollide=false;idle=0;stuck=0;
            state.Enter((brain.Task==FamiliarTask.Investigate || brain.Task==FamiliarTask.Work) && p.Distance(target)<22 && context.Free(p.Center)
                ?FamiliarPose.Investigate:Pose.Fly);
            FluidMovement.Steer(p,target,profile.Flight);
            FaceTarget(state,p,target.X-p.Center.X);return;
        }
        if(onGround)airborne=0;
        if((state.State==Pose.Fly || state.State==Pose.Swim) && wait){state.Enter(Pose.Idle);p.tileCollide=true;}
        if(state.State==Pose.Fly || state.State==Pose.Swim)
        {
            p.tileCollide=false;
            Vector2 surface;
            if(!BubbleFlightMovement.LandingSite(context,out surface))
            {FluidMovement.Steer(p,target,profile.Flight);return;}
            var landing=surface-Vector2.UnitY*2;
            FluidMovement.Steer(p,landing,profile.Flight);
            if(p.Distance(landing)<5 && context.Free(p.Center))
            {p.velocity*=.25f;p.tileCollide=true;state.Enter(Pose.Land);stuck=0;}
            return;
        }
        p.tileCollide=true;
        float dx=(wait?target.X:context.GroundX)-p.Center.X;
        bool followNeeded=!wait && Math.Abs(dx)>follow.DeadZone && context.NeedsGroundHop;
        p.velocity.Y=Math.Min(motion.MaxFall,p.velocity.Y+motion.Gravity);
        if(pet.IsManul && grounded && !brain.BossActive && !context.Moving && !followNeeded)
        {
            if(pet.EatTicks>0){p.velocity.X*=.7f;idle=0;state.Enter(FamiliarPose.Eat);return;}
            if(pet.GrumbleTicks>0){p.velocity.X*=.7f;idle=0;state.Enter(FamiliarPose.Grumble);return;}
        }
        if(pet.PetTicks>0 && grounded && !brain.BossActive && !context.Moving && !followNeeded)
        {p.velocity.X*=.7f;idle=0;state.Enter(Pose.Petted);return;}
        if(pet.JoyTicks>0 && grounded && !context.Moving && !followNeeded)
        {p.velocity.X*=.7f;idle=0;state.Enter(FamiliarPose.Joy);return;}
        if(pet.AlertTicks>0 && grounded && !followNeeded)
        {p.velocity.X*=.7f;idle=0;state.Enter(FamiliarPose.Alert);return;}
        if(pet.IsManul && StretchTicks>0 && grounded && !brain.BossActive && !context.Moving && !followNeeded)
        {p.velocity.X*=.7f;state.Enter(FamiliarPose.Stretch);return;}
        if(!grounded)
        {
            if(state.State!=Pose.Hop)state.Enter(Pose.Hop);
            p.velocity.X+=Math.Clamp(Math.Clamp(dx/10,-motion.RunSpeed,motion.RunSpeed)-p.velocity.X,-motion.Steering,motion.Steering);
            idle=0;return;
        }
        if(state.State==Pose.Hop){state.Enter(Pose.Land);return;}
        if(state.State==Pose.Land && state.Age<profile.Clips[Pose.Land].Duration){p.velocity.X*=.8f;return;}
        if(followNeeded)
        {
            idle=0; int sign=Math.Sign(dx);state.Face(sign);
            bool fast=Math.Abs(dx)>follow.RunDistance || Math.Abs(owner.velocity.X)>motion.Speed;
            float speed=fast?motion.RunSpeed:motion.Speed;
            p.velocity.X+=Math.Clamp(Math.Clamp(dx/9,-speed,speed)-p.velocity.X,-motion.Steering,motion.Steering);
            bool obstacle=Collision.SolidCollision(p.position+new Vector2(sign*motion.ObstacleProbe,0),p.width,p.height);
            if(obstacle)
            {
                stuck++;
                if(state.State!=Pose.HopPrepare)state.Enter(Pose.HopPrepare);
                else if(state.Age>=profile.Clips[Pose.HopPrepare].Duration)
                {p.velocity.Y=-MathF.Sqrt(2*motion.Gravity*motion.StepHeight);state.Enter(Pose.Hop);}
            }
            else {stuck=Math.Abs(p.velocity.X)<.3f?stuck+1:0;state.Enter(fast?Pose.Run:FamiliarPose.Walk);}
            return;
        }
        stuck=0;p.velocity.X*=motion.Drag;idle++;
        if(owner.HeldItem.fishingPole>0)
        {
            if(idle%30==1)
            {
                bobberIndex=-1;
                foreach(var bobber in Main.ActiveProjectiles) if(bobber.bobber && bobber.owner==owner.whoAmI){bobberIndex=bobber.whoAmI;break;}
            }
            if(bobberIndex>=0 && Main.projectile[bobberIndex] is {active:true,bobber:true} hook && hook.owner==owner.whoAmI)
            {FaceTarget(state,p,hook.Center.X-p.Center.X);if(idle%180==1)pet.Say(FamiliarSpeech.Fishing);state.Enter(FamiliarPose.Sit);return;}
        }
        else bobberIndex=-1;
        if(!pet.IsManul&&data.Care.Habits&&!data.Quiet&&data.Care.Temperament!=FamiliarTemperament.Gentle&&!brain.BossActive&&!wait&&idle>60&&idle<300&&idle%90==0)
        {
            foreach(var npc in Main.ActiveNPCs)
                if(npc.type==Terraria.ID.NPCID.Butterfly && npc.Distance(p.Center)<120 && Collision.CanHitLine(p.Center,1,1,npc.Center,1,1))
                {FaceTarget(state,p,npc.Center.X-p.Center.X);pet.Say(FamiliarSpeech.Butterfly);break;}
        }
        if(idle>=data.IdleSleep)state.Enter(Pose.Sleep);
        else if(pet.IsManul && data.Care.Habits && !data.Quiet && !brain.BossActive && idle>=310 && idle<350)state.Enter(FamiliarPose.Groom);
        else if(pet.IsManul && (idle>=360 || (idle>=160 && data.Care.Habits && owner.HasBuff(Terraria.ID.BuffID.Campfire))))state.Enter(FamiliarPose.Rest);
        else if(idle>=(pet.IsManul?90:FamiliarSettings.IdleSit) || wait)state.Enter(FamiliarPose.Sit);
        else state.Enter(Pose.Idle);
    }
    private static void FaceTarget(PetStateMachine state,Projectile p,float dx)
    {if(Math.Abs(dx)>10)state.Face(Math.Sign(dx));else if(Math.Abs(p.velocity.X)>1)state.Face(Math.Sign(p.velocity.X));}
}
