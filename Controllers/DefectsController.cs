using Microsoft.AspNetCore.Mvc;
using DefectDashboard.Models;
using DefectDashboard.Services;

namespace DefectDashboard.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DefectsController : ControllerBase
{
    private readonly DefectRepository _repository;
    private readonly SimilarityService _similarityService;
    private readonly ILogger<DefectsController> _logger;

    public DefectsController(DefectRepository repository, SimilarityService similarityService, ILogger<DefectsController> logger)
    {
        _repository = repository;
        _similarityService = similarityService;
        _logger = logger;
    }

    [HttpGet("aoi-xray")]
    public async Task<IActionResult> GetAoiXrayRepeats()
    {
        try
        {
            var results = await _repository.GetTodaysAoiXrayRepeatsAsync();
            return Ok(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching AOI/X-Ray repeats");
            return StatusCode(500, new { error = "Failed to fetch AOI/X-Ray repeat data." });
        }
    }

    [HttpGet("test-repeats")]
    public async Task<IActionResult> GetTestRepeats()
    {
        try
        {
            var todayDefects = await _repository.GetTodaysTestDefectsAsync();
            var results = new List<TestDefectResult>();

            // Group by Assembly + DefectName to batch Claude API calls
            var groups = todayDefects
                .GroupBy(d => new { d.Assembly, d.DefectName })
                .ToList();

            foreach (var group in groups)
            {
                var historical = await _repository.GetHistoricalTestDefectsAsync(
                    group.Key.Assembly, group.Key.DefectName);

                foreach (var defect in group)
                {
                    var result = new TestDefectResult
                    {
                        Barcode = defect.Barcode,
                        Assembly = defect.Assembly,
                        DefectName = defect.DefectName,
                        LocationID = defect.LocationID,
                        Comment = defect.Comment
                    };

                    if (historical.Count > 0 && !string.IsNullOrWhiteSpace(defect.Comment))
                    {
                        var (similarCount, topMatches) = await _similarityService.AnalyzeSimilarityAsync(
                            defect.Comment, historical);
                        result.SimilarHistoricalCount = similarCount;
                        result.TopMatches = topMatches;
                    }

                    results.Add(result);
                }
            }

            return Ok(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching test repeats");
            return StatusCode(500, new { error = "Failed to fetch test repeat data." });
        }
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary()
    {
        try
        {
            var aoiTask = _repository.GetTodaysAoiXrayRepeatsAsync();
            var testTask = _repository.GetTodaysTestDefectsAsync();
            await Task.WhenAll(aoiTask, testTask);

            var aoiResults = aoiTask.Result;
            var testResults = testTask.Result;

            return Ok(new
            {
                aoiXrayRepeatCount = aoiResults.Count,
                testDefectCount = testResults.Count,
                totalTodayAoiDefects = aoiResults.Sum(r => r.TodayCount),
                date = DateTime.Now.ToString("yyyy-MM-dd")
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching summary");
            return StatusCode(500, new { error = "Failed to fetch summary data." });
        }
    }
}
