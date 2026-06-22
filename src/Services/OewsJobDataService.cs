using CostOfLiving.Web.Models;
using CsvHelper;
using System.Globalization;

namespace CostOfLiving.Web.Services
{
    public class OewsJobDataService
    {
        private readonly IWebHostEnvironment _hostEnvironment;
        private Dictionary<string, Dictionary<string, OewsJobData>>? _stateJobsByFips;
        private Dictionary<string, List<OewsJobData>>? _jobsByState;
        private List<OewsJobTitle>? _allJobTitles;

        public OewsJobDataService(IWebHostEnvironment hostEnvironment)
        {
            _hostEnvironment = hostEnvironment;
        }

        public async Task<Dictionary<string, Dictionary<string, OewsJobData>>> GetStateJobsAsync()
        {
            if (_stateJobsByFips != null)
                return _stateJobsByFips;

            _stateJobsByFips = new();
            var csvPath = Path.Combine(_hostEnvironment.WebRootPath, "data", "jobs", "OEWS_STATE_RAW.csv");

            if (!File.Exists(csvPath))
            {
                return _stateJobsByFips;
            }

            using (var reader = new StreamReader(csvPath))
            using (var csv = new CsvReader(reader, CultureInfo.InvariantCulture))
            {
                csv.Read();
                csv.ReadHeader();

                while (csv.Read())
                {
                    var stateFips = csv.GetField("state_fips") ?? "";
                    var occCode = csv.GetField("occ_code") ?? "";
                    var occTitle = csv.GetField("occ_title") ?? "";
                    
                    if (!decimal.TryParse(csv.GetField("hourly_pct10") ?? "0", out var pct10))
                        pct10 = 0;
                    if (!decimal.TryParse(csv.GetField("hourly_pct25") ?? "0", out var pct25))
                        pct25 = 0;
                    if (!decimal.TryParse(csv.GetField("hourly_median") ?? "0", out var median))
                        median = 0;
                    if (!decimal.TryParse(csv.GetField("hourly_pct75") ?? "0", out var pct75))
                        pct75 = 0;
                    if (!decimal.TryParse(csv.GetField("hourly_pct90") ?? "0", out var pct90))
                        pct90 = 0;

                    var jobData = new OewsJobData
                    {
                        OccCode = occCode,
                        OccTitle = occTitle,
                        HourlyPct10 = pct10,
                        HourlyPct25 = pct25,
                        HourlyMedian = median,
                        HourlyPct75 = pct75,
                        HourlyPct90 = pct90
                    };

                    if (!_stateJobsByFips.ContainsKey(stateFips))
                    {
                        _stateJobsByFips[stateFips] = new();
                    }

                    _stateJobsByFips[stateFips][occCode] = jobData;
                }
            }

            return _stateJobsByFips;
        }

        public async Task<Dictionary<string, List<OewsJobData>>> GetJobsByStateAsync()
        {
            if (_jobsByState != null)
                return _jobsByState;

            var stateJobs = await GetStateJobsAsync();
            _jobsByState = new();

            foreach (var (stateFips, jobs) in stateJobs)
            {
                var distinctJobs = jobs.Values
                    .GroupBy(j => j.OccCode)
                    .Select(g => g.First())
                    .ToList();

                _jobsByState[stateFips] = distinctJobs;
            }

            return _jobsByState;
        }

        public async Task<List<OewsJobTitle>> GetAllJobTitlesAsync()
        {
            if (_allJobTitles != null)
                return _allJobTitles;

            _allJobTitles = new();
            var stateJobs = await GetStateJobsAsync();

            var uniqueJobs = stateJobs.Values
                .SelectMany(dict => dict.Values)
                .GroupBy(j => j.OccCode)
                .Select(g => new OewsJobTitle
                {
                    OccCode = g.Key,
                    OccTitle = g.First().OccTitle
                })
                .OrderBy(j => j.OccTitle)
                .ToList();

            _allJobTitles = uniqueJobs;
            return _allJobTitles;
        }

        public async Task<OewsJobData?> GetJobByStateAndCodeAsync(string stateFips, string occCode)
        {
            var jobs = await GetStateJobsAsync();
            if (jobs.TryGetValue(stateFips, out var stateJobs) && stateJobs.TryGetValue(occCode, out var job))
            {
                return job;
            }

            return null;
        }
    }
}
