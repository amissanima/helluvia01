using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.RuntimeDetour;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;
using helluvia01.Content.Particles;

namespace WandPeerProbe;

internal static class MinaRefuge
{
    const BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
    static readonly Type Ward = typeof(MinaAmuletWardOrbProjectile);
    static readonly Type Boss = typeof(MinaTheWitchBoss);
    static readonly int Break = (int)Ward.GetField("BreakAt", Static)!.GetRawConstantValue()!;
    static readonly int Gather = (int)Ward.GetField("GatherAt", Static)!.GetRawConstantValue()!;
    static readonly int Blast = (int)Ward.GetField("BlastAt", Static)!.GetRawConstantValue()!;
    static readonly int Dock = (int)Ward.GetField("DockAt", Static)!.GetRawConstantValue()!;
    static readonly int DockDuration = (int)Ward.GetField("Dock", Static)!.GetRawConstantValue()!;
    static readonly HashSet<string> Frames = new();
    static bool started, observed, advanced, done, dashDone;
    static bool isolatedNetworkPalm;
    static int dashTick;
    internal static bool TestingRelease => Probe.Ready && Probe.Scenario == "mina-refuge" && !done;
    internal static int Phase { get; private set; } = -999;
    internal static Vector2 Origin => new(Main.spawnTileX * 16f, Main.spawnTileY * 16f - 920f);
    static bool Active => File.Exists(Path.Combine(Probe.Root, "fire"));

    static Hook warpProbe, raysProbe, backdropProbe, dashRaysProbe, inkProbe;
    static readonly HashSet<int> WarpFrames = new(), RayFrames = new();
    static readonly HashSet<int> DashBackdropFrames = new();
    static readonly HashSet<(string beat, int age)> DashImpactFrames = new();
    static readonly List<(string beat, int age)> pendingDashFrames = new();
    // tML can reuse an owner/identity after an earlier visual expires.
    static readonly HashSet<ModProjectile> DashHitProjectiles = new();
    delegate bool EdgeDepth(RenderTarget2D source, RenderTarget2D destination, Vector2 center, float strength, float radius);

    delegate void SapphireRays(SpriteBatch sb, Vector2 pos, float diameter, float rotation, Color outer, Color inner,
        Color core, float intensity, float density, float coreRadius, Matrix? transform, Effect shader, float innerHole);
    delegate void Backdrop(SpriteBatch sb, float white, float flare);
    delegate void DashRays(SpriteBatch sb, Vector2 center, float angle, int age);
    delegate Rectangle PreserveWorld(MinaScenePass scene, SpriteBatch sb, RenderTarget2D source);

    internal static void InstallWarpProbe()
    {
        warpProbe = new Hook(typeof(EffectDrawing).GetMethod("ApplyEdgeDepthPass")!,
            typeof(MinaRefuge).GetMethod(nameof(ObserveWarp), Static)!);
        raysProbe = new Hook(typeof(EffectDrawing).GetMethod("DrawSapphireRaysCore", Static)!,
            typeof(MinaRefuge).GetMethod(nameof(ObserveRays), Static)!);
        backdropProbe = new Hook(typeof(EffectDrawing).GetMethod("DrawMinaConstellationBackdrop", Static)!,
            typeof(MinaRefuge).GetMethod(nameof(ObserveBackdrop), Static)!);
        inkProbe = new Hook(typeof(MinaScenePass).GetMethod("PreserveRefugeWorld", Instance)!,
            typeof(MinaRefuge).GetMethod(nameof(ObserveInk), Static)!);
        if (typeof(EffectDrawing).GetMethod("DrawMinaDashHitRays", Static) is { } dashRays)
            dashRaysProbe = new Hook(dashRays, typeof(MinaRefuge).GetMethod(nameof(ObserveDashRays), Static)!);
    }

    static string DashBeat => dashTick < 25 ? "warmup" : dashTick < 65 ? "feint" : dashTick < 135 ? "palm" : dashTick < 195 ? "displaced" : dashTick < 240 ? "counter" : dashTick < 305 ? "instant" : "cadence";

