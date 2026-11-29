using System;
using helluvia01.Content.Mechanics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public abstract class MeleeSwingProjectile : ModProjectile
{
    protected int BladeType => (int)Projectile.ai[2];
    protected MeleeWeaponProfile Profile => MeleeWeaponProfile.For(BladeType);
    private float ItemScale => Projectile.velocity.Length();
    public override string Texture => "Terraria/Images/Item_1";
    private int age;
    protected float Progress { get; private set; }
    protected float PreviousProgress { get; private set; }
    protected float AimAngle { get; private set; }
    protected float Handedness { get; private set; }
    protected Player Owner => Main.player[Projectile.owner];
    protected int Stroke => (int)Projectile.ai[0];
    protected bool Casting => Profile.Alternate != null && Stroke == Profile.ComboCount;
    protected MeleeStroke Move => Casting ? Profile.Alternate : Profile.Primary(Stroke);
    protected float EdgeLength => (Profile.Length ?? 40f) * Projectile.scale;
    protected bool Cutting => Profile != null && (Move.ContactDamage ?? true) && Progress > Move.Start && PreviousProgress < Move.End;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.HeldProjDoesNotUsePlayerGfxOffY[Type] = true;
        ProjectileID.Sets.AllowsContactDamageFromJellyfish[Type] = true;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        Projectile.friendly = true;
        Projectile.hide = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.timeLeft = 120;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Cutting ? null : false;
    public override bool? CanCutTiles() => false;

    public override void AI()
    {
        Player player = Owner;
        if (Profile == null || !player.active || player.dead || player.CCed || player.noItems ||
            (!Casting && (uint)Stroke >= (uint)Profile.ComboCount) ||
            (Projectile.owner == Main.myPlayer && player.HeldItem.type != BladeType))
        {
            Projectile.Kill();
            return;
        }

        int duration = Math.Max(1, (int)Projectile.ai[1]);
        if (age == 0)
        {
            Projectile.timeLeft = duration;
            AimAngle = Projectile.velocity.ToRotation();
            Projectile.spriteDirection = Projectile.velocity.X == 0f ? player.direction : Math.Sign(Projectile.velocity.X);
        }
        PreviousProgress = Progress;
        Progress = Math.Min(1f, ++age / (float)duration);
        player.ChangeDir(Projectile.spriteDirection);
        Handedness = player.direction * player.gravDir;
        Projectile.rotation = AngleAt(Progress);
        Projectile.scale = (Profile.Scale ?? 1f) * ItemScale;
        player.heldProj = Projectile.whoAmI;
        player.SetCompositeArmFront(true, ArmStretch, ArmRotation(Projectile.rotation));
        Projectile.Center = HandAt(Projectile.rotation);

        if (Move.ActionTime is float trigger && PreviousProgress < trigger && Progress >= trigger)
            OnAction();
        if (!Main.dedServ)
        {
            if (Cutting && PreviousProgress <= Move.Start && Profile.SwingSound is { } sound)
                SoundEngine.PlaySound(sound, Projectile.Center);
            UpdateEffects();
        }
    }

    protected virtual void OnAction() { }
    protected virtual void UpdateEffects() { }
    protected virtual void DrawBehindBlade() { }
    protected virtual void DrawOverBlade() { }

    protected virtual float AngleAt(float t) => AimAngle + Move.AngleAt(t) * Handedness;

    private float ArmRotation(float worldAngle) => (worldAngle - Owner.fullRotation) * Owner.gravDir - MathHelper.PiOver2;

    protected virtual Player.CompositeArmStretchAmount ArmStretch => Player.CompositeArmStretchAmount.Full;

    protected virtual Vector2 HandAt(float angle)
    {
        Player player = Owner;
        Vector2 hand = player.GetFrontHandPosition(ArmStretch, ArmRotation(angle));
        if (player.gravDir < 0f)
            hand.Y = 2f * player.Center.Y - hand.Y;
        return player.RotatedRelativePoint(hand);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Cutting)
            return false;
        float reach = EdgeLength + 5f;
        Vector2 nearest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        if (Vector2.DistanceSquared(nearest, Projectile.Center) > (reach + 32f) * (reach + 32f))
            return false;

        float start = AngleAt(Math.Max(Move.Start, PreviousProgress));
        float end = AngleAt(Math.Min(Move.End, Progress));
        // Sweep the angular interval crossed this tick. Even a very fast prefix cannot skip a thin target.
        int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(end - start) * reach / 7f));
        for (int i = 0; i <= steps; i++)
        {
            float angle = MathHelper.Lerp(start, end, i / (float)steps);
            Vector2 grip = HandAt(angle);
            Vector2 tip = grip + angle.ToRotationVector2() * reach;
            float distance = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), grip, tip,
                10f * ItemScale, ref distance))
                return true;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) =>
        modifiers.HitDirectionOverride = target.Center.X >= Owner.Center.X ? 1 : -1;

    public override bool PreDraw(ref Color lightColor)
    {
        if (age == 0)
            return false;
        DrawBehindBlade();
        DrawBlade(lightColor);
        DrawOverBlade();
        return false;
    }

    protected virtual void DrawBlade(Color lightColor)
    {
        Main.instance.LoadItem(BladeType);
        Texture2D texture = TextureAssets.Item[BladeType].Value;
        bool flip = Handedness < 0f;
        Vector2 origin = Profile.Grip ?? new Vector2(0, texture.Height);
        if (flip)
            origin.Y = texture.Height - origin.Y;
        Color metal = Color.Lerp(lightColor, Color.White, .34f);
        if (Profile.SheenColor is Color sheen)
        {
            float phase = .5f + .5f * MathF.Sin(Progress * MathHelper.TwoPi + Projectile.rotation);
            metal = Color.Lerp(metal, sheen, .12f + .23f * phase);
        }
        Main.EntitySpriteDraw(texture, Projectile.Center - Main.screenPosition, null, metal,
            Projectile.rotation + ((flip ? 1 : -1) * (Profile.TipAngle ?? -MathHelper.PiOver4)), origin, Projectile.scale,
            flip ? SpriteEffects.FlipVertically : SpriteEffects.None);
    }
}
