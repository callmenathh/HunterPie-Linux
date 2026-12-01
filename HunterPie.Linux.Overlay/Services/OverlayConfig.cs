using System.Text.Json;
using System.Text.Json.Serialization;

namespace HunterPie.Linux.Overlay.Services;

public sealed class WidgetPosition
{
    public bool Enabled { get; set; } = true;

    /// <summary>Left edge as a fraction of the screen width (0..1).</summary>
    public double X { get; set; }

    /// <summary>Top edge as a fraction of the screen height (0..1).</summary>
    public double Y { get; set; }

    public double Scale { get; set; } = 1.0;
}

public sealed class MonsterWidgetConfig
{
    public WidgetPosition Position { get; set; } = new() { X = 0.30, Y = 0.015 };
    public bool ShowOnlyTarget { get; set; }
    public bool ShowParts { get; set; } = true;
    public bool ShowAilments { get; set; } = true;
    public bool ShowStamina { get; set; } = true;
    public int MaxParts { get; set; } = 8;
}

public sealed class DamageMeterConfig
{
    public WidgetPosition Position { get; set; } = new() { X = 0.008, Y = 0.36 };
    public bool ShowDps { get; set; } = true;
}

/// <summary>~/.config/HunterPie/linux-overlay.json. Written with defaults on first run; edit it to move widgets.</summary>
public sealed class OverlayConfig
{
    public double Opacity { get; set; } = 1.0;
    public int RefreshMs { get; set; } = 100;
    public MonsterWidgetConfig Monsters { get; set; } = new();
    public DamageMeterConfig DamageMeter { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    public static string FilePath
    {
        get
        {
            string? xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            string root = string.IsNullOrWhiteSpace(xdg)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config")
                : xdg;
            return Path.Combine(root, "HunterPie", "linux-overlay.json");
        }
    }

    public static OverlayConfig Load()
    {
        string path = FilePath;
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<OverlayConfig>(File.ReadAllText(path), Options) ?? new OverlayConfig();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Invalid {path}, using defaults: {ex.Message}");
            return new OverlayConfig();
        }

        var config = new OverlayConfig();
        config.Save();
        return config;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Couldn't save overlay config: {ex.Message}");
        }
    }
}
