namespace DefectDashboard.Models;

public class AoiXrayRepeat
{
    public string PartNumber { get; set; } = "";
    public string DefectName { get; set; } = "";
    public string LocationID { get; set; } = "";
    public int TodayCount { get; set; }
    public int PastYearCount { get; set; }
}
