using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace WandPeerProbe;

// No drawing overrides: walk, jump and swing through the live player update. Observe
// the resulting DrawData after tML's natural armor layers, then save the backbuffer.
public sealed class ArmorMotion : ModPlayer
{
    private static readonly string[][] Sets = {
        new[] { "IndexwrightVisor", "IndexwrightCoat", "IndexwrightBoots" },
        new[] { "RelayweaverMask", "RelayweaverMantle", "RelayweaverTreads" }
    };
    private static readonly string[] Names = { "indexwright", "relayweaver" };
    private static readonly string[] Stages = { "stand", "walk", "jump", "land", "use" };
    // Append rather than renumbering the existing shared armor scenario.
    private const int FallStage = 5;
    private const int MovingUseStage = 6;
    // Let the standing swing finish before asking for a new swing under motion.
    private const int MovingUseDelay = 34;
    private static string PhaseName => stage switch { FallStage => "fall", MovingUseStage => "moving-use", _ => Stages[stage] };
    private static readonly int[] WalkRows = { 7, 11, 15 };
    // Terraria advances past row 6 before drawing its sustained on-ground loop.
    private static readonly int[] FullStride = Enumerable.Range(7, 13).ToArray();
    private static readonly HashSet<int> StrideSeen = new();
    private static readonly HashSet<int> WalkSeen = new();
    private static readonly Dictionary<(Texture2D, Rectangle), Cell> Cells = new();
    private static readonly Dictionary<Texture2D, Color[]> Textures = new();
    private static readonly List<(string piece, DrawData data)> Layers = new();
    private static int trial, stage, stageTicks, floorX, floorY;
    private static Vector2 center;
    private static ulong drawnTick;
    private static bool started, finished;
    private static int Facing => trial % 2 == 0 ? 1 : -1;
    private static int Set => trial / 4;
    private static bool Male => trial % 4 < 2;
    internal static bool Crimson => Probe.Scenario == "crimson-reliquary";
    internal static bool Selected => Crimson || Probe.Scenario == "armor-motion";
    private static bool Active => Selected && started && !finished;
    private static readonly string[] Reliquary = { "CrimsonReliquaryHood", "CrimsonReliquaryMantle", "CrimsonReliquaryTreads" };
    private static readonly Texture2D[] Padded = new Texture2D[3];
    private static Texture2D Cape;
    private static int EquipIndex => Crimson ? 10 : 0;

    // Terraria pauses single-player simulation when the private window is
    // inactive. Let this isolated probe run without taking OS keyboard focus.
    private static readonly System.Reflection.PropertyInfo WindowActive = typeof(Game).GetProperty(nameof(Game.IsActive));
    internal static void KeepPrivateClientUpdating()
    {
        if (!finished && !Main.instance.IsActive)
            WindowActive.SetValue(Main.instance, true);
    }

    internal static void Update()
    {
        if (finished || !File.Exists(Path.Combine(Probe.Root, "fire"))) return;
        var p = Main.LocalPlayer;
        if (!started)
        {
            // A centered, flat isolated runway well above terrain. Only the private world is touched.
            floorX = Main.spawnTileX;
            floorY = Math.Max(85, Main.spawnTileY - 68);
            for (int x = floorX - 65; x <= floorX + 65; x++)
                for (int y = floorY - 16; y <= floorY + 2; y++)
                {
                    Tile tile = Main.tile[x, y];
                    tile.ClearEverything();
                    if (y < floorY) continue;
                    tile.HasTile = true;
                    tile.TileType = TileID.Stone;
                    WorldGen.SquareTileFrame(x, y);
                }
            Main.dayTime = true;
            Main.time = 27000;
            Main.GameZoomTarget = 2f;
            Main.playerInventory = false;
            p.selectedItem = 0;
            p.inventory[0] = new Item(ItemID.CopperBroadsword);
            if (Crimson && !CheckVanity()) { finished = true; return; }
            started = true;
            ResetTrial(p);
        }
        stageTicks++;
        if (stageTicks > 280 || p.dead)
        {
            Probe.Record("armorError", new { trial, stage = PhaseName, stageTicks, p.dead, p.direction,
                vx = p.velocity.X, vy = p.velocity.Y, row = p.legFrame.Y / 56, animation = p.itemAnimation,
                layers = Layers.Count, x = p.Center.X, y = p.Center.Y });
            finished = true;
        }
    }

