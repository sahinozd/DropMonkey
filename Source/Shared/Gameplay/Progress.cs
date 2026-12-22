using System.Globalization;
using System.Text.Json.Serialization;

using DropMonkey.Services;

namespace DropMonkey.Gameplay;

/// <summary>What a mission asks for, always within one run. Dive is retired (diving was removed in
/// 2.3); it stays so the numbers of the other kinds, and old saves, keep their meaning.</summary>
public enum MissionKind { Floors, Bananas, Combo, CloseCalls, Golden, Score, Zone, PowerUps, Smashes, Dive, Fever }

/// <summary>One active mission: a kind and how hard it is. Each kind gets harder every time it is done.</summary>
public sealed class Mission
{
    public MissionKind Kind { get; set; }
    public int Tier { get; set; }

    /// <summary>Set when the current run completes it; the reward is paid when the run ends.</summary>
    [JsonIgnore]
    public bool Done { get; set; }
}

/// <summary>A monkey helmet. It unlocks once the player has earned enough bananas in total.</summary>
public sealed record Skin(string Name, int Cost);

/// <summary>Missions, skins, lifetime stats and the daily drop: everything that carries over between runs.</summary>
public static class Progress
{
    public const int MissionSlots = 3;

    /// <summary>The helmets, in the order of their sprites (monkey, monkey1, ...).</summary>
    public static readonly Skin[] Skins =
    [
        new("SILVER", 0),
        new("RACER", 50),
        new("JUNGLE", 150),
        new("FROSTY", 300),
        new("COSMIC", 600),
        new("GOLDEN", 1000),
    ];

    private static readonly int Kinds = Enum.GetValues<MissionKind>().Length;

    // Targets for the first tiers of each kind; later tiers keep growing by the last step.
    private static readonly Dictionary<MissionKind, (int[] Targets, int Step)> Ladder = new()
    {
        [MissionKind.Floors] = ([10, 20, 30, 45, 60, 80], 20),
        [MissionKind.Bananas] = ([5, 10, 15, 20, 30], 10),
        [MissionKind.Combo] = ([3, 5, 8, 10, 15], 5),
        [MissionKind.CloseCalls] = ([1, 3, 5, 8], 3),
        [MissionKind.Golden] = ([1, 2, 3, 5], 2),
        [MissionKind.Score] = ([25, 50, 100, 150, 250], 100),
        [MissionKind.Zone] = ([2, 3, 4, 5, 6], 1),
        [MissionKind.PowerUps] = ([1, 2, 3, 4, 5], 1),
        [MissionKind.Smashes] = ([1, 2, 3], 1),
        [MissionKind.Fever] = ([1, 2, 3], 1),
    };

    /// <summary>True for the kinds still handed out.</summary>
    public static bool Active(MissionKind kind) => Enum.IsDefined(kind) && kind != MissionKind.Dive;

    /// <summary>What a mission asks for at a tier.</summary>
    public static int Target(MissionKind kind, int tier)
    {
        if (!Ladder.TryGetValue(kind, out (int[] Targets, int Step) rung))
        {
            return int.MaxValue;
        }

        (int[] targets, int step) = rung;
        return tier < targets.Length ? targets[tier] : targets[^1] + ((tier - targets.Length + 1) * step);
    }

    /// <summary>Bananas paid for completing a mission: 10 at the first tier, up to 60.</summary>
    public static int Reward(int tier) => Math.Min(60, 10 + (tier * 10));

    /// <summary>The mission as players read it.</summary>
    public static string Describe(Mission mission)
    {
        int n = Target(mission.Kind, mission.Tier);
        string s = n == 1 ? "" : "S";
        return mission.Kind switch
        {
            MissionKind.Floors => $"FALL THROUGH {n} FLOORS",
            MissionKind.Bananas => $"GRAB {n} BANANAS",
            MissionKind.Combo => $"REACH A X{n} COMBO",
            MissionKind.CloseCalls => $"MAKE {n} CLOSE CALL{s}",
            MissionKind.Golden => $"GRAB {n} GOLDEN BANANA{s}",
            MissionKind.Score => $"SCORE {n} POINTS",
            MissionKind.Zone => $"REACH ZONE {n}",
            MissionKind.PowerUps => $"COLLECT {n} POWER-UP{s}",
            MissionKind.Smashes => $"SMASH {n} FLOOR{s}",
            MissionKind.Fever => n == 1 ? "START BANANA FEVER" : $"START BANANA FEVER {n} TIMES",
            _ => "",
        };
    }

