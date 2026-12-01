using HunterPie.Core.Game.Entity.Enemy;
using HunterPie.Core.Game.Enums;

namespace HunterPie.Linux.Overlay.Services;

// Immutable per-tick snapshots. Both the live game feed and the demo feed produce these,
// so the view models don't care where data comes from.

public sealed record PartSnapshot(object Key, string Name, float Health, float MaxHealth, float Flinch, float MaxFlinch, float Sever, float MaxSever, int Breaks);

public sealed record AilmentSnapshot(object Key, string Name, float BuildUp, float MaxBuildUp, float Timer, float MaxTimer, int Count);

public sealed record MonsterSnapshot(
    object Key,
    string Name,
    float Health,
    float MaxHealth,
    float Stamina,
    float MaxStamina,
    bool IsEnraged,
    float EnrageTimer,
    float EnrageMaxTimer,
    Target Target,
    Crown Crown,
    VariantType Variant,
    float CaptureThreshold,
    IReadOnlyList<PartSnapshot> Parts,
    IReadOnlyList<AilmentSnapshot> Ailments);

public sealed record MemberSnapshot(object Key, string Name, int Damage, Weapon Weapon, bool IsMyself, int Slot);

public sealed record OverlaySnapshot(
    bool IsAttached,
    string Status,
    IReadOnlyList<MonsterSnapshot> Monsters,
    IReadOnlyList<MemberSnapshot> Party,
    float QuestTimeSeconds,
    bool IsHudOpen)
{
    public static OverlaySnapshot Waiting(string status) => new(false, status, [], [], 0, true);
}

public interface IOverlayFeed
{
    OverlaySnapshot Read();
}
