namespace DefectDashboard.Models;

public class TestDefectResult
{
    public string Barcode { get; set; } = "";
    public string Assembly { get; set; } = "";
    public string DefectName { get; set; } = "";
    public string LocationID { get; set; } = "";
    public string Comment { get; set; } = "";
    public int SimilarHistoricalCount { get; set; }
    public List<SimilarMatch> TopMatches { get; set; } = new();
}

public class TodayTestDefect
{
    public string Barcode { get; set; } = "";
    public string Assembly { get; set; } = "";
    public string DefectName { get; set; } = "";
    public string LocationID { get; set; } = "";
    public string Comment { get; set; } = "";
}

public class HistoricalTestDefect
{
    public string Barcode { get; set; } = "";
    public DateTime CurrentTime { get; set; }
    public string Comment { get; set; } = "";
}
