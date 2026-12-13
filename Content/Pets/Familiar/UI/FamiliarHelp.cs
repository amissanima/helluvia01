using System;
using System.Linq;

namespace helluvia01.Content.Pets.Familiar;

// A single command catalogue shared by the chat usage and the journal.
internal static class FamiliarHelp
{
    internal readonly record struct CommandEntry(string Key,string Syntax);
    internal static readonly CommandEntry[] Commands = {
        new("journal","/pet journal"),
        new("light","/pet light"),
        new("lightmode","/pet lightmode [cursor/player/point/dark]"),
        new("stay","/pet stay"),
        new("follow","/pet follow"),
        new("keys","/pet keys [reset]"),
        new("dps","/pet dps"),
        new("peak","/pet peak"),
        new("stats","/pet stats"),
        new("reset","/pet reset"),
        new("test","/pet test [seconds]"),
        new("cancel","/pet cancel"),
        new("compare","/pet compare"),
        new("testdetails","/pet testdetails [last/previous]"),
        new("weapon","/pet weapon"),
        new("sources","/pet sources"),
        new("build","/pet build"),
        new("boss","/pet boss"),
        new("history","/pet history"),
        new("skin","/pet skin [id]"),
        new("name","/pet name [text/reset]"),
        new("commands","/pet commands"),
        new("help","/pet help"),
        new("work","/pet work [torch/plant/garden/fetch/deliver/cancel]"),
    };
    internal static readonly string[] Topics = { "Start", "Keys", "Bag", "Chests", "Loot", "Explore", "Ore", "Combat", "Care", "Skin", "Work", "Limits" };
    internal static string Usage => string.Join(" | ",Commands.Select(c=>c.Syntax));
}
