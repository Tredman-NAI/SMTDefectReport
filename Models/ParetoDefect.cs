namespace DefectDashboard.Models;

public class ParetoDefect
{
    public string Barcode { get; set; } = "";
    public string Assembly { get; set; } = "";
    public string JobId { get; set; } = "";
    public string LocationId { get; set; } = "";
    public string PartNumber { get; set; } = "";
    public string Reference { get; set; } = "";
    public string DefectName { get; set; } = "";
    public DateTime CurrentTime { get; set; }
    public string ArmyFilter { get; set; } = "";
    public string PackageType { get; set; } = "";
    public string FutureBuilds { get; set; } = "";
    public int? Fp { get; set; }
}
