using System;
using System.Collections.Immutable;
using Microsoft.Xna.Framework;
using Terraria;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Pets.Core;

public enum Pose { Idle, Turn, HopPrepare, Hop, Land, Run, Stop, Swim, Sleep, Petted = 12, Fly,
    BubbleBack, BubbleFront, Pop, Bubble, Heart, Dust, Splash, SleepZ, Item, Buff, Fallback, FirstTrick }
public readonly record struct PetClip(string Name, int Width, int Height, int Frames, int Delay, bool Loop, Vector2 Pivot)
{
    public int Duration => Frames * Delay;
    public Rectangle Frame(int tick) => new(0, Height * (Loop ? tick / Delay % Frames : Math.Min(tick / Delay, Frames - 1)), Width, Height);
}
public sealed record FollowSettings(float Rest = 40, float Trail = 56, float Prediction = 5, float DeadZone = 15,
    float RunDistance = 110, float FlightDistance = 310, float RescueDistance = 1600, int Takeoff = 45,
    int Settle = 20, int WaterDelay = 6, int StuckTicks = 75, int SearchDepth = 128, int DirectionTicks = 10);
public sealed record HopSettings(float Gravity = .52f, float Height = 18, float StepHeight = 38, float MaxFall = 12,
    float Speed = 5, float RunSpeed = 11, float Steering = .44f, float Drag = .77f, float IceDrag = .95f,
    float AirLookahead = 6, float LaunchLookahead = 5, float ObstacleProbe = 16, float StrideResponse = 16);
public sealed record FluidSettings(float Speed, float Gain, float Acceleration, float Offset, float Drop);
public sealed record BehaviorSettings(int IdleDelay = 180, int SleepDelay = 900, int PetCooldown = 180,
    float MovingSpeed = .5f, int FishingInterval = 30, float ScratchRange = 96, int CelebrationCooldown = 120, int CelebrationChance = 3);
public sealed record VisualSettings(float BubbleOffset = -14, float Radius = 35, int Inflate = 16,
    float Squash = .10f, float Tilt = .02f, float Rock = .045f, int ParticleInterval = 60, int ParticleLife = 32, float Scale = 1, int FlightRestFrame = -1, Pose FlightBody = Pose.Fly, int IdleFrame = -1, int SwimFrame = -1, int SleepFrame = -1)
{
    public ImmutableDictionary<Pose, int> HeldFrames { get; init; } = ImmutableDictionary<Pose, int>.Empty;
    public bool ParticlesEnabled { get; init; } = true;
    public EffectDrawing.CompanionSpritePreset Sprites { get; init; } = EffectDrawing.CompanionSprites;
}
public sealed record BonusSettings(bool Enabled = false, float WaterSpeed = .05f, float SleepRange = 96, int CombatDelay = 360);
public sealed record PetProfile(string Folder, ImmutableDictionary<Pose, PetClip> Clips, Point Hitbox,
    FollowSettings Follow, HopSettings Hop, FluidSettings Flight, FluidSettings Swim, BehaviorSettings Behavior,
    VisualSettings Visual, BonusSettings Bonuses, IPetBehavior Personality)
{
    public string Path(string mod, Pose pose) => mod + "/" + Folder + "/" + Clips[pose].Name;
}

public readonly record struct PetContext(Projectile Pet, Player Owner, PetProfile Profile, int TravelDirection)
{
    public bool Authority => Pet.owner == Main.myPlayer;
    public float GroundX => Owner.Center.X + Owner.velocity.X * Profile.Follow.Prediction -
        TravelDirection * (Moving ? Profile.Follow.Trail : Profile.Follow.Rest);
    public bool NeedsGroundHop => Math.Abs(GroundX - Pet.Center.X) > Profile.Follow.DeadZone &&
        (Moving || Math.Abs(Owner.Center.X - Pet.Center.X) > Profile.Follow.Rest + Profile.Follow.DeadZone);
    public bool MovingHorizontally => Math.Abs(Owner.velocity.X) > Profile.Behavior.MovingSpeed;
    public bool Moving => Owner.velocity.LengthSquared() > Profile.Behavior.MovingSpeed * Profile.Behavior.MovingSpeed;
    public static bool Supported(Entity e) => Collision.TileCollision(e.position, Vector2.UnitY * 2, e.width, e.height).Y < 2;
    public bool Free(Vector2 center) => !Collision.SolidCollision(center - Pet.Size / 2, Pet.width, Pet.height);
}

public sealed class PetStateMachine(Projectile pet)
{
    public Pose State => (Pose)(int)pet.ai[0];
    public int Age => (int)pet.ai[1];
    public int Facing => pet.ai[2] < 0 ? -1 : 1;
    public void Face(int direction)
    {
        if (direction == 0 || direction == Facing || pet.owner != Main.myPlayer) return;
        pet.ai[2] = direction;
        pet.netUpdate = true;
    }
    public void Enter(Pose next)
    {
        if (State == next || pet.owner != Main.myPlayer) return;
        pet.ai[0] = (int)next;
        pet.ai[1] = 0;
        pet.netUpdate = true;
    }
    public void Tick() => pet.ai[1]++;
}

public readonly record struct PetAnimator(PetProfile Profile, PetStateMachine Machine)
{
    public PetClip Clip => Profile.Clips[Machine.State];
    public Rectangle Frame => Clip.Frame(Machine.Age);
    public bool Finished => Machine.Age >= Clip.Duration;
    public bool EnteredFrame(int frame) => Machine.Age % Clip.Delay == 0 && Frame.Y / Clip.Height == frame;
    public bool Midpoint => EnteredFrame(Clip.Frames / 2);
}

