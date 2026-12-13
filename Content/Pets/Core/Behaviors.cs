using System;
using Terraria;
using Terraria.ModLoader;
using Terraria.GameInput;

namespace helluvia01.Content.Pets.Core;

public interface IPetBehavior { Pose Choose(in PetContext context); }

public sealed class CompanionControls : ModSystem
{
    internal ModKeybind PetKey { get; private set; }
    public override void Load() => PetKey = KeybindLoader.RegisterKeybind(Mod, "PetCompanion", "P");
}

public sealed class CompanionPlayer : ModPlayer
{
    private bool physicalPetKeyDown;
    private ulong scratchUntil;
    internal bool ConsumeScratch()
    {
        if (scratchUntil == 0 || Main.GameUpdateCount > scratchUntil) return false;
        scratchUntil = 0;
        return true;
    }
    internal int Companion = -1;
    private ulong lastCombat;
    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        var key = ModContent.GetInstance<CompanionControls>().PetKey;
        bool down = Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.P);
        bool edge = down && !physicalPetKeyDown;
        physicalPetKeyDown = down;
        if (Main.drawingPlayerChat || Main.blockInput) { scratchUntil = 0; return; }
        if (key.JustPressed || (edge && (key.GetAssignedKeys().Count == 0 || key.GetAssignedKeys().Contains("P"))))
            scratchUntil = Main.GameUpdateCount + 8;
    }
    public override void OnHurt(Player.HurtInfo info) => lastCombat = Main.GameUpdateCount;
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        lastCombat = Main.GameUpdateCount;
        if (Player.whoAmI == Main.myPlayer && target.life <= 0 && !target.friendly && target.lifeMax > 5 &&
            Companion >= 0 && Main.projectile[Companion] is { active: true } p && p.owner == Player.whoAmI &&
            p.ModProjectile is BaseCompanionPet pet && Player.HasBuff(pet.BuffType)) pet.CelebrateKill();
    }
    private BaseCompanionPet Active => Companion >= 0 && Main.projectile[Companion] is { active: true } p &&
        p.owner == Player.whoAmI && p.ModProjectile is BaseCompanionPet pet && Player.HasBuff(pet.BuffType) &&
        pet.Profile.Bonuses.Enabled ? pet : null;
    public override void UpdateLifeRegen()
    {
        if (Active is {} pet && pet.Sleeping && Main.GameUpdateCount - lastCombat >= (ulong)pet.Profile.Bonuses.CombatDelay &&
            Player.Distance(pet.Projectile.Center) <= pet.Profile.Bonuses.SleepRange) Player.lifeRegen++;
    }
    public override void PostUpdateRunSpeeds()
    {
        if (Player.wet && !Player.lavaWet && !Player.honeyWet && !Player.shimmerWet && Active is {} pet)
        {
            Player.maxRunSpeed *= 1 + pet.Profile.Bonuses.WaterSpeed;
            Player.accRunSpeed *= 1 + pet.Profile.Bonuses.WaterSpeed;
        }
    }
}

public sealed class IdleBehaviors
{
    private int resting, bobber = -1;
    public void Step(in PetContext c, PetStateMachine state, PetAnimator animation)
    {
        if (!c.Authority) return;
        var settings = c.Profile.Behavior;

        if (c.Moving || c.NeedsGroundHop ||
            !PetContext.Supported(c.Pet) || c.Pet.velocity.Y < 0)
        {
            resting = 0;
            if (IsAction(state.State)) state.Enter(Pose.Idle);
            return;
        }
        if (state.State != Pose.Idle && !IsAction(state.State)) return;
        resting++;
        if (state.State != Pose.Sleep && IsAction(state.State) && animation.Finished) state.Enter(Pose.Idle);
        if (c.Owner.HeldItem.fishingPole > 0 && resting % settings.FishingInterval == 0)
        {
            bobber = -1;
            foreach (var proj in Main.ActiveProjectiles)
                if (proj.bobber && proj.owner == c.Owner.whoAmI) { bobber = proj.whoAmI; break; }
        }
        if (c.Owner.HeldItem.fishingPole > 0 && bobber >= 0 && Main.projectile[bobber] is { active: true, bobber: true } floatProj && floatProj.owner == c.Owner.whoAmI)
        {
            state.Face(Math.Sign(floatProj.Center.X - c.Pet.Center.X));
            if (state.State == Pose.Sleep) state.Enter(Pose.Idle);
            return;
        }
        if (state.State != Pose.Idle) return;
        if (resting >= settings.SleepDelay) state.Enter(Pose.Sleep);
        else if (resting % settings.IdleDelay == 0) state.Enter(c.Profile.Personality.Choose(c));
    }
    private static bool IsAction(Pose p) => p is Pose.Sleep or Pose.Petted or >= Pose.FirstTrick;
}

