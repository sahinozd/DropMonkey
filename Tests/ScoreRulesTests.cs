using DropMonkey.Scoreboard;

namespace DropMonkey.Tests;

public class ScoreRulesTests
{
    [Theory]
    [InlineData("Monkey 42", true)]
    [InlineData("", false)]
    [InlineData(" leading", false)]
    [InlineData("<script>", false)]
    [InlineData("seventeen_chars__", false)]
    public void ValidatesNames(string name, bool valid) => Assert.Equal(valid, ScoreRules.IsValidName(name));

    [Fact]
    public void ValidatesPlayerIds()
    {
        Assert.True(ScoreRules.IsValidPlayerId(Guid.NewGuid().ToString("N")));
        Assert.False(ScoreRules.IsValidPlayerId("not-a-guid"));
    }

    [Theory]
    [InlineData(50, 30, true)]
    [InlineData(5000, 30, false)]
    [InlineData(0, 30, false)]
    [InlineData(10, 0, false)]
    public void RejectsImplausibleScores(int score, double seconds, bool plausible) =>
        Assert.Equal(plausible, ScoreRules.IsPlausible(score, seconds));
}
