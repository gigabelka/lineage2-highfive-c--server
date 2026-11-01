#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminServerInfo.java (the server page: the operating system, the uptime,
// the counts of the characters, the memory and the threads). The reference file is GPL; only its behaviour and page fields are taken, not its code. See PLAN.md,
// Licensing.
// See NOTICE in the repository root.
using System.Diagnostics;
using System.Globalization;
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//serverinfo</c> shows the operating system, the time in game and on the host, the uptime, the characters online, the managed memory and the threads. The
/// page is the reference's <c>serverinfo.htm</c>, whose fields are the same names.
/// </summary>
/// <remarks>
/// The reference reads the JVM's memory and thread MX beans and its garbage collectors. The port reads the managed heap, the process's threads and the .NET
/// garbage collector, so the free memory is the memory the host still has rather than the heap's committed maximum.
/// </remarks>
public sealed class AdminServerInfo(WorldRegistry world, AdminData data, AdminHtml html) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_serverinfo"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var clock = world.Clock;
        var process = Process.GetCurrentProcess();
        var up = DateTime.Now - process.StartTime;
        var online = world.Players.ToList();
        var gms = online.Count(character => data.GetAccessLevel(character.AccessLevel).IsGm);
        var memory = GC.GetGCMemoryInfo();
        var used = GC.GetTotalMemory(forceFullCollection: false) / (1024 * 1024);
        var available = memory.TotalAvailableMemoryBytes / (1024 * 1024);
        var collection = GC.GetGCMemoryInfo().Index;

        html.Show(
            player,
            "serverinfo.htm",
            new Dictionary<string, string>
            {
                ["%os_name%"] = Environment.OSVersion.Platform.ToString(),
                ["%os_ver%"] = Environment.OSVersion.VersionString,
                ["%slots%"] = online.Count.ToString(CultureInfo.InvariantCulture),
                ["%gameTime%"] = $"{clock.GameHour:00}:{clock.GameMinute:00}",
                ["%dayNight%"] = clock.IsNight ? "Night" : "Day",
                ["%geodata%"] = "Disabled",
                ["%serverTime%"] = DateTime.Now.ToString("hh:mm tt", CultureInfo.InvariantCulture),
                ["%serverUpTime%"] = $"{(int)up.TotalDays} Days, {up.Hours} Hours, {up.Minutes} Minutes",
                ["%onlineAll%"] = online.Count.ToString(CultureInfo.InvariantCulture),
                ["%offlineTrade%"] = "0",
                ["%onlineGM%"] = gms.ToString(CultureInfo.InvariantCulture),
                ["%onlineReal%"] = "not tracked",
                ["%usedMem%"] = $"{used} Mb",
                ["%freeMem%"] = $"{available} Mb",
                ["%totalMem%"] = $"{used + available} Mb",
                ["%live%"] = process.Threads.Count.ToString(CultureInfo.InvariantCulture),
                ["%nondaemon%"] = process.Threads.Count.ToString(CultureInfo.InvariantCulture),
                ["%daemon%"] = "0",
                ["%peak%"] = process.Threads.Count.ToString(CultureInfo.InvariantCulture),
                ["%totalstarted%"] = process.Threads.Count.ToString(CultureInfo.InvariantCulture),
                ["%gcol%"] = ".NET",
                ["%colcount%"] = collection.ToString(CultureInfo.InvariantCulture),
                ["%coltime%"] = $"{GC.GetTotalPauseDuration().TotalMilliseconds:0} ms",
            });
        return true;
    }
}
