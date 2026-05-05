namespace DefectDashboard.Models;

public class FutureBuild
{
    public string ProdId { get; set; } = "";
    public string ItemId { get; set; } = "";
    public string CurrentStatus { get; set; } = "";
    public int QtyScheduled { get; set; }
}