    static Rectangle ObserveInk(PreserveWorld orig, MinaScenePass scene, SpriteBatch sb, RenderTarget2D source)
    {
        if (Phase == -19 && Main.netMode == NetmodeID.SinglePlayer && Frames.Add("ink-under-charge"))
        {
            using var stream = File.Create(Path.Combine(Probe.Root, Probe.Role, "mina-ink-under-charge.png"));
            source.SaveAsPng(stream, source.Width, source.Height);
        }
        return orig(scene, sb, source);
    }

    static void ObserveBackdrop(Backdrop orig, SpriteBatch sb, float white, float flare)
    {
        orig(sb, white, flare);
        if (done && flare > 0f && DashBackdropFrames.Add(dashTick))
            Probe.Record("minaRedBackdrop", new { tick = dashTick, beat = DashBeat, flare });
        else if (!done && Phase + Blast >= Dock - 2 && flare > 0f && Main.netMode == NetmodeID.SinglePlayer && Frames.Add("ruby-red-draw"))
            Probe.Record("minaRubyRedBackdrop", new { age = Phase + Blast, flare });
    }

    static void ObserveDashRays(DashRays orig, SpriteBatch sb, Vector2 center, float angle, int age)
    {
        orig(sb, center, angle, age);
        if (!done || !DashImpactFrames.Add((DashBeat, age))) return;
        Vector2 p = Vector2.Transform(center - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        Probe.Record("minaHitRays", new { tick = dashTick, beat = DashBeat, age, x = p.X, y = p.Y, angle });
        if (age is 1 or 3 or 8) pendingDashFrames.Add((DashBeat, age));
    }

    internal static void ObserveDashHurt(Player player, Player.HurtInfo info)
    {
        if (done && !dashDone && player.whoAmI == Main.myPlayer &&
            FindBoss() is { } boss && info.DamageSource.SourceNPCIndex == boss.NPC.whoAmI)
        {
            bool palmRush = info.CooldownCounter == ImmunityCooldownID.Bosses ||
                (Boss.GetField("_isSuddenStrikeActive", Instance)!.GetValue(boss) is true && Tell(boss) == "Palm");
            Probe.Record("minaDashHurt", new { tick = dashTick, beat = DashBeat, info.Damage, info.Dodgeable, palmRush });
        }
    }

    static void ObserveRays(SapphireRays orig, SpriteBatch sb, Vector2 pos, float diameter, float rotation, Color outer,
        Color inner, Color core, float intensity, float density, float coreRadius, Matrix? transform, Effect shader, float innerHole)
    {
        orig(sb, pos, diameter, rotation, outer, inner, core, intensity, density, coreRadius, transform, shader, innerHole);
        if (Main.netMode != NetmodeID.SinglePlayer || FindWard() is not { } ward || density != 1.27f) return;
        Vector2 center = (Vector2)Ward.GetProperty("Core", Instance)!.GetValue(ward.ModProjectile)!;
        int elapsed = (int)ward.ai[2] - Gather;
        if (pos != center - Main.screenPosition || !RayFrames.Add(elapsed)) return;
        Probe.Record("rubyRadialShader", new { elapsed, diameter, intensity, transformed = transform.HasValue,
            shaderIntensity = shader?.Parameters["uIntensity"]?.GetValueSingle(),
            shaderHole = shader?.Parameters["uInnerHole"]?.GetValueSingle() });
    }

    internal static void ClearWarpProbe()
    {
        warpProbe?.Dispose();
        warpProbe = null;
        raysProbe?.Dispose();
        raysProbe = null;
        backdropProbe?.Dispose();
        backdropProbe = null;
        dashRaysProbe?.Dispose();
        dashRaysProbe = null;
        inkProbe?.Dispose();
        inkProbe = null;
        WarpFrames.Clear();
        RayFrames.Clear();
        DashBackdropFrames.Clear();
        DashImpactFrames.Clear();
        DashHitProjectiles.Clear();
        pendingDashFrames.Clear();
    }

    static bool ObserveWarp(EdgeDepth orig, RenderTarget2D source, RenderTarget2D destination, Vector2 center, float strength, float radius)
    {
        int age = Phase + Blast - Break;
        // Other Mina attacks also use this shared pass at lower strengths.
        if (Main.netMode != NetmodeID.SinglePlayer || strength < 1f || age < 222 || age > 259 || !WarpFrames.Add(age))
            return orig(source, destination, center, strength, radius);

        int width = source.Width, height = source.Height;
        var before = new Color[width * height];
        var after = new Color[width * height];
        source.GetData(before);
        bool applied = orig(source, destination, center, strength, radius);
        if (!applied) return false;
        destination.GetData(after);
        Vector2 focus = Vector2.Transform(center - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix)
            + new Vector2(width - Main.screenWidth, height - Main.screenHeight) * .5f;
        int centerSamples = 0, centerChanged = 0, edgeSamples = 0, edgeChanged = 0, edgeInk = 0;
        int beforeChroma = 0, afterChroma = 0;
        static bool IsColored(Color c) => Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) > 18;
        var luma = new byte[after.Length];
        for (int i = 0; i < after.Length; i++)
        {
            if (IsColored(before[i])) beforeChroma++;
            if (IsColored(after[i])) afterChroma++;
            float d = Vector2.Distance(new Vector2(i % width + .5f, i / width + .5f), focus) / height;
            int diff = Math.Abs(before[i].R - after[i].R);
            if (d < .20f) { centerSamples++; if (diff > 2) centerChanged++; }
            if (d > .45f) { edgeSamples++; if (diff > 40) edgeChanged++; if (before[i].R > 120) edgeInk++; }
            luma[i] = after[i].R;
        }
        File.WriteAllBytes(Path.Combine(Probe.Root, Probe.Role, $"mina-warp-{age}.raw"), luma);
        Probe.Record("rubyWarp", new { age, width, height, centerSamples, centerChanged, edgeSamples, edgeChanged, edgeInk, beforeChroma, afterChroma,
            playerCentered = center == Main.LocalPlayer.Center, strength, radius });
        return true;
    }

