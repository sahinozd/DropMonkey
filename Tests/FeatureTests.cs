using DropMonkey.Gameplay;
using DropMonkey.Services;

namespace DropMonkey.Tests;

public class FloorKindTests
{
    private const float Step = 1 / 60f;

    // Puts the first floor's gap at the left edge and keeps the monkey on the right, so it lands on bricks.
    private static (DropRun Run, Floor Floor) LandingOnBricks(int seed, FloorKind kind)
    {
        var run = new DropRun(seed);
        Floor floor = run.Floors[0];
        floor.Kind = kind;
        floor.DriftAmplitude = 0;
        floor.GapCenter = floor.BaseCenter = 100;
        return (run, floor);
    }

    [Fact]
    public void ABouncyFloorThrowsTheMonkeyBackOnceThenCrashes()
    {
        (DropRun run, Floor floor) = LandingOnBricks(2, FloorKind.Bouncy);
        bool bounced = false;
        for (int i = 0; i < 900 && !run.IsOver; i++)
        {
            run.TargetX = DropRun.Width - 50;
            run.Update(Step);
            bounced |= run.Events.Any(e => e.Kind == RunEventKind.Bounce);
        }

        Assert.True(bounced);
        Assert.True(floor.Bounced);
        Assert.True(run.IsOver);
        Assert.Equal(1, run.Bounces);
    }

    [Fact]
    public void ABounceLetsThePlayerSteerIntoTheGap()
    {
        (DropRun run, Floor floor) = LandingOnBricks(2, FloorKind.Bouncy);
        for (int i = 0; i < 900 && run.FloorsPassed == 0 && !run.IsOver; i++)
        {
            run.TargetX = floor.Bounced ? floor.GapCenter : DropRun.Width - 50;
            run.Update(Step);
        }

        Assert.False(run.IsOver);
        Assert.Equal(1, run.FloorsPassed);
    }

    [Fact]
    public void ACrackedPanelCrumblesForNoPointAndNoCombo()
    {
        (DropRun run, Floor floor) = LandingOnBricks(3, FloorKind.Cracked);
        floor.SideCenter = DropRun.Width - 150;
        floor.SideWidth = 220;
        run.Bananas.Clear();
        run.Bananas.Add(new Banana { X = DropRun.Width - 150, Y = DropRun.MonkeyY + 5 });
        bool crumbled = false;
        for (int i = 0; i < 900 && run.FloorsPassed == 0 && !run.IsOver; i++)
        {
            run.TargetX = floor.SideCenter;
            run.Update(Step);
            crumbled |= run.Events.Any(e => e.Kind == RunEventKind.Crumble);
        }

        Assert.False(run.IsOver);
        Assert.True(crumbled);
        Assert.Equal(1, run.FloorsPassed);
        Assert.Equal(1, run.Score);
        Assert.Equal(0, run.Combo);
    }

    [Fact]
    public void TheSecondGapOfATwoGapFloorIsAWayThrough()
    {
        (DropRun run, Floor floor) = LandingOnBricks(4, FloorKind.TwoGap);
        floor.SideCenter = DropRun.Width - 120;
        floor.SideWidth = 110;
        for (int i = 0; i < 900 && run.FloorsPassed == 0 && !run.IsOver; i++)
        {
            run.TargetX = floor.SideCenter;
            run.Update(Step);
        }

        Assert.False(run.IsOver);
        Assert.Equal(1, run.FloorsPassed);
    }

    [Fact]
    public void AClosingGapNarrowsAsItRises()
    {
        var run = new DropRun(5);
        Floor floor = run.Floors[0];
        floor.Kind = FloorKind.Closing;
        floor.DriftAmplitude = 0;
        run.Update(Step);
        float far = floor.GapWidth;
        for (int i = 0; i < 400 && floor.Y > DropRun.MonkeyY + 10; i++)
        {
            run.TargetX = floor.GapCenter;
            run.Update(Step);
        }

        Assert.True(floor.GapWidth < far);
        Assert.True(floor.GapWidth < floor.BaseWidth);
        Assert.True(floor.GapWidth > DropRun.HitHalfWidth * 2);
    }

