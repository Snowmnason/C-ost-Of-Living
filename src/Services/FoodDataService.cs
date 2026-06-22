using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;

namespace CostOfLiving.Web.Services;

/// <summary>
/// Loads USDA food cost data from CSV files.
/// Mirrors loadFoodStateData / loadFoodCountyData / getFoodCostByHouseholdType from dataLoader.ts.
/// Food values in the CSV are annual totals; divide by 12 for monthly cost.
/// </summary>
public class FoodDataService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<FoodDataService> _logger;

    // state_fips -> column -> annual cost
    private Dictionary<string, FoodCosts>? _byStateFips;
    // msa_code -> column -> annual cost
    private Dictionary<string, FoodCosts>? _byMsaCode;

    private readonly object _lock = new();
    private bool _loaded;

    public FoodDataService(IWebHostEnvironment env, ILogger<FoodDataService> logger)
    {
        _env    = env;
        _logger = logger;
    }

    // ── Public getters ────────────────────────────────────────────────────────

    /// <summary>Returns monthly food cost for the given household type and state FIPS code.</summary>
    public decimal GetStateMonthlyFoodCost(string stateFips, string householdType)
    {
        EnsureLoaded();
        if (!_byStateFips!.TryGetValue(stateFips, out var costs)) return 0;
        return MonthlyFromAnnual(GetColumn(costs, householdType));
    }

    /// <summary>Returns monthly food cost for the given household type and MSA code.</summary>
    public decimal GetCountyMonthlyFoodCost(string msaCode, string householdType)
    {
        EnsureLoaded();
        if (!_byMsaCode!.TryGetValue(msaCode, out var costs)) return 0;
        return MonthlyFromAnnual(GetColumn(costs, householdType));
    }

    // ── Household type -> CSV column mapping ──────────────────────────────────
    // Mirrors mapHouseholdTypeToFoodColumn() from dataLoader.ts

    private static decimal GetColumn(FoodCosts costs, string householdType) => householdType switch
    {
        "1 Adult, 1 Kid"                      => costs.Adult1Children1,
        "1 Adult, 2 Kids"                     => costs.Adult1Children2,
        "1 Adult, 3 Kids"                     => costs.Adult1Children3,
        "2 Adults (1 Working), 0 Kids"        => costs.Adults2Children0,
        "2 Adults (1 Working), 1 Kid"         => costs.Adults2Children1,
        "2 Adults (1 Working), 2 Kids"        => costs.Adults2Children2,
        "2 Adults (1 Working), 3 Kids"        => costs.Adults2Children3,
        "2 Adults (Both Working), 0 Kids"     => costs.Adults2Children0,
        "2 Adults (Both Working), 1 Kid"      => costs.Adults2Children1,
        "2 Adults (Both Working), 2 Kids"     => costs.Adults2Children2,
        "2 Adults (Both Working), 3 Kids"     => costs.Adults2Children3,
        _                                     => costs.Adult1Children0,  // default: 1 Adult, 0 Kids
    };

    private static decimal MonthlyFromAnnual(decimal annual)
        => Math.Round(annual / 12m, 2);

    // ── Loading ───────────────────────────────────────────────────────────────

    private void EnsureLoaded()
    {
        if (_loaded) return;
        lock (_lock)
        {
            if (_loaded) return;
            var cfg = new CsvConfiguration(CultureInfo.InvariantCulture)
                { MissingFieldFound = null, BadDataFound = null };
            _byStateFips = LoadFile(Path.Combine(_env.WebRootPath, "data", "food", "FOOD_STATE_RAW.csv"), "state_fips", cfg);
            _byMsaCode   = LoadFile(Path.Combine(_env.WebRootPath, "data", "food", "FOOD_COUNTY_RAW.csv"), "msa_code", cfg);
            _loaded = true;
        }
    }

    private Dictionary<string, FoodCosts> LoadFile(string path, string keyColumn, CsvConfiguration cfg)
    {
        var map = new Dictionary<string, FoodCosts>();
        try
        {
            using var reader = new StreamReader(path);
            using var csv    = new CsvReader(reader, cfg);
            csv.Read(); csv.ReadHeader();
            while (csv.Read())
            {
                var key = csv.GetField(keyColumn)?.Trim() ?? "";
                if (key == "") continue;
                map[key] = new FoodCosts
                {
                    Adult1Children0  = Parse(csv, "adult_1_children_0"),
                    Adult1Children1  = Parse(csv, "adult_1_children_1"),
                    Adult1Children2  = Parse(csv, "adult_1_children_2"),
                    Adult1Children3  = Parse(csv, "adult_1_children_3"),
                    Adults2Children0 = Parse(csv, "adults_2_children_0"),
                    Adults2Children1 = Parse(csv, "adults_2_children_1"),
                    Adults2Children2 = Parse(csv, "adults_2_children_2"),
                    Adults2Children3 = Parse(csv, "adults_2_children_3"),
                };
            }
        }
        catch (Exception ex) { _logger.LogError(ex, "Failed to load food CSV: {Path}", path); }
        return map;
    }

    private static decimal Parse(CsvReader csv, string col)
        => decimal.TryParse(csv.GetField(col), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
}

public record FoodCosts
{
    public decimal Adult1Children0  { get; init; }
    public decimal Adult1Children1  { get; init; }
    public decimal Adult1Children2  { get; init; }
    public decimal Adult1Children3  { get; init; }
    public decimal Adults2Children0 { get; init; }
    public decimal Adults2Children1 { get; init; }
    public decimal Adults2Children2 { get; init; }
    public decimal Adults2Children3 { get; init; }
}
