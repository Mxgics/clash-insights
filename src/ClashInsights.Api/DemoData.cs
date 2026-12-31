using System.Text.Json;
using Microsoft.EntityFrameworkCore;
namespace ClashInsights.Api;
public static class DemoData {
    public static async Task Seed(InsightDb db) {
        if (await db.Snapshots.AnyAsync(x => x.Source == "Demo")) return;
        var names = new[] { "Zach", "Ember", "Atlas", "Nova", "Scout", "Oak" };
        var tags = new[] { "#P0Y28", "#P0Y29", "#P0Y2L", "#P0Y2Q", "#P0Y2G", "#P0Y2R" };
        var now = DateTimeOffset.UtcNow;
        static int Progress(int i, int hour) => i switch { 2 => Math.Min(hour,235), 3 => Math.Min(hour,135), 4 => 0, _ => hour };
        for (var day = 0; day < 336; day++) {
            var at = now.AddHours(day-335);
            if (day is >= 110 and <= 115) continue;
            for (var i=0; i<names.Length; i++) db.Snapshots.Add(new() { Source="Demo", Kind="player", Tag=tags[i], ObservedAt=at,
                Json=JsonSerializer.Serialize(new { tag=tags[i],name=names[i],townHallLevel=16-i/2,trophies=4200-i*310+Progress(i,day)*(14-i),donations=100+i*42+Progress(i,day)*37,donationsReceived=120+Progress(i,day)*8 }) });
            var count = day < 310 ? 4 : day < 335 ? 5 : 6;
            db.Snapshots.Add(new() { Source="Demo", Kind="clan",Tag="#Q0Y28",ObservedAt=at,Json=JsonSerializer.Serialize(new {
                tag="#Q0Y28", name="The Night Watch",clanLevel=21,clanPoints=38240+day*80,
                memberList=Enumerable.Range(0,count).Select(i => new { tag=tags[i],name=names[i],role=i==0?"leader":"member",trophies=4200-i*310+Progress(i,day)*(14-i),donations=100+i*42+Progress(i,day)*37 }) }) });
        }
        foreach (var final in new[] { false, true }) {
            var at = final ? now.AddDays(-2) : now;
            var members = Enumerable.Range(0, 5).Select(i => new {
                tag=tags[i], name=names[i], attacks=Enumerable.Repeat(new {}, i == 4 ? 0 : final ? 2 : 1)
            }).ToArray();
            db.Snapshots.Add(new() { Source="Demo", Kind="war", Tag="#Q0Y28", ObservedAt=at,
                Json=JsonSerializer.Serialize(new {
                    state=final ? "warEnded" : "inWar", teamSize=5, attacksPerMember=2,
                    preparationStartTime=at.AddDays(-1).ToString("yyyyMMdd'T'HHmmss.fff'Z'"),
                    clan=new { stars=final ? 14 : 9, attacks=members.Sum(m => m.attacks.Count()), members },
                    opponent=new { name=final ? "Storm Guard" : "Iron Wolves", stars=8 }
                }) });
        }
        db.Attempts.Add(new() { Source="Demo",Kind="fixture",Tag="Demo",At=now,Status="Synthetic sample data seeded" });
        await db.SaveChangesAsync();
    }
}
