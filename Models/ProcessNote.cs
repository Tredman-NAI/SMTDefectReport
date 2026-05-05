namespace DefectDashboard.Models;

public class ProcessNote
{
    public string ProdId { get; set; } = "";
    public string ItemId { get; set; } = "";
    public string? PartRevision { get; set; }
    public int ProcessNum { get; set; }
    public string ProcessName { get; set; } = "";
    public string Note { get; set; } = "";
    public string? LastModifiedBy { get; set; }
    public DateTime LastModifiedDate { get; set; }
}
