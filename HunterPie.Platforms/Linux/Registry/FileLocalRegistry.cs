using HunterPie.Core.Domain.Interfaces;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace HunterPie.Platforms.Linux.Registry;

/// <summary>
/// Replacement for HKCU\SOFTWARE\HunterPie: a JSON file at ~/.config/HunterPie/registry.json (mode 0600).
/// Values keep their type (string, numbers, bool, byte[]) so CryptoService's byte[] secret round-trips.
/// </summary>
internal class FileLocalRegistry : ILocalRegistryAsync, ILocalRegistry
{
    private readonly string _path = Path.Combine(LinuxPaths.ConfigDirectory, "registry.json");
    private readonly object _lock = new();

    public Task SetAsync<T>(string name, T value) => Task.Run(() => Set(name, value));
    public Task<bool> ExistsAsync(string name) => Task.Run(() => Exists(name));
    public Task<object?> GetAsync(string name) => Task.Run(() => Get(name));
    public Task<T?> GetAsync<T>(string name) => Task.Run(() => Get<T>(name));
    public Task DeleteAsync(string name) => Task.Run(() => Delete(name));

    public void Set<T>(string name, T value)
    {
        lock (_lock)
        {
            JsonObject root = Load();
            root[name] = Encode(value);
            Save(root);
        }
    }

    public bool Exists(string name) => Get(name) is not null;

    public object? Get(string name)
    {
        lock (_lock)
            return Load()[name] is JsonObject entry ? Decode(entry) : null;
    }

    public T? Get<T>(string name)
    {
        object? val = Get(name);

        if (val is null)
            return default;

        if (val is T typed)
            return typed;

        return Convert.ChangeType(val, typeof(T)) is T converted ? converted : default;
    }

    public void Delete(string name)
    {
        lock (_lock)
        {
            JsonObject root = Load();
            if (root.Remove(name))
                Save(root);
        }
    }

    private static JsonObject Encode(object? value) => value switch
    {
        byte[] bytes => new JsonObject { ["type"] = "bytes", ["value"] = Convert.ToBase64String(bytes) },
        string str => new JsonObject { ["type"] = "string", ["value"] = str },
        bool b => new JsonObject { ["type"] = "bool", ["value"] = b },
        int i => new JsonObject { ["type"] = "int", ["value"] = i },
        long l => new JsonObject { ["type"] = "long", ["value"] = l },
        _ => new JsonObject { ["type"] = "string", ["value"] = value?.ToString() }
    };

    private static object? Decode(JsonObject entry)
    {
        JsonNode? value = entry["value"];

        return entry["type"]?.GetValue<string>() switch
        {
            "bytes" => Convert.FromBase64String(value!.GetValue<string>()),
            "bool" => value!.GetValue<bool>(),
            "int" => value!.GetValue<int>(),
            "long" => value!.GetValue<long>(),
            _ => value?.GetValue<string>()
        };
    }

    private JsonObject Load()
    {
        try
        {
            return File.Exists(_path)
                ? JsonNode.Parse(File.ReadAllText(_path)) as JsonObject ?? new JsonObject()
                : new JsonObject();
        }
        catch (JsonException)
        {
            return new JsonObject();
        }
    }

    private void Save(JsonObject root) =>
        LinuxPaths.WritePrivateFile(_path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
}
