using HunterPie.Core.Game.Entity.Enemy;
using HunterPie.Core.Game.Enums;
using HunterPie.Linux.Overlay.Services;
using System.Collections.ObjectModel;

namespace HunterPie.Linux.Overlay.ViewModels;

public sealed class PartViewModel(object key) : ViewModelBase
{
    public object Key { get; } = key;

    public string Name { get; private set => Set(ref field, value); } = "";
    public double Ratio { get; private set => Set(ref field, value); }
    public double FlinchRatio { get; private set => Set(ref field, value); }
    public string Text { get; private set => Set(ref field, value); } = "";
    public int Breaks { get; private set => Set(ref field, value); }
    public bool HasBreaks { get; private set => Set(ref field, value); }

    public void Update(PartSnapshot s)
    {
        Name = s.Name;
        bool useHealth = s.MaxHealth > 0;
        float cur = useHealth ? s.Health : s.Flinch;
        float max = useHealth ? s.MaxHealth : s.MaxFlinch;
        Ratio = max > 0 ? Math.Clamp(cur / max, 0, 1) : 0;
        FlinchRatio = s.MaxFlinch > 0 ? Math.Clamp(s.Flinch / s.MaxFlinch, 0, 1) : 0;
        Text = $"{cur:0}/{max:0}";
        Breaks = s.Breaks;
        HasBreaks = s.Breaks > 0;
    }
}

public sealed class AilmentViewModel(object key) : ViewModelBase
{
    public object Key { get; } = key;

    public string Name { get; private set => Set(ref field, value); } = "";
    public double Ratio { get; private set => Set(ref field, value); }
    public bool IsActive { get; private set => Set(ref field, value); }
    public string Text { get; private set => Set(ref field, value); } = "";
    public int Count { get; private set => Set(ref field, value); }
    public bool IsVisible { get; private set => Set(ref field, value); }

    public void Update(AilmentSnapshot s)
    {
        Name = s.Name;
        IsActive = s.Timer > 0;
        Ratio = IsActive
            ? (s.MaxTimer > 0 ? Math.Clamp(s.Timer / s.MaxTimer, 0, 1) : 0)
            : (s.MaxBuildUp > 0 ? Math.Clamp(s.BuildUp / s.MaxBuildUp, 0, 1) : 0);
        Text = IsActive ? $"{Math.Ceiling(s.Timer):0}s" : $"{Ratio * 100:0}%";
        Count = s.Count;
        IsVisible = IsActive || s.BuildUp > 0;
    }
}

public sealed class MonsterViewModel(object key) : ViewModelBase
{
    public object Key { get; } = key;

    public string Name { get; private set => Set(ref field, value); } = "";
    public double HealthRatio { get; private set => Set(ref field, value); }
    public string HealthText { get; private set => Set(ref field, value); } = "";
    public string HealthPercentText { get; private set => Set(ref field, value); } = "";
    public double StaminaRatio { get; private set => Set(ref field, value); }
    public bool HasStamina { get; private set => Set(ref field, value); }
    public bool IsEnraged { get; private set => Set(ref field, value); }
    public string EnrageText { get; private set => Set(ref field, value); } = "";
    public bool IsTarget { get; private set => Set(ref field, value); }
    public bool IsOtherTarget { get; private set => Set(ref field, value); }
    public string CrownText { get; private set => Set(ref field, value); } = "";
    public bool HasCrown { get; private set => Set(ref field, value); }
    public string VariantText { get; private set => Set(ref field, value); } = "";
    public bool HasVariant { get; private set => Set(ref field, value); }
    public bool IsCapturable { get; private set => Set(ref field, value); }
    public double CaptureRatio { get; private set => Set(ref field, value); }
    public bool HasCapture { get; private set => Set(ref field, value); }
    public bool IsDimmed { get; private set => Set(ref field, value); }

    public bool ShowParts { get; set => Set(ref field, value); } = true;
    public bool ShowAilments { get; set => Set(ref field, value); } = true;
    public bool ShowStamina { get; set => Set(ref field, value); } = true;

    public ObservableCollection<PartViewModel> Parts { get; } = new();
    public ObservableCollection<AilmentViewModel> Ailments { get; } = new();

    public void Update(MonsterSnapshot s, MonsterWidgetConfig config, bool anyTarget)
    {
        Name = s.Name;
        double ratio = s.MaxHealth > 0 ? Math.Clamp(s.Health / s.MaxHealth, 0, 1) : 0;
        HealthRatio = ratio;
        HealthText = $"{s.Health:N0} / {s.MaxHealth:N0}";
        HealthPercentText = $"{ratio * 100:0}%";
        HasStamina = s.MaxStamina > 0;
        StaminaRatio = HasStamina ? Math.Clamp(s.Stamina / s.MaxStamina, 0, 1) : 0;
        IsEnraged = s.IsEnraged;
        EnrageText = s.IsEnraged && s.EnrageTimer > 0 ? $"ENRAGED {Math.Ceiling(s.EnrageTimer):0}s" : "ENRAGED";
        IsTarget = s.Target == Target.Self;
        IsOtherTarget = s.Target == Target.Another;
        IsDimmed = anyTarget && !IsTarget;
        HasCrown = s.Crown != Crown.None;
        CrownText = s.Crown switch
        {
            Crown.Gold => "👑 Gold",
            Crown.Silver => "👑 Silver",
            Crown.Mini => "👑 Mini",
            _ => ""
        };
        VariantText = s.Variant.HasFlag(VariantType.ArchTempered) ? "Arch-Tempered"
            : s.Variant.HasFlag(VariantType.Tempered) ? "Tempered"
            : s.Variant.HasFlag(VariantType.Frenzy) ? "Frenzied"
            : "";
        HasVariant = VariantText.Length > 0;
        HasCapture = s.CaptureThreshold > 0 && s.CaptureThreshold < 1;
        CaptureRatio = s.CaptureThreshold;
        IsCapturable = HasCapture && ratio <= s.CaptureThreshold && ratio > 0;

        ShowParts = config.ShowParts;
        ShowAilments = config.ShowAilments;
        ShowStamina = config.ShowStamina && HasStamina;

        CollectionSync.Sync(Parts, s.Parts.Take(config.MaxParts).ToArray(),
            p => p.Key, vm => vm.Key, p => new PartViewModel(p.Key), (vm, p) => vm.Update(p));

        CollectionSync.Sync(Ailments, s.Ailments,
            a => a.Key, vm => vm.Key, a => new AilmentViewModel(a.Key), (vm, a) => vm.Update(a));
    }
}