    internal static void Position(Player player)
    {
        if (dashDone || !Active || !player.active || player.dead || player.name is not ("ModTester" or "ModWitness")) return;
        if (player.statLifeMax < 500)
            player.statLife = player.statLifeMax = player.statLifeMax2 = 500;
        bool witness = player.name == "ModWitness";
        bool stepIn = File.Exists(Path.Combine(Probe.Root, "refuge-step-in"));
        float evadeOffset = done && Main.netMode == NetmodeID.SinglePlayer && dashTick is >= 135 and < 185 &&
            FindBoss() is { } witch && (bool)Boss.GetField("_isSuddenStrikeActive", Instance)!.GetValue(witch)! ? 330f : 0f;
        player.Center = Origin + new Vector2(witness ? stepIn ? 185 : 725 : -60, evadeOffset);
        player.velocity = Vector2.Zero;
        player.fallStart = (int)(player.position.Y / 16f);
    }

    internal static void Update()
    {
        if (dashDone || !Active) return;
        if (done) { UpdateDash(); return; }
        if (Main.netMode != NetmodeID.MultiplayerClient && !started)
        {
            started = true;
            Player player = Main.player.First(p => p.active && p.name == "ModTester");
            foreach (Player peer in Main.ActivePlayers) Position(peer);
            int npc = NPC.NewNPC(new EntitySource_DebugCommand("mina-refuge"), (int)Origin.X, (int)Origin.Y - 90,
                ModContent.NPCType<MinaTheWitchBoss>());
            var boss = (MinaTheWitchBoss)Main.npc[npc].ModNPC;
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz, player, 0);
            if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: npc);
            var proj = FindWard() ?? throw new InvalidOperationException("Boss didn't spawn the Ruby ward");
            Ward.GetMethod("DebugStart", Instance)!.Invoke(proj.ModProjectile, new object[] { "stars", player });
            proj.Center = Origin;
            // Prevent natural ward replacement during the isolated attack.
            typeof(MinaTheWitchBoss).GetField("_wardProtection", Instance)!.SetValue(boss, 3000);
            Probe.Record("refugeSpawned", new { npc, proj.identity, damage = proj.damage, age = proj.ai[2] });
        }
        Projectile p = FindWard();
        if (p == null) return;
        int age = (int)p.ai[2];
        bool docked = Main.netMode == NetmodeID.SinglePlayer && age < 0 && Phase + Blast >= Dock + DockDuration - 1;
        Phase = age - Blast;
        if (age >= Break + 4 && age < Break + 62 && !observed)
        {
            observed = true;
            var core = (Vector2)Ward.GetProperty("Core", Instance)!.GetValue(p.ModProjectile)!;
            bool visible = Ward.GetProperty("RefugeVisible", Instance)?.GetValue(p.ModProjectile) is true;
            var contains = Ward.GetMethod("InsideRefuge", Instance)!;
            bool Safe(int x) => (bool)contains.Invoke(p.ModProjectile, new object[] { core + new Vector2(x, 0) })!;
            Probe.Record("refugeFracture", new { age, x = core.X, y = core.Y, visible,
                radius = Ward.GetField("RefugeRadius", Static)?.GetRawConstantValue(), edgeSafe = Safe(184), outsideSafe = Safe(185) });
        }
        if (age >= Break + (Main.netMode == NetmodeID.SinglePlayer ? 296 : 56) && !advanced && Main.netMode != NetmodeID.MultiplayerClient)
        {
            advanced = true;
            File.WriteAllText(Path.Combine(Probe.Root, "refuge-step-in"), "");
            p.ai[2] = Gather - 20;
            if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncProjectile, number: p.whoAmI);
        }
        if (age == Blast - 1 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            var peers = Main.player.Where(x => x.active).Select(x => new { x.name, x = x.Center.X, y = x.Center.Y, x.dead }).ToArray();
            Probe.Record("refugeBeforeBlast", peers);
            // Frame both ends of the real return for the single-player backbuffer captures.
            if (Main.netMode == NetmodeID.SinglePlayer && FindBoss() is { } mina)
                mina.NPC.Center = Origin + new Vector2(230f, -90f);
        }
        if (Main.netMode == NetmodeID.SinglePlayer && age >= 0)
        {
            var orb = p.ModProjectile;
            if (FindBoss() is { } witch && (age == Gather - 2 || age >= Dock - 2 && age <= Dock + 27))
            {
                var clock = Boss.GetField("_palmAge", Instance)!;
                if (age == Gather - 2) clock.SetValue(witch, 299);
                Probe.Record("minaRubyWatchdog", new { age, clock = clock.GetValue(witch),
                    stars = Boss.GetProperty("StarsOpen", Instance)!.GetValue(witch),
                    charge = Boss.GetField("_charge", Instance)!.GetValue(witch),
                    rush = Boss.GetField("_isSuddenStrikeActive", Instance)!.GetValue(witch),
                    strikeTicks = Boss.GetField("_strikeTicks", Instance)!.GetValue(witch) });
            }
            var core = (Vector2)Ward.GetProperty("Core", Instance)!.GetValue(orb)!;
            Probe.Record("rubyBeat", new { age, gather = Gather, blast = Blast, dock = Dock,
                stars = Float(Ward, "BackgroundStars", orb), reform = Float(Ward, "Reform", orb),
                blur = Float(Ward, "RecallBlur", orb), travel = Vector2.Distance(core, p.Center),
                refuge = Ward.GetProperty("RefugeVisible", Instance)!.GetValue(orb), harmless = orb.CanDamage() is false,
                accent = typeof(MinaScenePass).GetProperty("RubyAccentActive", Instance)?.GetValue(ModContent.GetInstance<MinaScenePass>()) is true });
            if (age >= Blast - 42 && age <= Blast + 17) RecordRecall(orb, core, age);
            if (age >= Gather - 1 && age <= Blast) RecordLinkAndRay(orb, age);
        }
        if (docked || Main.netMode != NetmodeID.SinglePlayer && age >= Dock + 4)
        {
            done = true;
            if (docked && FindBoss() is { } mina)
                Probe.Record("rubyDocked", new { age, returnTicks = DockDuration, orbitDistance = Vector2.Distance(p.Center, mina.NPC.Center) });
            var hitPlayer = ModLoader.GetMod("helluvia01").Code.GetType(Ward.Namespace + ".MinaRefugeHitPlayer");
            if (Probe.Role == "observer" && hitPlayer != null)
            {
                Player local = Main.LocalPlayer;
                // Replay the actual receiver entry point after clearing normal damage immunity.
                ModPlayer component = null;
                foreach (ModPlayer mp in local.ModPlayers)
                    if (mp.GetType() == hitPlayer) { component = mp; break; }
                if (component == null) throw new InvalidOperationException("Missing Ruby hit receiver");
                var release = (ulong)hitPlayer.GetField("_lastRelease", Instance)!.GetValue(component)!;
                int before = local.statLife;
                local.immune = false;
                local.immuneTime = 0;
                hitPlayer.GetMethod("Apply", Instance)!.Invoke(component, new object[] { release, (int)p.ai[0], 12, 1 });
                Probe.Record("refugeReplay", new { release, alive = !local.dead, unchanged = before == local.statLife });
            }
            Probe.Record("refugeDone", new { age });
        }
    }

    static MinaTheWitchBoss FindBoss()
    {
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is MinaTheWitchBoss boss) return boss;
        return null;
    }

    static void UpdateDash()
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is MinaTransientVfxProjectile && p.ai[0] == 1 && p.ai[2] < 0 &&
                DashHitProjectiles.Add(p.ModProjectile))
                Probe.Record("minaHitProjectile", new { p.owner, p.identity, victim = -(int)p.ai[2] - 1,
                    p.damage, p.friendly, p.hostile, canDamage = p.ModProjectile.CanDamage() });

        if (FindBoss() is not { } boss) return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            // Clear any ordinary contact immunity from the earlier feint before testing Palm damage.
            if (!isolatedNetworkPalm && Probe.Role == "owner" && (int)Boss.GetField("_charge", Instance)!.GetValue(boss)! > 0)
            {
                isolatedNetworkPalm = true;
                Main.LocalPlayer.immune = false;
                Main.LocalPlayer.immuneTime = 0;
            }
            return;
        }
        Player target = Main.player.First(p => p.active && p.name == "ModTester");
        dashTick++;
        bool single = Main.netMode == NetmodeID.SinglePlayer;
        int counterAt = single ? 195 : 125;
        if (dashTick == 25 || dashTick == 65 || (single && dashTick is 135 or 245) || dashTick == counterAt)
        {
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz, target, 0);
            Boss.GetField("_palmAge", Instance)!.SetValue(boss, 0); // Independent fixture cases only.
            boss.NPC.Center = target.Center + (!single && dashTick == 65 ? new Vector2(42, -8) : new Vector2(200, -80));
            target.immune = false;
            target.immuneTime = 0;
            if (dashTick == 25) boss.StartSingleRepositionSnap(target);
            else if (single && dashTick == 65)
            {
                // Seed the existing FINAL post-feint pause (the decision to follow with Palm is already made).
                Boss.GetField("_feintPauseTicks", Instance)!.SetValue(boss, 3);
                Boss.GetField("_strikeFollowupCount", Instance)!.SetValue(boss, 1);
            }
            else if (dashTick == counterAt) Boss.GetMethod("StartCounter", Instance)!.Invoke(boss, new object[] { target });
            else boss.LaunchSuddenPalmStrike(target);
            if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: boss.NPC.whoAmI);
            ReportDashTell(boss, dashTick == 25 ? "Feint" : "Palm");
        }
        if (single && dashTick >= 305)
        {
            // Prevent scheduled attack-cycle slots from winning before the watchdog. Leave
            // idle repositioning, the dash state machine and its clock fully in production AI.
            Boss.GetField("_stateTimer", Instance)!.SetValue(boss, 26);
            if (dashTick == 305) Boss.GetField("_idleSnapCooldown", Instance)!.SetValue(boss, 1);
        }
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            int Timer(string name) => (int)Boss.GetField(name, Instance)!.GetValue(boss)!;
            Probe.Record("dashBeat", new { tick = dashTick, tell = Tell(boss), charge = Timer("_charge"),
                strikeTicks = Timer("_strikeTicks"), rushing = Boss.GetField("_isSuddenStrikeActive", Instance)!.GetValue(boss),
                age = Timer("_palmAge"), feintTick = Timer("_feintDashTicks"), feintTotal = Timer("_feintDashTotal"),
                feintsRemaining = Timer("_feintsRemaining"), boss.NPC.damage,
                flare = Float(Boss, "PalmStarFlare", boss) });
        }
        if (dashTick >= (single ? 600 : 170))
        {
            dashDone = true;
            Probe.Record("minaChoreographyDone", new { dashTick });
        }
    }

    static float Float(Type type, string property, object instance) =>
        (float?)type.GetProperty(property, Instance)?.GetValue(instance) ?? 0f;

    static void RecordRecall(ModProjectile orb, Vector2 core, int age)
    {
        var nodes = (Array)Ward.GetMethod("EnsureNodes", Instance)!.Invoke(orb, null)!;
        var point = Ward.GetMethod("StarPoint", Instance)!;
        var settled = new List<int>();
        var arriving = new List<int>();
        for (int i = 0; i < nodes.Length; i++)
        {
            object node = nodes.GetValue(i)!;
            Vector2 At(int tick) => (Vector2)point.Invoke(orb, new object[] { node, (float)(tick - Break) })!;
            if (At(age) != core) continue;
            settled.Add(i);
            if (At(age - 1) != core) arriving.Add(i);
        }
        var measure = Ward.GetMethod("RecallFlare", Instance);
        var flare = measure?.Invoke(orb, new object[] { age - Gather });
        object Field(string name) => flare?.GetType().GetProperty(name)?.GetValue(flare);
        Probe.Record("rubyRecall", new { age, settled, arriving, collected = Field("Collected"), arrivals = Field("Arrivals"),
            snap = Field("Snap"), length = Field("Length"), opacity = Field("Opacity"),
            fill = Field("Fill"), flash = Field("Flash"),
            repeatable = flare != null && flare.Equals(measure!.Invoke(orb, new object[] { age - Gather })) });
    }

    static void RecordLinkAndRay(ModProjectile orb, int age)
    {
        int elapsed = age - Gather;
        var nodes = (Array)Ward.GetMethod("EnsureNodes", Instance)!.Invoke(orb, null)!;
        var ignition = Ward.GetMethod("LinkIgnition", Static);
        var contacts = new object[nodes.Length];
        float firstNear = float.PositiveInfinity;
        for (int i = 0; i < nodes.Length; i++)
        {
            object node = nodes.GetValue(i)!;
            object Get(string name) => node.GetType().GetField(name)!.GetValue(node)!;
            var appearance = ignition?.Invoke(null, new object[] { node, elapsed });
            object State(string name) => appearance?.GetType().GetProperty(name)?.GetValue(appearance);
            contacts[i] = new { parent = Get("Parent"), end = Get("LinkEnd"), lit = State("Lit"), flash = State("Flash"), scale = State("Scale") };
            if (i < 6) firstNear = Math.Min(firstNear, (float)Get("PullAt"));
        }
        Probe.Record("rubyLinkAndRay", new { elapsed, contacts, firstNear, rays = Float(Ward, "RecallRays", orb) });
    }

    static string Tell(MinaTheWitchBoss boss) => Boss.GetProperty("CurrentDashTell", Instance)?.GetValue(boss)?.ToString();

    static void ReportDashTell(MinaTheWitchBoss boss, string expected) =>
        Probe.Record("minaDashTell", new { expected, tell = Tell(boss) });

    internal static Projectile FindWard()
    {
        foreach (Projectile candidate in Main.ActiveProjectiles)
            if (candidate.ModProjectile is MinaAmuletWardOrbProjectile && candidate.ai[1] == 0) return candidate;
        return null;
    }

    internal static void Draw()
    {
        if (done)
        {
            if (FindBoss() is { } boss && Tell(boss) is ("Feint" or "Palm") and var tell && Frames.Add(tell))
            {
                Probe.SaveFrame("mina-" + tell + ".png");
                ReportDashTell(boss, tell);
            }
            if (Main.netMode == NetmodeID.SinglePlayer && FindBoss() is { } mina)
            {
                foreach (var (beat, hitAge) in pendingDashFrames) Capture($"hit-{beat}-{hitAge}");
                pendingDashFrames.Clear();
                if (dashTick is >= 24 and <= 42 or >= 63 and <= 88 or 101 or >= 243 and <= 268 or 281 or >= 543 and <= 568) Capture("red-" + dashTick);
                if (Float(Boss, "PalmStarFlare", mina) >= 0.78f && (int)Boss.GetField("_charge", Instance)!.GetValue(mina)! > 0)
                    Capture("windup");
                if (dashTick >= 145 && Tell(mina) == "None" && Float(Boss, "PalmStarFlare", mina) == 0f)
                    Capture("settled");
                if (dashTick <= 7) Capture("docked");
            }
            return;
        }
        int age = Phase + Blast;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (age - Break is >= 0 and <= 15) Capture("initial-" + (age - Break));
            if (age >= Break + 222 && age <= Break + 259) Capture("accent-" + (age - Break));
            if (age >= Break + 280 && age < Break + 289) Capture("offscreen");
            if (age >= Gather - 19 && age <= Gather - 15) Capture("before-stars");
            if (age >= Gather - 5 && age <= Gather) Capture("white-lead");
            if (age >= Blast - 12 && age <= Blast - 6) Capture("recall");
            if (age - Blast is -39 or -37 or -25 or -20 or -16 or -12 or -9 or >= -8 and <= 2 or 8 or 16) Capture("collect-" + (age - Blast));
            if (age - Blast is -41 or -31 or -23 or -19 or -17) Capture("rays-" + (age - Blast));
            if (age - Gather is 4 or 8 or 12 or 16 or 24 or 32 or 48 or 57) Capture("link-" + (age - Gather));
            if (age >= Gather && age <= Gather + 65 && FindWard() is { } ward)
            {
                var nodes = (Array)Ward.GetMethod("EnsureNodes", Instance)!.Invoke(ward.ModProjectile, null)!;
                int firstContact = nodes.Cast<object>().Min(node => (int)Math.Ceiling(Convert.ToDouble(node.GetType().GetField("LinkEnd")!.GetValue(node))));
                int since = age - Gather - firstContact;
                if (since is -1 or 0 or 5 or 11) Capture("contact-" + since);
            }
            if (age >= Dock - 8 && age < Dock) Capture("reform");
            if (age >= Dock + 14 && age <= Dock + 25) Capture("return");
            if (age >= Dock + 27 && age <= Dock + 34) Capture("return-late");
        }
        string stage = age >= Break + 12 && age < Break + 54 ? "fracture" :
            age >= Gather + 38 && age < Blast - 12 ? "threads" :
            age >= Blast + 3 && age < Dock ? "release" : null;
        if (stage != null) Capture(stage);
    }

    static void Capture(string stage)
    {
        if (!Frames.Add(stage)) return;
        Probe.SaveFrame("mina-" + stage + ".png");
        var ward = FindWard();
        Vector2 Screen(Vector2 p) => Vector2.Transform(p - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        Vector2 ruby = ward != null ? Screen(ward.Center) : Vector2.Zero;
        Vector2 mina = FindBoss() is { } boss ? Screen(boss.NPC.Center) : Vector2.Zero;
        Vector2 core = ward != null ? Screen((Vector2)Ward.GetProperty("Core", Instance)!.GetValue(ward.ModProjectile)!) : Vector2.Zero;
        var stars = new List<object>();
        if (ward != null && (stage.StartsWith("link-", StringComparison.Ordinal) || stage.StartsWith("contact-", StringComparison.Ordinal)))
        {
            var nodes = (Array)Ward.GetMethod("EnsureNodes", Instance)!.Invoke(ward.ModProjectile, null)!;
            var point = Ward.GetMethod("StarPoint", Instance)!;
            foreach (object node in nodes)
            {
                Vector2 p = Screen((Vector2)point.Invoke(ward.ModProjectile, new object[] { node, (float)(Phase + Blast - Break) })!);
                stars.Add(new { x = p.X, y = p.Y, end = node.GetType().GetField("LinkEnd")!.GetValue(node) });
            }
        }
        Vector2 player = Screen(Main.LocalPlayer.Center);
        Probe.Record("refugeFrame", new { stage, age = Phase + Blast, cx = Main.LocalPlayer.Center.X, cy = Main.LocalPlayer.Center.Y,
            playerX = player.X, playerY = player.Y,
            rubyX = ruby.X, rubyY = ruby.Y, minaX = mina.X, minaY = mina.Y, coreX = core.X, coreY = core.Y,
            zoomX = Main.GameViewMatrix.Zoom.X, zoomY = Main.GameViewMatrix.Zoom.Y, stars });
    }

    internal static void CenterDashCamera()
    {
        if (!Active) return;
        Main.mapEnabled = false;
        if (Main.netMode == NetmodeID.SinglePlayer && !done && FindWard() is { } ruby
            && (int)ruby.ai[2] >= Break + 280 && (int)ruby.ai[2] < Break + 289)
        {
            Main.screenPosition = Origin + new Vector2(235f, -Main.screenHeight * 0.5f);
            return;
        }
        if (Main.netMode == NetmodeID.SinglePlayer && done && dashTick < 9 && FindWard() is { } ward && FindBoss() is { } witch)
        {
            Main.screenPosition = (ward.Center + witch.NPC.Center) * 0.5f - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
            return;
        }
        if (done && Main.netMode == NetmodeID.SinglePlayer && dashTick >= 24)
        {
            Main.screenPosition = Main.LocalPlayer.Center - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
            return;
        }
        if (done && (Main.netMode != NetmodeID.SinglePlayer || dashTick >= 25) && FindBoss() is { } boss)
            Main.screenPosition = boss.NPC.Center - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
    }
}

public sealed class MinaRefugeProbePlayer : ModPlayer
{
    bool Selected => Probe.Ready && Probe.Scenario == "mina-refuge";
    public override void PreUpdate() { if (Selected) MinaRefuge.Position(Player); }
    public override void PostUpdate() { if (Selected) MinaRefuge.Position(Player); }
    public override void OnHurt(Player.HurtInfo info)
    {
        if (Selected) MinaRefuge.ObserveDashHurt(Player, info);
        if (MinaRefuge.TestingRelease && Player.whoAmI == Main.myPlayer && !info.Dodgeable &&
            info.CooldownCounter == ImmunityCooldownID.General && info.DamageSource.SourceNPCIndex >= 0)
            Probe.Record("refugeHit", new { phase = MinaRefuge.Phase, age = MinaRefuge.FindWard()?.ai[2], info.Damage, info.Dodgeable });
    }
}

public sealed class MinaRefugeProbeContact : GlobalNPC
{
    // Remove unrelated melee contact from the fixture, not Ruby's Player.Hurt or star collisions.
    public override bool CanHitPlayer(NPC npc, Player target, ref int cooldownSlot) =>
        !MinaRefuge.TestingRelease || npc.ModNPC is not MinaTheWitchBoss;
}
