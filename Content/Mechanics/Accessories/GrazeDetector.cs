#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Accessories;

// A fresh per-entity instance distinguishes two spawns sharing a slot and type.
public sealed class SilkNpcIdentity : GlobalNPC
{
    public override bool InstancePerEntity => true;
}

public sealed class GrazeProjectileIdentity : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    private static ulong nextGeneration;
    public ulong Generation { get; private set; }
    public int SourceNpc { get; private set; } = -1;
    public int SourceType { get; private set; } = -1;
    public SilkNpcIdentity? SourceSpawn { get; private set; }
    public override void OnHitPlayer(Projectile projectile, Player target, Player.HurtInfo info)
    {
        target.GetModPlayer<NocturnalSilkPlayer>().RecordContact(projectile, Generation);
    }
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        Generation = ++nextGeneration;
        SourceNpc = -1; SourceType = -1; SourceSpawn = null;
        if (source is EntitySource_Parent parent && parent.Entity is NPC npc)
        { SourceNpc = npc.whoAmI; SourceType = npc.type; SourceSpawn = npc.GetGlobalNPC<SilkNpcIdentity>(); }
    }
}

public readonly record struct GrazeEvent(Vector2 WorldPosition, int SourceNpc, int SourceType, SilkNpcIdentity? SourceSpawn);

/// <summary>Per-player reusable detector. A pass is confirmed only after exiting the outer zone.</summary>
public sealed class GrazeDetector
{
    private struct Track
    {
        public ulong Generation, Tick;
        public int Identity, Type, Owner;
        public Vector2 Relative, World, Half, PlayerHalf;
        public bool Armed, Entered, Spoiled, Consumed;
        public Vector2 Contact;
        public float ClosestDistanceSq;
    }
    private readonly Track[] tracks = new Track[Main.maxProjectiles];
    private Vector2 previousPlayer;
    private bool hasPlayer;
    public void Interrupt() => hasPlayer = false;
    internal void RecordContact(Projectile p, ulong generation)
    {
        tracks[p.whoAmI] = new Track { Generation = generation, Identity = p.identity,
            Type = p.type, Owner = p.owner, Consumed = true };
    }

    public bool TryScan(Player player, GrazeProfile cfg, out GrazeEvent result)
    {
        result = default;
        ulong tick = Main.GameUpdateCount;
        Vector2 playerCenter = player.Center;
        Vector2 playerHalf = new(player.width * 0.5f, player.height * 0.5f);
        bool continuous = hasPlayer && Vector2.DistanceSquared(previousPlayer, playerCenter) <= cfg.MaximumSampleStep * cfg.MaximumSampleStep;
        previousPlayer = playerCenter; hasPlayer = true;
        bool vulnerable = !player.immune;
        foreach (int timer in player.hurtCooldowns) if (timer > 0) { vulnerable = false; break; }
        bool found = false;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.hostile || p.friendly || p.damage <= 0 || p.trap || p.aiStyle == ProjAIStyleID.Beam) continue;
            if (Vector2.DistanceSquared(p.Center, playerCenter) > cfg.TrackingRadius * cfg.TrackingRadius) continue;
            if (ProjectileLoader.CanDamage(p) == false || !ProjectileLoader.CanHitPlayer(p, player)) continue;
            Rectangle hitbox = p.Hitbox;
            ProjectileLoader.ModifyDamageHitbox(p, ref hitbox);
            if (hitbox.Width <= 0 || hitbox.Height <= 0 || Math.Max(hitbox.Width, hitbox.Height) > cfg.MaximumHitboxExtent) continue;
            // Custom collision geometry (beams, chains, etc.) is intentionally not approximated by a rectangle.
            if (ProjectileLoader.Colliding(p, hitbox, player.Hitbox).HasValue) continue;
            Vector2 world = new(hitbox.X + hitbox.Width * 0.5f, hitbox.Y + hitbox.Height * 0.5f);
            Vector2 relative = world - playerCenter;
            Vector2 half = new(hitbox.Width * 0.5f, hitbox.Height * 0.5f);
            var id = p.GetGlobalProjectile<GrazeProjectileIdentity>();
            ref Track t = ref tracks[i];
            bool same = t.Generation == id.Generation && t.Identity == p.identity && t.Type == p.type && t.Owner == p.owner;
            Vector2 inner = playerHalf + half;
            Vector2 outer = inner + new Vector2(cfg.Margin);
            if (!same || !continuous || t.Tick + 1 != tick ||
                Vector2.DistanceSquared(t.World, world) > cfg.MaximumSampleStep * cfg.MaximumSampleStep)
            {
                bool consumed = same && t.Consumed;
                t = new Track { Generation = id.Generation, Identity = p.identity, Type = p.type, Owner = p.owner,
                    Tick = tick, Relative = relative, World = world, Half = half, PlayerHalf = playerHalf,
                    Armed = !GrazeGeometry.Inside(relative, outer), Consumed = consumed, ClosestDistanceSq = float.PositiveInfinity };
                continue;
            }
            // Conservative envelope if either hitbox changes size during the sample.
            inner = Vector2.Max(playerHalf, t.PlayerHalf) + Vector2.Max(half, t.Half);
            outer = inner + new Vector2(cfg.Margin);
            Vector2 before = t.Relative;
            bool outside = !GrazeGeometry.Inside(relative, outer);
            bool moving = Vector2.DistanceSquared(t.World, world) >= cfg.MinimumSpeed * cfg.MinimumSpeed;
            bool sweptOuter = GrazeGeometry.Intersects(before, relative, outer);
            bool sweptInner = GrazeGeometry.Intersects(before, relative, inner);
            if (!t.Consumed)
            {
                if (!t.Armed && outside && !sweptOuter) t.Armed = true;
                if (t.Armed && sweptOuter)
                {
                    t.Entered = true;
                    if (!moving || !vulnerable || sweptInner ||
                        !Collision.CanHitLine(player.position, player.width, player.height, p.position, p.width, p.height)) t.Spoiled = true;
                    Vector2 d = relative - before;
                    float q = d.LengthSquared() < 0.00001f ? 0f : MathHelper.Clamp(-Vector2.Dot(before, d) / d.LengthSquared(), 0f, 1f);
                    float distanceSq = Vector2.Lerp(before, relative, q).LengthSquared();
                    if (distanceSq < t.ClosestDistanceSq)
                    { t.ClosestDistanceSq = distanceSq; t.Contact = Vector2.Lerp(t.World, world, q); }
                }
                if (t.Entered && outside)
                {
                    t.Consumed = true; // even missed/blocked opportunities cannot be farmed later
                    if (!t.Spoiled && vulnerable && !found)
                    { result = new(t.Contact, id.SourceNpc, id.SourceType, id.SourceSpawn); found = true; }
                }
            }
            t.Tick = tick; t.Relative = relative; t.World = world; t.Half = half; t.PlayerHalf = playerHalf;
        }
        return found;
    }
}
