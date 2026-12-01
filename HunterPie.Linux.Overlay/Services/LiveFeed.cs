using HunterPie.Core.Game;
using HunterPie.Core.Game.Entity.Enemy;
using HunterPie.Core.Game.Entity.Party;
using HunterPie.Linux.Host;

namespace HunterPie.Linux.Overlay.Services;

/// <summary>Reads the current HunterPie game context into snapshots.</summary>
public sealed class LiveFeed(GameSession session, GameStrings strings) : IOverlayFeed
{
    public OverlaySnapshot Read()
    {
        if (session.Context is not { } ctx)
            return OverlaySnapshot.Waiting("Waiting for Monster Hunter Wilds…");

        try
        {
            return new OverlaySnapshot(
                IsAttached: true,
                Status: ctx.Process.Name,
                Monsters: ctx.Game.Monsters.ToArray().Select(ToSnapshot).ToArray(),
                Party: ctx.Game.Player.Party.Members.ToArray()
                    .Select(m => new MemberSnapshot(m, m.Name, m.Damage, m.Weapon, m.IsMyself, m.Slot))
                    .ToArray(),
                QuestTimeSeconds: ctx.Game.TimeElapsed,
                IsHudOpen: ctx.Game.IsHudOpen);
        }
        catch (InvalidOperationException)
        {
            // Collection modified by the scan thread mid-copy; next tick will catch up.
            return OverlaySnapshot.Waiting(ctx.Process.Name) with { IsAttached = true };
        }
    }

    private MonsterSnapshot ToSnapshot(IMonster m) => new(
        Key: m,
        Name: m.Name,
        Health: m.Health,
        MaxHealth: m.MaxHealth,
        Stamina: m.Stamina,
        MaxStamina: m.MaxStamina,
        IsEnraged: m.IsEnraged,
        EnrageTimer: m.Enrage?.Timer ?? 0,
        EnrageMaxTimer: m.Enrage?.MaxTimer ?? 0,
        Target: m.Target,
        Crown: m.Crown,
        Variant: m.Variant,
        CaptureThreshold: m.CaptureThreshold,
        Parts: m.Parts.ToArray()
            .Where(p => p.MaxHealth > 0 || p.MaxFlinch > 0 || p.MaxSever > 0)
            .Select(p => new PartSnapshot(p, strings.Part(p.Id), p.Health, p.MaxHealth, p.Flinch, p.MaxFlinch, p.Sever, p.MaxSever, p.Count))
            .ToArray(),
        Ailments: m.Ailments.ToArray()
            .Where(a => a.MaxBuildUp > 0 || a.MaxTimer > 0)
            .Select(a => new AilmentSnapshot(a, strings.Ailment(a.Id), a.BuildUp, a.MaxBuildUp, a.Timer, a.MaxTimer, a.Counter))
            .ToArray());
}
