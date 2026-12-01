using HunterPie.DI;
using HunterPie.DI.Module;

namespace HunterPie.Linux.Cli;

internal class CliModule : IDependencyModule
{
    public void Register(IDependencyRegistry registry)
    {
        registry
            .WithSingle<ScanService>()
            .WithSingle<LocalizationRepository>();
    }
}
