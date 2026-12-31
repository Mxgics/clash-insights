using ClashInsights.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using System.Net;
using System.Text.Json;
namespace ClashInsights.Tests;
public class DatabaseTests {
 [Fact] public async Task PersistentHistoryAndCollectorRecovery() {
  var connection=Environment.GetEnvironmentVariable("CLASH_TEST_CONNECTION");
  Assert.False(string.IsNullOrEmpty(connection),"Run scripts/Test-Local.ps1 to supply the isolated test database connection.");
  var name="clash_test_"+Guid.NewGuid().ToString("N");
  var admin=new NpgsqlConnectionStringBuilder(connection){Database="postgres"};
  await using var control=new NpgsqlConnection(admin.ConnectionString);await control.OpenAsync();
  await using(var create=new NpgsqlCommand("CREATE DATABASE "+name,control))await create.ExecuteNonQueryAsync();
  var testConnection=new NpgsqlConnectionStringBuilder(connection){Database=name}.ConnectionString;
  try {
   var dbOptions=new DbContextOptionsBuilder<InsightDb>().UseNpgsql(testConnection).Options;
   await using(var db=new InsightDb(dbOptions)) {
    await db.Database.MigrateAsync();
    var now=DateTimeOffset.UtcNow;
    // More than the previous shared cap, with an older player that must remain visible.
    db.Snapshots.Add(new(){Source="Live",Kind="player",Tag="#P0Y28",ObservedAt=now.AddDays(-80),Json="{\"name\":\"Older player\",\"trophies\":120}"});
    for(int i=0;i<30240;i++)db.Snapshots.Add(new(){Source="Live",Kind="player",Tag="#P0Y29",ObservedAt=now.AddSeconds(-i),Json="{\"name\":\"Recent player\",\"trophies\":200}"});
    db.Snapshots.Add(new(){Source="Live",Kind="player",Tag="#P0Y2L",ObservedAt=now.AddDays(-100),Json="{\"name\":\"Expired\"}"});
    foreach (var (days, start, state) in new[] { (100,"expired","warEnded"), (4,"first","inWar"), (3,"first","warEnded"), (1,"second","inWar") })
        db.Snapshots.Add(new(){Kind="war",Tag="#Q0Y28",ObservedAt=now.AddDays(-days),
            Json=JsonSerializer.Serialize(new { state, preparationStartTime=start })});
    foreach (var hour in new[] { -4,-3,-2,-1 }) {
        db.Snapshots.Add(new(){Kind="clan",Tag="#Q0Y29",ObservedAt=now.AddHours(hour),
            Json=JsonSerializer.Serialize(new { memberList=new[] { new { tag="#P0Y2Q", donations=hour==-4 ? 1 : 2 } } })});
        db.Snapshots.Add(new(){Kind="player",Tag="#P0Y2Q",ObservedAt=now.AddHours(hour),
            Json=JsonSerializer.Serialize(new { warStars=hour==-1 ? 2 : 1 })});
    }
    // A private player whose tag equals a public clan tag must not be admitted by the clan allowlist.
    db.Snapshots.Add(new(){Kind="player",Tag="#Q0Y29",ObservedAt=now,Json="{\"name\":\"Private collision\",\"warStars\":9}"});
    await db.SaveChangesAsync();
    var clanOnly=await Queries.Summary(db,new(){Mode="Live"},"public",default,new([],["#Q0Y29"]),false);
    Assert.Empty(clanOnly.Players);
    var activity=Assert.Single(Assert.Single(clanOnly.Clans).Members).Activity;
    Assert.Equal(["donations"],activity.Signals);
    Assert.Equal("Active",activity.Status);
    Assert.Equal(now.AddHours(-3).ToUnixTimeSeconds(),activity.LastActiveAt!.Value.ToUnixTimeSeconds());
    var summary=await Queries.Summary(db,new(){Mode="Live"},"test",default);
    Assert.Equal(["warStars"],Assert.Single(Assert.Single(summary.Clans).Members).Activity.Signals);
    var war=Assert.Single(summary.Wars);
    Assert.NotNull(war.Current);
    // Summary does not age-filter; the Live purge removes rows past retention.
    Assert.Equal(["Final","Final"],war.Recent.Select(r=>r.Status));
    Assert.Contains(summary.Players,p=>p.Tag=="#P0Y28");
    Assert.Single((await Queries.History(db,"Live","#P0Y28",90,default))!);
    Assert.Empty((await Queries.History(db,"Live","#P0Y28",7,default))!);
    Assert.Equal(30240,(await Queries.History(db,"Live","#P0Y29",90,default))!.Length);
    // The private war above shares a tag with an allowlisted player.
    var publicSummary=await Queries.Summary(db,new(){Mode="Live"},"public",default,new(["#P0Y29","#Q0Y28"],[]),includeAttempts:false);
    Assert.DoesNotContain(publicSummary.Players,player=>player.Tag=="#P0Y28");
    Assert.Contains(publicSummary.Players,player=>player.Tag=="#P0Y29");
    Assert.Empty(publicSummary.Attempts);
    Assert.Empty(publicSummary.Wars);
    Assert.Null(await Queries.History(db,"Live","#P0Y28",90,default,["#P0Y29"]));
    await DemoData.Seed(db);
    var demo=await Queries.Summary(db,new(){Mode="Demo"},"test",default);
    Assert.Equal(["Active","Inactive","Joined recently","Quiet","Unavailable"],
        Assert.Single(demo.Clans).Members.Select(m=>m.Activity.Status).Distinct().Order(StringComparer.Ordinal));
   }
   // PostgreSQL ownership spans independent connections.
   await using(var a=new NpgsqlConnection(testConnection))await using(var b=new NpgsqlConnection(testConnection)) {
    await a.OpenAsync();await b.OpenAsync();
    await using var ca=new NpgsqlCommand("SELECT pg_try_advisory_lock(739125)",a);
    await using var cb=new NpgsqlCommand("SELECT pg_try_advisory_lock(739125)",b);
    Assert.Equal(true,await ca.ExecuteScalarAsync());Assert.Equal(false,await cb.ExecuteScalarAsync());
    ca.CommandText="SELECT pg_advisory_unlock(739125)";await ca.ExecuteScalarAsync();
   }
   await CheckWarWake(testConnection);
   var handler=new ThrottledHandler();
   await RunCollector(testConnection,handler,false);
   Assert.Equal(1,handler.Calls);
   await RunCollector(testConnection,handler,true);
   Assert.Equal(1,handler.Calls); // restart respects database-wide Retry-After
   await using(var db=new InsightDb(dbOptions)) {
    // Demo rows seeded above are never purged; the collector assertions concern Live data only.
    Assert.False(await db.Snapshots.AnyAsync(s=>s.Source=="Live" && s.Tag=="#P0Y2L"));
    Assert.True(await db.Snapshots.AnyAsync(s=>s.Source=="Live" && s.Tag=="#P0Y28"));
    Assert.Equal("Rate limited",(await db.Attempts.SingleAsync(a=>a.Source=="Live" && a.Kind=="player")).Status);
    Assert.True((await db.Schedules.FindAsync("global"))!.NextEligibleAt>DateTimeOffset.UtcNow.AddMinutes(20));
   }
  } finally {
   NpgsqlConnection.ClearAllPools();
   await using var drop=new NpgsqlCommand("DROP DATABASE "+name+" WITH (FORCE)",control);await drop.ExecuteNonQueryAsync();
  }
 }
 private static ServiceProvider CollectorServices(string connection,HttpMessageHandler handler) {
  var services=new ServiceCollection();services.AddLogging();
  services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Clash:ApiToken","test-only"}}).Build());
  services.AddDbContext<InsightDb>(o=>o.UseNpgsql(connection));
  services.AddTransient(p=>new ClashClient(new HttpClient(handler,false){BaseAddress=new Uri("https://fixture.invalid/")},p.GetRequiredService<IConfiguration>()));
  return services.BuildServiceProvider();
 }
 private sealed class WarHandler(DateTimeOffset end):HttpMessageHandler {
  public int WarCalls;
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct) {
   var json=JsonSerializer.Serialize(new { name="Clan" });
   if(request.RequestUri!.AbsolutePath.EndsWith("/currentwar")) {
    WarCalls++;
    json=JsonSerializer.Serialize(new { state="inWar", endTime=end.ToString("yyyyMMdd'T'HHmmss.fff'Z'") });
   }
   return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(json)});
  }
 }
 private static async Task CheckWarWake(string connection) {
  var end=DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()).AddMinutes(3);
  using var handler=new WarHandler(end);
  using var provider=CollectorServices(connection,handler);
  using var scope=provider.CreateScope();
  var services=scope.ServiceProvider;
  var settings=new TrackingOptions{Mode="Live",ClanTags=["#Q0Y28"],IntervalMinutes=60,RequestSpacingMilliseconds=0};
  using var collector=new Collector(services.GetRequiredService<IServiceScopeFactory>(),Options.Create(settings),new(),services.GetRequiredService<ILogger<Collector>>());
  var before=DateTimeOffset.UtcNow;
  var wait=await collector.Collect(services,settings,default);
  var db=services.GetRequiredService<InsightDb>();
  var war=await db.Schedules.AsNoTracking().SingleAsync(s=>s.Id=="war:#Q0Y28");
  Assert.Equal(end.AddMinutes(2),war.NextEligibleAt);
  Assert.InRange(wait!.Value,war.NextEligibleAt-DateTimeOffset.UtcNow,war.NextEligibleAt-before);
  await collector.Collect(services,settings,default);
  Assert.Equal(1,handler.WarCalls);
  // Simulate reaching the deadline without sleeping for five minutes.
  db.ChangeTracker.Clear();
  war.NextEligibleAt=DateTimeOffset.UtcNow;
  db.Schedules.Update(war);
  await db.SaveChangesAsync();
  await collector.Collect(services,settings,default);
  Assert.Equal(2,handler.WarCalls);
 }
 private static async Task RunCollector(string connection,ThrottledHandler handler,bool restarted) {
  using var provider=CollectorServices(connection,handler);var status=new CollectorStatus();
  using var collector=new Collector(provider.GetRequiredService<IServiceScopeFactory>(),Options.Create(new TrackingOptions{Mode="Live",PlayerTags=["#P0Y28"]}),status,provider.GetRequiredService<ILogger<Collector>>());
  await collector.StartAsync(default);
  using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15));
  while(!(restarted?status.Message.Contains("persisted"):status.Message.Contains("deferred")))await Task.Delay(30,timeout.Token);
  await collector.StopAsync(default);
 }
 private sealed class ThrottledHandler:HttpMessageHandler {
  public int Calls;
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){Calls++;var r=new HttpResponseMessage(HttpStatusCode.TooManyRequests);r.Headers.RetryAfter=new(TimeSpan.FromMinutes(30));return Task.FromResult(r);}
 }
 [Fact]public void MissingRosterCannotInventDepartures(){
  var rows=new List<Snapshot>{new(){Kind="clan",Tag="#P0Y28",ObservedAt=DateTimeOffset.UtcNow.AddHours(-1),Json="{\"name\":\"Clan\",\"memberList\":[{\"tag\":\"#P0Y29\",\"name\":\"Member\"}]}"},new(){Kind="clan",Tag="#P0Y28",ObservedAt=DateTimeOffset.UtcNow,Json="{\"name\":\"Clan\"}"}};
  var clan=Dashboard.Build(rows,[],new(),"").Clans.Single();Assert.Empty(clan.Left);Assert.Null(clan.Points);
 }
 [Fact] public void CapacityIsBounded(){Assert.False(new TrackingOptions{PlayerTags=Enumerable.Repeat("#P0Y28",11).ToArray()}.IsValid());}
 [Fact] public void PublicTagsMustBeTracked(){Assert.False(new TrackingOptions{ClanTags=["#P0Y28"],PublicClanTags=["#P0Y29"]}.IsValid());}
 [Theory][InlineData("[]")][InlineData("{\"error\":\"bad\"}")][InlineData("{\"name\":\"Clan\",\"memberList\":null}")]
 public void MalformedUpstreamIsRejected(string json){using var doc=JsonDocument.Parse(json);Assert.False(ClashClient.ValidPayload(doc.RootElement,"clans/test"));}
}
