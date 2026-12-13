using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Pets.Core;

internal sealed class PetRenderer
{
    private struct Particle
    {
        public Pose Pose;
        public Vector2 Position, Velocity;
        public int Age, Duration;
    }
    private readonly Particle[] particles = new Particle[8];
    private int next;
    private Pose previous;
    private float strain, previousSpeed;
    private int flightTick;
    private float flightTilt;
    private Vector2 lastBubbleCenter;

    private void Emit(Pose pose, Vector2 position, Vector2 velocity, int duration)
    {
        particles[next] = new() { Pose = pose, Position = position, Velocity = velocity, Duration = duration };
        next = (next + 1) % particles.Length;
    }
    public void Update(in PetContext c, PetStateMachine state)
    {
        var p = c.Pet;
        var v = c.Profile.Visual;
        foreach (ref var particle in particles.AsSpan())
            if (particle.Age < particle.Duration) { particle.Age++; particle.Position += particle.Velocity; }
        strain = MathHelper.Lerp(strain, Math.Clamp(p.velocity.X - previousSpeed, -1, 1), v.Sprites.StrainResponse);
        previousSpeed = p.velocity.X;
        var pose = state.State;
        if (pose != Pose.Fly || previous != Pose.Fly)
        {
            flightTick = 0;
            flightTilt = 0;
        }
        else if (c.MovingHorizontally)
        {
            flightTick++;
            float targetTilt = Math.Clamp(p.velocity.X * v.Tilt, -v.Sprites.MaxTilt, v.Sprites.MaxTilt);
            flightTilt = MathHelper.Lerp(flightTilt, targetTilt, v.Sprites.StrainResponse);
        }
        if (pose != previous && v.ParticlesEnabled)
        {
            if (previous == Pose.Fly) Emit(Pose.Pop, lastBubbleCenter, Vector2.Zero, c.Profile.Clips[Pose.Pop].Duration);
            if (previous == Pose.Swim || pose == Pose.Swim) Emit(Pose.Splash, p.Bottom, -Vector2.UnitY * v.Sprites.SplashRise, v.ParticleLife);
            
            if (pose == Pose.Land && !p.wet && PetContext.Supported(p)) Emit(Pose.Dust, p.Bottom, -p.velocity * v.Sprites.DustRecoil, v.ParticleLife);
        }
        if (v.ParticlesEnabled && state.Age > 0 && state.Age % v.ParticleInterval == 0 && pose is Pose.Fly or Pose.Swim or Pose.Sleep)
            Emit(pose == Pose.Sleep ? Pose.SleepZ : Pose.Bubble, p.Top, -Vector2.UnitY * v.Sprites.BubbleRise, v.ParticleLife);
        previous = pose;
        lastBubbleCenter = p.Bottom + Vector2.UnitY * v.BubbleOffset * v.Scale;
    }
    public void Draw(Projectile p, PetProfile profile, PetStateMachine state, Dictionary<Pose, Asset<Texture2D>> sheets, Color light, int heartTicks, int starTicks)
    {
        var pose = state.State;
        var visual = profile.Visual;
        var clip = profile.Clips[pose];
        int motionTick = pose == Pose.Fly ? flightTick : state.Age;
        float wave = MathF.Sin(motionTick * visual.Sprites.Frequency);
        float squash = pose switch {
            Pose.HopPrepare => visual.Squash * Math.Clamp((float)state.Age / clip.Duration, 0, 1),
            Pose.Land => visual.Squash * Math.Max(0, 1 - (float)state.Age / clip.Duration),
            Pose.Idle or Pose.Sleep => wave * visual.Sprites.Breath, _ => 0 };
        var bodyScale = new Vector2(1 + squash, 1 / (1 + squash));
        var pivot = p.Bottom;
        float rotation = pose == Pose.Idle && Main.raining ? -visual.Sprites.RainAngle * state.Facing : 0;
        var center = pivot + Vector2.UnitY * visual.BubbleOffset * visual.Scale;
        float inflate = MathHelper.SmoothStep(0, 1, Math.Min(1, (state.Age + 1f) / visual.Inflate));
        var bubbleScale = new Vector2(1 + strain * visual.Sprites.BubbleStrain, 1 - strain * visual.Sprites.BubbleStrain) * (visual.Radius / visual.Sprites.ReferenceRadius) * inflate;
        if (pose == Pose.Fly)
        {
            rotation = flightTilt + wave * visual.Rock;
            pivot = center + (pivot - center).RotatedBy(rotation) + Vector2.UnitY * wave * visual.Sprites.RockHeight;
            DrawLayer(Pose.BubbleBack, center, 0, rotation, bubbleScale, inflate);
        }
        var body = pose == Pose.Fly ? visual.FlightBody : pose;
        int restFrame = pose switch
        {
            Pose.Idle => visual.IdleFrame,
            Pose.Fly => visual.FlightRestFrame,
            Pose.Swim => visual.SwimFrame,
            Pose.Sleep => visual.SleepFrame,
            _ => visual.HeldFrames.TryGetValue(pose, out int frame) ? frame : -1
        };
        if (pose == Pose.Swim)
        {
            // Layer a gentle stroke over the swimming frames.
            float stroke = wave * visual.Sprites.Breath;
            bodyScale = new Vector2(1 + stroke, 1 / (1 + stroke));
            rotation = wave * visual.Rock * state.Facing;
            pivot.Y += wave * visual.Sprites.RockHeight * visual.Scale;
        }
        int bodyTick = restFrame < 0 ? motionTick : restFrame * profile.Clips[body].Delay;
        DrawLayer(body, pivot, bodyTick, rotation, bodyScale, 1, state.Facing < 0);
        if (pose == Pose.Fly) DrawLayer(Pose.BubbleFront, center, 0, rotation, bubbleScale, inflate);
        if (heartTicks > 0)
            DrawLayer(Pose.Heart, p.Top - Vector2.UnitY * (6 + (visual.Sprites.HeartTicks - heartTicks) * visual.Sprites.HeartRise), 0, 0,
                Vector2.One, Math.Min(1, heartTicks / 10f));
        if (starTicks > 0)
        {
            var star = EffectDrawing.PointedStarRay;
            for (int i = 0; i < visual.Sprites.StarCount; i++)
            {
                float phase = MathHelper.TwoPi * i / visual.Sprites.StarCount + (visual.Sprites.StarTicks - starTicks) * .075f;
                var pos = p.Top + new Vector2(MathF.Cos(phase) * visual.Sprites.StarOrbit, MathF.Sin(phase) * 4 - 7);
                var tint = EffectDrawing.Surface(Color.Gold, Math.Min(1, starTicks / 12f));
                for (int axis = 0; axis < 2; axis++)
                    Main.EntitySpriteDraw(star, pos - Main.screenPosition, null, tint, phase + axis * MathHelper.PiOver2,
                        star.Size() / 2, visual.Sprites.StarSize / star.Width, SpriteEffects.None);
            }
        }
        foreach (var particle in particles)
            if (particle.Age < particle.Duration)
                DrawLayer(particle.Pose, particle.Position, particle.Age, 0, Vector2.One,
                    particle.Pose == Pose.Pop ? 1 : 1 - (float)particle.Age / particle.Duration);
        void DrawLayer(Pose layer, Vector2 pos, int age, float angle, Vector2 scale, float alpha, bool flip = false)
        {
            var sprite = profile.Clips[layer];
            Main.EntitySpriteDraw(sheets[layer].Value, pos - Main.screenPosition, sprite.Frame(age),
                EffectDrawing.Surface(light, alpha), angle, sprite.Pivot, scale * visual.Scale, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
        }
    }
}

