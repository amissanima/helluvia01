using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace helluvia01.Content.Pets.Core;

public interface IPetMovement { void Step(in PetContext c, PetStateMachine state, PetAnimator animation); }

public sealed class GroundHopMovement : IPetMovement
{
    public void Step(in PetContext c, PetStateMachine state, PetAnimator animation)
    {
        var p = c.Pet;
        var hop = c.Profile.Hop;
        float dx = c.GroundX - p.Center.X;
        bool advancing = c.MovingHorizontally;
        bool follow = c.NeedsGroundHop;
        bool grounded = p.velocity.Y >= 0 && PetContext.Supported(p);
        bool fast = Math.Abs(dx) > c.Profile.Follow.RunDistance || Math.Abs(c.Owner.velocity.X) > hop.Speed;
        int direction = Math.Sign(dx);
        p.tileCollide = true;
        p.velocity.Y = Math.Min(hop.MaxFall, p.velocity.Y + hop.Gravity);
        if (advancing)
        {
            // Track the moving follow point. Overshooting it slows the next stride
            // without turning the pet back toward a point behind the player.
            int heading = c.TravelDirection;
            float pace = Math.Max(0, c.Owner.velocity.X * heading);
            float stride = Math.Clamp(pace + dx * heading / hop.StrideResponse, 0, hop.RunSpeed);
            p.velocity.X += Math.Clamp(heading * stride - p.velocity.X, -hop.Steering, hop.Steering);
            state.Face(heading);
            state.Enter(Pose.Run);
            if (grounded)
            {
                var ahead = new Vector2(heading * hop.ObstacleProbe, 0);
                bool obstacle = Collision.SolidCollision(p.position + ahead, p.width, p.height);
                p.velocity.Y = -MathF.Sqrt(2 * hop.Gravity * (obstacle ? hop.StepHeight : hop.Height));
            }
            return;
        }
        if (!grounded)
        {
            if (state.State is not (Pose.Hop or Pose.Run)) state.Enter(fast ? Pose.Run : Pose.Hop);
            float max = fast ? hop.RunSpeed : hop.Speed;
            float target = Math.Clamp(dx / hop.AirLookahead, -max, max);
            p.velocity.X += Math.Clamp(target - p.velocity.X, -hop.Steering, hop.Steering);
            return;
        }
        var tile = Framing.GetTileSafely(p.Bottom.ToTileCoordinates());
        p.velocity.X *= tile.HasTile && TileID.Sets.IceSkateSlippery[tile.TileType] ? hop.IceDrag : hop.Drag;
        switch (state.State)
        {
            case Pose.Run:
            case Pose.Hop: state.Enter(Pose.Land); return;
            case Pose.Land:
                if (!animation.Finished) return;
                state.Enter(follow ? Pose.Idle : Pose.Stop); return;
            case Pose.Stop:
                if (!follow && !animation.Finished) return;
                state.Enter(Pose.Idle); return;
            case Pose.Turn:
                if (animation.Midpoint && follow) state.Face(direction);
                if (animation.Finished) state.Enter(Pose.Idle);
                return;
            case Pose.HopPrepare:
                if (!follow) { state.Enter(Pose.Stop); return; }
                if (!animation.Finished || !c.Authority) return;
                var ahead = new Vector2(direction * hop.ObstacleProbe, 0);
                bool obstacle = Collision.SolidCollision(p.position + ahead, p.width, p.height);
                p.velocity = new(direction * Math.Min(Math.Abs(dx) / hop.LaunchLookahead, fast ? hop.RunSpeed : hop.Speed),
                    -MathF.Sqrt(2 * hop.Gravity * (obstacle ? hop.StepHeight : hop.Height)));
                state.Enter(obstacle ? Pose.Hop : Pose.Run);
                return;
        }
        if (follow) state.Enter(direction == state.Facing ? Pose.HopPrepare : Pose.Turn);
    }
}

public abstract class FluidMovement : IPetMovement
{
    protected abstract FluidSettings Settings(PetProfile profile);
    public virtual void Step(in PetContext c, PetStateMachine state, PetAnimator animation)
    {
        var s = Settings(c.Profile);
        var target = c.Owner.Center + c.Owner.velocity * c.Profile.Follow.Prediction + new Vector2(-c.TravelDirection * s.Offset, s.Drop);
        Steer(c.Pet, target, s);
        if ((state.State != Pose.Fly || c.MovingHorizontally) && Math.Abs(target.X - c.Pet.Center.X) > c.Profile.Follow.DeadZone &&
            Math.Sign(target.X - c.Pet.Center.X) == Math.Sign(c.Pet.velocity.X)) state.Face(Math.Sign(c.Pet.velocity.X));
    }
    private static Vector2 Limit(Vector2 v, float max) => v.LengthSquared() > max * max ? v * (max / v.Length()) : v;
    public static void Steer(Projectile p, Vector2 target, FluidSettings s)
    {
        var desired = Limit((target - p.Center) * s.Gain, s.Speed);
        p.velocity += Limit(desired - p.velocity, s.Acceleration);
    }
}
public sealed class SwimMovement : FluidMovement
{
    protected override FluidSettings Settings(PetProfile profile) => profile.Swim;
}
public sealed class BubbleFlightMovement : FluidMovement
{
    protected override FluidSettings Settings(PetProfile profile) => profile.Flight;
    public static bool LandingSite(in PetContext c, out Vector2 center)
    {
        var p = c.Pet;
        // A wide pet may not fit in the shaft the player landed in. Try both shoulders
        // and the owner's column, starting above step height.
        for (int column = 0; column < 3; column++)
        {
            float x = column switch { 0 => c.GroundX, 1 => c.Owner.Center.X, _ => 2 * c.Owner.Center.X - c.GroundX };
            center = new(x, c.Owner.Bottom.Y - p.height / 2f - c.Profile.Hop.StepHeight);
            if (c.Free(center) && FindFloor(c, ref center)) return true;
        }
        center = default;
        return false;
    }
    private static bool FindFloor(in PetContext c, ref Vector2 center)
    {
        var p = c.Pet;
        var down = new Vector2(0, 4);
        for (int i = 0; i < c.Profile.Follow.SearchDepth; i += 4)
        {
            var step = Collision.TileCollision(center - p.Size / 2, down, p.width, p.height);
            center += step;
            if (step.Y < down.Y) return true;
        }
        return false;
    }
}

