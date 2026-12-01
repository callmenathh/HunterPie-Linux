using HunterPie.Core.Client;
using HunterPie.Platforms.Linux.Memory;
using HunterPie.Platforms.Linux.Process;
using System.Diagnostics;

namespace HunterPie.Linux.Cli;

/// <summary>Environment checks: ptrace permissions, game version detection, memory reading.</summary>
internal static class Doctor
{
    public static int Run(string? exePath)
    {
        bool ok = true;

        string scope = TryRead("/proc/sys/kernel/yama/ptrace_scope") ?? "(no yama)";
        Console.WriteLine($"kernel.yama.ptrace_scope = {scope}");
        Console.WriteLine(scope switch
        {
            "0" => "  OK: HunterPie can read the game's memory from anywhere.",
            "1" => "  NOTE: HunterPie must be the game's ancestor (Steam launch option 'hunterpie-launch %command%'),\n" +
                   "        or run 'sudo sysctl kernel.yama.ptrace_scope=0', or give the binary CAP_SYS_PTRACE.",
            _ => "  WARNING: ptrace is restricted; reading game memory requires CAP_SYS_PTRACE (or root)."
        });

        exePath ??= FindWildsExe();
        if (exePath is { } && File.Exists(exePath))
        {
            string? version = PeVersionReader.GetFileVersion(exePath);
            string map = Path.Combine(ClientInfo.AddressPath, $"MonsterHunterWilds.{version}.map");
            Console.WriteLine($"Game: {exePath}");
            Console.WriteLine($"  FileVersion {version ?? "?"}, ImageBase 0x{PeVersionReader.GetImageBase(exePath) ?? 0:X}");
            Console.WriteLine(File.Exists(map)
                ? $"  OK: address map found ({Path.GetFileName(map)})"
                : $"  MISSING: no address map for {version}. Update the Address/ folder from upstream HunterPie.");
            ok &= File.Exists(map);
        }
        else
        {
            Console.WriteLine("Game: Monster Hunter Wilds executable not found (pass its path as argument).");
        }

        // Memory read test against a child process we own.
        using var child = Process.Start(new ProcessStartInfo("sleep", "10") { UseShellExecute = false })!;
        Thread.Sleep(100);
        (IntPtr baseAddress, string path)? module = ProcFs.FindModule(child.Id, "sleep");
        if (module is { } m)
        {
            byte[] header = new byte[4];
            bool read = new LinuxMemory(child.Id).ReadRaw(m.baseAddress, header, 4);
            bool isElf = read && header[0] == 0x7F && header[1] == 'E' && header[2] == 'L' && header[3] == 'F';
            Console.WriteLine(isElf
                ? "Memory read (process_vm_readv): OK"
                : "Memory read (process_vm_readv): FAILED");
            ok &= isElf;
        }
        child.Kill();

        return ok ? 0 : 1;
    }

    private static string? FindWildsExe()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] libraries =
        [
            Path.Combine(home, ".local/share/Steam/steamapps"),
            Path.Combine(home, ".steam/steam/steamapps"),
            Path.Combine(home, ".var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps")
        ];

        // Also read extra library folders from libraryfolders.vdf
        var all = new List<string>(libraries);
        foreach (string lib in libraries)
        {
            string vdf = Path.Combine(lib, "libraryfolders.vdf");
            if (!File.Exists(vdf))
                continue;

            foreach (string line in File.ReadLines(vdf))
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith("\"path\""))
                    all.Add(Path.Combine(trimmed.Split('"')[3], "steamapps"));
            }
        }

        return all
            .Select(lib => Path.Combine(lib, "common/MonsterHunterWilds/MonsterHunterWilds.exe"))
            .FirstOrDefault(File.Exists);
    }

    private static string? TryRead(string path)
    {
        try { return File.ReadAllText(path).Trim(); }
        catch (Exception) { return null; }
    }
}
