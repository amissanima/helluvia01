using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.Core;
using Terraria.ModLoader.IO;
using Terraria.UI;

namespace SealLiveProbe;

public sealed class SealLiveMod : Mod { }

public sealed class Probe : ModSystem
{
    const string Ns = "helluvia01.Content.Mechanics.Perks.";
    const string OwnerName = "ModTester", ObserverName = "ModWitness", World = "ModTestWorld";
    const string Unowned = "GossamerShroudPerk", Unknown = "MissingSealProbePact";
    const string CodexLayer = "helluvia01: Covenant HUD & Codex";
    const BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly string[] Perks = { "SeveredConduitPerk", "GlassCannonPerk", "TheMidasPact" };
    static readonly string[] Tabs = { "All", "Profane", "Ascendant", "Cataclysmic", "Angelic", "Diabolical", "Heretic" };
    static readonly MethodInfo GetModPlayer = typeof(Player).GetMethods().Single(m =>
        m.Name == nameof(Player.GetModPlayer) && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
    static readonly MethodInfo DrawLayer = typeof(GameInterfaceLayer).GetMethod("DrawSelf", NonPublicInstance);
    static string root, role, step, action;
    static Mod target;
    static int sealItem, age, stepNumber;
    static bool ready, arranged, failed;
    static MethodInfo getSeal, resolveDownside, canSeal, isSealed, toggle;
    static PropertyInfo hasEquipped, selected;
    static MethodInfo getPerks, stacksOf;
    static string pendingClick;
    static Point? hover, card, hud;
    static (int X, int Y, bool L, bool R, bool LR, bool RR)? previousInput;
    static ModSystem codex;
    static FieldInfo codexOpen, codexBounds;
    static int captureFrames;
    static bool captureRequested;
    static string captureName;
    static Matrix layoutToScreen;
    static Color[] priorDetail, priorGutter, priorPlate;

    static string Fixture => role == "observer" ? ObserverName : OwnerName;
    static string Profile => Path.Combine(root, role);
    static string PlayerPath => Path.Combine(Profile, "Players", Fixture + ".plr");
    static string WorldPath => Path.Combine(Profile, "Worlds", World + ".wld");
    static bool Same(string a, string b) => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
    static void Require(bool condition, string error) { if (!condition) throw new InvalidOperationException(error); }

    public override void Load() => Main.OnPostDraw += PostDraw;
    public override void Unload() => Main.OnPostDraw -= PostDraw;

    static void Record(string kind, object data) => File.AppendAllText(Path.Combine(Profile, "events.jsonl"),
        JsonSerializer.Serialize(new { kind, data, pid = Environment.ProcessId, tick = Main.GameUpdateCount }) + "\n");

    public override void PostSetupContent()
    {
        root = Environment.GetEnvironmentVariable("SEAL_TEST_ROOT");
        role = Environment.GetEnvironmentVariable("SEAL_TEST_ROLE");
        // SubworldLibrary child processes must never inherit the integration behavior.
        if (root == null || Environment.GetCommandLineArgs().Contains("-subworld")) { root = null; return; }
        Require((role is "owner" or "observer" or "server") && Same(Profile, Main.SavePath) &&
            File.Exists(Path.Combine(root, "private-run")), "Refusing to operate outside a private tML profile");
        target = ModLoader.GetMod("helluvia01");
        var modFile = (TmodFile)typeof(Mod).GetProperty("File", NonPublicInstance).GetValue(target);
        Require(Same(modFile.path, Path.Combine(Main.SavePath, "Mods", "helluvia01.tmod")), "Incorrect loaded Helluvia .tmod");
        Record("loaded", new { path = modFile.path, mvid = target.Code.ManifestModule.ModuleVersionId });
        if (Main.dedServ) return;
        Require(Same(PlayerPath, Path.Combine(Main.PlayerPath, Fixture + ".plr")) && !File.Exists(PlayerPath), "Unexpected player fixture destination");
        var data = new PlayerFileData(PlayerPath, false) {
            Metadata = FileMetadata.FromCurrentSettings(FileType.Player), Player = new Player { name = Fixture }
        };
        Player.SavePlayer(data, skipMapSave: true);
        var verified = Player.GetFileData(PlayerPath, false);
        Require(verified.Player.name == Fixture && verified.Player.loadStatus == 0 && !verified.IsCloudSave && Same(verified.Path, PlayerPath),
            "Private player fixture did not round-trip");
        Record("fixture", new { name = verified.Player.name, path = verified.Path });
        card = ReadPoint("SEAL_TEST_CARD");
        hud = ReadPoint("SEAL_TEST_HUD");

        static Point? ReadPoint(string name)
        {
            if (Environment.GetEnvironmentVariable(name) is not { } coordinates) return null;
            var values = coordinates.Split(',').Select(int.Parse).ToArray();
            return new Point(values[0], values[1]);
        }
    }

    public override void PostUpdateEverything()
    {
        if (root == null || failed || Main.gameMenu || Main.worldName != World) return;
        try { UpdateScenario(); }
        catch (Exception error) { Fail(error); }
    }

    static void Fail(Exception error)
    {
        failed = true;
        Record("probeError", error.ToString());
    }

    static void UpdateScenario()
    {
        if (!ready)
        {
            if (!Main.dedServ && (!Main.LocalPlayer.active || Main.LocalPlayer.name != Fixture ||
                Main.ActivePlayerFileData.IsCloudSave || !Same(Main.ActivePlayerFileData.Path, PlayerPath))) return;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                Require(!Main.ActiveWorldFileData.IsCloudSave && Same(Main.ActiveWorldFileData.Path, WorldPath), "Incorrect private world path");
            ready = true;
            Record("joined", new { world = Main.worldName, player = Main.dedServ ? null : Main.LocalPlayer.name, netMode = Main.netMode });
        }
        if (!File.Exists(Path.Combine(root, "arrange"))) return;
        var player = Main.player.SingleOrDefault(p => p.active && p.name == OwnerName);
        if (player == null) return;
        if (!arranged)
        {
            arranged = true;
            Arrange(player);
        }
        string signal = Path.Combine(root, $"step-{stepNumber + 1}.json");
        if (File.Exists(Path.ChangeExtension(signal, ".ready")))
        {
            using var command = JsonDocument.Parse(File.ReadAllText(signal));
            stepNumber++;
            step = command.RootElement.GetProperty("step").GetString();
            action = command.RootElement.GetProperty("command").GetString();
            age = 0;
            if (role == "owner") Apply(player, action);
        }
        // This samples after functional equipment hooks, vanilla slot replication and the
        // game's own mod packets. Commands never write selections on the server/observer.
        if (step == null || ++age != 110) return;
        if (role == "owner") Require(pendingClick == null, $"No Codex interface draw processed {pendingClick}");
        if (action is not ("openCodex" or "captureCodex") && !action.StartsWith("tab:", StringComparison.Ordinal)) Snapshot(player);
    }

    static void Arrange(Player player)
    {
        var perkType = target.Code.GetType(Ns + "PerkPlayer", throwOnError: true);
        getPerks = GetModPlayer.MakeGenericMethod(perkType);
        stacksOf = perkType.GetMethod("GetStacks", new[] { typeof(string) });
        // Seed identical ownership explicitly since existing PerkPlayer ownership is not
        // the thing under test. All selection and equipment sync uses the actual game.
        var pp = (ModPlayer)getPerks.Invoke(player, null);
        pp.LoadData(new TagCompound { ["PerkNames"] = Perks.ToList(), ["PerkStacks"] = new List<int> { 1, 1, 1 } });
        Require(Perks.All(p => (int)stacksOf.Invoke(pp, new object[] { p }) == 1), "Could not seed the three known pacts");
        player.ConsumedLifeCrystals = 15;
        player.ConsumedManaCrystals = 9;
        if (role == "owner")
        {
            player.statLifeMax = 400;
            player.statManaMax = 200;
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                NetMessage.SendData(MessageID.PlayerLifeMana, -1, -1, null, player.whoAmI);
                NetMessage.SendData(MessageID.PlayerMana, -1, -1, null, player.whoAmI);
            }
        }
        var miss = new List<string>();
        var sealType = target.Code.GetType(Ns + "PactSealPlayer");
        if (sealType == null) miss.Add("PactSealPlayer");
        else
        {
            getSeal = GetModPlayer.MakeGenericMethod(sealType);
            hasEquipped = sealType.GetProperty("HasEquippedSeal");
            selected = sealType.GetProperty("SealedPactId");
            canSeal = sealType.GetMethod("CanSeal", new[] { typeof(string) });
            isSealed = sealType.GetMethod("IsSealed", new[] { typeof(string) });
            toggle = sealType.GetMethod("RequestToggleSeal", new[] { typeof(string) });
            if (hasEquipped == null || selected == null || canSeal == null || isSealed == null || toggle == null)
                miss.Add("PactSealPlayer public API is incomplete");
        }
        if (target.TryFind<ModItem>("PalladiumSeal", out var item)) sealItem = item.Type;
        else miss.Add("PalladiumSeal");
        resolveDownside = target.Code.GetType(Ns + "PerkStatPipeline")?.GetMethod("ResolveDownside",
            BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Player), typeof(string), typeof(string), typeof(float) }, null);
        if (resolveDownside == null) miss.Add("PerkStatPipeline.ResolveDownside");
        Record("arranged", new { who = player.whoAmI, pacts = Perks, missing = miss });
    }

    static void Apply(Player player, string command)
    {
        if (command.StartsWith("toggle:", StringComparison.Ordinal))
        {
            string id = command[7..];
            var seal = getSeal.Invoke(player, null);
            toggle.Invoke(seal, new object[] { id });
            Record("request", new { who = player.whoAmI, id });
            return;
        }
        if (command.StartsWith("tab:", StringComparison.Ordinal))
        {
            Require((bool)codexOpen.GetValue(codex), "Codex must already be open for tab input");
            pendingClick = command;
            return;
        }
        switch (command)
        {
            case "unequipped": break;
            case "vanity": SetSlot(player, 13, sealItem); break;
            case "equip": SetSlot(player, 13, 0); SetSlot(player, 3, sealItem); break;
            case "remove": SetSlot(player, 3, 0); break;
            case "openCodex":
                if (Environment.GetEnvironmentVariable("SEAL_TEST_UI_SCALE") is { } scale)
                    Main.UIScale = float.Parse(scale, CultureInfo.InvariantCulture);
                codex = target.Find<ModSystem>("PerkSelectionUISystem");
                codexOpen = codex.GetType().GetField("_codexOpen", NonPublicInstance);
                codexBounds = codex.GetType().GetField("_codexBounds", NonPublicInstance);
                Require(codexOpen != null && codexBounds != null && !(bool)codexOpen.GetValue(codex), "Codex hook/bounds unavailable or Codex already open");
                pendingClick = command;
                break;
            case "rightClick":
                Require(card != null && (bool)codexOpen.GetValue(codex), "Codex must already be open for card input");
                pendingClick = command;
                break;
            case "captureCodex":
                Require((bool)codexOpen.GetValue(codex), "Codex must already be open for capture");
                captureName = "codex";
                captureRequested = true;
                hover = card ?? new Point(3, 3);
                captureFrames = 12;
                break;
            default: throw new ArgumentOutOfRangeException(nameof(command), command);
        }
    }

    static void SetSlot(Player player, int slot, int itemType)
    {
        var item = itemType == 0 ? new Item() : new Item(itemType);
        Require(itemType == 0 || item.accessory, "Palladium Seal must be an accessory");
        player.armor[slot] = item;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, PlayerItemSlotID.Armor0 + slot);
    }

    static void Snapshot(Player player)
    {
        var seal = getSeal.Invoke(player, null);
        var pp = getPerks.Invoke(player, null);
        bool Test(MethodInfo method, string id) => (bool)method.Invoke(seal, new object[] { id });
        int Stacks(string id) => (int)stacksOf.Invoke(pp, new object[] { id });
        float Toll(string id) => (float)resolveDownside.Invoke(null, new object[] { player, id, "seal.integration.numeric", -10f });
        var weapon = new Item(ItemID.AmethystStaff) { damage = 1000 };
        int weaponDamage = player.GetWeaponDamage(weapon);
        int? neutralWeaponDamage = null;
        if (role == "owner" && step == "unequipped")
        {
            // Measure Midas's neutral point through the same weapon hook rather than
            // hardcoding a particular damage multiplier or disabling either weapon boon.
            Item previous = player.inventory[49];
            try
            {
                player.inventory[49] = new Item(ItemID.PlatinumCoin) { stack = 5 };
                neutralWeaponDamage = player.GetWeaponDamage(weapon);
            }
            finally { player.inventory[49] = previous; }
        }
        Record("state", new {
            step, who = player.whoAmI, equipped = (bool)hasEquipped.GetValue(seal), selected = (string)selected.GetValue(seal),
            functionalSlot = player.armor[3].type == sealItem, vanitySlot = player.armor[13].type == sealItem,
            @sealed = Perks.Select(id => Test(isSealed, id)).ToArray(), canSeal = Perks.Select(id => Test(canSeal, id)).ToArray(),
            canSealUnowned = Test(canSeal, Unowned), canSealUnknown = Test(canSeal, Unknown), unownedStacks = Stacks(Unowned),
            stacks = Perks.Select(Stacks).ToArray(), negative = Perks.Select(Toll).ToArray(), unrelated = Toll(Unknown),
            mana = player.statManaMax2, life = player.statLifeMax2, baseMana = player.statManaMax, baseLife = player.statLifeMax,
            weaponDamage, neutralWeaponDamage, copper = player.inventory.Where(i => !i.IsAir).Sum(i => i.type switch {
                ItemID.CopperCoin => i.stack, ItemID.SilverCoin => 100L * i.stack,
                ItemID.GoldCoin => 10000L * i.stack, ItemID.PlatinumCoin => 1000000L * i.stack, _ => 0L
            })
        });
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (root == null || role != "owner" || codex == null || failed || (pendingClick == null && captureFrames <= 0)) return;
        int index = layers.FindIndex(layer => layer.Name == CodexLayer);
        if (index < 0) { Fail(new InvalidOperationException("Codex interface layer missing")); return; }
        var original = layers[index];
        layers[index] = new LegacyGameInterfaceLayer(original.Name, () => {
            try
            {
                if (pendingClick != null)
                {
                    // Deliver one press to the real UI update handler, in UI coordinates.
                    SetInput();
                    codex.UpdateUI(new GameTime());
                }
                layoutToScreen = Matrix.CreateScale(CodexScale) * Main.UIScaleMatrix;
                return (bool)DrawLayer.Invoke(original, null);
            }
            catch (Exception error) { Fail(error); return true; }
            finally { RestoreInput(); }
        }, InterfaceScaleType.UI) { Active = original.Active };
    }

    static float CodexScale => (float?)codex.GetType().GetField("_codexScale", NonPublicInstance)?.GetValue(codex) ?? 1f;

    static object Panels(Rectangle bounds) => Activator.CreateInstance(codex.GetType().GetNestedType("CodexPanels", BindingFlags.NonPublic), bounds);

    static void SetInput()
    {
        previousInput = (Main.mouseX, Main.mouseY, Main.mouseLeft, Main.mouseRight, Main.mouseLeftRelease, Main.mouseRightRelease);
        var click = pendingClick;
        bool tab = click.StartsWith("tab:", StringComparison.Ordinal);
        var point = click == "openCodex" ? (hud is Point hudScreen ? Vector2.Transform(hudScreen.ToVector2(), Matrix.Invert(Main.UIScaleMatrix)).ToPoint()
            : new Point(40, Main.screenHeight - (Main.drawingPlayerChat ? 104 : 42)))
            : hover is Point screen ? Vector2.Transform(screen.ToVector2(), Matrix.Invert(Main.UIScaleMatrix)).ToPoint() : new Point(3, 3);
        if (tab)
        {
            var panels = Panels((Rectangle)codexBounds.GetValue(codex));
            var rect = (Rectangle)panels.GetType().GetMethod("Tab", NonPublicInstance).Invoke(panels,
                new object[] { Array.IndexOf(Tabs, click.Split(':')[1]), Tabs.Length });
            point = (rect.Center.ToVector2() * CodexScale).ToPoint();
        }
        Main.mouseX = point.X;
        Main.mouseY = point.Y;
        Main.mouseLeft = click == "openCodex" || tab;
        Main.mouseRight = click == "rightClick";
        Main.mouseLeftRelease = Main.mouseRightRelease = true;
        if (click != null) Record("codexInput", new { click, x = point.X, y = point.Y, screenX = Main.MouseScreen.X, screenY = Main.MouseScreen.Y });
    }

    static void RestoreInput()
    {
        if (previousInput is { } saved)
        {
            (Main.mouseX, Main.mouseY, Main.mouseLeft, Main.mouseRight, Main.mouseLeftRelease, Main.mouseRightRelease) = saved;
            previousInput = null;
        }
        if (pendingClick == "openCodex")
        {
            if (!(bool)codexOpen.GetValue(codex)) { Fail(new InvalidOperationException("HUD left-click did not open the Codex")); return; }
            // Park the cursor off the panel during behavioral checks.
            hover = new Point(3, 3);
            captureFrames = 12;
        }
        else if (pendingClick?.StartsWith("tab:", StringComparison.Ordinal) == true)
        {
            string[] args = pendingClick.Split(':');
            string filter = codex.GetType().GetField("_rarityFilter", NonPublicInstance).GetValue(codex).ToString();
            if (filter != args[1]) { Fail(new InvalidOperationException($"Tab click opened {filter}, not {args[1]}")); return; }
            captureName = filter + (args.Length == 3 ? "-phase2" : "");
            captureRequested = true;
            captureFrames = 12;
        }
        pendingClick = null;
    }

    static void PostDraw(GameTime _)
    {
        if (previousInput != null) RestoreInput();
        if (root == null || failed || captureFrames <= 0 || --captureFrames > 0) return;
        try
        {
            Require((bool)codexOpen.GetValue(codex), "Codex closed before the frame was captured");
            var bounds = (Rectangle)codexBounds.GetValue(codex);
            var device = Main.instance.GraphicsDevice;
            int w = device.PresentationParameters.BackBufferWidth, h = device.PresentationParameters.BackBufferHeight;
            Point Screen(float x, float y) => Vector2.Transform(new Vector2(x, y), layoutToScreen).ToPoint();
            var top = Screen(bounds.Left, bounds.Top);
            var bottom = Screen(bounds.Right, bounds.Bottom);
            Require(bottom.X - top.X > 100 && bottom.Y - top.Y > 100 && top.X >= 0 && top.Y >= 0 && bottom.X <= w && bottom.Y <= h,
                $"Invalid Codex bounds {bounds} in {w}x{h} backbuffer");
            var info = new { w, h, bounds = new[] { top.X, top.Y, bottom.X - top.X, bottom.Y - top.Y }, scale = layoutToScreen.M11, uiScale = Main.UIScale };
            if (!captureRequested) { Record("codexReady", info); return; }
            var pixels = new Color[w * h];
            device.GetBackBufferData(pixels);
            for (int i = 0; i < pixels.Length; i++) pixels[i].A = 255;
            using var texture = new Texture2D(device, w, h);
            texture.SetData(pixels);
            using (var png = File.Create(Path.Combine(Profile, captureName + ".png"))) texture.SaveAsPng(png, w, h);
            captureRequested = false;
            if (captureName == "codex") { Record("codexFrame", info); return; }

            var panels = Panels(bounds);
            var ledger = (Rectangle)panels.GetType().GetProperty("Ledger", NonPublicInstance).GetValue(panels);
            var details = (Rectangle)panels.GetType().GetProperty("Details", NonPublicInstance).GetValue(panels);
            int[] Pixel(int x, int y)
            {
                var p = Screen(x + 0.5f, y + 0.5f);
                Color c = pixels[p.Y * w + p.X];
                return new[] { (int)c.R, c.G, c.B };
            }
            Color[] Region(int left, int top, int right, int bottom)
            {
                var a = Screen(left, top);
                var b = Screen(right, bottom);
                Color[] region = new Color[(b.X - a.X) * (b.Y - a.Y)];
                for (int y = a.Y; y < b.Y; y++)
                    Array.Copy(pixels, y * w + a.X, region, (y - a.Y) * (b.X - a.X), b.X - a.X);
                return region;
            }
            bool secondPhase = captureName.EndsWith("-phase2", StringComparison.Ordinal);
            int? Compare(Color[] section, ref Color[] prior)
            {
                int? diff = secondPhase ? section.Zip(prior, (current, previous) => current != previous).Count(changed => changed) : null;
                prior = section;
                return diff;
            }
            var row = (Rectangle)panels.GetType().GetMethod("Row", NonPublicInstance).Invoke(panels, new object[] { 0 });
            Record("codexTab", new {
                captureName, info,
                changed = Compare(Region(details.X + 12, details.Y + 95, details.Right - 24, details.Bottom - 10), ref priorDetail),
                outsideChanged = Compare(Region(details.Right + 1, details.Y, details.Right + 12, details.Bottom), ref priorGutter),
                plateChanged = Compare(Region(row.X + 10, row.Y + 34, row.X + 46, row.Y + 46), ref priorPlate),
                frame = Pixel(bounds.X + bounds.Width / 3, bounds.Y + 1),
                surface = Pixel(bounds.X + 8, bounds.Y + 119), ledger = Pixel(ledger.X + 3, ledger.Y + 43),
                record = Pixel(details.X + 2, details.Y + 43), inspected = codex.GetType().GetField("_inspectedId", NonPublicInstance).GetValue(codex)
            });
        }
        catch (Exception error) { Fail(error); }
    }
}
