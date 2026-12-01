using HunterPie.Linux.Overlay.Services;
using System.Collections.ObjectModel;

namespace HunterPie.Linux.Overlay.ViewModels;

public sealed class OverlayViewModel(OverlayConfig config, bool showStatus) : ViewModelBase
{
    public OverlayConfig Config { get; } = config;

    public ObservableCollection<MonsterViewModel> Monsters { get; } = new();
    public DamageMeterViewModel DamageMeter { get; } = new();

    public bool IsVisible { get; private set => Set(ref field, value); }
    public bool ShowMonsters { get; private set => Set(ref field, value); }
    public bool ShowDamageMeter { get; private set => Set(ref field, value); }
    public string Status { get; private set => Set(ref field, value); } = "";
    public bool ShowStatus { get; private set => Set(ref field, value); }

    public void Update(OverlaySnapshot s)
    {
        Status = $"HunterPie · {s.Status}";
        ShowStatus = showStatus || !s.IsAttached;
        IsVisible = s.IsHudOpen;

        bool anyTarget = s.Monsters.Any(m => m.Target == HunterPie.Core.Game.Enums.Target.Self);
        var monsters = s.Monsters
            .Where(m => m.MaxHealth > 0)
            .Where(m => !Config.Monsters.ShowOnlyTarget || !anyTarget || m.Target == HunterPie.Core.Game.Enums.Target.Self)
            .ToArray();

        CollectionSync.Sync(Monsters, monsters, m => m.Key, vm => vm.Key,
            m => new MonsterViewModel(m.Key),
            (vm, m) => vm.Update(m, Config.Monsters, anyTarget));

        DamageMeter.Update(s, Config.DamageMeter);

        ShowMonsters = Config.Monsters.Position.Enabled && Monsters.Count > 0;
        ShowDamageMeter = Config.DamageMeter.Position.Enabled && DamageMeter.HasMembers;
    }
}
