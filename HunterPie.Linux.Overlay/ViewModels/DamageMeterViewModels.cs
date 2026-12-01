using HunterPie.Core.Game.Enums;
using HunterPie.Linux.Overlay.Services;
using Avalonia.Media;
using System.Collections.ObjectModel;

namespace HunterPie.Linux.Overlay.ViewModels;

public sealed class MemberViewModel(object key) : ViewModelBase
{
    private static readonly IBrush[] Palette =
    [
        new SolidColorBrush(Avalonia.Media.Color.Parse("#4FC3F7")),
        new SolidColorBrush(Avalonia.Media.Color.Parse("#FF8A65")),
        new SolidColorBrush(Avalonia.Media.Color.Parse("#AED581")),
        new SolidColorBrush(Avalonia.Media.Color.Parse("#BA68C8"))
    ];

    public object Key { get; } = key;

    public string Name { get; private set => Set(ref field, value); } = "";
    public string WeaponText { get; private set => Set(ref field, value); } = "";
    public string DamageText { get; private set => Set(ref field, value); } = "";
    public string DpsText { get; private set => Set(ref field, value); } = "";
    public string ShareText { get; private set => Set(ref field, value); } = "";
    public double Ratio { get; private set => Set(ref field, value); }
    public IBrush Color { get; private set => Set(ref field, value); } = Palette[0];
    public bool IsMyself { get; private set => Set(ref field, value); }
    public bool ShowDps { get; private set => Set(ref field, value); }

    public void Update(MemberSnapshot s, int total, int top, float seconds, bool showDps)
    {
        Name = s.Name;
        WeaponText = WeaponShort(s.Weapon);
        DamageText = s.Damage.ToString("N0");
        DpsText = seconds > 1 ? $"{s.Damage / seconds:0.0}/s" : "";
        ShareText = total > 0 ? $"{100.0 * s.Damage / total:0}%" : "0%";
        Ratio = top > 0 ? (double)s.Damage / top : 0;
        Color = Palette[Math.Abs(s.Slot) % Palette.Length];
        IsMyself = s.IsMyself;
        ShowDps = showDps;
    }

    private static string WeaponShort(Weapon weapon) => weapon switch
    {
        Weapon.Greatsword => "GS",
        Weapon.SwordAndShield => "SnS",
        Weapon.DualBlades => "DB",
        Weapon.Longsword => "LS",
        Weapon.Hammer => "HM",
        Weapon.HuntingHorn => "HH",
        Weapon.Lance => "LN",
        Weapon.GunLance => "GL",
        Weapon.SwitchAxe => "SA",
        Weapon.ChargeBlade => "CB",
        Weapon.InsectGlaive => "IG",
        Weapon.Bow => "Bow",
        Weapon.HeavyBowgun => "HBG",
        Weapon.LightBowgun => "LBG",
        _ => ""
    };
}

public sealed class DamageMeterViewModel : ViewModelBase
{
    public ObservableCollection<MemberViewModel> Members { get; } = new();

    public string TimerText { get; private set => Set(ref field, value); } = "00:00";
    public string TotalText { get; private set => Set(ref field, value); } = "";
    public bool HasMembers { get; private set => Set(ref field, value); }

    public void Update(OverlaySnapshot s, DamageMeterConfig config)
    {
        var members = s.Party.OrderByDescending(m => m.Damage).ToArray();
        int total = members.Sum(m => m.Damage);
        int top = members.Length > 0 ? members[0].Damage : 0;
        float seconds = s.QuestTimeSeconds;

        TimerText = TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(seconds >= 3600 ? @"h\:mm\:ss" : @"mm\:ss");
        TotalText = total > 0 ? $"{total:N0} dmg" : "";
        HasMembers = members.Length > 0 && total > 0;

        CollectionSync.Sync(Members, members, m => m.Key, vm => vm.Key,
            m => new MemberViewModel(m.Key),
            (vm, m) => vm.Update(m, total, top, seconds, config.ShowDps));
    }
}
