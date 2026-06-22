namespace CostOfLiving.Web.Models
{
    public class ProfileData
    {
        public int? Age { get; set; }
        public string Sex { get; set; } = string.Empty;
        public string FilingStatus { get; set; } = string.Empty;
        public string HouseholdType { get; set; } = string.Empty;
        public decimal Contribution401k { get; set; } = 0;
    }
}
