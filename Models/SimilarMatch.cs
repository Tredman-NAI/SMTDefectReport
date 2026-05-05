namespace DefectDashboard.Models;

public class SimilarMatch
{
    public string Barcode { get; set; } = "";
    public DateTime Date { get; set; }
    public string Comment { get; set; } = "";
    public string Confidence { get; set; } = ""; // "high", "medium", "low"
}
