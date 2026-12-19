using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Sts2Sim.Core.Entities.Players;
using Sts2Sim.Core.Entities.Relics;
using Sts2Sim.Core.Models;
using Sts2Sim.Core.Models.Relics;

namespace SimRunner;

/// <summary>Live demo 的可选修改项；正式实验传 null，行为与 2026-12-14 官方结果一致。</summary>
public sealed record DemoConfig(string Relic = "none", decimal? StrikeDamage = null);

/// <summary>自定义演示遗物：复刻 StS1 Fasting（每回合 -1 能量，战斗开始 +力量/+敏捷）。
/// StS2 v0.114.0 仓库没有 Fasting 卡，故用 modifier 近似；仅用于 live demo，不是正式实验。</summary>
public sealed class DemoFastingRelic : RelicModel
{
    public decimal StrengthGain { get; set; } = 3m;
    public decimal DexterityGain { get; set; } = 3m;

    public override RelicRarity Rarity => RelicRarity.Starter;
    public override bool ShouldReceiveCombatHooks => true;

    public override decimal ModifyMaxEnergy(Player player, decimal amount) =>
        ReferenceEquals(player, Owner) ? amount - 1m : amount;
}

public sealed record DemoRequest(
    int Energy,
    int Draw,
    string? Relic = null,
    double? StrikeDamage = null,
    int Seeds = 100);

public sealed record DemoSummary(
    int Seeds,
    double HpMean,
    double HpStd,
    double HpQ95,
    double HpMedian,
    int HpMin,
    int HpMax,
    double WinRate,
    double TurnsMean,
    int Deaths,
    int Timeouts);

public sealed record DemoOfficialBaseline(
    string DeckId,
    string EnemyId,
    string Policy,
    int Energy,
    int Draw,
    int Seeds,
    double HpMean,
    double HpQ95,
    double HpMeanCiLo,
    double HpMeanCiHi,
    double HpQ95CiLo,
    double HpQ95CiHi,
    double TurnsMean);

public sealed record DemoSimResponse(
    string CharacterId,
    string DeckId,
    string EnemyId,
    string Policy,
    int Energy,
    int Draw,
    int EffectiveEnergy,
    string Relic,
    decimal StrikeDamage,
    int Seeds,
    DemoSummary Summary,
    int[] HpLosses,
    int[] Turns,
    double ElapsedMs,
    bool Cached,
    DemoOfficialBaseline? OfficialBaseline);

public sealed record DemoMeta(
    string CharacterId,
    string DeckId,
    string EnemyId,
    string Policy,
    int DefaultEnergy,
    int DefaultDraw,
    int DefaultSeeds,
    decimal DefaultStrikeDamage,
    decimal MinStrikeDamage,
    decimal MaxStrikeDamage,
    int MaxTurns,
    string DataVersion,
    IReadOnlyList<string> Relics,
    DemoOfficialBaseline? OfficialBaseline);

