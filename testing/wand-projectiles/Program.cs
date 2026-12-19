using System;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Projectiles;

class WandStub : ModItem, ITinkerWandHost
{
    public int Payments;
    public bool TryConsumeChannelMana(float amount) { Payments++; return true; }
}
class DrillProbe : LuminousDrillProjectile
{
    public int Emissions, Explosions;
    public Vector2 Origin, Direction;
    protected override void EmitPayload(Vector2 origin, Vector2 direction) { Emissions++; Origin = origin; Direction = direction; }
    protected override void Detonate() { Explosions++; }
}
class ProjectileTests
{
    public static bool DenyTile(int x, int y, int type, ref bool damaged) => false;
    static void Check(bool ok, string msg) { if (!ok) throw new Exception(msg); }
    static T Make<T>() where T : NoitaSpellProjectileBase, new()
    {
        var mod = new T(); var p = new Projectile { owner = 1, velocity = Vector2.UnitY };
        for (Type t = typeof(ModProjectile); t != null; t = t.BaseType) foreach (var field in t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)) if (field.FieldType == typeof(Projectile)) field.SetValue(mod, p);
        mod.SetDefaults(); return mod;
    }
    static byte[] Send(NoitaSpellProjectileBase p) { using var s = new MemoryStream(); using var w = new BinaryWriter(s); p.SendExtraAI(w); return s.ToArray(); }
    static void Receive(NoitaSpellProjectileBase p, byte[] bytes) { using var rd = new BinaryReader(new MemoryStream(bytes)); p.ReceiveExtraAI(rd); }
    static void Main()
    {
        typeof(Terraria.Program).GetField("SavePath", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).SetValue(null, Environment.GetEnvironmentVariable("TMPDIR") ?? Path.GetTempPath());
        Terraria.Main.dedServ = true;
        // A headless hook probe does not run tML mod autoload. Register the real wand damage class.
        var ci = typeof(ModContent).Assembly.GetType("Terraria.ModLoader.ContentInstance");
        var register = ci.GetMethod("Register", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        register.Invoke(null, new object[] { new helluvia01.Content.Mechanics.TinkerWands.WandDamage() });
        var original = Make<BasicNoitaProjectile>();
        Check(original.Projectile.DamageType is helluvia01.Content.Mechanics.TinkerWands.WandDamage, "wand projectile has the wrong damage class");
        original.Initialize(new CompiledShot { SpellId = SpellId.SparkBoltTrigger, Speed = 14, Damage = 19, LifetimeTicks = 27, IsPiercing = true, IsPhasing = true, FriendlyFire = true, TriggerPayload = new() { new() { SpellId = SpellId.Chainsaw, LifetimeTicks = 2, Damage = 7 } } });
        var bytes = Send(original); var peer = Make<BasicNoitaProjectile>(); Receive(peer, bytes);
        Check(peer.Shot?.TriggerPayload.Count == 1 && peer.Shot.TriggerPayload[0].Damage == 7, "trigger payload lost on peer");
        Check(peer.Shot.FriendlyFire && peer.Projectile.penetrate == -1 && !peer.Projectile.tileCollide && peer.Projectile.timeLeft == 27, "peer modifiers/lifetime");
        for (int n = 0; n < bytes.Length; n++) { var bad = Make<BasicNoitaProjectile>(); Receive(bad, bytes[..n]); Check(bad.Shot == null, "accepted truncated data"); }
        var chaos = Make<BasicNoitaProjectile>();
        chaos.Initialize(new() { SpellId = SpellId.SparkBolt, LifetimeTicks = 20, IsLarpaCopy = true });
        Check(chaos.Projectile.tileCollide, "Chaos copy is not an orbit satellite");
        var drill = Make<LuminousDrillProjectile>(); Terraria.Main.netMode = Terraria.ID.NetmodeID.MultiplayerClient;
        drill.Initialize(new() { SpellId = SpellId.LuminousDrillTimer, LifetimeTicks = 8, IsPingPong = true });
        var other = Make<LuminousDrillProjectile>(); other.Projectile.velocity = Vector2.Zero; Receive(other, Send(drill));
        var aimField = typeof(LuminousDrillProjectile).GetField("_beamDir", BindingFlags.Instance | BindingFlags.NonPublic);
        Check(Vector2.Distance((Vector2)aimField.GetValue(other), Vector2.UnitY) < 0.001f, "Drill aim lost when velocity is zero");
        var timer = Make<LuminousDrillProjectile>(); timer.Initialize(new() { SpellId = SpellId.LuminousDrillTimer, LifetimeTicks = 8, TriggerPayload = new() { new() { SpellId = SpellId.SparkBolt, LifetimeTicks = 5 } } });
        timer.OnHitNPC(null, default, 0);
        Check(!(bool)typeof(NoitaSpellProjectileBase).GetField("_triggerFired", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(timer), "Drill timer consumed on hit");
        // Larpa copies must be moving projectiles, not lost orbit satellites or extra channeled wands.
        var common = typeof(NoitaSpellProjectileBase).GetMethod("ApplyCommonModifierAI", BindingFlags.Instance | BindingFlags.NonPublic);
        Check(!(bool)common.Invoke(chaos, new object[] { 34f, 1.07f }), "Chaos copy entered orbit branch");
        var omega = Make<OmegaSawbladeProjectile>(); omega.Initialize(new() { SpellId = SpellId.OmegaSawblade, LifetimeTicks = 100 });
        Terraria.Main.player[1] = new Player { active = true, whoAmI = 1 }; // Unrelated viewer; no wand in its replica.
        for (int i = 0; i < Terraria.Main.dust.Length; i++) Terraria.Main.dust[i] = new Dust();
        omega.AI(); Check(omega.IsChanneling, "peer released Omega without owner input");
        for (int i = 0; i < Terraria.Main.player.Length; i++) Terraria.Main.player[i] ??= new Player { whoAmI = i };
        var circle = Make<CircleOfVigourProjectile>(); circle.Initialize(new() { SpellId = SpellId.CircleOfVigour, LifetimeTicks = 120 });
        var remote = Terraria.Main.player[1]; remote.statLife = 20; remote.statLifeMax2 = 100;
        circle.AI(); Check(remote.statLife == 20, "viewer healed someone else's player");
        var black = Make<BlackHoleProjectile>(); black.Initialize(new() { SpellId = SpellId.BlackHole, IsAccelerating = true, LifetimeTicks = 1, IsNolla = true });
        Check(black.Projectile.timeLeft == 1, "Black Hole ignored Nolla lifetime");
        Check(WandTerrain.IsTerrain(Terraria.ID.TileID.Stone) && !WandTerrain.IsTerrain(Terraria.ID.TileID.LihzahrdBrick) && !WandTerrain.IsTerrain(Terraria.ID.TileID.Containers) && !WandTerrain.IsTerrain(Terraria.ID.TileID.Demonite), "unsafe terrain policy");
        Check(typeof(NoitaSpellProjectileBase).IsAssignableFrom(typeof(NoitaSpellProjectile)), "legacy spawn path bypasses authoritative shot behavior");
        // Lifetime snapshots must not rewind when a later vanilla position packet repeats the immutable tree.
        peer.Projectile.timeLeft = 3; Receive(peer, bytes); Check(peer.Projectile.timeLeft == 3, "duplicate receive reset lifetime");
        var traversed = 0; var raw = new CompiledShot { SpellId = SpellId.SparkBoltTrigger, Damage = 10, LifetimeTicks = 99999, Speed = float.NaN, BurstCount = 10000 };
        raw.TriggerPayload.Add(new() { SpellId = SpellId.SparkBolt, Damage = 20, LifetimeTicks = 1 });
        raw.TriggerPayload.Add(raw); // deliberate cycle: cannot hang or allocate without bound
        int budget = WandShotWire.Nodes; var scaled = WandShotWire.Snapshot(raw, d => { traversed++; return d * 1.5f + 4; }, ref budget);
        Check(scaled.Damage == 19 && scaled.TriggerPayload[0].Damage == 34 && NoitaSpellProjectileBase.CopyDamage(scaled.Damage, .55f) == 10, "root/trigger/larpa scaling mismatch");
        Check(traversed <= WandShotWire.Nodes && scaled.BurstCount == 16 && scaled.LifetimeTicks == 3600 && scaled.Speed == 0, "snapshot exceeded budget or admitted NaN");
        for (int i = 0; i < 100; i++) raw.TriggerPayload.Add(new() { SpellId = SpellId.SparkBolt, LifetimeTicks = 2 });
        original.Initialize(raw); Check(Send(original).Length <= WandShotWire.FrameBytes + 2, "wire size unbounded");
        var broken = (byte[])bytes.Clone(); broken[2] = 255; Receive(chaos, broken); Check(chaos.Shot.IsLarpaCopy, "unexpected overwrite");
        var pristine = Make<BasicNoitaProjectile>(); Receive(pristine, broken); Check(pristine.CanDamage() == false && !pristine.PreAI(), "unknown version was active");
        Check(typeof(helluvia01.Content.Mechanics.TinkerWands.Players.TinkerWandPlayer).GetMethod("HasActiveChanneledSawblade", new[] { typeof(Item) }) != null, "missing per-source channel query");
        var fired = typeof(NoitaSpellProjectileBase).GetField("_triggerFired", BindingFlags.Instance | BindingFlags.NonPublic);
        Terraria.Main.netMode = Terraria.ID.NetmodeID.SinglePlayer;
        var normal = Make<BasicNoitaProjectile>(); normal.Projectile.owner = Terraria.Main.myPlayer;
        normal.Initialize(new() { SpellId = SpellId.SparkBolt, LifetimeTicks = 2, IsPiercing = true, TriggerPayload = new() { new() { SpellId = SpellId.SparkBolt, LifetimeTicks = 2 } } });
        // A non-owner instance must not consume a trigger; validates the receiving engine's authority gate.
        normal.Projectile.owner = 1; normal.OnHitNPC(null, default, 0); normal.OnKill(0);
        Check(!(bool)fired.GetValue(normal), "nonowner consumed payload");
        var wandItem = new Item(); var wandHost = new WandStub(); var impostor = new WandStub();
        var setter = typeof(Item).GetProperty("ModItem").GetSetMethod(true); setter.Invoke(wandItem, new object[] { wandHost });
        var local = Terraria.Main.player[Terraria.Main.myPlayer]; local.active = true; local.inventory[0] = wandItem; local.selectedItem = 0;
        var ownSaw = Make<OmegaSawbladeProjectile>(); ownSaw.Projectile.owner = local.whoAmI;
        ownSaw.Initialize(new() { SpellId = SpellId.OmegaSawblade, LifetimeTicks = 60 });
        Check(ownSaw.ChannelsFrom(wandItem), "lost source wand");
        setter.Invoke(wandItem, new object[] { impostor }); Check(!ownSaw.ChannelsFrom(wandItem), "replaced ModItem inherited original wand authority");
        // A locally invoked finalization must not charge a replacement item, even if the physical slot did not change.
        Terraria.Main.mouseLeft = true; ownSaw.Projectile.active = true; ownSaw.AI();
        Check(!ownSaw.Projectile.active && impostor.Payments == 0, "unequipping Omega did not terminate the channel");
        Check(peer.Projectile.damage == peer.Shot.Damage, "peer projectile damage does not match snapshot");
        // Beam geometry owns movement, but must not swallow common timed modifiers.
        var age = typeof(NoitaSpellProjectileBase).GetProperty("AiTicks", BindingFlags.NonPublic | BindingFlags.Instance);
        Terraria.Main.netMode = Terraria.ID.NetmodeID.MultiplayerClient; other.AI();
        Check((int)age.GetValue(other) == 1 && other.Projectile.velocity == Vector2.Zero, "anchored beam skipped common modifier clock or moved");
        var timed = Make<DrillProbe>(); timed.Projectile.owner = local.whoAmI;
        Terraria.Main.netMode = Terraria.ID.NetmodeID.SinglePlayer;
        timed.Initialize(new() { SpellId = SpellId.LuminousDrillTimer, LifetimeTicks = 8, IsPingPong = true, IsExplosive = true, TriggerPayload = new() { new() { SpellId = SpellId.SparkBolt, LifetimeTicks = 3 } } });
        Terraria.Main.netMode = Terraria.ID.NetmodeID.MultiplayerClient;
        timed.OnHitNPC(null, default, 0); timed.OnTileCollide(Vector2.UnitY); timed.OnKill(2); Check(timed.Emissions == 0 && timed.Explosions == 1, "timer payload on impact or duplicate explosion");
        timed.OnKill(0); timed.OnKill(0);
        Check(timed.Emissions == 1 && timed.Explosions == 1 && timed.Origin == timed.Projectile.Center + 540 * Vector2.UnitY && timed.Direction == Vector2.UnitY, "timer did not emit exactly once at the aimed tip");

        // Exercise each boolean independently, so swapped flag bits cannot pass a round trip unnoticed.
        foreach (var prop in typeof(CompiledShot).GetProperties()) if (prop.PropertyType == typeof(bool))
            {
                var oneFlag = new CompiledShot { SpellId = SpellId.SparkBolt, LifetimeTicks = 20 }; prop.SetValue(oneFlag, true);
                var from = Make<BasicNoitaProjectile>(); var to = Make<BasicNoitaProjectile>(); from.Initialize(oneFlag); Receive(to, Send(from));
                foreach (var field in typeof(CompiledShot).GetProperties()) if (field.PropertyType == typeof(bool))
                        Check(Equals(field.GetValue(oneFlag), field.GetValue(to.Shot)), "wire flag " + field.Name);
            }
        // Corrupt the frame's aim or root id. Neither can arm an uninitialized peer.
        foreach (var error in new[] { "aim", "id", "length", "count" })
        {
            var invalid = (byte[])bytes.Clone();
            if (error == "aim") BitConverter.GetBytes(float.NaN).CopyTo(invalid, 5);
            if (error == "id") invalid[21] = (byte)SpellId.DamagePlus;
            if (error == "length") { invalid[0] = 255; invalid[1] = 255; }
            if (error == "count") invalid[^1] = 255;
            var inert = Make<BasicNoitaProjectile>(); Receive(inert, invalid); Check(inert.Shot == null && inert.CanDamage() == false, "activated malformed " + error);
        }
        var familyType = typeof(NoitaSpellProjectileBase).GetNestedType("CastFamily", BindingFlags.NonPublic);
        var family = Activator.CreateInstance(familyType, new object[] { wandItem }); var reserve = familyType.GetMethod("Reserve");
        for (int i = 0; i < Terraria.Main.projectile.Length; i++) Terraria.Main.projectile[i] ??= new Projectile();
        for (int i = 0; i < 130; i++) Check((bool)reserve.Invoke(family, new object[] { 0, 380 }) == (i < 128), "cast-family budget");
        var map = (Tilemap)Activator.CreateInstance(typeof(Tilemap), BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new object[] { (ushort)80, (ushort)80 }, null);
        var tileMember = typeof(Terraria.Main).GetMember("tile")[0];
        if (tileMember is FieldInfo tf) tf.SetValue(null, map); else ((PropertyInfo)tileMember).SetValue(null, map);
        Terraria.Main.maxTilesX = 80; Terraria.Main.maxTilesY = 80;
        var stone = Terraria.Main.tile[40, 40]; stone.HasTile = true; stone.TileType = Terraria.ID.TileID.Stone;
        var altar = Terraria.Main.tile[50, 50]; altar.HasTile = true; altar.TileType = Terraria.ID.TileID.LihzahrdAltar;
        var batch = new WandTerrain.Batch(); batch.Carve(40, 40); Check(stone.HasTile, "client mutated terrain");
        Terraria.Main.netMode = Terraria.ID.NetmodeID.Server;
        batch.Carve(50, 50); Check(altar.HasTile, "protected tile destroyed");
        foreach (var field in typeof(TileLoader).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            if (field.FieldType.IsArray && field.GetValue(null) == null) field.SetValue(null, Array.CreateInstance(field.FieldType.GetElementType(), 0));
        batch.Carve(40, 40); Check(!stone.HasTile, "server failed to excavate plain stone");
        var second = Terraria.Main.tile[43, 42]; second.HasTile = true; second.TileType = Terraria.ID.TileID.Dirt; batch.Carve(43, 42); Check(!second.HasTile, "second terrain cell");
        var veto = typeof(TileLoader).GetField("HookCanKillTile", BindingFlags.Static | BindingFlags.NonPublic);
        Type delegateType = veto.FieldType.GetElementType(); var hooks = Array.CreateInstance(delegateType, 1);
        hooks.SetValue(typeof(ProjectileTests).GetMethod(nameof(DenyTile)).CreateDelegate(delegateType), 0); veto.SetValue(null, hooks);
        stone.HasTile = true; batch.Carve(40, 40); Check(stone.HasTile, "ignored a GlobalTile.CanKillTile veto");
        for (int i = 0; i < Terraria.NetMessage.buffer.Length; i++) Terraria.NetMessage.buffer[i] ??= new MessageBuffer();
        for (int i = 0; i < Netplay.Clients.Length; i++) Netplay.Clients[i] ??= new Terraria.RemoteClient();
        batch.Sync(); var packet = NetMessage.buffer[256].writeBuffer;
        Check(packet[2] == Terraria.ID.MessageID.TileSquare && BitConverter.ToInt16(packet, 3) == 39 && BitConverter.ToInt16(packet, 5) == 39 && packet[7] == 6 && packet[8] == 5, "wrong batched tile sync rectangle");
        veto.SetValue(null, Array.CreateInstance(delegateType, 0));
        // Actual server projectile hooks in an in-memory world. Clients supply metadata, not tile edits.
        var aimed = Make<LuminousDrillProjectile>(); aimed.Initialize(new() { SpellId = SpellId.LuminousDrill, LifetimeTicks = 8 });
        var drillServer = Make<LuminousDrillProjectile>(); drillServer.Projectile.Center = new Vector2(25 * 16 + 8, 25 * 16 + 8);
        var ahead = map[25, 30]; ahead.HasTile = true; ahead.TileType = Terraria.ID.TileID.Stone;
        var across = map[30, 25]; across.HasTile = true; across.TileType = Terraria.ID.TileID.Stone;
        Receive(drillServer, Send(aimed)); Check(ahead.HasTile && across.HasTile, "packet mined tiles");
        drillServer.AI(); Check(!ahead.HasTile && across.HasTile, "server mined off-axis or missed beam path");
        ahead.HasTile = true; drillServer.AI(); Check(ahead.HasTile, "drill replayed excavation");
        var eater = Make<BasicNoitaProjectile>(); eater.Initialize(new() { SpellId = SpellId.SparkBolt, IsMatterEater = true, LifetimeTicks = 10 });
        var serverBolt = Make<BasicNoitaProjectile>(); serverBolt.Projectile.Center = new Vector2(30 * 16 + 8, 25 * 16 + 8); Receive(serverBolt, Send(eater));
        Check(across.HasTile, "Matter Eater mined on receipt"); serverBolt.AI(); Check(!across.HasTile, "Matter Eater did not carve on server tick");
        var hole = Make<BlackHoleProjectile>(); hole.Initialize(new() { SpellId = SpellId.BlackHole, LifetimeTicks = 10 });
        var serverHole = Make<BlackHoleProjectile>(); serverHole.Projectile.Center = new Vector2(25 * 16 + 8, 30 * 16 + 8); Receive(serverHole, Send(hole));
        Check(ahead.HasTile, "Black Hole mined on receipt"); serverHole.AI(); Check(!ahead.HasTile, "server Black Hole tunnel");
        int removed = 0; var flood = new WandTerrain.Batch();
        for (int x = 10; x < 30; x++) for (int y = 10; y < 30; y++)
            {
                var cell = Terraria.Main.tile[x, y]; cell.HasTile = true; cell.TileType = Terraria.ID.TileID.Stone;
                flood.Carve(x, y); if (!cell.HasTile) removed++;
            }
        Check(removed > 0 && removed <= 256, "terrain mutations were not capped per simulation tick");

        // Install only the ModPlayer used by the real Player.Heal hook in this disposable process.
        Terraria.Main.netMode = Terraria.ID.NetmodeID.SinglePlayer;
        var tp = new helluvia01.Content.Mechanics.TinkerWands.Players.TinkerWandPlayer();
        register.Invoke(null, new object[] { tp });
        typeof(Player).GetField("modPlayers", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(local, new ModPlayer[] { tp });
        for (int i = 0; i < Terraria.Main.combatText.Length; i++) Terraria.Main.combatText[i] = new CombatText { active = true }; // No renderer in the hook probe.
        local.statLife = 20; local.statLifeMax2 = 200;
        var fieldCircle = Make<CircleOfVigourProjectile>(); fieldCircle.Projectile.owner = local.whoAmI;
        fieldCircle.Initialize(new() { SpellId = SpellId.CircleOfVigour, LifetimeTicks = 120 });
        Check(local.statLife == 38 && tp.CircleOfVigourHealCooldown == 120, "owner's field did not heal once");
        tp.CircleOfVigourHealCooldown = 0;
        typeof(CircleOfVigourProjectile).GetMethod("TryHeal", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(fieldCircle, new object[] { local, false });
        Check(local.statLife == 38, "one circle healed the same target twice");
        var receivedCircle = Make<CircleOfVigourProjectile>(); receivedCircle.Projectile.owner = local.whoAmI; Receive(receivedCircle, Send(fieldCircle));
        Check(local.statLife == 38 && tp.CircleOfVigourHealCooldown == 0, "receipt of circle replayed a heal");
        // A remote projectile array need not use the same slots as the sender.
        var parent = Make<BasicNoitaProjectile>(); parent.Initialize(new() { SpellId = SpellId.SparkBolt, LifetimeTicks = 32 });
        parent.Projectile.owner = 1; parent.Projectile.whoAmI = 7; parent.Projectile.identity = 91; parent.Projectile.active = true; parent.Projectile.Center = new Vector2(350, 250);
        var attach = typeof(Projectile).GetProperty("ModProjectile").GetSetMethod(true); attach.Invoke(parent.Projectile, new object[] { parent });
        Terraria.Main.projectile[7] = parent.Projectile;
        var sat = Make<BasicNoitaProjectile>(); sat.Initialize(new() { SpellId = SpellId.SparkBolt, IsLarpaCopy = true, LifetimeTicks = 32 }, 7, 1.2f);
        var satRemote = Make<BasicNoitaProjectile>(); Receive(satRemote, Send(sat));
        Terraria.Main.projectile[7] = new Projectile(); parent.Projectile.whoAmI = 22; Terraria.Main.projectile[22] = parent.Projectile;
        satRemote.PreAI(); Check(Math.Abs(Vector2.Distance(satRemote.Projectile.Center, parent.Projectile.Center) - 46f) < .02f, "orbit parent resolved by local slot, not owner/identity");
        var previous = satRemote.Projectile.Center; attach.Invoke(parent.Projectile, new object[] { Make<BasicNoitaProjectile>() });
        parent.Projectile.Center += new Vector2(150, 0); satRemote.PreAI(); Check(satRemote.Projectile.Center == previous, "orbit attached to recycled parent slot");
        Terraria.Main.netMode = Terraria.ID.NetmodeID.SinglePlayer;
        setter.Invoke(wandItem, new object[] { wandHost });
        var sustained = Make<OmegaSawbladeProjectile>(); sustained.Projectile.owner = local.whoAmI;
        sustained.Initialize(new() { SpellId = SpellId.OmegaSawblade, LifetimeTicks = 180 });
        Terraria.Main.mouseLeft = true; sustained.AI(); Check(wandHost.Payments == 1 && sustained.IsChanneling, "channel tick did not debit the source once");
        Terraria.Main.mouseLeft = false; sustained.AI(); Check(wandHost.Payments == 1 && !sustained.IsChanneling, "release consumed mana or failed to lunge");
        Console.WriteLine("PASS: wire round-trip, malformed frames, source damage and budgets, Orbit/Chaos, Drill timer/tip, detonation, Omega, healing, server excavation and batched tile packet");
    }
}