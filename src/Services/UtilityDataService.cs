using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;

namespace CostOfLiving.Web.Services;

/// <summary>
/// Loads electric, internet, phone, and car insurance data from CSV files.
/// Mirrors the loadInternetData / loadElectricData / loadCarInsuranceData / loadPhoneData
/// functions from the React dataLoader.ts.
/// </summary>
public class UtilityDataService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<UtilityDataService> _logger;

    // Per-state caches keyed by state_fips
    private Dictionary<string, decimal>? _electricByFips;
    private Dictionary<string, InternetStateStats>? _internetByFips;
    private Dictionary<string, decimal>? _carInsuranceBaseCostByFips;  // age-25 baseline
    private Dictionary<string, PhoneEntry>? _phoneByFips;

    // Per-county internet cache keyed by "stateFips-countyCode"
    private Dictionary<string, decimal>? _internetByCounty;

    public UtilityDataService(IWebHostEnvironment env, ILogger<UtilityDataService> logger)
    {
        _env = env;
        _logger = logger;
    }

    // ── Public getters ────────────────────────────────────────────────────────

    public decimal? GetElectricCost(string stateFips)
    {
        EnsureLoaded();
        return _electricByFips!.TryGetValue(stateFips, out var v) ? v : null;
    }

    public InternetStateStats? GetInternetStats(string stateFips)
    {
        EnsureLoaded();
        return _internetByFips!.TryGetValue(stateFips, out var v) ? v : null;
    }

    public decimal? GetInternetCostByCounty(string stateFips, string countyCode)
    {
        EnsureLoaded();
        var key = $"{stateFips}-{countyCode}";
        return _internetByCounty!.TryGetValue(key, out var v) ? v : null;
    }

    /// <summary>
    /// Returns the age-25, minimum-coverage baseline car insurance cost for a state.
    /// The caller applies age/gender adjustments on top via CalculateCarInsuranceCost.
    /// </summary>
    public decimal? GetCarInsuranceBaseCost(string stateFips)
    {
        EnsureLoaded();
        return _carInsuranceBaseCostByFips!.TryGetValue(stateFips, out var v) ? v : null;
    }

    public PhoneEntry? GetPhoneData(string stateFips)
    {
        EnsureLoaded();
        return _phoneByFips!.TryGetValue(stateFips, out var v) ? v : null;
    }

    // ── Age/gender car insurance adjustment ──────────────────────────────────
    // Mirrors calculateCarInsuranceCost() from dataLoader.ts

    private static readonly (int Age, decimal AvgPrice, decimal GenderDiff)[] AgePricingTable =
    {
        (16, 457, 41), (17, 381, 39), (18, 330, 31), (19, 230, 22), (20, 207, 18),
        (21, 163, 13), (22, 151, 9),  (23, 139, 8),  (24, 132, 6),  (25, 119, 3),
        (26, 114, 2),  (27, 112, 2),  (28, 110, 1),  (29, 109, 1),  (30, 106, -1),
        (35, 103, -2), (40, 102, -2), (45, 100, -2), (50, 97, -1),  (55, 94, 0),
        (60, 94, 0),   (65, 98, 1),   (70, 104, 2),  (75, 115, 5),  (80, 127, 9),
        (85, 136, 11), (90, 143, 12),
    };

    private static (int Age, decimal AvgPrice, decimal GenderDiff) GetAgeBucket(int? age)
    {
        int a = age ?? 25;
        a = Math.Clamp(a, 16, 90);
        var best = AgePricingTable[9]; // age 25 default
        foreach (var entry in AgePricingTable)
        {
            if (entry.Age <= a) best = entry;
            else break;
        }
        return best;
    }

    public decimal CalculateCarInsuranceCost(decimal baseCost, int? age, string? sex)
    {
        if (baseCost == 0) return 0;
        var bucket = GetAgeBucket(age);
        var age25 = AgePricingTable[9];
        decimal ageAdjPct = (bucket.AvgPrice - age25.AvgPrice) / age25.AvgPrice;
        decimal adjusted = baseCost * (1 + ageAdjPct);
        if (sex == "Female") adjusted += bucket.GenderDiff;
        return Math.Round(adjusted, 2);
    }

    // ── Loading ───────────────────────────────────────────────────────────────

    private readonly object _lock = new();
    private bool _loaded;

    private void EnsureLoaded()
    {
        if (_loaded) return;
        lock (_lock)
        {
            if (_loaded) return;
            LoadAll();
            _loaded = true;
        }
    }

    private void LoadAll()
    {
        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            { MissingFieldFound = null, BadDataFound = null };

        _electricByFips      = LoadElectric(config);
        (_internetByFips, _internetByCounty) = LoadInternet(config);
        _carInsuranceBaseCostByFips = LoadCarInsurance(config);
        _phoneByFips         = LoadPhone(config);
    }

    private Dictionary<string, decimal> LoadElectric(CsvConfiguration cfg)
    {
        var map = new Dictionary<string, decimal>();
        try
        {
            var path = Path.Combine(_env.WebRootPath, "data", "utilz", "ELECTRIC_RAW.csv");
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, cfg);
            csv.Read(); csv.ReadHeader();
            while (csv.Read())
            {
                var fips = csv.GetField("state_fips")?.Trim() ?? "";
                if (fips == "") continue;
                if (decimal.TryParse(csv.GetField("average_monthly_bill"), NumberStyles.Any, CultureInfo.InvariantCulture, out var cost))
                    map[fips] = cost;
            }
        }
        catch (Exception ex) { _logger.LogError(ex, "Failed to load ELECTRIC_RAW.csv"); }
        return map;
    }

    private (Dictionary<string, InternetStateStats> byState, Dictionary<string, decimal> byCounty) LoadInternet(CsvConfiguration cfg)
    {
        var stateTotals = new Dictionary<string, (decimal total, int count, decimal min, decimal max)>();
        var countyMap   = new Dictionary<string, decimal>();
        try
        {
            var path = Path.Combine(_env.WebRootPath, "data", "utilz", "TELECOM_INTERNET_RAW.csv");
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, cfg);
            csv.Read(); csv.ReadHeader();
            while (csv.Read())
            {
                var fips   = csv.GetField("state_fips")?.Trim() ?? "";
                var county = csv.GetField("county_code")?.Trim() ?? "";
                if (fips == "") continue;

                if (!decimal.TryParse(csv.GetField("county_lowest_cost"), NumberStyles.Any, CultureInfo.InvariantCulture, out var cost))
                    cost = 0;

                // County map
                if (county != "") countyMap[$"{fips}-{county}"] = cost;

                // State aggregation
                if (!stateTotals.TryGetValue(fips, out var acc))
                    acc = (0, 0, decimal.MaxValue, decimal.MinValue);
                stateTotals[fips] = (acc.total + cost, acc.count + 1,
                                     Math.Min(acc.min, cost), Math.Max(acc.max, cost));
            }
        }
        catch (Exception ex) { _logger.LogError(ex, "Failed to load TELECOM_INTERNET_RAW.csv"); }

        var byState = stateTotals.ToDictionary(
            kv => kv.Key,
            kv => new InternetStateStats
            {
                Avg = kv.Value.count > 0 ? Math.Round(kv.Value.total / kv.Value.count, 2) : 0,
                Min = kv.Value.min == decimal.MaxValue ? 0 : Math.Round(kv.Value.min, 2),
                Max = kv.Value.max == decimal.MinValue ? 0 : Math.Round(kv.Value.max, 2),
            });
        return (byState, countyMap);
    }

    private Dictionary<string, decimal> LoadCarInsurance(CsvConfiguration cfg)
    {
        var map = new Dictionary<string, decimal>();
        try
        {
            var path = Path.Combine(_env.WebRootPath, "data", "utilz", "CAR_INSURANCE_RAW.csv");
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, cfg);
            csv.Read(); csv.ReadHeader();
            while (csv.Read())
            {
                var fips     = csv.GetField("state_fips")?.Trim() ?? "";
                var ageGroup = csv.GetField("age_group")?.Trim() ?? "";
                if (fips == "" || ageGroup != "25") continue; // baseline: age 25
                if (decimal.TryParse(csv.GetField("minimum_coverage"), NumberStyles.Any, CultureInfo.InvariantCulture, out var cost))
                    map[fips] = cost;
            }
        }
        catch (Exception ex) { _logger.LogError(ex, "Failed to load CAR_INSURANCE_RAW.csv"); }
        return map;
    }

    private Dictionary<string, PhoneEntry> LoadPhone(CsvConfiguration cfg)
    {
        var map = new Dictionary<string, PhoneEntry>();
        try
        {
            var path = Path.Combine(_env.WebRootPath, "data", "utilz", "TELECOM_PHONE_RAW.csv");
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, cfg);
            csv.Read(); csv.ReadHeader();
            while (csv.Read())
            {
                var fips      = csv.GetField("state_fips")?.Trim() ?? "";
                var lineCount = csv.GetField("line_count")?.Trim() ?? "";
                if (fips == "" || lineCount != "1") continue; // 1-line plan as default
                map[fips] = new PhoneEntry
                {
                    Provider    = csv.GetField("provider_name")?.Trim() ?? "",
                    MonthlyCost = decimal.TryParse(csv.GetField("monthly_cost"), NumberStyles.Any, CultureInfo.InvariantCulture, out var c) ? c : 0,
                    AltProvider = csv.GetField("alternative_provider_name")?.Trim() ?? "",
                    AltCost     = decimal.TryParse(csv.GetField("alternative_monthly_cost"), NumberStyles.Any, CultureInfo.InvariantCulture, out var ac) ? ac : 0,
                };
            }
        }
        catch (Exception ex) { _logger.LogError(ex, "Failed to load TELECOM_PHONE_RAW.csv"); }
        return map;
    }
}

public record InternetStateStats
{
    public decimal Avg { get; init; }
    public decimal Min { get; init; }
    public decimal Max { get; init; }
}

public record PhoneEntry
{
    public string  Provider    { get; init; } = "";
    public decimal MonthlyCost { get; init; }
    public string  AltProvider { get; init; } = "";
    public decimal AltCost     { get; init; }
}
