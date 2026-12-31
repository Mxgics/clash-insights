using System.Text.Json;
using ClashInsights.Api;
namespace ClashInsights.Tests;

public class ActivityTests {
    static JsonElement Json(string value) => JsonSerializer.Deserialize<JsonElement>(value);

    [Theory]
    [InlineData("donations", false)]
    [InlineData("donationsReceived", false)]
    [InlineData("trophies", false)]
    [InlineData("builderBaseTrophies", false)]
    [InlineData("townHallLevel", false)]
    [InlineData("warStars", true)]
    [InlineData("attackWins", true)]
    [InlineData("achievements", true)]
    [InlineData("heroes", true)]
    [InlineData("heroEquipment", true)]
    public void CounterRules(string field, bool player) {
        JsonElement Sample(int n) {
            object value = field switch {
                "achievements" => new[] { new { name="A", value=n } },
                "heroes" or "heroEquipment" => new[] { new { name="A", level=n } },
                _ => n
            };
            return JsonSerializer.SerializeToElement(new Dictionary<string, object> { [field]=value });
        }
        var low=Sample(0);
        var high=Sample(1);
        Assert.Equal([field], Activity.Signals(low,high,player));
        Assert.Equal(field=="builderBaseTrophies" ? [field] : Array.Empty<string>(), Activity.Signals(high,low,player));
        Assert.Empty(Activity.Signals(high,high,player));
        Assert.Empty(Activity.Signals(Json("{}"),high,player));
        Assert.Empty(Activity.Signals(high,Json("{}"),player));
    }

    [Fact] public void RenameRequiresBothNames() {
        var before=Json("""{"name":"A"}""");
        var after=Json("""{"name":"B"}""");
        Assert.Equal(["name"], Activity.Signals(before,after,false));
        Assert.Empty(Activity.Signals(before,before,false));
        Assert.Empty(Activity.Signals(before,Json("{}"),false));
        Assert.Empty(Activity.Signals(Json("{}"),after,false));
    }

    [Theory]
    [InlineData(71,"Active")]
    [InlineData(72,"Quiet")]
    [InlineData(167,"Quiet")]
    [InlineData(168,"Inactive")]
    public void UsesLatestSignalObservation(int hours, string status) {
        var now=DateTimeOffset.UtcNow;
        var rows=Enumerable.Range(0,hours+2).Select(i=>new Observation(now.AddHours(i-hours-1),
            Json(i==0 ? """{"donations":1}""" : """{"donations":2}"""))).ToList();
        var estimate=Activity.Estimate(rows,[],now,60);
        Assert.Equal(now.AddHours(-hours),estimate.LastActiveAt);
        Assert.Equal(["donations"],estimate.Signals);
        Assert.Equal(status,estimate.Status);
    }

    [Theory]
    [InlineData(0,"Unavailable")]
    [InlineData(1,"Unavailable")]
    [InlineData(2,"Joined recently")]
    [InlineData(73,"Quiet")]
    [InlineData(169,"Inactive")]
    public void NoSignalUsesObservedDuration(int count,string status) {
        var now=DateTimeOffset.UtcNow;
        var rows=Enumerable.Range(0,count).Select(i=>new Observation(now.AddHours(i-count+1),Json("""{"trophies":42}"""))).ToList();
        var estimate=Activity.Estimate(rows,[],now,60);
        Assert.Null(estimate.LastActiveAt);
        Assert.Empty(estimate.Signals);
        Assert.Equal(status,estimate.Status);
    }

    [Fact] public void GapCannotEstablishInactivityAndAbsenceRestartsMembership() {
        var now=DateTimeOffset.UtcNow;
        var roster=Json("""[{"tag":"A","donations":1}]""");
        Observation old=new(now.AddDays(-8),roster), latest=new(now,roster);
        var rows=Activity.Membership([old,latest])["A"];
        Assert.Equal("Unavailable",Activity.Estimate(rows,[],now,60).Status);
        Assert.Single(Activity.Membership([old,new(now.AddDays(-1),Json("[]")),latest])["A"]);
    }

    [Fact] public void SnapshotWithoutRosterKeepsMembershipHistory() {
        var now=DateTimeOffset.UtcNow;
        var roster=Json("""[{"tag":"A","donations":1}]""");
        var rows=Activity.Membership([new(now.AddHours(-2),roster),new(now.AddHours(-1),Json("null")),new(now,roster)])["A"];
        Assert.Equal(2,rows.Count);
    }

    [Fact] public void MergeOnlyCurrentSpellAndCombineSimultaneousSignals() {
        var now=DateTimeOffset.UtcNow;
        List<Observation> rows=[new(now.AddHours(-1),Json("""{"trophies":1}""")),new(now,Json("""{"trophies":2}"""))];
        List<Observation> player=[new(now.AddHours(-2),Json("""{"warStars":1}""")),
            new(now.AddMinutes(-20),Json("""{"warStars":2,"attackWins":1}""")),
            new(now,Json("""{"warStars":2,"attackWins":2}"""))];
        Assert.Equal(["trophies","attackWins"],Activity.Estimate(rows,player,now,60).Signals);
        Assert.Empty(Activity.Estimate([rows[0],new(now,rows[0].Data)],player[..2],now,60).Signals);
    }

    [Fact] public void NewOrUnmeasuredHeroIsNotAnUpgrade() {
        var old=Json("""{"heroes":[{"name":"A","level":1},{"name":"B"}]}""");
        var current=Json("""{"heroes":[{"name":"B","level":2},{"name":"C","level":3},{"name":"A"}]}""");
        Assert.Empty(Activity.Signals(old,current,true));
    }
}
