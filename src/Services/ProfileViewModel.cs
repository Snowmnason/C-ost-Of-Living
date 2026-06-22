namespace CostOfLiving.Web.Services;

/// <summary>
/// All household type strings used throughout the application.
/// Must match the values in FoodDataService and HousingDataService.
/// </summary>
public static class HouseholdTypes
{
    public static readonly string[] All =
    [
        "1 Adult, 0 Kids",
        "1 Adult, 1 Kid",
        "1 Adult, 2 Kids",
        "1 Adult, 3 Kids",
        "2 Adults (1 Working), 0 Kids",
        "2 Adults (1 Working), 1 Kid",
        "2 Adults (1 Working), 2 Kids",
        "2 Adults (1 Working), 3 Kids",
        "2 Adults (Both Working), 0 Kids",
        "2 Adults (Both Working), 1 Kid",
        "2 Adults (Both Working), 2 Kids",
        "2 Adults (Both Working), 3 Kids",
    ];
}

/// <summary>
/// Profile data stored in session.  Matches ProfileContext fields in React.
/// </summary>
public class ProfileViewModel
{
    public int?    Age              { get; set; }
    public string  Sex              { get; set; } = "";
    public string  FilingStatus     { get; set; } = "Single";
    public string  HouseholdType    { get; set; } = "1 Adult, 0 Kids";
    public decimal Contribution401k { get; set; } = 0;
}
