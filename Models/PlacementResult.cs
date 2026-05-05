namespace DefectDashboard.Models;

public class PlacementResult
{
    public string Batch { get; set; } = "";
    public string Barcode { get; set; } = "";
    public string? PanelSN { get; set; }
    public List<PlacementRecord> Placements { get; set; } = [];
}

public class PlacementRecord
{
    public string PartNumber { get; set; } = "";
    public string Slot { get; set; } = "";
    public int Placements { get; set; }
    public string RecipeName { get; set; } = "";
    public DateTime TimePosted { get; set; }
    public string Workstation { get; set; } = "";
}