    [Fact]
    public void FloorsGetMoreVariedDeeperDown()
    {
        var kinds = new HashSet<FloorKind>();
        for (int seed = 0; seed < 40; seed++)
        {
            var run = new DropRun(seed);
            for (int i = 0; i < 6000 && !run.IsOver; i++)
            {
                Floor next = run.Floors.First(f => f.Y + DropRun.FloorThickness > DropRun.MonkeyY - DropRun.HitHalfHeight);
                run.TargetX = next.GapCenter;
                run.Update(Step);
                kinds.UnionWith(run.Floors.Select(f => f.Kind));
            }
        }

        Assert.Contains(FloorKind.Bouncy, kinds);
        Assert.Contains(FloorKind.TwoGap, kinds);
        Assert.Contains(FloorKind.Moving, kinds);
    }
}

public class RunMechanicsTests
{
    private const float Step = 1 / 60f;

    private static Floor NextFloor(DropRun run) =>
        run.Floors.First(f => f.Y + DropRun.FloorThickness > DropRun.MonkeyY - DropRun.HitHalfHeight);

    [Fact]
    public void TheFallKeepsItsPaceInAFeverAndThereIsNoDive()
    {
        var run = new DropRun(2) { Throttle = 1 };
        run.Bananas.Clear();
        for (int i = 0; i < DropRun.FeverCombo; i++)
        {
            run.Bananas.Add(new Banana { X = run.MonkeyX, Y = DropRun.MonkeyY + 5 });
            run.Update(Step);
        }

        Assert.True(run.Fever);
        Assert.False(run.Braking);
        Assert.Equal(run.Speed, run.Pace, 0.01f);
    }

    [Fact]
    public void TheBrakeRunsOutAndMustRefill()
    {
        var run = new DropRun(1) { Throttle = -1 };
        run.Update(Step);
        Assert.True(run.Braking);
        for (int i = 0; i < 200; i++)
        {
            run.TargetX = NextFloor(run).GapCenter;
            run.Update(Step);
        }

        Assert.True(run.BrakeSpent);
        Assert.False(run.Braking);
        run.Throttle = 0;
        for (int i = 0; i < 180; i++)
        {
            run.TargetX = NextFloor(run).GapCenter;
            run.Update(Step);
        }

        run.Throttle = -1;
        Assert.True(run.Braking);
    }

    [Fact]
    public void TenBananasInARowStartAFeverThatDoublesPointsAndSmashesFloors()
    {
        var run = new DropRun(2);
        run.Bananas.Clear();
        for (int i = 0; i < DropRun.FeverCombo; i++)
        {
            run.Bananas.Add(new Banana { X = run.MonkeyX, Y = DropRun.MonkeyY + 5 });
            run.Update(Step);
        }

        Assert.True(run.Fever);
        Assert.Equal(1, run.Fevers);
        int before = run.Score;
        run.Bananas.Add(new Banana { X = run.MonkeyX, Y = DropRun.MonkeyY + 5 });
        run.Update(Step);
        Assert.Equal((1 + DropRun.MaxComboBonus) * 2, run.Score - before);

        Floor floor = run.Floors[0];
        floor.DriftAmplitude = 0;
        floor.GapCenter = floor.BaseCenter = 100;
        for (int i = 0; i < 300 && run.FloorsPassed == 0 && !run.IsOver; i++)
        {
            run.TargetX = DropRun.Width - 50;
            run.Update(Step);
        }

        Assert.False(run.IsOver);
        Assert.True(floor.Smashed);
    }

