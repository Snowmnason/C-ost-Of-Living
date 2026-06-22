using System.Text.Json;
using System.Text.Json.Serialization;
using CostOfLiving.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace CostOfLiving.Web.Controllers;

public class CountyController : Controller
{
    private readonly DataLoaderService  _data;
    private readonly WageDataService    _wage;
    private readonly FoodDataService    _food;
    private readonly HousingDataService _housing;

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy   = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public CountyController(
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
        var rows    = _data.GetCountyRows();
        var jobs    = _wage.GetAllTitles()
                          .Select(t => new { occCode = t.OccCode, occTitle = t.OccTitle });
        var profile = GetProfile();
        var states  = rows.Select(row => row.State).Distinct().OrderBy(s => s);

        // Housing map: msaCode -> fmr cost per household type (client switches HH type without roundtrip)
        var housingMap = rows
            .Where(row => row.MsaCode != "")
            .GroupBy(row => row.MsaCode)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    var county = group.First();
                    return HouseholdTypes.All.ToDictionary(
                        householdType => householdType,
                        householdType => _housing.GetFmrCost(county.StateFips, county.CountyCode, householdType));
                });

        // Food map: msaCode -> { householdType -> monthlyCost }
        var foodMap = rows
            .Where(row => row.MsaCode != "")
            .GroupBy(row => row.MsaCode)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    var county = group.First();
                    return HouseholdTypes.All.ToDictionary(
                        householdType => householdType,
                        householdType => _food.GetCountyMonthlyFoodCost(county.MsaCode, householdType));
                });

        ViewData["DataJson"]    = JsonSerializer.Serialize(rows,       _json);
        ViewData["JobsJson"]    = JsonSerializer.Serialize(jobs,       _json);
        ViewData["ProfileJson"] = JsonSerializer.Serialize(profile,    _json);
        ViewData["StatesJson"]  = JsonSerializer.Serialize(states,     _json);
        ViewData["FoodJson"]    = JsonSerializer.Serialize(foodMap,    _json);
        ViewData["HousingJson"] = JsonSerializer.Serialize(housingMap, _json);

        return View();
    }

    /// <summary>
    /// Returns hourly wage percentiles for a given OCC code across all MSA codes.
    /// Response: { "12060": { hourlyMedian, ... }, ... }
    /// </summary>
    [HttpGet]
    public IActionResult JobWages(string occCode)
    {
        if (string.IsNullOrWhiteSpace(occCode)) return Json(new { });
        var counties = _data.GetCountyRows();
        var result = counties
            .Where(county => county.MsaCode != "")
            .GroupBy(county => county.MsaCode)
            .ToDictionary(
                group => group.Key,
                group => _wage.GetCountyJob(group.Key, occCode));
        return Json(result, _json);
    }
}
