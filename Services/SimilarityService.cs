using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using DefectDashboard.Models;

namespace DefectDashboard.Services;

public class SimilarityService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _model;
    private readonly ILogger<SimilarityService> _logger;

    public SimilarityService(IConfiguration configuration, IHttpClientFactory httpClientFactory, ILogger<SimilarityService> logger)
    {
        _httpClient = httpClientFactory.CreateClient();
        _apiKey = configuration["ClaudeApi:ApiKey"]
            ?? throw new InvalidOperationException("ClaudeApi:ApiKey not configured.");
        _model = configuration["ClaudeApi:Model"] ?? "claude-sonnet-4-5-20250929";
        _logger = logger;
    }

    public async Task<(int similarCount, List<SimilarMatch> topMatches)> AnalyzeSimilarityAsync(
        string todayComment,
        List<HistoricalTestDefect> historicalDefects)
    {
        if (string.IsNullOrWhiteSpace(todayComment) || historicalDefects.Count == 0)
            return (0, new List<SimilarMatch>());

        var historicalLines = historicalDefects.Select((h, i) =>
            $"[{i}] Barcode: {h.Barcode} | Date: {h.CurrentTime:yyyy-MM-dd} | Comment: {h.Comment}"
        );

        var prompt = $@"You are analyzing manufacturing defect comments to find repeat failures.

Today's defect comment:
""{todayComment}""

Historical defect comments (past year):
{string.Join("\n", historicalLines)}

Identify which historical comments describe a similar failure to today's comment. Consider the failure mode, symptoms, and root cause — not just keyword overlap.

Respond in this exact JSON format and nothing else:
{{
  ""similarCount"": <number of similar matches>,
  ""topMatches"": [
    {{
      ""index"": <index number from the list>,
      ""confidence"": ""high"" | ""medium"" | ""low""
    }}
  ]
}}

Return up to 3 top matches sorted by confidence (high first). If no matches are similar, return similarCount 0 and empty topMatches array.";

        var requestBody = new
        {
            model = _model,
            max_tokens = 512,
            messages = new[]
            {
                new { role = "user", content = prompt }
            }
        };

        var json = JsonSerializer.Serialize(requestBody);
        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("x-api-key", _apiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");

        try
        {
            var response = await _httpClient.SendAsync(request);
            var responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Claude API error {StatusCode}: {Body}", response.StatusCode, responseBody);
                return (0, new List<SimilarMatch>());
            }

            using var doc = JsonDocument.Parse(responseBody);
            var textContent = doc.RootElement
                .GetProperty("content")[0]
                .GetProperty("text")
                .GetString() ?? "";

            // Extract JSON from the response (handle possible markdown code blocks)
            var jsonStart = textContent.IndexOf('{');
            var jsonEnd = textContent.LastIndexOf('}');
            if (jsonStart < 0 || jsonEnd < 0)
                return (0, new List<SimilarMatch>());

            var resultJson = textContent[jsonStart..(jsonEnd + 1)];
            using var resultDoc = JsonDocument.Parse(resultJson);
            var root = resultDoc.RootElement;

            var similarCount = root.GetProperty("similarCount").GetInt32();
            var topMatches = new List<SimilarMatch>();

            if (root.TryGetProperty("topMatches", out var matchesArray))
            {
                foreach (var match in matchesArray.EnumerateArray())
                {
                    var index = match.GetProperty("index").GetInt32();
                    var confidence = match.GetProperty("confidence").GetString() ?? "low";

                    if (index >= 0 && index < historicalDefects.Count)
                    {
                        var hist = historicalDefects[index];
                        topMatches.Add(new SimilarMatch
                        {
                            Barcode = hist.Barcode,
                            Date = hist.CurrentTime,
                            Comment = hist.Comment,
                            Confidence = confidence
                        });
                    }
                }
            }

            return (similarCount, topMatches);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling Claude API for similarity analysis");
            return (0, new List<SimilarMatch>());
        }
    }
}
