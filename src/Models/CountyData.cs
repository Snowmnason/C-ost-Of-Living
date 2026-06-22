namespace CostOfLiving.Web.Models
{
    public class CountyData
    {
        public string State { get; set; } = string.Empty;
        public string StateAbbr { get; set; } = string.Empty;
        public string StateFips { get; set; } = string.Empty;
        public string CountyCode { get; set; } = string.Empty;
        public string MsaCode { get; set; } = string.Empty;
        public string CountyName { get; set; } = string.Empty;
        public decimal GrossIncome { get; set; }
        public decimal? InternetCost { get; set; }
        public decimal? ElectricCost { get; set; }
        public decimal? CarInsuranceCost { get; set; }
        public decimal? CarInsuranceBaseCost { get; set; }
        public decimal? PhoneCost { get; set; }
        public string? PhoneProvider { get; set; }
        public string? PhoneAltProvider { get; set; }
        public decimal? PhoneAltCost { get; set; }
        public decimal? FoodCost { get; set; }
    }
}
