using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Items;
using helluvia01.Content.Mechanics.TinkerWands.Projectiles;
using helluvia01.Content.Mechanics.TinkerWands.UI;

namespace WandPeerProbe;

// Observe the real inventory layer and its backbuffer; do not call the renderer or advance its clock.
internal static class Preview
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly (string name, float at)[] PlaybackFrames = {
        ("charge", .28f), ("wave", .68f), ("impact", 1.28f), ("payload", 1.51f)
    };
    private static readonly string[] Deck = { "SparkBoltTrigger", "BouncingBurst", "TriplicateBolt", "LuminousDrill", "BlackHole" };
    private static NoitaWandBase wand;
    private static float firstMana;
    private static int phase, frame, wraps;
    private static float previous;
    internal static int Spawned;

    internal static void Update()
    {
        if (wand == null && File.Exists(Path.Combine(Probe.Root,"fire")))
        {
            if (Environment.GetEnvironmentVariable("WAND_PREVIEW_SCALE") is { } scale)
                Main.UIScale = float.Parse(scale, CultureInfo.InvariantCulture);
            wand = Probe.Equip("WandOfMultitudes", Deck);
            if (!wand.Engine.TryConsumeMana(400f)) throw new InvalidOperationException("could not arrange regenerating mana");
            firstMana = wand.Engine.CurrentMana;
            WandTinkerUISystem.ToggleForWand(wand);
            return;
        }
        if (phase == 1)
        {
            foreach (Item card in wand.SpellSlots) card.TurnToAir();
            wand.RebuildEngine();
            phase = 2;
        }
        else if (phase == 3)
        {
            wand.SpellSlots[0] = new Item(ModContent.Find<ModItem>("helluvia01/NoitaSpell_BlackHole").Type);
            wand.RebuildEngine();
            wand.Engine.ReconfigurePreservingResources(wand.Engine.Stats with { ManaChargePerSecond = 0 }, new[]{SpellId.BlackHole});
            if (!wand.Engine.TryConsumeMana(wand.Engine.CurrentMana)) throw new InvalidOperationException("could not arrange dry wand");
            phase = 4;
        }
    }

    internal static void Draw()
    {
        if (wand == null || phase >= 5 || !Main.playerInventory)
            return;
        var state = (WandTinkerState)typeof(WandTinkerUISystem).GetField("_state", BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        if (state.ActiveWand != wand)
            throw new InvalidOperationException("wrong wand in the editor");
        object playback = typeof(WandTinkerState).GetField("_preview", Private).GetValue(state);
        object timeline = Read(playback,"Timeline");
        float time = (float)Read(playback,"Time");
        string status = Read(playback,"Status").ToString();
        if (phase == 0)
        {
            if (time + .1f < previous) wraps++;
            previous = time;
            if (frame < PlaybackFrames.Length && time >= PlaybackFrames[frame].at)
            {
                Capture(PlaybackFrames[frame].name);
                frame++;
            }
            else if (frame == PlaybackFrames.Length && wraps == 1 && time >= PlaybackFrames[0].at)
            {
                Capture("repeat");
                phase = 1;
            }
        }
        else if (phase == 2 && status == "Empty") { Capture("empty"); phase = 3; }
        else if (phase == 4 && status == "Mana")
        {
            Capture("mana"); phase = 5;
            Probe.Record("previewDone", new { firstMana, wraps, Spawned });
        }

        void Capture(string stage)
        {
            if (wand.LastCast != null || wand.Engine.CooldownTicks != 0 || Spawned != 0)
                throw new InvalidOperationException("the preview performed a live cast");
            var card = (Rectangle)typeof(WandTinkerState).GetProperty("PreviewBounds", Private).GetValue(state);
            var (w,h) = Probe.SaveFrame("preview-"+stage+".png");
            string[] cues = ((IEnumerable)Read(timeline,"Cues")).Cast<object>().Select(c => $"{Read(c,"Depth")}:{Read(c,"Spell")}").ToArray();
            var ui = Main.UIScale;
            Probe.Record("previewFrame", new { stage, time, status, cues, w, h, ui, mana=wand.Engine.CurrentMana,
                card=new[]{ card.X, card.Y, card.Width, card.Height }, focused=Main.instance.IsActive });
        }
    }

    private static object Read(object obj, string property) => obj.GetType().GetProperty(property).GetValue(obj);
}

public sealed class PreviewIsolationGate : GlobalItem
{
    public override bool CanUseItem(Item item, Player player) => Probe.Scenario != "preview" || item.ModItem is not NoitaWandBase;
}

public sealed class PreviewSpawnProbe : GlobalProjectile
{
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (Probe.Scenario == "preview" && Probe.Ready && projectile.ModProjectile is NoitaSpellProjectileBase)
            Preview.Spawned++;
    }
}
