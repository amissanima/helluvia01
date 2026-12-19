#nullable enable
using System;
using System.IO;
using helluvia01.Content.Graphics;
using helluvia01.Content.NPCs.Bosses.MestarienMestari;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class BlackApertureRift : ModProjectile, IDeferredColoredVisual
{
    private const int DashStart = 12;
    private const int DashEnd = 22;
    private const int Collapse = 43;
    private const int Lifetime = 66;
    internal const float HalfWidth = 25f;
    private Vector2 endpointOffset;
    private bool blocked;
    private bool bossPresent;
    private int age;

    public override string Texture => "Terraria/Images/MagicPixel";
    // Draw above world grading but below Mestarien's arena and hazard cues.
    public int ColoredDrawOrder => 8;
    private Vector2 Origin => Projectile.Center;
    private Vector2 End => Origin + endpointOffset;
    private bool HasCorridor => endpointOffset.LengthSquared() >= 16f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 280;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = Lifetime;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanCutTiles() => false;
    public override bool? CanDamage() => HasCorridor && age >= Collapse && age < Collapse + 4 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float contact = 0f;
        return HasCorridor && Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Origin, End, HalfWidth * 2f, ref contact);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)age);
        writer.WriteVector2(endpointOffset);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        age = Math.Max(age, reader.ReadByte());
        endpointOffset = reader.ReadVector2();
    }

    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead)
        {
            Projectile.Kill();
            return;
        }

        age++;
        bool owner = Main.myPlayer == Projectile.owner;
        if (age >= DashStart && age < DashEnd && owner && !blocked)
        {
            // Sub-tile moves keep diagonal dashes from skipping thin walls.
            Vector2 step = Projectile.velocity * 8f;
            for (int i = 0; i < 3 && !blocked; i++)
            {
                Vector2 safe = Collision.TileCollision(player.position, step, player.width, player.height,
                    fallThrough: false, fall2: false, gravDir: (int)player.gravDir);
                player.position += safe;
                blocked = Vector2.DistanceSquared(step, safe) > 0.01f;
            }
            player.velocity = Vector2.Zero;
            player.fallStart = (int)(player.position.Y / 16f);
            if (Math.Abs(step.X) > 0.01f)
                player.ChangeDir(step.X > 0f ? 1 : -1);
            endpointOffset = player.Center - Origin;
            if (age == DashStart || age == DashEnd - 1 || blocked)
                Projectile.netUpdate = true;
        }

        if (Main.dedServ)
            return;

        if (age == 1)
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.65f, Volume = 0.6f }, Origin);
        if (age == Collapse - 6 && HasCorridor)
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.35f, Volume = 0.42f }, (Origin + End) * 0.5f);
        if (age == Collapse && HasCorridor)
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.55f, Volume = 0.8f }, (Origin + End) * 0.5f);

        if (!bossPresent || age % 8 == 0)
            bossPresent = HasActiveBoss();
        if (owner && !bossPresent)
            UpdateLocalCinematic();
    }

    internal static bool HasActiveBoss()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && (npc.boss || npc.type == NPCID.EaterofWorldsHead))
                return true;
        }
        return false;
    }

    private void UpdateLocalCinematic()
    {
        // Preserve stronger global passes and camera staging. The colored cue still renders locally.
        if (ScreenPostProcessSystem.DesaturateIntensity > 0.12f || ScreenPostProcessSystem.WorldWarpIntensity > 0.22f
            || ScreenPostProcessSystem.ImpactFrameTicks > 0)
            return;

        Vector2 corridor = endpointOffset;
        Vector2 focus = Origin + corridor * 0.5f;
        float gather = EffectDrawing.ApertureRamp(age, 1, DashStart);
        float travel = EffectDrawing.ApertureRamp(age, DashStart, DashEnd);
        float charge = EffectDrawing.ApertureRamp(age, DashEnd, Collapse - 1);
        float recoil = 1f - EffectDrawing.ApertureRamp(age, Collapse, Collapse + 10);
        float warp = HasCorridor ? (0.18f + 0.09f * charge - 0.06f * travel) * recoil
            : 0.18f * gather * (1f - EffectDrawing.ApertureRamp(age, DashStart, DashEnd));
        if (warp > 0.01f)
            ScreenPostProcessSystem.RequestFocusWarp(focus, warp, powerScale: 0.12f,
                maxRadius: 0.19f, chroma: 0.035f, rise: 0.4f, fall: 0.23f);

        if (!HasCorridor)
            return;

        float hold = EffectDrawing.ApertureRamp(age, DashEnd, DashEnd + 8);
        float strike = age >= Collapse ? 1f - EffectDrawing.ApertureRamp(age, Collapse, Collapse + 6) : 0f;
        float strength = (0.23f * hold + 0.12f * strike) * recoil;
        if (strength > 0.01f)
            ScreenPostProcessSystem.RequestMaskedBw(MaskedBwParams.Box(focus,
                new Vector2(corridor.Length() * 0.5f, HalfWidth), corridor.ToRotation(),
                intensity: strength, contrast: 1.45f, flashBoost: 0f, featherPx: 8f));

        if (age == Collapse)
        {
            Vector2 along = corridor.SafeNormalize(Vector2.UnitX);
            Vector2 punch = new(-along.Y, along.X);
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(focus, punch, 3.5f, 7f, 9, 550f, "BlackAperture"));
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!MestarienScenePass.IsDeferredToColoredPass)
            DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop) =>
        EffectDrawing.DrawBlackAperture(sb, Origin, End, Projectile.velocity, age, DashStart, DashEnd, Collapse, Lifetime,
            HalfWidth, onWhiteBackdrop || (bossPresent && MestarienScenePass.IsWhiteBackdropActive), compact: bossPresent);
}
