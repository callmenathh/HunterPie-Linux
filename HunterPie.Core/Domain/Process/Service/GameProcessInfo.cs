using SystemProcess = System.Diagnostics.Process;

namespace HunterPie.Core.Domain.Process.Service;

/// <summary>
/// Platform-agnostic description of a candidate game process.
/// </summary>
/// <param name="Process">The system process.</param>
/// <param name="WindowTitle">Main window title, or null when the platform can't provide it (e.g. Linux/Wayland).</param>
/// <param name="FileVersion">The game executable's PE FileVersion string, or null if unknown.</param>
/// <param name="ExecutablePath">Path to the game executable on the host file system, if known.</param>
public sealed record GameProcessInfo(
    SystemProcess Process,
    string? WindowTitle,
    string? FileVersion,
    string? ExecutablePath
)
{
    /// <summary>
    /// Returns true when the window title is unknown (nothing to check) or starts with <paramref name="prefix"/>.
    /// </summary>
    public bool TitleStartsWith(string prefix) =>
        WindowTitle is null || WindowTitle.ToUpperInvariant().StartsWith(prefix);
}