    /// <summary>How far a run has got towards a mission of this kind.</summary>
    public static int Measure(MissionKind kind, DropRun run) => kind switch
    {
        MissionKind.Floors => run.FloorsPassed,
        MissionKind.Bananas => run.BananasTaken,
        MissionKind.Combo => run.BestCombo,
        MissionKind.CloseCalls => run.NearMisses,
        MissionKind.Golden => run.GoldenTaken,
        MissionKind.Score => run.Score,
        MissionKind.Zone => run.ZoneNumber + 1,
        MissionKind.PowerUps => run.PowerUpsTaken,
        MissionKind.Smashes => run.Smashes,
        MissionKind.Fever => run.Fevers,
        _ => 0,
    };

    /// <summary>Marks the missions a run has just completed.</summary>
    /// <returns>The missions completed by this check, for the "mission complete" banner.</returns>
    public static List<Mission> Check(SaveData save, DropRun run)
    {
        var done = new List<Mission>();
        foreach (Mission mission in save.Missions.Where(m => !m.Done))
        {
            if (Measure(mission.Kind, run) >= Target(mission.Kind, mission.Tier))
            {
                mission.Done = true;
                done.Add(mission);
            }
        }

        return done;
    }

    /// <summary>Fills empty mission slots. A new player starts with floors, bananas and power-ups;
    /// after that each new mission is a kind that is not already active, at its next tier.</summary>
    public static void FillMissions(SaveData save, Random random)
    {
        if (save.MissionTiers.Length < Kinds)
        {
            int[] tiers = save.MissionTiers;
            Array.Resize(ref tiers, Kinds);
            save.MissionTiers = tiers;
        }

        save.Missions.RemoveAll(m => !Active(m.Kind));
        MissionKind[] starters = [MissionKind.Floors, MissionKind.Bananas, MissionKind.PowerUps];
        while (save.Missions.Count < MissionSlots)
        {
            MissionKind[] free = [.. Enum.GetValues<MissionKind>().Where(k => Active(k) && save.Missions.All(m => m.Kind != k))];
            MissionKind[] freeStarters = [.. starters.Where(free.Contains)];
            MissionKind kind = save.MissionsDone == 0 && freeStarters.Length > 0 ? freeStarters[0] : free[random.Next(free.Length)];
            save.Missions.Add(new Mission { Kind = kind, Tier = save.MissionTiers[(int)kind] });
        }
    }

    /// <summary>Adds a finished (or abandoned) run to the lifetime stats, pays for its completed
    /// missions and hands out new ones.</summary>
    /// <returns>The bananas the completed missions paid.</returns>
    public static int RecordRun(SaveData save, DropRun run, Random random)
    {
        Check(save, run);
        save.Runs++;
        save.SecondsPlayed += run.Elapsed;
        save.TotalFloors += run.FloorsPassed;
        save.TotalBananas += run.BananasTaken;
        save.GoldenBananas += run.GoldenTaken;
        save.BestFloors = Math.Max(save.BestFloors, run.FloorsPassed);
        save.BestCombo = Math.Max(save.BestCombo, run.BestCombo);
        save.CloseCalls += run.NearMisses;
        save.PowerUps += run.PowerUpsTaken;
        save.Smashes += run.Smashes;
        save.Fevers += run.Fevers;

        FillMissions(save, random);
        int paid = 0;
        foreach (Mission mission in save.Missions.Where(m => m.Done).ToList())
        {
            paid += Reward(mission.Tier);
            save.MissionTiers[(int)mission.Kind] = mission.Tier + 1;
            save.MissionsDone++;
            save.Missions.Remove(mission);
        }

        save.BonusBananas += paid;
        FillMissions(save, random);
        return paid;
    }

    /// <summary>Bananas earned in total: picked up in runs plus mission rewards. Skins unlock by it.</summary>
    public static int Bank(SaveData save) => save.TotalBananas + save.BonusBananas;

    public static bool Unlocked(SaveData save, int skin) => skin >= 0 && skin < Skins.Length && Bank(save) >= Skins[skin].Cost;

    /// <summary>The daily drop's day, in UTC so everyone in the world plays the same fall.</summary>
    public static string DailyDay(DateTime utcNow) => utcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>The seed that lays out a day's fall, such as 20261221.</summary>
    public static int DailySeed(string day) => int.Parse(day.Replace("-", ""), CultureInfo.InvariantCulture);
}
