using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using helluvia01.Content.Mechanics.Perks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

if (args.Length != 4)
    throw new ArgumentException("Expected loader dir, compiled mod DLL, package and scratch profile.");

string loaderDir = Path.GetFullPath(args[0]);
string modDll = Path.GetFullPath(args[1]);
var assemblies = Directory.EnumerateFiles(Path.Combine(loaderDir, "Libraries"), "*.dll", SearchOption.AllDirectories)
    .Append(Path.Combine(loaderDir, "tModLoader.dll")).Append(modDll)
    .GroupBy(path => Path.GetFileNameWithoutExtension(path), StringComparer.OrdinalIgnoreCase)
    .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
AssemblyLoadContext.Default.Resolving += (context, name) => assemblies.TryGetValue(name.Name!, out string? path)
    ? context.LoadFromAssemblyPath(path) : null;

Run(modDll, Path.GetFullPath(args[2]), Path.GetFullPath(args[3]));

[MethodImpl(MethodImplOptions.NoInlining)]
static void Run(string modDll, string package, string savePath)
{
    Directory.CreateDirectory(savePath);
    typeof(Terraria.Program).GetField("SavePath", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!
        .SetValue(null, savePath);
    Main.dedServ = true;
    CheckGlassCannon();
    CheckPhantomPacket();
    CheckLitaniesPacket();
    CheckPackage(modDll, package);
}

static void CheckGlassCannon()
{
    GlassCannonPerk perk = new();
    Player player = new() { statLifeMax2 = 400 };
    perk.PostUpdateEquips(player, 1);
    Expect(player.statLifeMax2 == 260, "Glass Cannon baseline maximum life");
    float speedBoon = player.GetAttackSpeed(DamageClass.Generic);
    float critBoon = player.GetCritChance(DamageClass.Generic);

    using var reduction = PerkStatPipeline.Register("LegacyHookChecks", nameof(GlassCannonPerk), "MaxLife", (_, loss) => loss * 0.4f);
    Player reduced = new() { statLifeMax2 = 400 };
    perk.PostUpdateEquips(reduced, 1);
    Expect(reduced.statLifeMax2 == 344, "Glass Cannon's maximum-life hook sees a 60% smaller downside delta");
    Expect(reduced.GetAttackSpeed(DamageClass.Generic) == speedBoon && reduced.GetCritChance(DamageClass.Generic) == critBoon,
        "Glass Cannon's crit and attack speed are not adjusted when the downside is reduced");
    Console.WriteLine("PASS Glass Cannon hook: 400 -> 260 baseline, 400 -> 344 with downside transform; benefits unchanged");
}

static void CheckPhantomPacket()
{
    var source = new FalseProphetsGospelGlobalProjectile { IsPhantom = true, OwnerBossIndex = 173 };
    var receiver = new FalseProphetsGospelGlobalProjectile();
    RoundTrip(source, receiver, new Projectile());
    Expect(receiver.IsPhantom && receiver.OwnerBossIndex == 173, "Phantom metadata reconstructs on a fresh receiver");
    RoundTrip(new FalseProphetsGospelGlobalProjectile(), receiver, new Projectile());
    Expect(!receiver.IsPhantom && receiver.OwnerBossIndex == -1, "Non-phantom packet clears prior metadata");
    Console.WriteLine("PASS False Prophet phantom flag and boss index round-trip");
}

static void CheckLitaniesPacket()
{
    var source = new TransmutedMatterGlobalProjectile();
    var receiver = new TransmutedMatterGlobalProjectile();
    var amplitude = typeof(TransmutedMatterGlobalProjectile).GetField("_hostileWaveAmplitude", BindingFlags.Instance | BindingFlags.NonPublic)!;
    var phase = typeof(TransmutedMatterGlobalProjectile).GetField("_wavePhase", BindingFlags.Instance | BindingFlags.NonPublic)!;
    amplitude.SetValue(source, 1.44f);
    phase.SetValue(source, 1.07f);
    Projectile authority = new() { hostile = true, velocity = new Vector2(6f, 0f) };
    Projectile replay = new() { hostile = true, velocity = authority.velocity };
    RoundTrip(source, receiver, replay);
    for (int i = 0; i < 45; i++)
    {
        source.AI(authority);
        receiver.AI(replay);
        Expect(replay.position == authority.position, $"Litany receiver geometry matches authority on tick {i}");
    }
    Expect(replay.position != Vector2.Zero, "The two projectile hooks actually curved");
    Console.WriteLine("PASS Litany phase and amplitude round-trip produce identical hook geometry for 45 ticks");
}

static void RoundTrip(GlobalProjectile sender, GlobalProjectile receiver, Projectile projectile)
{
    using MemoryStream payload = new();
    using BinaryWriter payloadWriter = new(payload);
    BitWriter bits = new();
    sender.SendExtraAI(projectile, bits, payloadWriter);
    using MemoryStream packet = new();
    using BinaryWriter packetWriter = new(packet);
    bits.Flush(packetWriter);
    payload.Position = 0;
    payload.CopyTo(packet);
    packet.Position = 0;
    using BinaryReader packetReader = new(packet);
    BitReader reader = new(packetReader);
    receiver.ReceiveExtraAI(projectile, reader, packetReader);
    Expect(reader.BitsRead == reader.MaxBits && packet.Position == packet.Length, "Reader must consume exactly one projectile record");
}

static void CheckPackage(string dll, string package)
{
    Type type = typeof(ModSystem).Assembly.GetType("Terraria.ModLoader.Core.TmodFile", throwOnError: true)!;
    var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    object file = type.GetConstructors(flags).Single(ctor => ctor.GetParameters().Length == 3).Invoke(new object?[] { package, null, null });
    using var handle = (IDisposable)type.GetMethod("Open", flags)!.Invoke(file, null)!;
    byte[] packagedDll = (byte[])type.GetMethod("GetBytes", flags, new[] { typeof(string) })!.Invoke(file, new object[] { "helluvia01.dll" })!;
    Expect(packagedDll.AsSpan().SequenceEqual(File.ReadAllBytes(dll)), "Package DLL differs from tested DLL");
    var hasFile = type.GetMethod("HasFile", flags, new[] { typeof(string) })!;
    foreach (string shader in new[] { "Content/Effects/ErosionDissolve.fxb", "Content/Effects/RadialRays.fxb" })
        Expect((bool)hasFile.Invoke(file, new object[] { shader })!, $"Package lacks {shader}");
    Console.WriteLine("PASS tested DLL matches isolated package; both shader assets are present");
}

static void Expect(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
