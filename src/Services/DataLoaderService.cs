using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;

namespace CostOfLiving.Web.Services;

/// <summary>
/// Assembles fully-populated state and county row DTOs by joining data from
/// UtilityDataService, FoodDataService, HousingDataService, and WageDataService.
///
/// The controller calls GetStateRows() / GetCountyRows() and serializes the result
/// as JSON for the Razor view.  All calculations (net income, totals, etc.) happen
/// client-side in col-calculator.js — exactly matching the React pattern.
/// </summary>
public class DataLoaderService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<DataLoaderService> _logger;
    private readonly UtilityDataService _utility;
    private readonly WageDataService    _wage;

    // Raw normal rows cached after first load
    private List<StateRow>?  _states;
    private List<CountyRow>? _counties;
    private readonly object  _lock = new();

    public DataLoaderService(
        IWebHostEnvironment env,
        ILogger<DataLoaderService> logger,
        UtilityDataService utility,
        WageDataService wage)
    {
        _env     = env;
        _logger  = logger;
        _utility = utility;
        _wage    = wage;
    }

    // ── Public getters ────────────────────────────────────────────────────────

    /// <summary>
    /// Returns all state rows with utility costs populated.
    /// grossIncome is set to state minimum wage × 160.
    /// Food and housing are NOT included here — those depend on the user's
    /// household type and are looked up client-side via the JSON blobs also
    /// passed to the view.
    /// </summary>
    public List<StateRow> GetStateRows()
    {
        EnsureLoaded();
        return _states!;
    }

    public List<CountyRow> GetCountyRows()
    {
        EnsureLoaded();
        return _counties!;
    }

    // ── Loading ───────────────────────────────────────────────────────────────

    private void EnsureLoaded()
    {
        if (_states != null) return;
        lock (_lock)
        {
            if (_states != null) return;
            var cfg = new CsvConfiguration(CultureInfo.InvariantCulture)
                { MissingFieldFound = null, BadDataFound = null };
            _states   = LoadStates(cfg);
            _counties = LoadCounties(cfg);
        }
    }

    private List<StateRow> LoadStates(CsvConfiguration cfg)
    {
        var rows = new List<StateRow>();
        try
        {
            var path = Path.Combine(_env.WebRootPath, "data", "Normals", "State Normal.csv");
            using var reader = new StreamReader(path);
            using var csv    = new CsvReader(reader, cfg);
            csv.Read(); csv.ReadHeader();
            while (csv.Read())
            {
                var state    = csv.GetField("state")?.Trim() ?? "";
                var fips     = csv.GetField("state_fips")?.Trim() ?? "";
                var abbr     = csv.GetField("state_abbr")?.Trim() ?? "";
                if (state == "") continue;

                var minWage      = _wage.GetMinWage(fips);
                var internet     = _utility.GetInternetStats(fips);
                var carBase      = _utility.GetCarInsuranceBaseCost(fips) ?? 0;
                var phone        = _utility.GetPhoneData(fips);

                rows.Add(new StateRow
                {
                    State        = state,
                    StateAbbr    = abbr,
                    StateFips    = fips,
                    Political    = csv.GetField("political")?.Trim() ?? "",
                    GrossIncome  = Math.Round(minWage * 160m, 2),
                    ElectricCost = _utility.GetElectricCost(fips),
                    InternetCost = internet?.Avg,
                    InternetMin  = internet?.Min,
                    InternetMax  = internet?.Max,
                    CarInsuranceBaseCost = carBase > 0 ? carBase : null,
                    CarInsuranceCost     = carBase > 0 ? carBase : null,
                    PhoneCost        = phone?.MonthlyCost,
                    PhoneProvider    = phone?.Provider,
                    PhoneAltProvider = phone?.AltProvider,
                    PhoneAltCost     = phone?.AltCost,
                });
            }
            _logger.LogInformation("Loaded {Count} state rows", rows.Count);
        }
        catch (Exception ex) { _logger.LogError(ex, "Failed to load State Normal.csv"); }
        return rows;
    }

    private List<CountyRow> LoadCounties(CsvConfiguration cfg)
    {
        var rows = new List<CountyRow>();
        try
        {
            var path = Path.Combine(_env.WebRootPath, "data", "Normals", "County Normal.csv");
            using var reader = new StreamReader(path);
            using var csv    = new CsvReader(reader, cfg);
            csv.Read(); csv.ReadHeader();
            while (csv.Read())
            {
                var county   = csv.GetField("county_name")?.Trim() ?? "";
                var fips     = csv.GetField("state_fips")?.Trim() ?? "";
                var abbr     = csv.GetField("state_abbr")?.Trim() ?? "";
                var countyCode = csv.GetField("county_code")?.Trim() ?? "";
                var msaCode  = csv.GetField("msa_code")?.Trim() ?? "";
                if (county == "") continue;

                var minWage  = _wage.GetMinWage(fips);
                var internet = _utility.GetInternetCostByCounty(fips, countyCode);
                var carBase  = _utility.GetCarInsuranceBaseCost(fips) ?? 0;
                var phone    = _utility.GetPhoneData(fips);

                rows.Add(new CountyRow
                {
                    CountyName   = county,
                    State        = csv.GetField("state")?.Trim() ?? "",
                    StateAbbr    = abbr,
                    StateFips    = fips,
                    CountyCode   = countyCode,
                    MsaCode      = msaCode,
                    GrossIncome  = Math.Round(minWage * 160m, 2),
                    ElectricCost = _utility.GetElectricCost(fips),
                    InternetCost = internet,
                    CarInsuranceBaseCost = carBase > 0 ? carBase : null,
                    CarInsuranceCost     = carBase > 0 ? carBase : null,
                    PhoneCost        = phone?.MonthlyCost,
                    PhoneProvider    = phone?.Provider,
                    PhoneAltProvider = phone?.AltProvider,
                    PhoneAltCost     = phone?.AltCost,
                });
            }
            _logger.LogInformation("Loaded {Count} county rows", rows.Count);
        }
        catch (Exception ex) { _logger.LogError(ex, "Failed to load County Normal.csv"); }
        return rows;
    }
}

