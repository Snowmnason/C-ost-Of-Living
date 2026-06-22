using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;

namespace CostOfLiving.Web.Services;

/// <summary>
/// Loads OEWS occupational wage data and federal/state minimum wages.
/// Mirrors loadOewsStateJobs / loadOewsCountyJobs / loadMinWageData from dataLoader.ts.
/// </summary>
public class WageDataService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<WageDataService> _logger;

    // Sorted list of all unique job titles across all geographies
    private List<JobTitle>? _allTitles;

    // State OEWS: state_fips -> occ_code -> OewsRow
    private Dictionary<string, Dictionary<string, OewsRow>>? _stateJobs;

    // County OEWS: msa_code -> occ_code -> OewsRow
    private Dictionary<string, Dictionary<string, OewsRow>>? _countyJobs;

    // Minimum wage by state_fips
    private Dictionary<string, decimal>? _minWageByFips;

    private readonly object _lock = new();
    private bool _loaded;

    public WageDataService(IWebHostEnvironment env, ILogger<WageDataService> logger)
    {
        _env    = env;
        _logger = logger;
    }

    // ── Public getters ────────────────────────────────────────────────────────

    public IReadOnlyList<JobTitle> GetAllTitles()
    {
        EnsureLoaded();
        return _allTitles!;
    }

    /// <summary>Returns the OEWS wage row for a state and job code, or null if not found.</summary>
    public OewsRow? GetStateJob(string stateFips, string occCode)
    {
        EnsureLoaded();
        if (!_stateJobs!.TryGetValue(stateFips, out var jobs)) return null;
        return jobs.TryGetValue(occCode, out var row) ? row : null;
    }

    /// <summary>Returns the OEWS wage row for a county (by MSA code) and job code, or null.</summary>
    public OewsRow? GetCountyJob(string msaCode, string occCode)
    {
        EnsureLoaded();
        if (!_countyJobs!.TryGetValue(msaCode, out var jobs)) return null;
        return jobs.TryGetValue(occCode, out var row) ? row : null;
    }

    /// <summary>
    /// Returns the hourly wage for the given job, geography, and percentile.
    /// Falls back to null if not found.
    /// </summary>
    public decimal? GetStateHourlyWage(string stateFips, string occCode, string percentile) =>
        GetStateJob(stateFips, occCode)?.GetHourly(percentile);

    public decimal? GetCountyHourlyWage(string msaCode, string occCode, string percentile) =>
        GetCountyJob(msaCode, occCode)?.GetHourly(percentile);

    /// <summary>Returns state minimum wage (defaults to federal $7.25 if not found).</summary>
    public decimal GetMinWage(string stateFips)
    {
        EnsureLoaded();
        return _minWageByFips!.TryGetValue(stateFips, out var w) ? w : 7.25m;
    }

    // ── Loading ───────────────────────────────────────────────────────────────

    private void EnsureLoaded()
    {
        if (_loaded) return;
        lock (_lock)
        {
            if (_loaded) return;
            var cfg = new CsvConfiguration(CultureInfo.InvariantCulture)
                { MissingFieldFound = null, BadDataFound = null };
            _minWageByFips = LoadMinWage(cfg);
            _stateJobs     = LoadOewsState(cfg);
            _countyJobs    = LoadOewsCounty(cfg);
            // Build a unified sorted title list from state jobs
            _allTitles     = _stateJobs
                .SelectMany(kv => kv.Value.Values)
                .GroupBy(r => r.OccCode)
                .Select(g => new JobTitle(g.Key, g.First().OccTitle))
                .OrderBy(t => t.OccTitle)
                .ToList();
            _loaded = true;
        }
    }

    private Dictionary<string, decimal> LoadMinWage(CsvConfiguration cfg)
    {
        var map = new Dictionary<string, decimal>();
        try
        {
            var path = Path.Combine(_env.WebRootPath, "data", "jobs", "FED_MIN_WAGE.csv");
            using var reader = new StreamReader(path);
            using var csv    = new CsvReader(reader, cfg);
            csv.Read(); csv.ReadHeader();
            while (csv.Read())
            {
                var fips = csv.GetField("state_fips")?.Trim() ?? "";
                if (fips == "") continue;
                if (decimal.TryParse(csv.GetField("min_wage"), NumberStyles.Any, CultureInfo.InvariantCulture, out var wage))
                    map[fips] = wage;
            }
        }
        catch (Exception ex) { _logger.LogError(ex, "Failed to load FED_MIN_WAGE.csv"); }
        return map;
    }

    private Dictionary<string, Dictionary<string, OewsRow>> LoadOewsState(CsvConfiguration cfg)
    {
        var result = new Dictionary<string, Dictionary<string, OewsRow>>();
        try
        {
            var path = Path.Combine(_env.WebRootPath, "data", "jobs", "OEWS_STATE_RAW.csv");
            using var reader = new StreamReader(path);
            using var csv    = new CsvReader(reader, cfg);
            csv.Read(); csv.ReadHeader();
            while (csv.Read())
            {
                var fips = csv.GetField("state_fips")?.Trim() ?? "";
                var code = csv.GetField("occ_code")?.Trim() ?? "";
                if (fips == "" || code == "" || code == "00-0000") continue;
                if (!result.TryGetValue(fips, out var jobs))
                    result[fips] = jobs = new Dictionary<string, OewsRow>();
                jobs[code] = ParseOewsRow(csv, code);
            }
        }
        catch (Exception ex) { _logger.LogError(ex, "Failed to load OEWS_STATE_RAW.csv"); }
        return result;
    }

    private Dictionary<string, Dictionary<string, OewsRow>> LoadOewsCounty(CsvConfiguration cfg)
    {
        var result = new Dictionary<string, Dictionary<string, OewsRow>>();
        foreach (var file in new[] { "OEWS_METRO_RAW.csv", "OEWS_NONMETRO_RAW.csv" })
        {
            try
            {
                var path = Path.Combine(_env.WebRootPath, "data", "jobs", file);
                using var reader = new StreamReader(path);
                using var csv    = new CsvReader(reader, cfg);
                csv.Read(); csv.ReadHeader();
                while (csv.Read())
                {
                    var msa  = csv.GetField("msa_code")?.Trim() ?? "";
                    var code = csv.GetField("occ_code")?.Trim() ?? "";
                    if (msa == "" || code == "" || code == "00-0000") continue;
                    if (!result.TryGetValue(msa, out var jobs))
                        result[msa] = jobs = new Dictionary<string, OewsRow>();
                    jobs[code] = ParseOewsRow(csv, code);
                }
            }
            catch (Exception ex) { _logger.LogError(ex, "Failed to load {File}", file); }
        }
        return result;
    }

    private static OewsRow ParseOewsRow(CsvReader csv, string occCode) => new()
    {
        OccCode    = occCode,
        OccTitle   = csv.GetField("occ_title")?.Trim() ?? "",
        HourlyPct10   = ParseHourly(csv.GetField("hourly_pct10")),
        HourlyPct25   = ParseHourly(csv.GetField("hourly_pct25")),
        HourlyMedian  = ParseHourly(csv.GetField("hourly_median")),
        HourlyPct75   = ParseHourly(csv.GetField("hourly_pct75")),
        HourlyPct90   = ParseHourly(csv.GetField("hourly_pct90")),
    };

    private static decimal? ParseHourly(string? val)
    {
        if (string.IsNullOrWhiteSpace(val)) return null;
        var t = val.Trim();
        if (t == "#" || t == "*") return null;
        if (decimal.TryParse(t.Replace(",", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out var d))
            return d;
        return null;
    }
}

public record JobTitle(string OccCode, string OccTitle);

public record OewsRow
{
    public string   OccCode      { get; init; } = "";
    public string   OccTitle     { get; init; } = "";
    public decimal? HourlyPct10  { get; init; }
    public decimal? HourlyPct25  { get; init; }
    public decimal? HourlyMedian { get; init; }
    public decimal? HourlyPct75  { get; init; }
    public decimal? HourlyPct90  { get; init; }

    public decimal? GetHourly(string percentile) => percentile switch
    {
        "pct10"  => HourlyPct10,
        "pct25"  => HourlyPct25,
        "pct75"  => HourlyPct75,
        "pct90"  => HourlyPct90,
        _        => HourlyMedian,
    };
}