    private static void ResetTrial(Player p)
    {
        stage = stageTicks = 0;
        WalkSeen.Clear();
        StrideSeen.Clear();
        p.Male = Male;
        p.ChangeDir(Facing);
        p.position = new Vector2(floorX * 16f + 8 - p.width / 2f, floorY * 16f - p.height);
        p.velocity = Vector2.Zero;
        p.fallStart = (int)(p.position.Y / 16f);
        p.itemAnimation = p.itemTime = 0;
        for (int i = 0; i < 3; i++)
            p.armor[EquipIndex + i] = new Item(ModContent.Find<ModItem>("helluvia01/" + (Crimson ? Reliquary : Sets[Set])[i]).Type);
    }

    private static bool CheckVanity()
    {
        string[] slots = { "Head", "Body", "Legs" };
        int[] silk = { 4, 6, 5 };
        for (int i = 0; i < 3; i++)
        {
            var modItem = ModContent.Find<ModItem>("helluvia01/" + Reliquary[i]);
            var item = new Item(modItem.Type);
            var recipes = Main.recipe.Take(Recipe.numRecipes).Where(r => r.createItem.type == item.type).ToArray();
            Recipe recipe = recipes.Length == 1 ? recipes[0] : null;
            var ingredients = recipe?.requiredItem.Select(a => new { a.type, a.stack }).ToArray();
            bool valid = item.vanity && item.defense == 0 && item.Name.StartsWith("Crimson Reliquary ") &&
                recipe != null && recipe.createItem.stack == 1 &&
                recipe.requiredTile.SequenceEqual(new[] { (int)TileID.Loom }) && ingredients.Length == 3 &&
                ingredients.Any(a => a.type == ItemID.Ruby && a.stack == 1) &&
                ingredients.Any(a => a.type == ItemID.Silk && a.stack == silk[i]) &&
                ingredients.Any(a => RecipeGroup.recipeGroups[RecipeGroupID.IronBar].ValidItems.Contains(a.type) && a.stack == 2) &&
                recipe.acceptedGroups.SequenceEqual(new[] { RecipeGroupID.IronBar });
            Probe.Record(valid ? "armorVanity" : "armorError", new { name = item.Name, item.vanity, item.defense, recipes = recipes.Length,
                ingredients, tiles = recipe?.requiredTile, groups = recipe?.acceptedGroups });
            if (!valid) return false;
            Padded[i] = ModContent.Request<Texture2D>($"{modItem.Texture}_{slots[i]}_Wide", ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
        }
        Cape = ModContent.Request<Texture2D>("helluvia01/Content/Items/Armor/CrimsonReliquary/CrimsonReliquaryCape", ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
        return true;
    }

    public override void SetControls()
    {
        if (!Active || Player != Main.LocalPlayer) return;
        bool moving = stage is 1 or MovingUseStage;
        Player.controlLeft = moving && Facing < 0;
        Player.controlRight = moving && Facing > 0;
        Player.controlJump = stage == 2;
        Player.controlUseItem = stage == 4 && stageTicks % 40 == 1 || stage == MovingUseStage && stageTicks % 40 == MovingUseDelay;
        Player.controlUp = Player.controlDown = Player.controlHook = Player.controlUseTile = Player.controlInv = false;
        Player.altFunctionUse = 0;
    }

    public override void TransformDrawData(ref PlayerDrawSet info)
    {
        if (!Active || Player != Main.LocalPlayer || info.shadow != 0 || info.headOnlyRender) return;
        var p = info.drawPlayer;
        if (p.head != p.armor[EquipIndex].headSlot || p.body != p.armor[EquipIndex + 1].bodySlot || p.legs != p.armor[EquipIndex + 2].legSlot) return;
        Texture2D head = TextureAssets.ArmorHead[p.head].Value;
        Texture2D body = TextureAssets.ArmorBodyComposite[p.body].Value;
        Texture2D legs = TextureAssets.ArmorLeg[p.legs].Value;
        Layers.Clear();
        foreach (var layer in info.DrawDataCache)
        {
            string piece = ReferenceEquals(layer.texture, head) ? "head" :
                ReferenceEquals(layer.texture, body) ? "body" : ReferenceEquals(layer.texture, legs) ? "legs" : null;
            Rectangle? composite = layer.sourceRect;
            if (Crimson)
            {
                if (ReferenceEquals(layer.texture, Padded[0])) piece = "head";
                if (ReferenceEquals(layer.texture, Padded[1]) && layer.sourceRect is Rectangle wide)
                {
                    piece = "body";
                    composite = new Rectangle(wide.X / 192 * 40, wide.Y / 228 * 56, 40, 56);
                }
                if (ReferenceEquals(layer.texture, Padded[2])) piece = "legs";
                if (ReferenceEquals(layer.texture, Cape)) piece = "cape";
                if (layer.color.A == 0) continue; // Wardrobe hides a redundant aligned shoulder.
            }
            if (piece == "body")
            {
                var r = composite;
                piece = Crimson && r == new Rectangle(0, 224, 40, 56) ? "front-arm" :
                    Crimson && r == new Rectangle(40, 224, 40, 56) ? "back-arm" :
                    r == info.compTorsoFrame ? "torso" : r == info.compBackShoulderFrame ? "back-shoulder" :
                    r == info.compFrontShoulderFrame ? "front-shoulder" : r == info.compBackArmFrame ? "back-arm" :
                    r == info.compFrontArmFrame ? "front-arm" : "body-other";
            }
            if (piece != null) Layers.Add((piece, layer));
        }
        center = Vector2.Transform(info.Position + p.Size * .5f - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        drawnTick = Main.GameUpdateCount;
    }

    internal static void Draw()
    {
        if (!Active || drawnTick != Main.GameUpdateCount || stageTicks < 2) return;
        var p = Main.LocalPlayer;
        int row = p.legFrame.Y / 56;
        bool still = Math.Abs(p.velocity.X) < .01f && Math.Abs(p.velocity.Y) < .01f;
        if (p.direction != Facing || p.Male != Male) return;
        string set = Crimson ? "crimson-reliquary" : Names[Set], avatar = Male ? "male" : "female", facing = Facing == 1 ? "right" : "left";
        bool recordStride = Crimson && stage == 1;
        if (recordStride && p.velocity.X * Facing > 2f && p.velocity.Y == 0 && FullStride.Contains(row) && StrideSeen.Add(row))
        {
            string strideFile = $"armor-stride-{avatar}-{facing}-{row}.png";
            var (width, height) = Probe.SaveFrame(strideFile);
            Probe.Record("armorStride", new { row, avatar, facing, samples = ReadSamples(set),
                file = strideFile, width, height, center = new[] { center.X, center.Y } });
        }
        bool take = stage switch {
            0 or 3 => still && row == 0 && stageTicks >= 18,
            1 => p.velocity.X * Facing > 1f && p.velocity.Y == 0 && WalkRows.Contains(row) && !WalkSeen.Contains(row),
            2 => p.velocity.Y < -1f && row == 5,
            4 => still && p.itemAnimation > 0 && p.bodyFrame.Y != 0,
            MovingUseStage => p.velocity.X * Facing > 1f && p.velocity.Y == 0f && FullStride.Contains(row) &&
                p.itemAnimation > 0 && p.bodyFrame.Y != 0 && stageTicks >= MovingUseDelay,
            FallStage => p.velocity.Y * p.gravDir > 2f && row == 5,
            _ => false
        };
        if (!take)
        {
            if (!recordStride || WalkSeen.Count < WalkRows.Length || StrideSeen.Count < FullStride.Length) return;
            stageTicks = 0;
            stage++;
            return;
        }
        string phase = stage == 1 ? $"walk-{row}" : PhaseName;
        string file = $"armor-{set}-{avatar}-{facing}-{phase}.png";
        var (w, h) = Probe.SaveFrame(file);
        Probe.Record("armorFrame", new { set, avatar, facing, phase, file, w, h, center = new[] { center.X, center.Y },
            direction = p.direction, vx = p.velocity.X, vy = p.velocity.Y, gravDir = p.gravDir, animation = p.itemAnimation,
            bodyRow = p.bodyFrame.Y / 56, legRow = row, samples = ReadSamples(set) });
        if (stage == 1 && WalkSeen.Add(row) && (WalkSeen.Count < WalkRows.Length || recordStride && StrideSeen.Count < FullStride.Length)) return;
        stageTicks = 0;
        if (Crimson && stage == 2) { stage = FallStage; return; }
        if (stage == FallStage) { stage = 3; return; }
        if (Crimson && stage == 4) { stage = MovingUseStage; return; }
        if (++stage < Stages.Length) return;
        if (++trial < (Crimson ? 1 : Sets.Length) * 4) ResetTrial(p);
        else { finished = true; Probe.Record("armorDone", new { trials = trial }); }
    }

    private static object[] ReadSamples(string set) => Layers.Select(pair => {
        var (piece, d) = pair;
        var r = d.sourceRect ?? d.texture.Bounds;
        return new { piece, src = Rect(r), cell = ReadCell(d.texture, r, set, piece), flip = (int)d.effect,
            light = new[] { (int)d.color.R, d.color.G, d.color.B, d.color.A }, rotation = d.rotation,
            xy = new[] { d.position.X, d.position.Y }, origin = new[] { d.origin.X, d.origin.Y },
            scale = new[] { d.scale.X, d.scale.Y } };
    }).ToArray();

    private static int[] Rect(Rectangle r) => new[] { r.X, r.Y, r.Width, r.Height };
    private sealed record Cell(int[] Size, bool Valid, int Ink, int[] Bounds, string ColorHash, string MaskHash, string TrimmedArtHash);

    private static Cell ReadCell(Texture2D tex, Rectangle r, string set, string piece)
    {
        if (Cells.TryGetValue((tex, r), out var cell)) return cell;
        int[] size = { tex.Width, tex.Height };
        if (!tex.Bounds.Contains(r) || r.Width <= 0 || r.Height <= 0)
            return Cells[(tex, r)] = new Cell(size, false, 0, null, null, null, null);
        if (!Textures.TryGetValue(tex, out var pixels))
        {
            pixels = new Color[tex.Width * tex.Height];
            tex.GetData(pixels);
            Textures.Add(tex, pixels);
            string armorSlot = piece is "head" or "legs" or "cape" ? piece : "body";
            using var stream = File.Create(Path.Combine(Probe.Root, Probe.Role, $"atlas-{set}-{armorSlot}.png"));
            tex.SaveAsPng(stream, tex.Width, tex.Height);
        }
        byte[] rgba = new byte[r.Width * r.Height * 4];
        byte[] mask = new byte[r.Width * r.Height];
        int ink = 0, left = r.Width, top = r.Height, right = 0, bottom = 0;
        for (int y = 0, i = 0; y < r.Height; y++)
            for (int x = 0; x < r.Width; x++, i++)
            {
                Color c = pixels[(r.Y + y) * tex.Width + r.X + x];
                if (c.A == 0) continue;
                rgba[i * 4] = c.R; rgba[i * 4 + 1] = c.G; rgba[i * 4 + 2] = c.B; rgba[i * 4 + 3] = c.A;
                mask[i] = 255;
                ink++;
                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x + 1);
                bottom = Math.Max(bottom, y + 1);
            }
        int width = right - left, height = bottom - top;
        int[] bounds = ink == 0 ? null : new[] { left, top, width, height };
        string trimmedHash = null;
        if (ink > 0)
        {
            // Strip transparent margins so a translated copy is recognized as the same art.
            var trimmed = new byte[2 + width * height * 4];
            trimmed[0] = (byte)width;
            trimmed[1] = (byte)height;
            for (int y = 0; y < height; y++)
                Buffer.BlockCopy(rgba, ((top + y) * r.Width + left) * 4, trimmed, 2 + y * width * 4, width * 4);
            trimmedHash = Convert.ToHexString(SHA256.HashData(trimmed));
        }
        return Cells[(tex, r)] = new Cell(size, true, ink, bounds,
            Convert.ToHexString(SHA256.HashData(rgba)), Convert.ToHexString(SHA256.HashData(mask)), trimmedHash);
    }
}