public static class DemoServer
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
    };

    private static readonly ConcurrentDictionary<string, DemoSimResponse> Cache = new();
    private static readonly SemaphoreSlim SimLock = new(1, 1);
    private static DemoOfficialBaseline? _officialBaseline;
    private static int _maxTurns = 50;
    private static string _dataVersion = "v0.114.0";

    private const string CharacterId = "ironclad";
    private const string DeckId = "q1_bash";
    private const string EnemyId = "seapunk";
    private const string Policy = "balanced";
    private const int DefaultEnergy = 3;
    private const int DefaultDraw = 5;
    private const int DefaultSeeds = 100;
    private const decimal DefaultStrikeDamage = 6m;
    private const decimal MinStrikeDamage = 4m;
    private const decimal MaxStrikeDamage = 10m;

    private static readonly HashSet<string> ValidRelics = new(StringComparer.OrdinalIgnoreCase)
    {
        "none",
        "philosophers_stone",
        "velvet_choker",
        "fasting",
        "fasting_plus",
    };

    public static int RelicEnergyDelta(string relic) => NormalizeRelic(relic) switch
    {
        "philosophers_stone" => 1,
        "velvet_choker" => 1,
        "fasting" => -1,
        "fasting_plus" => -1,
        _ => 0,
    };

    public static string NormalizeRelic(string? relic)
    {
        string value = string.IsNullOrWhiteSpace(relic)
            ? "none"
            : relic.Trim().ToLowerInvariant().Replace('-', '_').Replace(' ', '_');
        if (!ValidRelics.Contains(value))
        {
            throw new InvalidOperationException($"Unknown relic '{relic}'.");
        }

        return value;
    }

    public static async Task<int> RunAsync(string[] args, int maxTurns)
    {
        _maxTurns = maxTurns;
        string webDir = ResolveWebDir(arg(args, "--web", "code/live-demo"));
        string resultsPath = arg(args, "--results", "results/summary.csv");
        _officialBaseline = TryLoadOfficialBaseline(resultsPath);
        int port = int.Parse(arg(args, "--port", "5173"), CultureInfo.InvariantCulture);
        bool openBrowser = args.Contains("--open", StringComparer.OrdinalIgnoreCase);

        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://localhost:{port}");
        WebApplication app = builder.Build();

        var provider = new PhysicalFileProvider(webDir);
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = provider });
        app.UseStaticFiles(new StaticFileOptions { FileProvider = provider });

        app.MapGet("/api/meta", () =>
        {
            var meta = new DemoMeta(
                CharacterId,
                DeckId,
                EnemyId,
                Policy,
                DefaultEnergy,
                DefaultDraw,
                DefaultSeeds,
                DefaultStrikeDamage,
                MinStrikeDamage,
                MaxStrikeDamage,
                _maxTurns,
                _dataVersion,
                ValidRelics.OrderBy(value => value, StringComparer.Ordinal).ToArray(),
                _officialBaseline);
            return Results.Json(meta, JsonOpts);
        });

        app.MapPost("/api/simulate", async (HttpContext context) =>
        {
            DemoRequest? request;
            try
            {
                request = await JsonSerializer.DeserializeAsync<DemoRequest>(
                    context.Request.Body, JsonOpts);
            }
            catch (JsonException ex)
            {
                return Results.Json(new { error = $"Invalid JSON: {ex.Message}" }, JsonOpts, statusCode: 400);
            }

            if (request is null)
            {
                return Results.Json(new { error = "Empty request body." }, JsonOpts, statusCode: 400);
            }

            try
            {
                DemoSimResponse response = await SimulateAsync(request);
                return Results.Json(response, JsonOpts);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Json(new { error = ex.Message }, JsonOpts, statusCode: 400);
            }
            catch (Exception ex)
            {
                return Results.Json(new { error = ex.Message }, JsonOpts, statusCode: 500);
            }
        });

        Console.WriteLine($"Live demo: http://localhost:{port}");
        Console.WriteLine($"Web root: {webDir}");
        if (_officialBaseline is not null)
        {
            Console.WriteLine(
                $"Official baseline: hp_mean={_officialBaseline.HpMean:0.000}, " +
                $"q95={_officialBaseline.HpQ95:0.###}, turns={_officialBaseline.TurnsMean:0.000}");
        }

        if (openBrowser)
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(600);
                try
                {
                    Process.Start(new ProcessStartInfo($"http://localhost:{port}")
                    {
                        UseShellExecute = true,
                    });
                }
                catch
                {
                    // The printed URL is enough if the browser cannot be launched.
                }
            });
        }

        // Warm JIT and precompute the baseline so the page opens with a cached baseline.
        _ = Task.Run(async () =>
        {
            try
            {
                await SimulateAsync(new DemoRequest(DefaultEnergy, DefaultDraw, "none", null, DefaultSeeds));
            }
            catch
            {
                // Best-effort only; a failed prewarm must not affect the server.
            }
        });

        await app.RunAsync();
        return 0;
    }

    private static async Task<DemoSimResponse> SimulateAsync(DemoRequest request)
    {
        string relic = NormalizeRelic(request.Relic);
        if (request.Energy < 1 || request.Energy > 5)
            throw new InvalidOperationException("energy must be between 1 and 5.");
        if (request.Draw < 1 || request.Draw > 8)
            throw new InvalidOperationException("draw must be between 1 and 8.");
        if (request.Seeds < 10 || request.Seeds > 200)
            throw new InvalidOperationException("seeds must be between 10 and 200.");

        decimal? strikeOverride = null;
        if (request.StrikeDamage.HasValue)
        {
            double raw = request.StrikeDamage.Value;
            if (!double.IsFinite(raw) || raw < 1d || raw > 20d)
                throw new InvalidOperationException("strikeDamage must be between 1 and 20.");
            decimal value = Math.Round((decimal)raw, 2, MidpointRounding.AwayFromZero);
            if (value != DefaultStrikeDamage) strikeOverride = value;
        }

        decimal effectiveStrike = strikeOverride ?? DefaultStrikeDamage;
        string key = string.Create(
            CultureInfo.InvariantCulture,
            $"{request.Energy}|{request.Draw}|{relic}|{effectiveStrike:0.##}|{request.Seeds}");
        if (Cache.TryGetValue(key, out DemoSimResponse? cached))
        {
            return cached with { Cached = true, ElapsedMs = 0 };
        }

        await SimLock.WaitAsync();
        try
        {
            if (Cache.TryGetValue(key, out cached))
            {
                return cached with { Cached = true, ElapsedMs = 0 };
            }

            var spec = new ExperimentSpec(
                0,
                "live_demo",
                "Q1",
                CharacterId,
                DeckId,
                EnemyId,
                Policy,
                request.Energy,
                request.Draw,
                "none",
                "none",
                request.Seeds);
            var demo = new DemoConfig(relic, strikeOverride);

            var stopwatch = Stopwatch.StartNew();
            var hpLosses = new int[request.Seeds];
            var turns = new int[request.Seeds];
            int wins = 0;
            int deaths = 0;
            int timeouts = 0;
            for (int seedNum = 0; seedNum < request.Seeds; seedNum++)
            {
                string seed = $"S{seedNum:D5}";
                RunResult result = await Program.RunOneAsync(spec, seed, _maxTurns, demo);
                hpLosses[seedNum] = result.CombatHpLoss;
                turns[seedNum] = result.Turns;
                if (result.Win) wins++;
                if (result.Death) deaths++;
                if (result.Timeout) timeouts++;
            }

            stopwatch.Stop();
            DemoSummary summary = Summarize(hpLosses, turns, wins, deaths, timeouts);
            int effectiveEnergy = request.Energy + RelicEnergyDelta(relic);
            var response = new DemoSimResponse(
                CharacterId,
                DeckId,
                EnemyId,
                Policy,
                request.Energy,
                request.Draw,
                effectiveEnergy,
                relic,
                effectiveStrike,
                request.Seeds,
                summary,
                hpLosses,
                turns,
                Math.Round(stopwatch.Elapsed.TotalMilliseconds, 1),
                Cached: false,
                _officialBaseline);
            Cache[key] = response;
            return response;
        }
        finally
        {
            SimLock.Release();
        }
    }

    private static DemoSummary Summarize(
        int[] hpLosses,
        int[] turns,
        int wins,
        int deaths,
        int timeouts)
    {
        int n = hpLosses.Length;
        double mean = hpLosses.Average();
        double variance = n > 1
            ? hpLosses.Sum(value => (value - mean) * (value - mean)) / (n - 1)
            : 0d;
        int[] sorted = hpLosses.OrderBy(value => value).ToArray();
        double median = n % 2 == 1
            ? sorted[n / 2]
            : (sorted[n / 2 - 1] + sorted[n / 2]) / 2d;
        return new DemoSummary(
            n,
            Math.Round(mean, 4),
            Math.Round(Math.Sqrt(variance), 4),
            Math.Round(Quantile(sorted, 0.95), 4),
            median,
            sorted[0],
            sorted[^1],
            Math.Round((double)wins / n, 4),
            Math.Round(turns.Average(), 4),
            deaths,
            timeouts);
    }

    private static double Quantile(int[] sorted, double p)
    {
        if (sorted.Length == 0) return 0;
        double position = p * (sorted.Length - 1);
        int lower = (int)Math.Floor(position);
        int upper = (int)Math.Ceiling(position);
        double fraction = position - lower;
        return sorted[lower] + (sorted[upper] - sorted[lower]) * fraction;
    }

    private static DemoOfficialBaseline? TryLoadOfficialBaseline(string path)
    {
        string? resolved = ResolveFile(path, "results/summary.csv");
        if (resolved is null) return null;
        try
        {
            foreach (Dictionary<string, string> row in Program.ReadCsv(resolved))
            {
                if (!string.Equals(row["deck_id"], DeckId, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(row["enemy_id"], EnemyId, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(row["policy"], Policy, StringComparison.OrdinalIgnoreCase)) continue;
                if (row["energy"] != DefaultEnergy.ToString(CultureInfo.InvariantCulture)) continue;
                if (row["draw"] != DefaultDraw.ToString(CultureInfo.InvariantCulture)) continue;
                if (!string.Equals(row["upgrade_variant"], "none", StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(row["tracked_card"], "none", StringComparison.OrdinalIgnoreCase)) continue;
                return new DemoOfficialBaseline(
                    row["deck_id"],
                    row["enemy_id"],
                    row["policy"],
                    DefaultEnergy,
                    DefaultDraw,
                    int.Parse(row["n"], CultureInfo.InvariantCulture),
                    D(row["hp_mean"]),
                    D(row["hp_q95"]),
                    D(row["hp_mean_ci_lo"]),
                    D(row["hp_mean_ci_hi"]),
                    D(row["hp_q95_ci_lo"]),
                    D(row["hp_q95_ci_hi"]),
                    D(row["turns_mean"]));
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private static double D(string value) =>
        double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static string ResolveWebDir(string configured)
    {
        string? resolved = ResolveDirectory(configured, "code/live-demo");
        return resolved ?? throw new InvalidOperationException(
            $"Live demo web directory not found: {configured} (run from the repository root)");
    }

    private static string? ResolveDirectory(string configured, string fallbackRelative)
    {
        string full = Path.GetFullPath(configured);
        if (Directory.Exists(full)) return full;
        string? found = FindUpward(fallbackRelative, directory: true);
        return found;
    }

    private static string? ResolveFile(string configured, string fallbackRelative)
    {
        string full = Path.GetFullPath(configured);
        if (File.Exists(full)) return full;
        return FindUpward(fallbackRelative, directory: false);
    }

    private static string? FindUpward(string relative, bool directory)
    {
        string cwd = Directory.GetCurrentDirectory();
        for (int depth = 0; depth < 6; depth++)
        {
            string candidate = Path.Combine(cwd, relative);
            if (directory ? Directory.Exists(candidate) : File.Exists(candidate))
                return Path.GetFullPath(candidate);
            DirectoryInfo? parent = Directory.GetParent(cwd);
            if (parent is null) break;
            cwd = parent.FullName;
        }

        return null;
    }

    private static string arg(string[] args, string name, string fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        }

        return fallback;
    }
}
