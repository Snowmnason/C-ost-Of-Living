using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using CostOfLiving.Web.Models;

namespace CostOfLiving.Web.Controllers;

public class HomeController : Controller
{
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy        = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition      = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
    };

    public IActionResult Index()
    {
        return View();
    }

    public IActionResult Profile()
    {
        return View(GetProfileFromSession());
    }

    [HttpPost]
    public IActionResult SaveProfile(int? age, string? sex, string? filingStatus, string? householdType, decimal? contribution401k)
    {
        var profile = new ProfileData
        {
            Age              = age,
            Sex              = sex              ?? string.Empty,
            FilingStatus     = filingStatus     ?? string.Empty,
            HouseholdType    = householdType    ?? string.Empty,
            Contribution401k = contribution401k ?? 0,
        };

        HttpContext.Session.SetString("Profile", JsonSerializer.Serialize(profile, _json));
        return RedirectToAction("Profile");
    }

    private ProfileData GetProfileFromSession()
    {
        var json = HttpContext.Session.GetString("Profile");
        if (string.IsNullOrEmpty(json)) return new ProfileData();
        try { return JsonSerializer.Deserialize<ProfileData>(json, _json) ?? new ProfileData(); }
        catch { return new ProfileData(); }
    }

    public IActionResult Privacy()
    {
        return View();
    }

    public IActionResult Sources()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
