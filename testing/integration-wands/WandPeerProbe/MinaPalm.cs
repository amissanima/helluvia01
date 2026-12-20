using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

namespace WandPeerProbe;

internal static class MinaPalm
{
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly Type BossType = typeof(MinaTheWitchBoss);
    static readonly HashSet<ModProjectile> Visuals = new();
    const int Interval = 78, Trials = 7;
    static int age, launchAge, trial = -1, rushAge, bossSlot = -1, observedCharge;
    static bool dashAttempted, counterSeen, reactiveAttempted;
    static readonly HashSet<int> PortalFrames = new();
    static bool forceFrames, replayed, done;
    internal static bool Selected => Probe.Ready && Probe.Scenario == "mina-palm" && !done;
    internal static bool GodTrial => trial == 2;
    internal static bool Owner(Player p) => p.name == "ModTester";
    static bool Live => File.Exists(Path.Combine(Probe.Root, "fire"));
    static bool Network => Main.netMode != NetmodeID.SinglePlayer;
    static Vector2 Anchor => new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 420);
    static T Get<T>(MinaTheWitchBoss boss, string name) => (T)BossType.GetField(name, Instance)!.GetValue(boss)!;
    static MinaTheWitchBoss Boss => Main.npc.FirstOrDefault(n => n.active && n.ModNPC is MinaTheWitchBoss)?.ModNPC as MinaTheWitchBoss;
    internal static void Pin(Player p)
    {
        if (!Live || p.whoAmI != Main.myPlayer) return;
        Place(p);
        if (!Owner(p)) return;
        if (trial == 1 && forceFrames)
        {
            p.immune = true;
            p.immuneTime = 140;
            p.hurtCooldowns[ImmunityCooldownID.Bosses] = 160;
            p.hurtCooldowns[ImmunityCooldownID.Lava] = 180;
            p.shadowDodge = true;
        }
    }

    static void Place(Player p)
    {
        p.Center = Owner(p) ? Anchor + (trial == 1 && rushAge > 0
            ? new Vector2(120 + rushAge * 16, 245 - rushAge * 7) : Vector2.Zero)
            : Anchor + (rushAge is > 0 and <= 6 ? new Vector2(-475, -12) : new Vector2(950, 120));
        if (p.dashDelay >= 0) p.velocity = Vector2.Zero;
        p.fallStart = (int)(p.position.Y / 16);
    }

    internal static void BeforeBossAI()
    {
        if (!Main.dedServ || !Live) return;
        // Incoming remote position sync can overwrite the previous post-update fixture.
        foreach (Player p in Main.ActivePlayers) Place(p);
    }

    internal static void Update()
    {
        if (!Live || done) return;
        age++;
        if (!Network && age is >= 64 and <= 74)
        {
            Main.dayTime = false;
            Main.time = 14_000;
            if (age == 64 && Boss is { } portalBoss)
                BossType.GetMethod("EmitSignatureDashLaunchVfx", Instance)!.Invoke(portalBoss,
                    new object[] { Anchor + new Vector2(-355, 60), -1.12f, false });
        }
        if (!Main.dedServ && age == 1)
        {
            Player p = Main.LocalPlayer;
            p.ConsumedLifeCrystals = 15;
            p.ConsumedLifeFruit = 20;
            p.statLifeMax = p.statLifeMax2 = p.statLife = 500;
            p.lifeRegen = 0;
            p.lifeRegenCount = 0;
        }
        var boss = Boss;
        if (Main.netMode != NetmodeID.MultiplayerClient && age >= 10 && (age - 10) % Interval == 0 && (age - 10) / Interval < Trials)
        {
            Player p = Main.player.First(Owner);
            trial = (age - 10) / Interval;
            dashAttempted = counterSeen = false;
            rushAge = 0;
            forceFrames = trial == 1;
            Place(p);
            if (Network) foreach (Player other in Main.ActivePlayers) if (!Owner(other)) Place(other);
            if (boss == null)
            {
                bossSlot = NPC.NewNPC(new EntitySource_DebugCommand("mina-palm"), (int)Anchor.X - 515, (int)Anchor.Y,
                    ModContent.NPCType<MinaTheWitchBoss>());
                boss = (MinaTheWitchBoss)Main.npc[bossSlot].ModNPC;
                // Let the natural initialization complete before forcing the test phase.
                return;
            }
            Start(boss, p);
        }
        if (Main.netMode != NetmodeID.MultiplayerClient && age == 11 && boss != null)
            Start(boss, Main.player.First(Owner));

        if (boss != null)
        {
            bossSlot = boss.NPC.whoAmI;
            int charge = Get<int>(boss, "_charge");
            bool rushing = Get<bool>(boss, "_isSuddenStrikeActive");
            int step = Get<int>(boss, "_strikeTicks");
            if (Main.netMode == NetmodeID.MultiplayerClient && charge > 0 && observedCharge == 0)
            {
                trial++;
                ResetLocalVictim(Main.LocalPlayer);
                dashAttempted = counterSeen = false;
                forceFrames = trial == 1 && Probe.Role == "owner";
            }
            observedCharge = charge;
            if (!rushing) rushAge = 0;
            int counter = Get<int>(boss, "_counterTarget");
            if (counter >= 0 && !counterSeen)
            {
                counterSeen = true;
                Probe.Record("palmCounter", new { trial, age, counter });
            }
            if (rushing)
            {
                if (rushAge == 0)
                {
                    launchAge = age;
                    Probe.Record("palmLaunch", new { trial, age, step, bossSlot, target = boss.NPC.target,
                        flare = BossType.GetProperty("PalmStarFlare", Instance)!.GetValue(boss) });
                }
                rushAge = step + 1;
                var p = Main.player.First(Owner);
                Probe.Record("palmPursuit", new { trial, age, step, distance = Vector2.Distance(boss.NPC.Center, p.Center),
                    x = p.Center.X, y = p.Center.Y, target = boss.NPC.target, boss.NPC.damage, p.creativeGodMode, p.dashDelay, p.eocDash });
            }
        }
        if (Main.dedServ) foreach (Player p in Main.ActivePlayers) Place(p);
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is MinaTransientVfxProjectile && p.ai[0] == 1 && p.ai[2] < 0 && Visuals.Add(p.ModProjectile))
                Probe.Record(trial == 6 && (counterSeen || age - launchAge >= 13) ? "palmCounterVisual" : "palmVisual", new { trial, age, victim = -(int)p.ai[2] - 1, p.owner, p.identity, p.damage, p.hostile, p.friendly });

        if (!Main.dedServ && Probe.Role == "owner" && localHits > recordedHits)
        {
            recordedHits = localHits;
            var p = Main.LocalPlayer;
            Probe.Record("palmAfter", new { trial, p.statLife, p.immune, p.immuneTime, boss = p.hurtCooldowns[1], lava = p.hurtCooldowns[4] });
        }
        if (!Main.dedServ && Probe.Role == "owner" && localHits > 0 && !replayed)
        {
            replayed = true;
            if (Network) CheckReplay();
        }
        if (age >= (90 + (Trials - 1) * Interval))
        {
            Probe.Record("palmDone", new { age, localHits, life = Main.dedServ ? 0 : Main.LocalPlayer.statLife });
            done = true;
        }
    }

    static void Start(MinaTheWitchBoss boss, Player p)
    {
        boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz, p, 0);
        boss.NPC.Center = Anchor + new Vector2(-515, trial == 0 ? -155 : 0);
        if (!Main.dedServ) ResetLocalVictim(p);
        boss.LaunchSuddenPalmStrike(p);
        if (Main.dedServ) NetMessage.SendData(MessageID.SyncNPC, number: boss.NPC.whoAmI);
        Probe.Record("palmTell", new { trial, age, charge = Get<int>(boss, "_charge") });
    }

    static void ResetLocalVictim(Player p)
    {
        p.statLife = 500;
        p.immune = false;
        p.immuneTime = p.hurtCooldowns[1] = p.hurtCooldowns[4] = 0;
        p.shadowDodge = false;
    }

    internal static void TryDash(Player p)
    {
        if (!Live || p.whoAmI != Main.myPlayer || Boss is not { } boss) return;
        bool reactive = trial == 6 && Owner(p) && !reactiveAttempted && Get<int>(boss, "_strikeTicks") >= 13 &&
            (bool)BossType.GetMethod("CanCounter", Instance)!.Invoke(boss, new object[] { p })!;
        if (dashAttempted && !reactive) return;
        bool real = trial != 5;
        bool run = trial switch
        {
            3 => Owner(p) && Get<int>(boss, "_charge") is > 3 and <= 5,
            4 or 5 => Owner(p) && rushAge is >= 2 and <= 5,
            6 => !Owner(p) && rushAge is >= 2 and <= 5,
            _ => false
        };
        if (!(run || reactive) || p.dashDelay != 0) return;
        if (reactive) reactiveAttempted = true;
        else dashAttempted = true;
        // Run tML's real Ninja dash handler from the second tap, not an injected dash edge.
        p.dashType = trial == 3 ? 2 : 1; // Shield dash stays active across the launch boundary.
        p.dashTime = real ? 13 : 0;
        p.controlRight = p.releaseRight = true;
        p.DashMovement();
        if (!real) p.velocity.X = 16.9f; // Same impulse/control without the second tap.
        Probe.Record("palmDash", new { trial, age, rushAge, real, reactive, started = p.dashDelay < 0, p.velocity.X });
    }

    internal static void Camera()
    {
        if (!Network && age is >= 64 and <= 74)
            Main.screenPosition = Anchor + new Vector2(-355, 60) - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        else if (trial == 0 && rushAge is >= 1 and <= 8)
            Main.screenPosition = Anchor + new Vector2(-460, -143) - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
    }

    internal static void Draw()
    {
        if (!Network && age is >= 66 and <= 74 && PortalFrames.Add(age))
            Probe.SaveFrame($"mina-feint-portal-{age - 64}.png");
        if (!Network && trial == 0 && rushAge is >= 2 and <= 8 && PortalFrames.Add(rushAge))
            Probe.SaveFrame($"mina-portal-{rushAge - 1}.png");
    }

    static int localHits, recordedHits;
    internal static void Hit(Player p, Player.HurtInfo info)
    {
        if (p.whoAmI != Main.myPlayer) return;
        if (info.DamageSource.SourceNPCIndex != bossSlot)
        {
            Probe.Record("palmOtherHurt", new { trial, age, info.Damage, info.DamageSource.SourceNPCIndex, info.DamageSource.SourceProjectileLocalIndex });
            return;
        }
        if (info.CooldownCounter != ImmunityCooldownID.Bosses && (Boss is not { } boss || !Get<bool>(boss, "_isSuddenStrikeActive"))) return;
        localHits++;
        forceFrames = false;
        Probe.Record("palmHurt", new { trial, age, elapsed = age + 1 - launchAge, p.whoAmI, info.Damage, info.SourceDamage,
            info.Dodgeable, info.CooldownCounter, p.statLife, p.immune, p.immuneTime, boss = p.hurtCooldowns[1], lava = p.hurtCooldowns[4] });
    }

    static void CheckReplay()
    {
        var mod = ModLoader.GetMod("helluvia01");
        var type = mod.Code.GetType("helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss.MinaCommittedPalmPlayer");
        if (type == null) return; // Same probe runs against the old package.
        var local = Main.LocalPlayer;
        ModPlayer state = null;
        foreach (ModPlayer modPlayer in local.ModPlayers)
            if (modPlayer.GetType() == type) state = modPlayer;
        ulong accepted;
        if (type.GetField("_windows", Instance)?.GetValue(state) is System.Collections.IDictionary windows)
        {
            object window = windows[bossSlot]!;
            accepted = (ulong)window.GetType().GetField("Sequence", Instance)!.GetValue(window)!;
        }
        else accepted = (ulong)type.GetField("_lastImpact", Instance)!.GetValue(state)!;
        int before = local.statLife;
        void Inject(ulong seq, int victim)
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write((byte)9); w.Write(seq); w.Write((short)bossSlot); w.Write((byte)victim); w.Write(0f);
            stream.Position = 0;
            using var reader = new BinaryReader(stream);
            mod.HandlePacket(reader, 256);
        }
        Inject(accepted, local.whoAmI);
        Inject(accepted - 1, local.whoAmI);
        Inject(accepted + 1, Main.player.First(p => p.active && !Owner(p)).whoAmI);
        Probe.Record("palmReplay", new { accepted, before, after = local.statLife, localHits });
    }
}

public sealed class MinaPalmProbePlayer : ModPlayer
{
    public override void ResetEffects() { if (MinaPalm.Selected && MinaPalm.GodTrial) Player.creativeGodMode = true; }
    public override void PreUpdate() { if (MinaPalm.Selected) MinaPalm.Pin(Player); }
    public override void PreUpdateMovement() { if (MinaPalm.Selected) MinaPalm.TryDash(Player); }
    public override void PostUpdate() { if (MinaPalm.Selected) MinaPalm.Pin(Player); }
    public override void OnHurt(Player.HurtInfo info) { if (MinaPalm.Selected) MinaPalm.Hit(Player, info); }
    public override bool ImmuneTo(PlayerDeathReason source, int slot, bool dodgeable) =>
        MinaPalm.Selected && Player.shadowDodge && source.SourceNPCIndex >= 0 && Main.npc[source.SourceNPCIndex].ModNPC is MinaTheWitchBoss;
}

public sealed class MinaPalmProbeBoss : GlobalNPC
{
    public override bool PreAI(NPC npc)
    {
        if (MinaPalm.Selected && npc.ModNPC is MinaTheWitchBoss) MinaPalm.BeforeBossAI();
        return true;
    }
}