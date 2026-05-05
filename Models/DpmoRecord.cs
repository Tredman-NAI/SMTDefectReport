namespace DefectDashboard.Models;

public class DpmoRecord
{
    public string Assembly { get; set; } = "";
    public string Batch { get; set; } = "";
    public int Quantity { get; set; }
    public string Identifier { get; set; } = "";
    public string Operation { get; set; } = "";
    public DateTime StatusDate { get; set; }
    public int OpportunityCount { get; set; }
    public string? MachineId { get; set; }
    public string? MachineName { get; set; }
    public string? PrinterTopMachine { get; set; }
    public string? SmtTopMachine { get; set; }
    public string? ReflowTopMachine { get; set; }
    public string? PrinterBottomMachine { get; set; }
    public string? SmtBottomMachine { get; set; }
    public string? ReflowBottomMachine { get; set; }
    public int DefectCount { get; set; }
    public string RohsStatus { get; set; } = "";
    public int Fp { get; set; }
}
