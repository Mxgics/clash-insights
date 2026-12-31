using ClashInsights.Api;
namespace ClashInsights.Tests;

public class WarTests {
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 11, 30, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("inWar", "20261231T120000.000Z", 32)]
    [InlineData("preparation", "20261231T120000.000Z", 32)]
    [InlineData("inWar", "20261231T130000.000Z", 60)]
    [InlineData("inWar", "20261231T105900.000Z", 60)]
    [InlineData("warEnded", "20261231T120000.000Z", 60)]
    [InlineData("inWar", "invalid", 60)]
    [InlineData("inWar", null, 60)]
    public void NextWarPoll(string state, string? end, int minutes) =>
        Assert.Equal(Now.AddMinutes(minutes), WarTiming.Next(state, end, Now, Now.AddHours(1)));

    [Theory]
    [InlineData("inWar", "20261231T112900.000Z", 32)]
    [InlineData("preparation", "20261231T112900.000Z", 32)]
    public void RecentlyEndedWarRetriesAtClockMinute(string state, string end, int minute) =>
        Assert.Equal(Now.Date.AddHours(11).AddMinutes(minute), WarTiming.Next(state, end, Now, Now.AddHours(1)).UtcDateTime);

    [Fact]
    public void RetryCannotDelayNormalPoll() =>
        Assert.Equal(Now.AddMinutes(1), WarTiming.Next("inWar", "20261231T112900.000Z", Now, Now.AddMinutes(1)));

    private static Snapshot War(string json, int minutes = 0) =>
        new() { Kind = "war", Tag = "#P0Y28", Json = json, ObservedAt = Now.AddMinutes(minutes) };

    [Fact]
    public void LatestObservationPerWarSeparatesRemainingFromFinalMisses() {
        var view = Dashboard.Build([
            War("""{"state":"inWar","preparationStartTime":"first"}""", -120),
            War("""{"state":"inWar","preparationStartTime":"second","attacksPerMember":2,"clan":{"members":[{"name":"A","attacks":[{},{}]}]}}"""),
            War("""{"state":"warEnded","preparationStartTime":"first","attacksPerMember":2,"clan":{"members":[{"name":"A","attacks":[{}]},{"name":"B"}]}}""", -60)
        ], [], new(), "", Now);
        var war = Assert.Single(view.Wars);
        Assert.Equal(0, war.Current!.Remaining);
        var final = Assert.Single(war.Recent);
        Assert.Equal("Final", final.Status);
        Assert.Equal(3, final.Remaining);
        Assert.Collection(final.Members!,
            b => Assert.Equal(("B", 0, 2), (b.Name, b.Used, b.Remaining)),
            a => Assert.Equal(("A", 1, 1), (a.Name, a.Used, a.Remaining)));
    }

    [Theory]
    [InlineData("""{"state":"warEnded","clan":{"members":[{"name":"A"}]}}""")]
    [InlineData("""{"state":"warEnded","attacksPerMember":2,"clan":{}}""")]
    [InlineData("""{"state":"warEnded","attacksPerMember":2,"clan":{"members":[]}}""")]
    public void MissingDataIsUnavailable(string json) {
        var report = Assert.Single(Dashboard.Build([War(json)], [], new(), "", Now).Wars[0].Recent);
        Assert.Null(report.Members);
        Assert.Null(report.Remaining);
    }

    [Theory]
    [InlineData(-31)]
    [InlineData(-1)]
    public void ExpiredBattleWithoutFinalSnapshotIsIncomplete(int minutes) {
        var war = Dashboard.Build([War("""{"state":"inWar","endTime":"20261231T110000.000Z"}""", minutes)], [], new(), "", Now).Wars[0];
        Assert.Null(war.Current);
        Assert.Equal("Incomplete capture", Assert.Single(war.Recent).Status);
    }
}