    [Fact]
    public void TinyMonkeyFitsAGapTooNarrowForTheNormalOne()
    {
        var run = new DropRun(3);
        run.PowerUps.Add(new PowerUp { X = run.MonkeyX, Y = DropRun.MonkeyY, Kind = PowerKind.Tiny });
        run.Update(Step);
        Assert.True(run.Tiny);

        Floor floor = run.Floors[0];
        floor.DriftAmplitude = 0;
        floor.GapWidth = (DropRun.HitHalfWidth * 2) - 10;
        for (int i = 0; i < 300 && run.FloorsPassed == 0 && !run.IsOver; i++)
        {
            run.TargetX = floor.GapCenter;
            run.Update(Step);
        }

        Assert.False(run.IsOver);
        Assert.Equal(1, run.FloorsPassed);
    }

    [Fact]
    public void BananaRainFillsTheStretchesAheadWithoutRiskingTheCombo()
    {
        var run = new DropRun(4);
        run.Bananas.Clear();
        run.PowerUps.Add(new PowerUp { X = run.MonkeyX, Y = DropRun.MonkeyY, Kind = PowerKind.Rain });
        run.Update(Step);

        Assert.True(run.RainTime > 0);
        Assert.True(run.Bananas.Count(b => b.Bonus) >= 5);
        run.Bananas.Add(new Banana { X = run.MonkeyX, Y = DropRun.MonkeyY + 5 });
        run.Update(Step);
        run.Bananas.Add(new Banana { X = 40, Y = DropRun.MonkeyY - 100, Bonus = true });
        run.Update(Step);
        Assert.Equal(1, run.Combo);
    }

    [Fact]
    public void ABirdEndsTheRunUnlessShielded()
    {
        var run = new DropRun(5);
        run.Hazards.Add(new Hazard { Kind = HazardKind.Bird, X = run.MonkeyX, Y = DropRun.MonkeyY + 20 });
        run.Update(Step);
        Assert.True(run.IsOver);

        var shielded = new DropRun(5);
        shielded.PowerUps.Add(new PowerUp { X = shielded.MonkeyX, Y = DropRun.MonkeyY, Kind = PowerKind.Shield });
        shielded.Update(Step);
        shielded.Hazards.Add(new Hazard { Kind = HazardKind.Bird, X = shielded.MonkeyX, Y = DropRun.MonkeyY + 20 });
        shielded.Update(Step);
        Assert.False(shielded.IsOver);
        Assert.False(shielded.Shielded);
        Assert.Contains(shielded.Events, e => e.Kind == RunEventKind.HazardSmash);
    }

    [Fact]
    public void TheSameSeedLaysOutTheSameFallAtAnyFrameRate()
    {
        Dictionary<int, (FloorKind, float, float)> Layout(float step)
        {
            var run = new DropRun(20261221);
            var floors = new Dictionary<int, (FloorKind, float, float)>();
            for (int i = 0; i < 20 / step && !run.IsOver; i++)
            {
                run.TargetX = NextFloor(run).GapCenter;
                run.Update(step);
                foreach (Floor f in run.Floors)
                {
                    floors.TryAdd(f.Number, (f.Kind, f.BaseCenter, f.SideCenter));
                }
            }

            return floors;
        }

        Dictionary<int, (FloorKind, float, float)> slow = Layout(1 / 30f), fast = Layout(1 / 144f);
        int[] shared = [.. slow.Keys.Intersect(fast.Keys)];
        Assert.True(shared.Length >= 8);
        Assert.All(shared, n => Assert.Equal(slow[n], fast[n]));
    }
}

public class ProgressTests
{
    private const float Step = 1 / 60f;

    private static DropRun RunWithBananas(int bananas)
    {
        var run = new DropRun(7);
        run.Bananas.Clear();
        for (int i = 0; i < bananas; i++)
        {
            run.Bananas.Add(new Banana { X = run.MonkeyX, Y = DropRun.MonkeyY + 5 });
            run.Update(Step);
        }

        return run;
    }

    [Fact]
    public void ANewPlayerStartsWithFloorsBananasAndPowerUps()
    {
        var save = new SaveData();
        Progress.FillMissions(save, new Random(1));
        Assert.Equal([MissionKind.Floors, MissionKind.Bananas, MissionKind.PowerUps], save.Missions.Select(m => m.Kind));
        Assert.All(save.Missions, m => Assert.Equal(0, m.Tier));
    }

