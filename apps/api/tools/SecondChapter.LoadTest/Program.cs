// Pilot-scale load test (M8). No third-party tools: HttpClient, many concurrent virtual members.
//   dotnet run -c Release --project tools/SecondChapter.LoadTest -- <api-url> <tokens-file> [virtualUsers=200] [seconds=120]
// Each virtual member signs in with a seeded token and repeats what the app does on open and while chatting,
// with 1-3 s of think time. Reports p50/p95/p99 per endpoint. Fails (exit 1) if any read p95 >= 400 ms or more
// than 1% of requests fail (CLAUDE.md: API p95 under 400 ms for reads).
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

var api = args.Length > 0 ? args[0].TrimEnd('/') : "http://localhost:8080";
var tokens = File.ReadAllLines(args.Length > 1 ? args[1] : "tokens.txt").Select(l => l.Split(',')).Where(p => p.Length == 2).ToArray();
var users = args.Length > 2 ? int.Parse(args[2]) : 200;
var seconds = args.Length > 3 ? int.Parse(args[3]) : 120;
var samples = new ConcurrentDictionary<string, ConcurrentBag<double>>();
var failures = new ConcurrentDictionary<string, int>();
var handler = new SocketsHttpHandler { MaxConnectionsPerServer = 1000, PooledConnectionLifetime = TimeSpan.FromMinutes(5) };
var stop = DateTime.UtcNow.AddSeconds(seconds);
Console.WriteLine($"Load test: {users} virtual members for {seconds}s against {api} ({tokens.Length} seeded members)");

async Task<HttpResponseMessage?> Call(HttpClient http, string name, Func<Task<HttpResponseMessage>> send)
{
    var sw = Stopwatch.StartNew();
    try
    {
        var r = await send();
        sw.Stop();
        await r.Content.LoadIntoBufferAsync();
        samples.GetOrAdd(name, _ => []).Add(sw.Elapsed.TotalMilliseconds);
        if (!r.IsSuccessStatusCode)
        {
            failures.AddOrUpdate($"{name} {(int)r.StatusCode}", 1, (_, n) => n + 1);
        }

        return r;
    }
    catch (Exception ex)
    {
        failures.AddOrUpdate($"{name} {ex.GetType().Name}", 1, (_, n) => n + 1);
        return null;
    }
}

async Task Member(int vu)
{
    var (id, token) = (tokens[vu % tokens.Length][0], tokens[vu % tokens.Length][1]);
    using var http = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri(api), Timeout = TimeSpan.FromSeconds(10) };
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    var rnd = new Random(vu);
    await Task.Delay(rnd.Next(0, 5000)); // ramp up over 5 s
    var n = 0;
    while (DateTime.UtcNow < stop)
    {
        // App open.
        await Call(http, "GET /v1/me", () => http.GetAsync("/v1/me"));
        await Call(http, "GET /v1/notifications/unread-count", () => http.GetAsync("/v1/notifications/unread-count"));
        var today = await Call(http, "GET /v1/discovery/today", () => http.GetAsync("/v1/discovery/today"));
        await Task.Delay(rnd.Next(1000, 3000));
        var matches = await Call(http, "GET /v1/matches", () => http.GetAsync("/v1/matches"));
        await Call(http, "GET /v1/requests", () => http.GetAsync("/v1/requests?direction=received"));
        await Task.Delay(rnd.Next(1000, 3000));

        // Chat, if matched.
        var matchId = matches is { IsSuccessStatusCode: true }
            ? JsonDocument.Parse(await matches.Content.ReadAsStringAsync()).RootElement.GetProperty("items").EnumerateArray().Select(m => m.GetProperty("id").GetString()).FirstOrDefault()
            : null;
        if (matchId is not null)
        {
            await Call(http, "GET /v1/matches/{id}/messages", () => http.GetAsync($"/v1/matches/{matchId}/messages"));
            if (n % 2 == 0)
            {
                await Call(http, "POST /v1/matches/{id}/messages", () => http.PostAsJsonAsync($"/v1/matches/{matchId}/messages",
                    new { text = $"Load message {n} from {id[..8]}", clientKey = Guid.NewGuid().ToString("N") }));
            }
        }

        // Occasionally: plans screen, a like, notifications.
        if (n % 5 == 0)
        {
            await Call(http, "GET /v1/billing/plans", () => http.GetAsync("/v1/billing/plans"));
            await Call(http, "GET /v1/notifications", () => http.GetAsync("/v1/notifications"));
            var card = today is { IsSuccessStatusCode: true }
                ? JsonDocument.Parse(await today.Content.ReadAsStringAsync()).RootElement.EnumerateArray().Select(c => c.GetProperty("memberId").GetString()).FirstOrDefault()
                : null;
            if (card is not null)
            {
                await Call(http, "POST /v1/discovery/{id}/like", () => http.PostAsync($"/v1/discovery/{card}/like", null));
            }
        }

        n++;
        await Task.Delay(rnd.Next(1000, 3000));
    }
}

var wall = Stopwatch.StartNew();
await Task.WhenAll(Enumerable.Range(0, users).Select(Member));
wall.Stop();

static double P(List<double> sorted, double q) => sorted.Count == 0 ? 0 : sorted[(int)Math.Min(sorted.Count - 1, Math.Ceiling(q * sorted.Count) - 1)];
var total = samples.Values.Sum(b => b.Count);
var failed = failures.Values.Sum();
var ok = true;
Console.WriteLine();
Console.WriteLine($"| Endpoint | Requests | p50 ms | p95 ms | p99 ms | Max ms |");
Console.WriteLine($"| --- | ---: | ---: | ---: | ---: | ---: |");
foreach (var (name, bag) in samples.OrderBy(k => k.Key))
{
    var s = bag.OrderBy(x => x).ToList();
    var p95 = P(s, 0.95);
    var read = name.StartsWith("GET", StringComparison.Ordinal);
    var verdict = read && p95 >= 400 ? " **over 400**" : "";
    ok &= !(read && p95 >= 400);
    Console.WriteLine($"| {name} | {s.Count} | {P(s, 0.5):0} | {p95:0}{verdict} | {P(s, 0.99):0} | {s[^1]:0} |");
}

var reads = samples.Where(k => k.Key.StartsWith("GET", StringComparison.Ordinal)).SelectMany(k => k.Value).OrderBy(x => x).ToList();
Console.WriteLine();
Console.WriteLine($"All reads: p95 {P(reads, 0.95):0} ms. Requests: {total} in {wall.Elapsed.TotalSeconds:0}s ({total / wall.Elapsed.TotalSeconds:0.0}/s). Failed: {failed} ({100.0 * failed / Math.Max(1, total):0.00}%).");
foreach (var (k, v) in failures.OrderByDescending(f => f.Value))
{
    Console.WriteLine($"  failure: {k} x{v}");
}

ok &= failed <= total / 100;
Console.WriteLine(ok ? "RESULT: PASS" : "RESULT: FAIL");
return ok ? 0 : 1;
