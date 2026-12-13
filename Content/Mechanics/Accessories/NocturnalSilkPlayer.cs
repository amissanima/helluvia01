#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles.Accessories;
using helluvia01.Content.Projectiles.Accessories;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed class NocturnalSilkPlayer : ModPlayer
{
    private GrazeDetector? detector;
    private int cooldown;
    internal MothCompanion[]? Moths { get; private set; }
    internal int VisualCooldown { get; private set; }
    internal void RecordContact(Projectile p, ulong generation) => detector?.RecordContact(p, generation);

    public override void PostUpdate()
    {
        if (Main.dedServ) return;
        if (VisualCooldown > 0) VisualCooldown--;
        var profile = Player.GetModPlayer<AccessoryPlayer>().GetVisual<NocturnalSilkProfile>();
        if (profile == null || Player.dead || Player.invis) { Moths = null; return; }
        Moths ??= new[] { new MothCompanion(0, Player.whoAmI), new MothCompanion(1, Player.whoAmI) };
        foreach (var moth in Moths) moth.Update(Player, profile.Visual);
    }

    public override void UpdateDead()
    {
        detector?.Interrupt(); Moths = null;
        // Keep cooldown through death/equipment changes; no reset exploit.
    }

    internal void OnGrazeVisual(Vector2 point)
    {
        VisualCooldown = NocturnalSilkProfile.Default.Graze.CooldownTicks;
        if (Moths == null) return;
        var moth = Vector2.DistanceSquared(Moths[0].Position, point) <= Vector2.DistanceSquared(Moths[1].Position, point) ? Moths[0] : Moths[1];
        moth.Dive(point, NocturnalSilkProfile.Default.Visual.DiveTicks);
    }

    internal void TickGraze()
    {
        if (cooldown > 0) cooldown--;
        var profile = Player.GetModPlayer<AccessoryPlayer>().Get<NocturnalSilkProfile>();
        if (profile == null || Player.dead || Player.ghost) { detector?.Interrupt(); return; }
        detector ??= new GrazeDetector();
        // Scan even while on cooldown, consuming opportunities only once per projectile lifetime.
        if (!detector.TryScan(Player, profile.Graze, out GrazeEvent graze) || cooldown > 0) return;
        Item weapon = Player.HeldItem;
        if (weapon.IsAir || weapon.damage <= 0 || weapon.accessory || weapon.pick > 0 || weapon.axe > 0 || weapon.hammer > 0) return;
        int target = FindTarget(Player, graze, profile.Graze.SearchRadius);
        if (target < 0) return;
        // Damage is pre-scaled exactly once. No direct bonus to the weapon itself.
        float rate = 60f / Math.Clamp(weapon.useTime, profile.Graze.MinimumWeaponInterval, profile.Graze.MaximumWeaponInterval);
        int damage = (int)Math.Clamp(Player.GetWeaponDamage(weapon) * rate * profile.Graze.NominalDpsFraction, 1f, profile.Graze.MaximumDamage);
        int slot = Projectile.NewProjectile(Player.GetSource_Misc("NocturnalSilkGraze"), graze.WorldPosition, Vector2.Zero,
            ModContent.ProjectileType<SilkenCounterstrike>(), damage, 0f, Main.myPlayer, Player.whoAmI, target, Main.npc[target].type);
        if ((uint)slot < Main.maxProjectiles && Main.projectile[slot].ModProjectile is SilkenCounterstrike needle)
        {
            needle.BindTarget(Main.npc[target]);
            cooldown = profile.Graze.CooldownTicks;
        }
    }

    private static int FindTarget(Player player, GrazeEvent graze, float radius)
    {
        bool Valid(NPC n) => n.active && n.CanBeChasedBy(player) && Vector2.DistanceSquared(n.Center, player.Center) <= radius * radius;
        if ((uint)graze.SourceNpc < Main.maxNPCs)
        {
            NPC source = Main.npc[graze.SourceNpc];
            if (source.type == graze.SourceType && Valid(source) && source.GetGlobalNPC<SilkNpcIdentity>() == graze.SourceSpawn &&
                Collision.CanHitLine(graze.WorldPosition, 1, 1, source.position, source.width, source.height)) return source.whoAmI;
        }
        int index = -1; float best = radius * radius;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!Valid(n) || !Collision.CanHitLine(graze.WorldPosition, 1, 1, n.position, n.width, n.height)) continue;
            float dist = Vector2.DistanceSquared(n.Center, graze.WorldPosition);
            if (dist < best) { best = dist; index = i; }
        }
        return index;
    }
}

public sealed class GrazeSystem : ModSystem
{
    public override void PostUpdateProjectiles()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        for (int i = 0; i < Main.maxPlayers; i++)
            if (Main.player[i].active) Main.player[i].GetModPlayer<NocturnalSilkPlayer>().TickGraze();
    }
}