// ── Row DTOs ──────────────────────────────────────────────────────────────────
// These are serialized to JSON and passed to the Razor view.
// Property names use camelCase via JsonSerializerOptions in the controller.

public record StateRow
{
    public string  State        { get; init; } = "";
    public string  StateAbbr    { get; init; } = "";
    public string  StateFips    { get; init; } = "";
    public string  Political    { get; init; } = "";
    public decimal GrossIncome  { get; init; }
    public decimal? ElectricCost          { get; init; }
    public decimal? InternetCost          { get; init; }
    public decimal? InternetMin           { get; init; }
    public decimal? InternetMax           { get; init; }
    public decimal? CarInsuranceBaseCost  { get; init; }
    public decimal? CarInsuranceCost      { get; init; }
    public decimal? PhoneCost             { get; init; }
    public string?  PhoneProvider         { get; init; }
    public string?  PhoneAltProvider      { get; init; }
    public decimal? PhoneAltCost          { get; init; }
}

public record CountyRow
{
    public string  CountyName   { get; init; } = "";
    public string  State        { get; init; } = "";
    public string  StateAbbr    { get; init; } = "";
    public string  StateFips    { get; init; } = "";
    public string  CountyCode   { get; init; } = "";
    public string  MsaCode      { get; init; } = "";
    public decimal GrossIncome  { get; init; }
    public decimal? ElectricCost         { get; init; }
    public decimal? InternetCost         { get; init; }
    public decimal? CarInsuranceBaseCost { get; init; }
    public decimal? CarInsuranceCost     { get; init; }
    public decimal? PhoneCost            { get; init; }
    public string?  PhoneProvider        { get; init; }
    public string?  PhoneAltProvider     { get; init; }
    public decimal? PhoneAltCost         { get; init; }
}

