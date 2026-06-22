namespace CostOfLiving.Web.Models
{
    public class OewsJobData
    {
        public string OccCode { get; set; } = string.Empty;
        public string OccTitle { get; set; } = string.Empty;
        public decimal? HourlyPct10 { get; set; }
        public decimal? HourlyPct25 { get; set; }
        public decimal? HourlyMedian { get; set; }
        public decimal? HourlyPct75 { get; set; }
        public decimal? HourlyPct90 { get; set; }
    }

    public class OewsJobTitle
    {
        public string OccCode { get; set; } = string.Empty;
        public string OccTitle { get; set; } = string.Empty;
    }

    public class OewsStateResult
    {
        public List<OewsJobTitle> Titles { get; set; } = new();
        public Dictionary<string, Dictionary<string, OewsJobData>> ByStateFips { get; set; } = new();
    }

    public class OewsCountyResult
    {
        public List<OewsJobTitle> Titles { get; set; } = new();
        public Dictionary<string, Dictionary<string, OewsJobData>> ByMsaCode { get; set; } = new();
    }
}
