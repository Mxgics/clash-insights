using Microsoft.EntityFrameworkCore;
using System.Text.Json;
namespace ClashInsights.Api;
public static class Queries {
 private sealed record ActivityRow(string Kind, string Tag, DateTimeOffset ObservedAt, string? Payload);
 public sealed record PublicScope(IReadOnlyCollection<string> PlayerTags, IReadOnlyCollection<string> ClanTags);
 public static async Task<DashboardView> Summary(InsightDb db, TrackingOptions options, string status, CancellationToken ct, PublicScope? scope=null, bool includeAttempts=true) {
  // Player and clan tags are separate namespaces: a public clan tag must never admit a private player with the same tag.
  var playerTags=scope?.PlayerTags.Select(Tags.Normalize).Distinct(StringComparer.Ordinal).ToArray();
  var clanTags=scope?.ClanTags.Select(Tags.Normalize).Distinct(StringComparer.Ordinal).ToArray();
  var source=db.Snapshots.AsNoTracking().Where(s=>s.Source==options.Mode);
  if(scope is not null) source=source.Where(s=>(s.Kind=="player" && playerTags!.Contains(s.Tag)) || (s.Kind!="player" && clanTags!.Contains(s.Tag)));
  var keys=await source.Select(s=>new {s.Kind,s.Tag}).Distinct().ToListAsync(ct);
  var rows=new List<Snapshot>();
  foreach(var key in keys) {
   if (key.Kind=="war") {
    // Keys already respect the allowlist. Transfer only the latest snapshot per war; Live retention purging bounds the rows.
    rows.AddRange(await db.Snapshots.FromSql($"""
     SELECT DISTINCT ON (COALESCE("Json"->>'preparationStartTime', "Json"->>'endTime'), "Json"->'opponent'->>'tag') *
     FROM "Snapshots"
     WHERE "Source"={options.Mode} AND "Kind"='war' AND "Tag"={key.Tag}
     ORDER BY COALESCE("Json"->>'preparationStartTime', "Json"->>'endTime'), "Json"->'opponent'->>'tag', "ObservedAt" DESC
     """).AsNoTracking().ToListAsync(ct));
   } else {
    rows.AddRange(await source.Where(s=>s.Kind==key.Kind && s.Tag==key.Tag).OrderByDescending(s=>s.ObservedAt).Take(key.Kind=="clan"?2:1).ToListAsync(ct));
   }
  }
  var attemptSource=db.Attempts.AsNoTracking().Where(s=>s.Source==options.Mode);
  if(scope is not null) attemptSource=attemptSource.Where(s=>(s.Kind=="player" && playerTags!.Contains(s.Tag)) || (s.Kind!="player" && clanTags!.Contains(s.Tag)));
  var attempts=includeAttempts?await attemptSource.OrderByDescending(s=>s.At).Take(25).ToListAsync(ct):[];
  var now=DateTimeOffset.UtcNow;
  var dashboard=Dashboard.Build(rows,attempts,options,status,now);
  var clans=dashboard.Clans.Where(c=>c.Members.Length>0).Select(c=>c.Tag).ToArray();
  if(clans.Length==0) return dashboard;
  // Only keys already visible in this summary may contribute private player signals.
  var members=dashboard.Clans.SelectMany(c=>c.Members).Select(m=>m.Tag).ToHashSet();
  var players=dashboard.Players.Select(p=>p.Tag).Where(members.Contains).ToArray();
  var cutoff=now.AddDays(-14);
  var history=await db.Database.SqlQuery<ActivityRow>($"""
   SELECT "Kind", "Tag", "ObservedAt", (CASE WHEN "Kind"='clan' THEN
     CASE WHEN jsonb_typeof("Json"->'memberList')='array' THEN COALESCE((SELECT jsonb_agg(jsonb_build_object(
       'tag',m->'tag','name',m->'name','donations',m->'donations','donationsReceived',m->'donationsReceived',
       'trophies',m->'trophies','builderBaseTrophies',m->'builderBaseTrophies','townHallLevel',m->'townHallLevel'))
      FROM jsonb_array_elements("Json"->'memberList') m),'[]'::jsonb) END
   ELSE jsonb_build_object(
     'warStars',"Json"->'warStars','attackWins',"Json"->'attackWins',
     'achievements',(SELECT jsonb_agg(jsonb_build_object('name',a->'name','village',a->'village','value',a->'value'))
       FROM jsonb_array_elements(CASE WHEN jsonb_typeof("Json"->'achievements')='array' THEN "Json"->'achievements' END) a),
     'heroes',"Json"->'heroes','heroEquipment',"Json"->'heroEquipment')
   END)::text AS "Payload"
   FROM "Snapshots"
   WHERE "Source"={options.Mode} AND "ObservedAt" BETWEEN {cutoff} AND {now}
     AND (("Kind"='clan' AND "Tag"=ANY({clans})) OR ("Kind"='player' AND "Tag"=ANY({players})))
   ORDER BY "ObservedAt"
   """).ToListAsync(ct);
  var observations=history.ToLookup(r=>(r.Kind,r.Tag),r=>new Observation(r.ObservedAt,
      JsonSerializer.Deserialize<JsonElement>(r.Payload ?? "null")));
  foreach(var clan in dashboard.Clans) {
   var roster=Activity.Membership(observations[("clan",clan.Tag)].Where(r=>r.At<=clan.ObservedAt));
   for(int i=0;i<clan.Members.Length;i++) {
    var member=clan.Members[i];
    if(roster.TryGetValue(member.Tag,out var spell))
     clan.Members[i]=member with { Activity=Activity.Estimate(spell,observations[("player",member.Tag)].ToList(),now,options.IntervalMinutes) };
   }
  }
  return dashboard;
 }
 public static async Task<HistoryPoint[]?> History(InsightDb db,string mode,string tag,int days,CancellationToken ct,IReadOnlyCollection<string>? allowedTags=null) {
  tag=Tags.Normalize(tag);
  if(allowedTags is not null && !allowedTags.Select(Tags.Normalize).Contains(tag,StringComparer.Ordinal))return null;
  var cutoff=DateTimeOffset.UtcNow.AddDays(-days);
  var rows=await db.Snapshots.AsNoTracking().Where(s=>s.Source==mode && s.Kind=="player" && s.Tag==tag && s.ObservedAt>=cutoff).OrderBy(s=>s.ObservedAt).ToListAsync(ct);
  return Dashboard.Build(rows,[],new(){Mode=mode},"").Players.FirstOrDefault()?.History ?? [];
 }
}
