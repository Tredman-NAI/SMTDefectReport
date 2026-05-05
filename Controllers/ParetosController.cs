using Microsoft.AspNetCore.Mvc;
using DefectDashboard.Services;

namespace DefectDashboard.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ParetosController : ControllerBase
{
    private readonly ParetoRepository _repository;
    private readonly ILogger<ParetosController> _logger;
    private readonly IHttpClientFactory _httpClientFactory;

    public ParetosController(ParetoRepository repository, ILogger<ParetosController> logger, IHttpClientFactory httpClientFactory)
    {
        _repository = repository;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
    }

    [HttpGet("defects")]
    public async Task<IActionResult> GetDefects([FromQuery] int days = 365)
    {
        try
        {
            days = Math.Clamp(days, 7, 1095);
            var results = await _repository.GetDefectsAsync(days);
            return Ok(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching Pareto defects");
            return StatusCode(500, new { error = "Failed to fetch defect data." });
        }
    }

    [HttpGet("dpmo")]
    public async Task<IActionResult> GetDpmo([FromQuery] int days = 365)
    {
        try
        {
            days = Math.Clamp(days, 7, 1095);
            var results = await _repository.GetDpmoRecordsAsync(days);
            return Ok(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching DPMO data");
            return StatusCode(500, new { error = "Failed to fetch DPMO data." });
        }
    }

    [HttpGet("futurebuilds")]
    public async Task<IActionResult> GetFutureBuilds()
    {
        try
        {
            var results = await _repository.GetFutureBuildsAsync();
            return Ok(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching future builds");
            return StatusCode(500, new { error = "Failed to fetch future builds data." });
        }
    }

    [HttpGet("notes")]
    public async Task<IActionResult> GetNotes()
    {
        try
        {
            var results = await _repository.GetNotesAsync();
            return Ok(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching process notes");
            return StatusCode(500, new { error = "Failed to fetch process notes." });
        }
    }

    [HttpGet("mcab")]
    public async Task<IActionResult> GetMcabIssues()
    {
        try
        {
            var results = await _repository.GetMcabIssuesAsync();
            return Ok(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching MCAB issues");
            return StatusCode(500, new { error = "Failed to fetch MCAB data." });
        }
    }

    [HttpGet("placements")]
    public async Task<IActionResult> GetPlacements([FromQuery] string batch, [FromQuery] string barcode)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(batch) || string.IsNullOrWhiteSpace(barcode))
                return BadRequest(new { error = "batch and barcode are required." });

            var results = await _repository.GetPlacementsAsync(batch, barcode);
            return Ok(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching placements for {Batch}/{Barcode}", batch, barcode);
            return StatusCode(500, new { error = "Failed to fetch placement data." });
        }
    }

    [HttpGet("troubleshoot")]
    public async Task<IActionResult> GetTroubleshootReports()
    {
        try
        {
            var client = _httpClientFactory.CreateClient("OperateEase");
            var response = await client.GetStringAsync("Operator/Troubleshoot");
            return Content(response, "application/json");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching troubleshoot reports");
            return StatusCode(500, new { error = "Failed to fetch troubleshoot data." });
        }
    }

    [HttpGet("troubleshoot/image/{imageId}")]
    public async Task<IActionResult> GetTroubleshootImage(int imageId)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("OperateEase");
            var response = await client.GetStringAsync($"Operator/TroubleShootImage/{imageId}");
            return Content(response, "application/json");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching troubleshoot image {ImageId}", imageId);
            return StatusCode(500, new { error = "Failed to fetch image." });
        }
    }
}
