using System.Text.Json;
namespace ClashInsights.Api;

public sealed record ActivityEstimate(DateTimeOffset? LastActiveAt, string[] Signals, string Status);
public sealed record Observation(DateTimeOffset At, JsonElement Data);

public static class Activity {
    private static JsonElement Field(JsonElement item, string key) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(key, out var value) ? value : default;
    private static string? Text(JsonElement item, string key) =>
        Field(item,key) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
    private static int? Number(JsonElement item, string key) =>
        Field(item,key) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out var n) ? n : null;

    public static string[] Signals(JsonElement before, JsonElement after, bool player) {
        var signals = new List<string>();
        void Increase(string key) {
            if (Number(after,key) > Number(before,key)) signals.Add(key);
        }
        if (player) {
            Increase("warStars");
            Increase("attackWins");
            foreach (var key in new[] { "achievements", "heroes", "heroEquipment" }) {
                var previous = Field(before,key);
                var current = Field(after,key);
                if (previous.ValueKind != JsonValueKind.Array || current.ValueKind != JsonValueKind.Array) continue;
                var metric = key == "achievements" ? "value" : "level";
                var values = new Dictionary<(string, string?), int>();
                foreach (var item in previous.EnumerateArray())
                    if (Text(item,"name") is string name && Number(item,metric) is int n)
                        values[(name,Text(item,"village"))] = n;
                foreach (var item in current.EnumerateArray())
                    if (Text(item,"name") is string name && values.TryGetValue((name,Text(item,"village")),out var n)
                        && Number(item,metric) > n) {
                        signals.Add(key);
                        break;
                    }
            }
        } else {
            Increase("donations");
            Increase("donationsReceived");
            Increase("trophies");
            Increase("townHallLevel");
            if (Number(before,"builderBaseTrophies") is int old && Number(after,"builderBaseTrophies") is int next && old != next)
                signals.Add("builderBaseTrophies");
            if (Text(before,"name") is string a && Text(after,"name") is string b && a != b) signals.Add("name");
        }
        return signals.ToArray();
    }

    // Inputs are chronological, within the window and limited to the current membership spell.
    public static ActivityEstimate Estimate(List<Observation> roster, List<Observation> player, DateTimeOffset now, int intervalMinutes) {
        if (roster.Count < 2) return new(null, [], "Unavailable");
        var maxGap = TimeSpan.FromMinutes(intervalMinutes * 2);
        var continuousFrom = roster[0].At;
        DateTimeOffset? last = null;
        string[] signals = [];
        void Scan(List<Observation> rows, bool tracked) {
            for (int i=1; i<rows.Count; i++) {
                var previous = rows[i-1];
                var current = rows[i];
                if (!tracked && current.At - previous.At > maxGap) continuousFrom = current.At;
                if (previous.At < roster[0].At || current.At < last) continue;
                var changes = Signals(previous.Data,current.Data,tracked);
                if (changes.Length == 0) continue;
                signals = current.At == last ? [..signals, ..changes] : changes;
                last = current.At;
            }
        }
        Scan(roster,false);
        Scan(player,true);
        var age = now - (last ?? roster[0].At);
        var status = age < TimeSpan.FromDays(3) ? (last.HasValue ? "Active" : "Joined recently")
            : now - roster[^1].At > maxGap ? "Unavailable"
            : age < TimeSpan.FromDays(7) ? "Quiet"
            : now - continuousFrom >= TimeSpan.FromDays(7) ? "Inactive" : "Unavailable";
        return new(last,signals,status);
    }

    public static Dictionary<string,List<Observation>> Membership(IEnumerable<Observation> snapshots) {
        var members = new Dictionary<string,List<Observation>>();
        foreach (var snapshot in snapshots) {
            // A snapshot without a roster says nothing about membership; only an observed list (even empty) does.
            if (snapshot.Data.ValueKind != JsonValueKind.Array) continue;
            var present = new Dictionary<string,List<Observation>>();
            foreach (var member in snapshot.Data.EnumerateArray()) {
                    if (Text(member,"tag") is not string tag || present.ContainsKey(tag)) continue;
                    var history = members.GetValueOrDefault(tag) ?? [];
                    history.Add(new(snapshot.At,member));
                    present[tag] = history;
                }
            members = present;
        }
        return members;
    }
}
