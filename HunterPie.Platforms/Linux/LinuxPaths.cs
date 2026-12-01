namespace HunterPie.Platforms.Linux;

internal static class LinuxPaths
{
    /// <summary>$XDG_CONFIG_HOME/HunterPie (defaults to ~/.config/HunterPie).</summary>
    public static string ConfigDirectory
    {
        get
        {
            string? xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            string root = string.IsNullOrWhiteSpace(xdg)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config")
                : xdg;

            string path = Path.Combine(root, "HunterPie");
            Directory.CreateDirectory(path);
            return path;
        }
    }

    /// <summary>Writes a file atomically and restricts it to the current user (0600).</summary>
    public static void WritePrivateFile(string path, string contents)
    {
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, contents);
        File.SetUnixFileMode(tmp, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.Move(tmp, path, overwrite: true);
    }
}
