namespace DefectDashboard.Models;

public class McabIssue
{
    public long IssueId { get; set; }
    public string Assembly { get; set; } = "";
    public string PartNumber { get; set; } = "";
    public string References { get; set; } = "";
    public DateTime? DateOpened { get; set; }
    public DateTime? DateClosed { get; set; }
    public string? Owner { get; set; }
    public string ProblemDescription { get; set; } = "";
    public string? Containment { get; set; }
    public string? CorrectiveAction { get; set; }
    public bool Active { get; set; }
    public string? Type { get; set; }
    public string? Area { get; set; }
    public long? TroubleshootReportId { get; set; }
    public decimal? StartingDpmo { get; set; }
    public decimal? EndingDpmo { get; set; }
}
