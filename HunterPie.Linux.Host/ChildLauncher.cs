using System.Diagnostics;

namespace HunterPie.Linux.Host;

/// <summary>
/// Implements "&lt;app&gt; run -- &lt;command...&gt;": starts the command (Steam's %command%) as a child.
/// Being the game's ancestor grants ptrace access under the default kernel.yama.ptrace_scope=1.
/// </summary>
public static class ChildLauncher
{
    /// <returns>The started child, or null if <paramref name="args"/> isn't a "run" invocation.</returns>
    /// <exception cref="ArgumentException">"run" without a command.</exception>
    public static Process? StartFromArgs(string[] args)
    {
        if (args.FirstOrDefault() != "run")
            return null;

        int separator = Array.IndexOf(args, "--");
        if (separator < 0 || separator == args.Length - 1)
            throw new ArgumentException("usage: run -- <command...>");

        var psi = new ProcessStartInfo(args[separator + 1]) { UseShellExecute = false };
        foreach (string arg in args[(separator + 2)..])
            psi.ArgumentList.Add(arg);

        // hunterpie-launch strips Steam's LD_PRELOAD (overlay renderer) from HunterPie; give it back to the game.
        if (Environment.GetEnvironmentVariable("HUNTERPIE_CHILD_LD_PRELOAD") is { Length: > 0 } preload)
            psi.Environment["LD_PRELOAD"] = preload;
        psi.Environment.Remove("HUNTERPIE_CHILD_LD_PRELOAD");

        return Process.Start(psi);
    }

    /// <summary>Arguments after "run -- cmd..." are not ours; returns only the options before "--".</summary>
    public static string[] OwnArgs(string[] args)
    {
        int separator = Array.IndexOf(args, "--");
        return separator < 0 ? args : args[..separator];
    }
}
