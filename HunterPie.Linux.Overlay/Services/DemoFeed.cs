using HunterPie.Core.Game.Entity.Enemy;
using HunterPie.Core.Game.Enums;

namespace HunterPie.Linux.Overlay.Services;

/// <summary>Fake, animated hunt data to preview the overlay without the game (--demo).</summary>
public sealed class DemoFeed : IOverlayFeed
{
    private readonly DateTime _start;

    /// <param name="startAtSeconds">Pretend the hunt started this many seconds ago.</param>
    public DemoFeed(double startAtSeconds = 0) => _start = DateTime.UtcNow.AddSeconds(-startAtSeconds);

    private sealed record DemoMonster(string Name, float MaxHp, Crown Crown, VariantType Variant, Target Target, string[] Parts);

    private static readonly DemoMonster[] Monsters =
    [
        new("Rey Dau", 32_400, Crown.Gold, VariantType.Tempered, Target.Self,
            ["Head", "Left Wing", "Right Wing", "Tail", "Horn", "Left Foreleg"]),
        new("Chatacabra", 9_800, Crown.Mini, VariantType.Normal, Target.None,
            ["Head", "Tongue", "Left Arm"]),
    ];

    private static readonly (string Name, Weapon Weapon, float Share)[] Party =
    [
        ("Nath", Weapon.Longsword, 0.38f),
        ("Hunter2", Weapon.Bow, 0.29f),
        ("Palico Fan", Weapon.ChargeBlade, 0.21f),
        ("Gunlance Main", Weapon.GunLance, 0.12f),
    ];

    public OverlaySnapshot Read()
    {
        double t = (DateTime.UtcNow - _start).TotalSeconds;

        var monsters = Monsters.Select((m, mi) =>
        {
            float hpPct = (float)(1 - ((t * (mi == 0 ? 0.012 : 0.03)) % 0.95));
            float hp = m.MaxHp * hpPct;
            bool enraged = (t + (mi * 7)) % 40 > 28;

            var parts = m.Parts.Select((p, pi) =>
            {
                float max = 1200 + (pi * 150);
                float cur = (float)(max * (1 - (((t * 0.05) + (pi * 0.17)) % 1)));
                return new PartSnapshot($"{m.Name}/{p}", p, cur, max, cur * 0.4f, max * 0.4f, 0, 0, (int)((t / 20) + pi) % 3);
            }).ToArray();

            var ailments = new[]
            {
                new AilmentSnapshot($"{m.Name}/poison", "Poison", (float)(((t * 9) + (mi * 50)) % 180), 180, 0, 0, 1),
                new AilmentSnapshot($"{m.Name}/para", "Paralysis", 0, 240, (float)(Math.Max(0, 8 - (t % 25))), 8, 2),
            };

            return new MonsterSnapshot(
                Key: m.Name,
                Name: m.Name,
                Health: hp,
                MaxHealth: m.MaxHp,
                Stamina: (float)(4000 * (0.5 + (0.5 * Math.Sin(t / 6)))),
                MaxStamina: 4000,
                IsEnraged: enraged,
                EnrageTimer: enraged ? (float)(40 - ((t + (mi * 7)) % 40)) : 0,
                EnrageMaxTimer: 12,
                Target: m.Target,
                Crown: m.Crown,
                Variant: m.Variant,
                CaptureThreshold: mi == 0 ? 0.2f : 0.3f,
                Parts: parts,
                Ailments: ailments);
        }).ToArray();

        float total = (float)(t * 410);
        var party = Party.Select((p, i) =>
            new MemberSnapshot(p.Name, p.Name, (int)(total * p.Share), p.Weapon, i == 0, i)).ToArray();

        return new OverlaySnapshot(true, "Demo", monsters, party, (float)t + 312, true);
    }
}
