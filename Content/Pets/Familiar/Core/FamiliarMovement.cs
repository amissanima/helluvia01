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
    public void Step(FamiliarPet pet,Player owner,PetStateMachine state,FamiliarBrain brain)
    {
        Projectile p=pet.Projectile;PetProfile profile=pet.Profile;
        var motion=profile.Hop; var follow=profile.Follow;
        if(Math.Abs(owner.velocity.X)>.5f)direction=Math.Sign(owner.velocity.X);
        var context=new PetContext(p,owner,profile,direction);
        bool grounded=p.velocity.Y>=0 && PetContext.Supported(p);
        bool onGround=PetContext.Supported(owner);
        float dist=p.Distance(owner.Center);
        if(dist>follow.RescueDistance)
        {
            Vector2 safe=owner.Center-new Vector2(0,owner.height);
            if(context.Free(safe)||context.Free(safe=owner.Center))p.Center=safe;
            else p.Center=owner.Center;
            p.velocity=Vector2.Zero;state.Enter(Pose.Fly);p.netUpdate=true;
        }
        bool job=brain.Task is FamiliarTask.Sort or FamiliarTask.Deposit or FamiliarTask.Light or FamiliarTask.Investigate;
        bool wait=brain.Task==FamiliarTask.Wait;
        Vector2 target=job||wait?brain.Target:owner.Center+new Vector2(-direction*follow.Trail,-12);
        if(job || wait && p.Distance(target)>36 || p.lavaWet || p.wet || dist>follow.FlightDistance || stuck>45 || (!onGround && ++airborne>45))
        {
            p.tileCollide=false;idle=0;
            state.Enter(brain.Task==FamiliarTask.Investigate && p.Distance(target)<22 && context.Free(p.Center)
                ?FamiliarPose.Investigate:Pose.Fly);
            FluidMovement.Steer(p,target,profile.Flight);
            FaceTarget(state,p,target.X-p.Center.X);return;
        }
        if(onGround)airborne=0;
        if(state.State==Pose.Fly)
        {
            p.tileCollide=false;
            Vector2 surface;
            if(wait)
            {
                surface=target; // wait points are the pet's previous resting position
                if(!context.Free(surface)) {p.velocity*=.8f;return;}
            }
            else if(!BubbleFlightMovement.LandingSite(context,out surface))
            {FluidMovement.Steer(p,target,profile.Flight);return;}
            var landing=surface-Vector2.UnitY*2;
            FluidMovement.Steer(p,landing,profile.Flight);
            if(p.Distance(landing)<5 && context.Free(p.Center))
            {p.velocity*=.25f;p.tileCollide=true;state.Enter(Pose.Land);stuck=0;}
            return;
        }
        p.tileCollide=true;
        float dx=(wait?target.X:context.GroundX)-p.Center.X;
        bool followNeeded=Math.Abs(dx)>follow.DeadZone && (wait || context.NeedsGroundHop);
        p.velocity.Y=Math.Min(motion.MaxFall,p.velocity.Y+motion.Gravity);
        if(pet.PetTicks>0 && grounded && !brain.BossActive && !context.Moving && !followNeeded)
        {p.velocity.X*=.7f;idle=0;state.Enter(Pose.Petted);return;}
        if(pet.JoyTicks>0 && grounded && !context.Moving && !followNeeded)
        {p.velocity.X*=.7f;idle=0;state.Enter(FamiliarPose.Joy);return;}
        if(pet.AlertTicks>0 && grounded && !followNeeded)
        {p.velocity.X*=.7f;idle=0;state.Enter(FamiliarPose.Alert);return;}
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
        if(idle>=FamiliarSettings.IdleSleep)state.Enter(Pose.Sleep);
        else if(idle>=FamiliarSettings.IdleSit || wait)state.Enter(FamiliarPose.Sit);
        else state.Enter(Pose.Idle);
    }
    private static void FaceTarget(PetStateMachine state,Projectile p,float dx)
    {if(Math.Abs(dx)>10)state.Face(Math.Sign(dx));else if(Math.Abs(p.velocity.X)>1)state.Face(Math.Sign(p.velocity.X));}
}
