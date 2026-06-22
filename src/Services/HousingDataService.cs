using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;

namespace CostOfLiving.Web.Services;

/// <summary>
/// Loads housing cost data from ZORI (Zillow rent index) and HUD FMR CSV files.
/// Mirrors loadZoriHousingByState / loadHugFmrData / getHugFmrCost from dataLoader.ts.
/// </summary>
public class HousingDataService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<HousingDataService> _logger;

    // Average ZORI rent by state_fips (average of all county values for that state)
    private Dictionary<string, decimal>? _zoriByStateFips;

    // HUD FMR by "stateFips-countyCode"
    private Dictionary<string, FmrRow>? _fmrByKey;

    private readonly object _lock = new();
    private bool _loaded;

    // The date column to use from the ZORI CSV — must match the React ZORI_DATE_COL
    private const string ZoriDateCol = "3/31/2026";

    public HousingDataService(IWebHostEnvironment env, ILogger<HousingDataService> logger)
    {
        _env    = env;
        _logger = logger;
    }

    // ── Public getters ────────────────────────────────────────────────────────

    /// <summary>Returns average ZORI rent for a state (used for both state and county views).</summary>
    public decimal? GetZoriAvgByStateFips(string stateFips)
    {
        EnsureLoaded();
        return _zoriByStateFips!.TryGetValue(stateFips, out var v) ? v : null;
    }

    /// <summary>
    /// Returns HUD Fair Market Rent for a county, adjusted by household type.
    /// Mirrors getHugFmrCost() from dataLoader.ts.
    /// </summary>
    public decimal? GetFmrCost(string stateFips, string countyCode, string householdType)
    {
        EnsureLoaded();
        var key = $"{stateFips.PadLeft(2, '0')}-{countyCode.PadLeft(3, '0')}";
        if (!_fmrByKey!.TryGetValue(key, out var row)) return null;
        return householdType switch
        {
            "1 Adult, 0 Kids"                  => row.Fmr0,
            "1 Adult, 1 Kid"                   => row.Fmr1,
            "1 Adult, 2 Kids"                  => row.Fmr2,
            "1 Adult, 3 Kids"                  => row.Fmr3,
            "2 Adults (1 Working), 0 Kids"     => row.Fmr1,
            "2 Adults (1 Working), 1 Kid"      => row.Fmr2,
            "2 Adults (1 Working), 2 Kids"     => row.Fmr3,
            "2 Adults (1 Working), 3 Kids"     => row.Fmr4,
            "2 Adults (Both Working), 0 Kids"  => row.Fmr1,
            "2 Adults (Both Working), 1 Kid"   => row.Fmr2,
            "2 Adults (Both Working), 2 Kids"  => row.Fmr3,
            "2 Adults (Both Working), 3 Kids"  => row.Fmr4,
            _                                  => row.Fmr0,
        };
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
            _zoriByStateFips = LoadZori(cfg);
            _fmrByKey        = LoadFmr(cfg);
            _loaded = true;
        }
    }

    private Dictionary<string, decimal> LoadZori(CsvConfiguration cfg)
    {
        var totals = new Dictionary<string, (decimal sum, int count)>();
        try
        {
            var path = Path.Combine(_env.WebRootPath, "data", "home", "ZORI_MULTI_COUNTY_RAW.csv");
            using var reader = new StreamReader(path);
            using var csv    = new CsvReader(reader, cfg);
            csv.Read(); csv.ReadHeader();
            while (csv.Read())
            {
                var fips = csv.GetField("state_fips")?.Trim().PadLeft(2, '0') ?? "";
                if (fips == "") continue;
                var raw = csv.GetField(ZoriDateCol)?.Trim() ?? "";
                if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var val) || val <= 0)
                    continue;
                var (sum, count) = totals.GetValueOrDefault(fips, (0, 0));
                totals[fips] = (sum + val, count + 1);
            }
        }
        catch (Exception ex) { _logger.LogError(ex, "Failed to load ZORI_MULTI_COUNTY_RAW.csv"); }

        return totals.ToDictionary(
            kv => kv.Key,
            kv => Math.Round(kv.Value.sum / kv.Value.count, 2));
    }

    private Dictionary<string, FmrRow> LoadFmr(CsvConfiguration cfg)
    {
        var map = new Dictionary<string, FmrRow>();
        try
        {
            var path = Path.Combine(_env.WebRootPath, "data", "home", "HUG_FMR_COUNTY_RAW.csv");
            using var reader = new StreamReader(path);
            using var csv    = new CsvReader(reader, cfg);
            csv.Read(); csv.ReadHeader();
            while (csv.Read())
            {
                var fips   = csv.GetField("state_fips")?.Trim().PadLeft(2, '0') ?? "";
                var county = csv.GetField("county_code")?.Trim().PadLeft(3, '0') ?? "";
                if (fips == "" || county == "") continue;
                map[$"{fips}-{county}"] = new FmrRow
                {
                    Fmr0 = Parse(csv, "fmr_0"),
                    Fmr1 = Parse(csv, "fmr_1"),
                    Fmr2 = Parse(csv, "fmr_2"),
                    Fmr3 = Parse(csv, "fmr_3"),
                    Fmr4 = Parse(csv, "fmr_4"),
                };
            }
        }
        catch (Exception ex) { _logger.LogError(ex, "Failed to load HUG_FMR_COUNTY_RAW.csv"); }
        return map;
    }

    private static decimal Parse(CsvReader csv, string col)
        => decimal.TryParse(csv.GetField(col), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
}

public record FmrRow
{
    public decimal Fmr0 { get; init; }
    public decimal Fmr1 { get; init; }
    public decimal Fmr2 { get; init; }
    public decimal Fmr3 { get; init; }
    public decimal Fmr4 { get; init; }
}
