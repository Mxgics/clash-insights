using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
namespace ClashInsights.Api;
public static class Queries {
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
  return Dashboard.Build(rows,attempts,options,status);
 }
 public static async Task<HistoryPoint[]?> History(InsightDb db,string mode,string tag,int days,CancellationToken ct,IReadOnlyCollection<string>? allowedTags=null) {
  tag=Tags.Normalize(tag);
  if(allowedTags is not null && !allowedTags.Select(Tags.Normalize).Contains(tag,StringComparer.Ordinal))return null;
  var cutoff=DateTimeOffset.UtcNow.AddDays(-days);
  var rows=await db.Snapshots.AsNoTracking().Where(s=>s.Source==mode && s.Kind=="player" && s.Tag==tag && s.ObservedAt>=cutoff).OrderBy(s=>s.ObservedAt).ToListAsync(ct);
  return Dashboard.Build(rows,[],new(){Mode=mode},"").Players.FirstOrDefault()?.History ?? [];
 }
}
