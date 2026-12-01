using System.Globalization;

namespace HunterPie.Platforms.Linux.Process;

/// <summary>Helpers to inspect Wine/Proton processes through /proc.</summary>
internal static class ProcFs
{
    public static IEnumerable<int> EnumeratePids()
    {
        foreach (string dir in Directory.EnumerateDirectories("/proc"))
            if (int.TryParse(Path.GetFileName(dir), out int pid))
                yield return pid;
    }

    public static string[]? ReadCmdline(int pid)
    {
        try
        {
            string raw = File.ReadAllText($"/proc/{pid}/cmdline");
            return raw.Length == 0 ? null : raw.TrimEnd('\0').Split('\0');
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static string? ReadComm(int pid)
    {
        try
        {
            return File.ReadAllText($"/proc/{pid}/comm").TrimEnd('\n');
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Process start time in clock ticks since boot (field 22 of /proc/[pid]/stat).</summary>
    public static ulong? ReadStartTime(int pid)
    {
        try
        {
            string stat = File.ReadAllText($"/proc/{pid}/stat");
            // comm can contain spaces/parens, so split after the last ')'
            string[] fields = stat[(stat.LastIndexOf(')') + 2)..].Split(' ');
            return ulong.Parse(fields[19], CultureInfo.InvariantCulture);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static TimeSpan? GetUptime(int pid)
    {
        if (ReadStartTime(pid) is not { } startTicks)
            return null;

        try
        {
            double systemUptime = double.Parse(
                File.ReadAllText("/proc/uptime").Split(' ')[0],
                CultureInfo.InvariantCulture);

            // USER_HZ is 100 on every mainstream Linux build
            return TimeSpan.FromSeconds(systemUptime - (startTicks / 100.0));
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static bool IsAlive(int pid, ulong startTime) =>
        ReadStartTime(pid) == startTime;

    /// <summary>
    /// Finds where Wine mapped <paramref name="moduleFileName"/> (e.g. "MonsterHunterWilds.exe").
    /// Returns the lowest mapped address and the host path of the file.
    /// </summary>
    public static (IntPtr BaseAddress, string Path)? FindModule(int pid, string moduleFileName)
    {
        IEnumerable<string> lines;
        try
        {
            lines = File.ReadLines($"/proc/{pid}/maps");
        }
        catch (Exception)
        {
            return null;
        }

        ulong? lowest = null;
        string? path = null;

        foreach (string line in lines)
        {
            // address perms offset dev inode pathname
            string[] parts = line.Split(' ', 6, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 6)
                continue;

            string mappedPath = parts[5].Trim();
            if (!Path.GetFileName(mappedPath).Equals(moduleFileName, StringComparison.OrdinalIgnoreCase))
                continue;

            ulong start = ulong.Parse(parts[0][..parts[0].IndexOf('-')], NumberStyles.HexNumber);
            if (lowest is null || start < lowest)
            {
                lowest = start;
                path = mappedPath;
            }
        }

        return lowest is { } l && path is { } p ? ((IntPtr)(long)l, p) : null;
    }

    /// <summary>Returns the Windows-style argv[0] basename without extension, e.g. "MonsterHunterWilds".</summary>
    public static string? GetWindowsImageName(string[] cmdline)
    {
        string argv0 = cmdline[0];
        int separator = Math.Max(argv0.LastIndexOf('\\'), argv0.LastIndexOf('/'));
        string file = argv0[(separator + 1)..];

        return file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? file[..^4]
            : null;
    }
}
