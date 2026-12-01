using HunterPie.DI;
using HunterPie.DI.Module;
using HunterPie.Platforms.Linux.Logging;
using HunterPie.Platforms.Linux.Process;
using HunterPie.Platforms.Linux.Registry;
using HunterPie.Platforms.Linux.Vault;

namespace HunterPie.Platforms.Linux;

internal class LinuxPlatformModule : IDependencyModule
{
    public void Register(IDependencyRegistry registry)
    {
        if (!OperatingSystem.IsLinux())
            return;

        registry
            .WithSingle<LinuxProcessWatcher>()
            .WithSingle<FileLocalRegistry>()
            .WithSingle<LinuxCredentialVault>()
            .WithSingle<LinuxNativeLogWriter>();
    }
}
