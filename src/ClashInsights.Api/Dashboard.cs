using System.Text.Json;
namespace ClashInsights.Api;
public sealed record HistoryPoint(DateTimeOffset At, int? Trophies, int? Donations);
public sealed record PlayerView(string Tag, string Name, int? TownHall, int? Trophies, int? Donations, int? Received, int? TrophyChange, DateTimeOffset ObservedAt, HistoryPoint[] History, string? League, int? BestTrophies, int? BuilderBaseTrophies, int? WarStars);
public sealed record MemberView(string Tag, string Name, string Role, int? Trophies, int? Donations, int? TownHall, int? Received, string? League, int? Rank) {
    public ActivityEstimate Activity { get; init; } = new(null, [], "Unavailable");
}
public sealed record ClanView(string Tag, string Name, int? Level, int? Points, DateTimeOffset ObservedAt, MemberView[] Members, string[] Joined, string[] Left, bool RosterAvailable, bool RosterComparisonAvailable, bool? WarLogPublic, int? WarWins, int? WarWinStreak, string? WarLeague);
public sealed record MemberAttacks(string Tag, string Name, int Used, int Remaining);
public sealed record AttackReport(string Opponent, DateTimeOffset ObservedAt, string Status, int? AttacksPerMember, MemberAttacks[]? Members) {
    public int? Remaining => Members?.Sum(m => m.Remaining);
}
public sealed record WarView(string Tag, string State, string Opponent, int? Stars, int? OpponentStars, int? Attacks, int? TeamSize, DateTimeOffset ObservedAt, AttackReport? Current, AttackReport[] Recent);
public sealed record DashboardView(string Mode, string CollectorStatus, int IntervalMinutes, int RetentionDays, PlayerView[] Players, ClanView[] Clans, WarView[] Wars, Attempt[] Attempts);
public static class Dashboard {
    public static DashboardView Build(List<Snapshot> snapshots, List<Attempt> attempts, TrackingOptions settings, string status, DateTimeOffset? asOf = null) {
        var now = asOf ?? DateTimeOffset.UtcNow;
        var players = snapshots.Where(x => x.Kind == "player").GroupBy(x => x.Tag).Select(group => {
            var rows = group.OrderBy(x => x.ObservedAt).ToArray();
            var latest = rows[^1]; var p = JsonSerializer.Deserialize<JsonElement>(latest.Json);
            var history = rows.Select(x => { var j = JsonSerializer.Deserialize<JsonElement>(x.Json); return new HistoryPoint(x.ObservedAt, Number(j,"trophies"), Number(j,"donations")); }).ToArray();
            return new PlayerView(latest.Tag, Text(p,"name"), Number(p,"townHallLevel"), Number(p,"trophies"), Number(p,"donations"), Number(p,"donationsReceived"), history.Length > 1 ? history[^1].Trophies-history[0].Trophies : null, latest.ObservedAt, history, League(p), Number(p,"bestTrophies"), Number(p,"builderBaseTrophies"), Number(p,"warStars"));
        }).OrderByDescending(x => x.Trophies).ToArray();
        var clans = snapshots.Where(x => x.Kind == "clan").GroupBy(x => x.Tag).Select(group => {
            var rows = group.OrderByDescending(x => x.ObservedAt).ToArray(); var latest = rows[0];
            var j = JsonSerializer.Deserialize<JsonElement>(latest.Json); var members = Members(j);
            var previousJson = rows.Length > 1 ? JsonSerializer.Deserialize<JsonElement>(rows[1].Json) : j;
            var comparable = rows.Length > 1 && Child(j,"memberList").ValueKind == JsonValueKind.Array && Child(previousJson,"memberList").ValueKind == JsonValueKind.Array;
            var previous = comparable ? Members(previousJson) : members;
            return new ClanView(latest.Tag, Text(j,"name"), Number(j,"clanLevel"), Number(j,"clanPoints"), latest.ObservedAt, members,
                members.Where(m => previous.All(p => p.Tag != m.Tag)).Select(m => m.Name).ToArray(),
                previous.Where(m => members.All(p => p.Tag != m.Tag)).Select(m => m.Name).ToArray(), Child(j,"memberList").ValueKind == JsonValueKind.Array, comparable, Boolean(j,"isWarLogPublic"), Number(j,"warWins"), Number(j,"warWinStreak"), OptionalText(Child(j,"warLeague"),"name"));
        }).ToArray();
        var wars = snapshots.Where(x => x.Kind == "war").GroupBy(x => x.Tag).Select(g => {
            var rows = g.OrderByDescending(x => x.ObservedAt)
                .Select(x => (x.ObservedAt, Data: JsonSerializer.Deserialize<JsonElement>(x.Json)))
                .DistinctBy(x => (OptionalText(x.Data,"preparationStartTime") ?? OptionalText(x.Data,"endTime"),
                    OptionalText(Child(x.Data,"opponent"),"tag"))).ToArray();
            var latest = rows[0];
            var j = latest.Data;
            AttackReport? current = null;
            var recent = new List<AttackReport>();
            foreach (var row in rows) {
                var state = Text(row.Data,"state");
                if (state is not ("preparation" or "inWar" or "warEnded")) continue;
                var ended = WarTiming.Parse(OptionalText(row.Data,"endTime")) <= now;
                if (state == "warEnded" || ended || row.ObservedAt != latest.ObservedAt)
                    recent.Add(Report(row.Data, row.ObservedAt, state == "warEnded" ? "Final" : "Incomplete capture"));
                else current = Report(row.Data, row.ObservedAt, "Current");
            }
            var clan = Child(j,"clan"); var opponent = Child(j,"opponent");
            return new WarView(g.Key, Text(j,"state"), Text(opponent,"name"), Number(clan,"stars"), Number(opponent,"stars"), Number(clan,"attacks"), Number(j,"teamSize"), latest.ObservedAt, current, recent.ToArray());
        }).ToArray();
        return new(settings.Mode,status,settings.IntervalMinutes,settings.RetentionDays,players,clans,wars,attempts.ToArray());
    }
    private static AttackReport Report(JsonElement war, DateTimeOffset at, string status) {
        var limit = Number(war,"attacksPerMember");
        var roster = Child(Child(war,"clan"),"members");
        var report = new AttackReport(Text(Child(war,"opponent"),"name"), at, status, limit, null);
        if (limit is not > 0 || roster.ValueKind != JsonValueKind.Array || roster.GetArrayLength() == 0
            || (Number(war,"teamSize") is int size && roster.GetArrayLength() != size)) return report;
        var members = new List<MemberAttacks>();
        foreach (var member in roster.EnumerateArray()) {
            var attacks = Child(member,"attacks");
            if (member.ValueKind != JsonValueKind.Object || attacks.ValueKind is not (JsonValueKind.Array or JsonValueKind.Undefined)) return report;
            // The official API omits attacks for a member who has not attacked. The roster and limit are still required.
            var used = attacks.ValueKind == JsonValueKind.Array ? attacks.GetArrayLength() : 0;
            if (used > limit.Value) return report;
            members.Add(new(Text(member,"tag"), Text(member,"name"), used, limit.Value - used));
        }
        return report with { Members = members.OrderByDescending(m => m.Remaining).ToArray() };
    }
    public static int? DonationDelta(int before, int after) => after < before ? null : after - before;
    private static MemberView[] Members(JsonElement j) => j.TryGetProperty("memberList", out var members) && members.ValueKind == JsonValueKind.Array
        ? members.EnumerateArray().Select(m => new MemberView(Text(m,"tag"), Text(m,"name"), Text(m,"role"), Number(m,"trophies"), Number(m,"donations"), Number(m,"townHallLevel"), Number(m,"donationsReceived"), League(m), Number(m,"clanRank"))).ToArray() : [];
    private static string? League(JsonElement j) => OptionalText(Child(j,"leagueTier"),"name") ?? OptionalText(Child(j,"league"),"name");
    private static string? OptionalText(JsonElement j, string key) { var p=Child(j,key); return p.ValueKind == JsonValueKind.String ? p.GetString() : null; }
    private static bool? Boolean(JsonElement j, string key) => Child(j,key).ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => null };
    private static JsonElement Child(JsonElement j, string key) => j.ValueKind == JsonValueKind.Object && j.TryGetProperty(key,out var p) ? p : default;
    private static string Text(JsonElement j, string key) { var p=Child(j,key); return p.ValueKind == JsonValueKind.String ? p.GetString()! : "Unavailable"; }
    private static int? Number(JsonElement j,string key) { var p=Child(j,key); return p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var n) ? n : null; }
}
