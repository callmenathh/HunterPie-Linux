using HunterPie.DI;
using HunterPie.DI.Module;

namespace HunterPie.Linux.Host;

internal class HostModule : IDependencyModule
{
    public void Register(IDependencyRegistry registry)
    {
        registry
            .WithSingle<ScanService>()
            .WithSingle<LocalizationRepository>()
            .WithSingle<GameStrings>();
    }
}
