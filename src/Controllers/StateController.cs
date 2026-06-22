using System.Text.Json;
using System.Text.Json.Serialization;
using CostOfLiving.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace CostOfLiving.Web.Controllers;

public class StateController : Controller
{
    private readonly DataLoaderService _data;
    private readonly WageDataService   _wage;
    private readonly FoodDataService   _food;
    private readonly HousingDataService _housing;

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy        = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition      = JsonIgnoreCondition.WhenWritingNull,
    };

    public StateController(
        DataLoaderService data,
        WageDataService wage,
        FoodDataService food,
        HousingDataService housing)
    {
        _data    = data;
        _wage    = wage;
        _food    = food;
        _housing = housing;
    }

    private ProfileViewModel GetProfile()
    {
        var json = HttpContext.Session.GetString("Profile");
        if (string.IsNullOrEmpty(json)) return new ProfileViewModel();
        try { return JsonSerializer.Deserialize<ProfileViewModel>(json, _json) ?? new ProfileViewModel(); }
        catch { return new ProfileViewModel(); }
    }

    public IActionResult Index()
    {
        var rows    = _data.GetStateRows();
        var jobs    = _wage.GetAllTitles()
                          .Select(t => new { occCode = t.OccCode, occTitle = t.OccTitle });
        var profile = GetProfile();

        // Build per-state food cost map: stateFips -> { householdType -> monthlyCost }
        // We send all household types so the client can switch without a server round-trip
        var foodMap = rows.ToDictionary(
            state => state.StateFips,
            state => HouseholdTypes.All.ToDictionary(
                householdType => householdType,
                householdType => _food.GetStateMonthlyFoodCost(state.StateFips, householdType)));

        // Build housing map: stateFips -> { householdType -> zoriRent }
        // (ZORI doesn't vary by household type, so use same cost for all types)
        var housingMap = rows.ToDictionary(
            state => state.StateFips,
            state => {
                var zoriRent = _housing.GetZoriAvgByStateFips(state.StateFips);
                return HouseholdTypes.All.ToDictionary(
                    householdType => householdType,
                    householdType => zoriRent);
            });

        ViewData["DataJson"]    = JsonSerializer.Serialize(rows,       _json);
        ViewData["JobsJson"]    = JsonSerializer.Serialize(jobs,       _json);
        ViewData["ProfileJson"] = JsonSerializer.Serialize(profile,    _json);
        ViewData["FoodJson"]    = JsonSerializer.Serialize(foodMap,    _json);
        ViewData["HousingJson"] = JsonSerializer.Serialize(housingMap, _json);

        return View();
    }

    /// <summary>
    /// Returns hourly wage percentiles for a given OCC code across all states.
    /// Called via fetch() when the user selects a job in the search bar.
    /// Response: { "01": { hourlyMedian, hourlyPct10, hourlyPct25, hourlyPct75, hourlyPct90 }, ... }
    /// </summary>
    [HttpGet]
    public IActionResult JobWages(string occCode)
    {
        if (string.IsNullOrWhiteSpace(occCode)) return Json(new { });
        var states = _data.GetStateRows();
        var result = states.ToDictionary(
            state => state.StateFips,
            state => _wage.GetStateJob(state.StateFips, occCode));
        return Json(result, _json);
    }
}