    [Fact]
    public void ARetiredDiveMissionIsReplaced()
    {
        var save = new SaveData { MissionsDone = 3 };
        save.Missions.Add(new Mission { Kind = MissionKind.Dive, Tier = 2 });
        for (int seed = 0; seed < 20; seed++)
        {
            Progress.FillMissions(save, new Random(seed));
            Assert.Equal(Progress.MissionSlots, save.Missions.Count);
            Assert.DoesNotContain(save.Missions, m => m.Kind == MissionKind.Dive);
        }
    }

    [Fact]
    public void CompletedMissionsPayBananasAndComeBackHarder()
    {
        var save = new SaveData();
        Progress.FillMissions(save, new Random(1));
        DropRun run = RunWithBananas(Progress.Target(MissionKind.Bananas, 0));

        List<Mission> done = Progress.Check(save, run);
        Assert.Equal(MissionKind.Bananas, Assert.Single(done).Kind);

        int paid = Progress.RecordRun(save, run, new Random(1));
        Assert.Equal(Progress.Reward(0), paid);
        Assert.Equal(1, save.MissionsDone);
        Assert.Equal(1, save.MissionTiers[(int)MissionKind.Bananas]);
        Assert.Equal(Progress.MissionSlots, save.Missions.Count);
        Assert.Equal(save.Missions.Count, save.Missions.Select(m => m.Kind).Distinct().Count());
        Assert.Equal(run.BananasTaken + paid, Progress.Bank(save));
    }

    [Fact]
    public void RecordingARunAddsToTheLifetimeStats()
    {
        var save = new SaveData { BestCombo = 2 };
        DropRun run = RunWithBananas(4);
        Progress.RecordRun(save, run, new Random(1));
        Progress.RecordRun(save, run, new Random(1));

        Assert.Equal(2, save.Runs);
        Assert.Equal(8, save.TotalBananas);
        Assert.Equal(4, save.BestCombo);
        Assert.True(save.SecondsPlayed > 0);
    }

    [Fact]
    public void SkinsUnlockWithBananasEarned()
    {
        var save = new SaveData();
        Assert.True(Progress.Unlocked(save, 0));
        Assert.False(Progress.Unlocked(save, 1));
        save.TotalBananas = 40;
        save.BonusBananas = Progress.Skins[1].Cost - 40;
        Assert.True(Progress.Unlocked(save, 1));
        Assert.False(Progress.Unlocked(save, 2));
        Assert.False(Progress.Unlocked(save, Progress.Skins.Length));
    }

    [Fact]
    public void MissionTargetsKeepGrowing()
    {
        foreach (MissionKind kind in Enum.GetValues<MissionKind>().Where(Progress.Active))
        {
            for (int tier = 0; tier < 12; tier++)
            {
                Assert.True(Progress.Target(kind, tier + 1) > Progress.Target(kind, tier));
                Assert.False(string.IsNullOrEmpty(Progress.Describe(new Mission { Kind = kind, Tier = tier })));
            }
        }
    }

    [Fact]
    public void TheDailyDropIsTheSameDayEverywhere()
    {
        string day = Progress.DailyDay(new DateTime(2026, 12, 21, 23, 59, 0, DateTimeKind.Utc));
        Assert.Equal("2026-12-21", day);
        Assert.Equal(20261221, Progress.DailySeed(day));
    }

    [Fact]
    public void OldSavesWithoutTheNewFieldsStillLoad()
    {
        SaveData? save = System.Text.Json.JsonSerializer.Deserialize<SaveData>("{\"Best\":12,\"Name\":\"Ana\",\"SoundOn\":true,\"PlayerId\":\"abc\"}");
        Assert.NotNull(save);
        Progress.FillMissions(save, new Random(1));
        Assert.Equal(12, save.Best);
        Assert.Equal(Progress.MissionSlots, save.Missions.Count);
        Assert.True(save.VibrateOn);
    }
}
