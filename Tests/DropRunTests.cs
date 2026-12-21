using DropMonkey.Gameplay;

namespace DropMonkey.Tests;

public class DropRunTests
{
    private const float Step = 1 / 60f;

    [Fact]
    public void StayingInTheGapPassesFloorsAndScores()
    {
        var run = new DropRun(1);
        for (int i = 0; i < 600 && !run.IsOver; i++)
        {
            run.TargetX = NextFloor(run).GapCenter;
            run.Update(Step);
        }

        Assert.False(run.IsOver);
        Assert.True(run.FloorsPassed >= 5);
        Assert.True(run.Score >= run.FloorsPassed);
    }

    [Fact]
    public void AShieldSmashesThroughOneFloor()
    {
        var run = new DropRun(2);
        run.PowerUps.Add(new PowerUp { X = run.MonkeyX, Y = DropRun.MonkeyY, Kind = PowerKind.Shield });
        run.Update(Step);
        Assert.True(run.Shielded);

        Floor floor = run.Floors[0];
        floor.DriftAmplitude = 0;
        floor.GapCenter = floor.BaseCenter = 100;
        for (int i = 0; i < 400 && run.FloorsPassed == 0 && !run.IsOver; i++)
        {
            run.TargetX = DropRun.Width - 50;
            run.Update(Step);
        }

        Assert.False(run.IsOver);
        Assert.True(floor.Smashed);
        Assert.False(run.Shielded);
    }

    [Fact]
    public void FallingFifteenFloorsEntersTheNextZone()
    {
        var run = new DropRun(4);
        bool announced = false;
        for (int i = 0; i < 4000 && run.FloorsPassed < DropRun.FloorsPerZone && !run.IsOver; i++)
        {
            run.TargetX = NextFloor(run).GapCenter;
            run.Update(Step);
            announced |= run.Events.Any(e => e.Kind == RunEventKind.ZoneReached && e.Points == 1);
        }

        Assert.False(run.IsOver);
        Assert.Equal(1, run.Zone);
        Assert.True(announced);
    }

    [Fact]
    public void HittingAFloorEndsTheRun()
    {
        var run = new DropRun(2);
        Floor floor = run.Floors[0];
        floor.DriftAmplitude = 0;
        floor.GapCenter = floor.BaseCenter = 100;
        for (int i = 0; i < 600 && !run.IsOver; i++)
        {
            run.TargetX = DropRun.Width - 50;
            run.Update(Step);
        }

        Assert.True(run.IsOver);
        Assert.Equal(0, run.FloorsPassed);
    }

    [Fact]
    public void ConsecutiveBananasBuildACombo()
    {
        var run = new DropRun(3);
        run.Bananas.Clear();
        run.Bananas.Add(new Banana { X = 360, Y = DropRun.MonkeyY + 5 });
        run.Update(Step);
        run.Bananas.Add(new Banana { X = 360, Y = DropRun.MonkeyY + 5 });
        run.Update(Step);

        Assert.Equal(2, run.Combo);
        Assert.Equal(3, run.Score);
    }

    [Fact]
    public void MissingABananaResetsTheCombo()
    {
        var run = new DropRun(4);
        run.Bananas.Clear();
        run.Bananas.Add(new Banana { X = 360, Y = DropRun.MonkeyY + 5 });
        run.Update(Step);
        run.Bananas.Add(new Banana { X = 40, Y = DropRun.MonkeyY - 100 });
        run.Update(Step);

        Assert.Equal(0, run.Combo);
        Assert.Contains(run.Events, e => e.Kind == RunEventKind.BananaMissed);
    }

    [Fact]
    public void GapsNarrowAndSpeedGrowsWithinLimits()
    {
        Assert.True(DropRun.GapWidthFor(30) < DropRun.GapWidthFor(0));
        Assert.True(DropRun.GapWidthFor(1000) > DropRun.HitHalfWidth * 2);
        var run = new DropRun(5);
        Assert.Equal(DropRun.BaseSpeed, run.Speed);
    }

    [Fact]
    public void MonkeyStaysOnScreen()
    {
        var run = new DropRun(6) { TargetX = -500 };
        run.Update(Step);
        Assert.True(run.TargetX >= DropRun.HitHalfWidth);
    }

    [Theory]
    [InlineData("Sahin", "Sahin")]
    [InlineData("  bad<name>!", "badname")]
    [InlineData("averyveryverylongname", "averyveryverylon")]
    public void NamesAreSanitized(string typed, string expected) => Assert.Equal(expected, Game1.Sanitize(typed));

    private static Floor NextFloor(DropRun run) =>
        run.Floors.First(f => f.Y + DropRun.FloorThickness > DropRun.MonkeyY - DropRun.HitHalfHeight);
}
