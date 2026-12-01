using HunterPie.Core.Crypto;
using HunterPie.Core.Observability.Logging;
using HunterPie.Core.Vault;
using System.Text.Json;
using Credential = HunterPie.Core.Vault.Model.Credential;

namespace HunterPie.Platforms.Linux.Vault;

/// <summary>
/// Stores the HunterPie account credential in ~/.config/HunterPie/credentials.json (mode 0600),
/// with the password encrypted by <see cref="ICryptoService"/> (same scheme as the Windows vault).
/// TODO: use the Secret Service API (libsecret / GNOME Keyring / KWallet) instead.
/// </summary>
internal class LinuxCredentialVault(ICryptoService cryptoService) : ICredentialVault
{
    private readonly ILogger _logger = LoggerFactory.Create();
    private readonly string _path = Path.Combine(LinuxPaths.ConfigDirectory, "credentials.json");

    private sealed record StoredCredential(string Username, string Password);

    public void Create(string username, string password)
    {
        try
        {
            var stored = new StoredCredential(username, cryptoService.Encrypt(password));
            LinuxPaths.WritePrivateFile(_path, JsonSerializer.Serialize(stored));
        }
        catch (Exception ex)
        {
            _logger.Error($"Failed to save credentials: {ex}");
        }
    }

    public void Delete()
    {
        if (File.Exists(_path))
            File.Delete(_path);
    }

    public Credential? Get()
    {
        if (!File.Exists(_path))
            return null;

        try
        {
            StoredCredential? stored = JsonSerializer.Deserialize<StoredCredential>(File.ReadAllText(_path));

            return stored is null
                ? null
                : new Credential(Username: stored.Username, Password: cryptoService.Decrypt(stored.Password));
        }
        catch (Exception ex)
        {
            _logger.Error($"Failed to read credentials: {ex}");
            return null;
        }
    }
}
