using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using DefectDashboard.Models;

namespace DefectDashboard.Services;

public class ParetoRepository
{
    private readonly string _connectionString;
    private readonly IMemoryCache _cache;
    private readonly ILogger<ParetoRepository> _logger;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public ParetoRepository(IConfiguration configuration, IMemoryCache cache, ILogger<ParetoRepository> logger)
    {
        _connectionString = configuration.GetConnectionString("NaiDb")
            ?? throw new InvalidOperationException("NaiDb connection string not configured.");
        _cache = cache;
        _logger = logger;
    }

    public async Task<List<ParetoDefect>> GetDefectsAsync(int days = 365)
    {
        return await _cache.GetOrCreateAsync($"pareto_defects_{days}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return await LoadDefectsAsync(days);
        }) ?? [];
    }

    public async Task<List<DpmoRecord>> GetDpmoRecordsAsync(int days = 365)
    {
        return await _cache.GetOrCreateAsync($"pareto_dpmo_{days}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return await LoadDpmoAsync(days);
        }) ?? [];
    }

    public async Task<List<FutureBuild>> GetFutureBuildsAsync()
    {
        return await _cache.GetOrCreateAsync("pareto_futurebuilds", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return await LoadFutureBuildsAsync();
        }) ?? [];
    }

    public async Task<List<ProcessNote>> GetNotesAsync()
    {
        return await _cache.GetOrCreateAsync("pareto_notes", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return await LoadNotesAsync();
        }) ?? [];
    }

    public async Task<List<McabIssue>> GetMcabIssuesAsync()
    {
        return await _cache.GetOrCreateAsync("pareto_mcab", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return await LoadMcabAsync();
        }) ?? [];
    }

    private async Task<List<ParetoDefect>> LoadDefectsAsync(int days = 365)
    {
        var results = new List<ParetoDefect>();

        const string sql = @"
WITH cte AS (
  SELECT mdp.name, mdp.package
  FROM MYDATA.dbo.ComponentTable_RealTime mdp
),
cteupcomingbuild AS (
  SELECT *
  FROM SMT_UI_CheatSheet uics
  WHERE uics.CurrentStatus NOT LIKE 'Complete'
    AND uics.CurrentStatus NOT LIKE 'Production'
),
CTEFP AS (
  SELECT *
  FROM (
    SELECT DISTINCT
      aby.Batch,
      aby.StatusDate_BaseDateTimeUTC,
      aby.Operation,
      aby.identifier,
      DENSE_RANK() OVER (PARTITION BY aby.batch, aby.operation ORDER BY aby.statusdate_basedatetimeUTC) [rank]
    FROM Aegis_BaseYield aby
    WHERE aby.StatusDate_BaseDateTimeUTC > DATEADD(day, -@days, GETDATE())
      AND (aby.Operation LIKE '%printer%' OR aby.Operation LIKE '%AOI%' OR aby.Operation LIKE '%x-ray%')
  ) t1
  WHERE t1.rank = '1'
)
SELECT DISTINCT
  t1.BARCODE,
  t1.Assembly,
  t1.JOBID,
  t1.LOCATIONID,
  t1.PARTNUMBER,
  t1.REFERENCE,
  t1.DEFECTNAME,
  t1.CurrentTime,
  t1.ARMYfilter,
  t1.packagetype,
  t1.futurebuilds,
  t1.FP
FROM (
  SELECT
    ajd.BARCODE,
    ajd.Assembly,
    ajd.JOBID,
    ajd.LOCATIONID,
    ajd.PARTNUMBER,
    ajd.REFERENCE,
    ajd.DEFECTNAME,
    ajd.CurrentTime,
    CASE
      WHEN ajd.Assembly LIKE '%ARMY%' THEN 'ARMY'
      WHEN ajd.Assembly LIKE '%IDM%' THEN 'ARMY'
      ELSE 'NONARMY'
    END AS ARMYfilter,
    cte.package AS packagetype,
    CASE WHEN b.ITEMID IS NOT NULL THEN 'buildscheduled' ELSE 'unscheduled' END AS futurebuilds,
    ctefp.rank AS FP
  FROM NAI_APPLICATION.dbo.Aegis_JobDefects ajd
  LEFT JOIN cte ON cte.name = ajd.PARTNUMBER
  LEFT JOIN cteupcomingbuild b ON b.ITEMID = ajd.Assembly
  LEFT JOIN CTEFP ON ctefp.Identifier = ajd.BARCODE
    AND ctefp.Batch = ajd.JOBID
    AND ctefp.Operation = ajd.LOCATIONID
  WHERE ajd.CurrentTime > DATEADD(day, -@days, GETDATE())
) t1
WHERE t1.LOCATIONID LIKE '%AOI%'
  OR t1.LOCATIONID LIKE '%X-Ray%'";

        _logger.LogInformation("Loading defect data ({Days} days)...", days);
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.CommandTimeout = 120 + (days > 365 ? (days - 365) / 2 : 0);
        cmd.Parameters.AddWithValue("@days", days);
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            results.Add(new ParetoDefect
            {
                Barcode = reader.IsDBNull(0) ? "" : reader.GetString(0),
                Assembly = reader.IsDBNull(1) ? "" : reader.GetString(1),
                JobId = reader.IsDBNull(2) ? "" : reader.GetString(2),
                LocationId = reader.IsDBNull(3) ? "" : reader.GetString(3),
                PartNumber = reader.IsDBNull(4) ? "" : reader.GetString(4),
                Reference = reader.IsDBNull(5) ? "" : reader.GetString(5),
                DefectName = reader.IsDBNull(6) ? "" : reader.GetString(6),
                CurrentTime = reader.IsDBNull(7) ? DateTime.MinValue : reader.GetDateTime(7),
                ArmyFilter = reader.IsDBNull(8) ? "" : reader.GetString(8),
                PackageType = reader.IsDBNull(9) ? "" : reader.GetString(9),
                FutureBuilds = reader.IsDBNull(10) ? "" : reader.GetString(10),
                Fp = reader.IsDBNull(11) ? null : Convert.ToInt32(reader.GetValue(11))
            });
        }

        _logger.LogInformation("Loaded {Count} defect records", results.Count);
        return results;
    }

    private async Task<List<DpmoRecord>> LoadDpmoAsync(int days = 365)
    {
        var results = new List<DpmoRecord>();

        const string sql = @"
WITH CTEFP AS (
  SELECT *
  FROM (
    SELECT DISTINCT
      aby.Batch,
      aby.StatusDate_BaseDateTimeUTC,
      aby.Operation,
      aby.identifier,
      DENSE_RANK() OVER (PARTITION BY aby.batch, aby.operation ORDER BY aby.statusdate_basedatetimeUTC) [rank]
    FROM Aegis_BaseYield aby
    WHERE aby.StatusDate_BaseDateTimeUTC > DATEADD(day, -@days, GETDATE())
      AND (aby.Operation LIKE '%printer%' OR aby.Operation LIKE '%AOI%' OR aby.Operation LIKE '%x-ray%')
  ) t1
  WHERE t1.rank = '1'
),
cted AS (
  SELECT
    ajd.assembly [assembly],
    ajd.jobid [jobid],
    ajd.locationid [operation],
    COUNT(*) defects,
    ajd.barcode [identifier]
  FROM DB01.NAI_APPLICATION.dbo.Aegis_JobDefects ajd
  WHERE ajd.CurrentTime > DATEADD(day, -@days, GETDATE())
    AND (ajd.locationid LIKE '%x-ray%' OR ajd.locationid LIKE '%AOI%')
  GROUP BY ajd.BARCODE, ajd.[Assembly], ajd.JOBID, ajd.LOCATIONID
),
cteln_raw AS (
  SELECT DISTINCT
    B.Name AS Batch,
    ch.ChildSN,
    OD.Name AS OpName,
    f.Name AS MachineName
  FROM aegis.dbo.ItemInventories II
  INNER JOIN aegis.dbo.ProductRouteTransactions PRT ON PRT.ItemInventoryID = II.ID
  INNER JOIN aegis.dbo.BatchRoutes BR ON BR.ID = PRT.BatchRouteID
  JOIN (
    SELECT DISTINCT ch.id, ii.Identifier ChildSN, ii2.Identifier ParentSN
    FROM AEGIS.DBO.ContainmentHistories ch
    JOIN AEGIS.DBO.ItemInventories ii ON ii.ID = ChildItemInventoryID
    JOIN AEGIS.DBO.ItemInventories ii2 ON ii2.id = ParentItemInventoryID
  ) CH ON ch.ParentSN = ii.Identifier
  INNER JOIN aegis.dbo.Batches B ON B.ID = BR.BatchID
  INNER JOIN aegis.dbo.OperationDefinitions OD ON OD.Operation_ID = BR.OperationID
  LEFT JOIN aegis.dbo.FactoryResourceBases f ON f.ID = prt.WorkstationID
  WHERE prt.TimeStarted_BaseDateTimeUTC > DATEADD(day, -@days, GETDATE())
    AND f.Name IS NOT NULL
),
cteln AS (
  SELECT
    Batch,
    ChildSN,
    MAX(CASE WHEN MachineName LIKE 'line1%' THEN '1' WHEN MachineName LIKE 'line2%' THEN '2' WHEN MachineName LIKE 'line%' THEN '3' END) AS MachineID,
    MAX(MachineName) AS MachineName,
    MAX(CASE WHEN OpName LIKE 'Printer Top%' THEN MachineName END) AS PrinterTopMachine,
    MAX(CASE WHEN OpName LIKE 'SMT Top%' THEN MachineName END) AS SmtTopMachine,
    MAX(CASE WHEN OpName LIKE 'Reflow Top%' THEN MachineName END) AS ReflowTopMachine,
    MAX(CASE WHEN OpName LIKE 'Printer Bottom%' THEN MachineName END) AS PrinterBottomMachine,
    MAX(CASE WHEN OpName LIKE 'SMT Bottom%' THEN MachineName END) AS SmtBottomMachine,
    MAX(CASE WHEN OpName LIKE 'Reflow Bottom%' THEN MachineName END) AS ReflowBottomMachine
  FROM cteln_raw
  GROUP BY Batch, ChildSN
)
SELECT DISTINCT
  aby.Assembly,
  aby.Batch,
  aby.Quantity,
  aby.Identifier,
  aby.Operation,
  aby.StatusDate_BaseDateTimeUTC,
  od.opportunitycount,
  cteln.machineID,
  cteln.MachineName,
  cteln.PrinterTopMachine,
  cteln.SmtTopMachine,
  cteln.ReflowTopMachine,
  cteln.PrinterBottomMachine,
  cteln.SmtBottomMachine,
  cteln.ReflowBottomMachine,
  CASE WHEN cted.defects IS NULL THEN 0 ELSE cted.defects END AS defectcount,
  CASE WHEN aby.assembly LIKE '%RH%' THEN 'ROHS' ELSE 'nonROHS' END AS ROHSstatus,
  CASE WHEN ctefp.rank IS NULL THEN 0 ELSE 1 END AS FP
FROM aegis_baseyield aby
JOIN aegisdb.factorylogix.dbo.batchroutes br ON br.id = aby.BatchRouteID
JOIN aegisdb.factorylogix.dbo.operationdefinitions od ON od.operation_ID = br.operationID
LEFT OUTER JOIN cted ON cted.identifier = aby.Identifier
  AND cted.operation = aby.Operation
  AND cted.jobid = aby.Batch
LEFT OUTER JOIN cteln ON cteln.Batch = aby.Batch
  AND cteln.ChildSN = aby.Identifier
LEFT OUTER JOIN CTEFP ON ctefp.Identifier = aby.Identifier
  AND ctefp.Batch = aby.Batch
  AND ctefp.Operation = aby.Operation
WHERE (aby.operation LIKE '%x-ray%' OR aby.operation LIKE '%AOI%')
  AND aby.StatusDate_BaseDateTimeUTC > DATEADD(day, -@days, GETDATE())";

        _logger.LogInformation("Loading DPMO data ({Days} days)...", days);
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.CommandTimeout = 300 + (days > 365 ? (days - 365) / 2 : 0);
        cmd.Parameters.AddWithValue("@days", days);
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            results.Add(new DpmoRecord
            {
                Assembly = reader.IsDBNull(0) ? "" : reader.GetString(0),
                Batch = reader.IsDBNull(1) ? "" : reader.GetString(1),
                Quantity = reader.IsDBNull(2) ? 0 : reader.GetInt32(2),
                Identifier = reader.IsDBNull(3) ? "" : reader.GetString(3),
                Operation = reader.IsDBNull(4) ? "" : reader.GetString(4),
                StatusDate = reader.IsDBNull(5) ? DateTime.MinValue : reader.GetDateTime(5),
                OpportunityCount = reader.IsDBNull(6) ? 0 : Convert.ToInt32(reader.GetValue(6)),
                MachineId = reader.IsDBNull(7) ? null : reader.GetString(7),
                MachineName = reader.IsDBNull(8) ? null : reader.GetString(8),
                PrinterTopMachine = reader.IsDBNull(9) ? null : reader.GetString(9),
                SmtTopMachine = reader.IsDBNull(10) ? null : reader.GetString(10),
                ReflowTopMachine = reader.IsDBNull(11) ? null : reader.GetString(11),
                PrinterBottomMachine = reader.IsDBNull(12) ? null : reader.GetString(12),
                SmtBottomMachine = reader.IsDBNull(13) ? null : reader.GetString(13),
                ReflowBottomMachine = reader.IsDBNull(14) ? null : reader.GetString(14),
                DefectCount = reader.IsDBNull(15) ? 0 : Convert.ToInt32(reader.GetValue(15)),
                RohsStatus = reader.IsDBNull(16) ? "" : reader.GetString(16),
                Fp = reader.IsDBNull(17) ? 0 : Convert.ToInt32(reader.GetValue(17))
            });
        }

        _logger.LogInformation("Loaded {Count} DPMO records", results.Count);
        return results;
    }

    private async Task<List<FutureBuild>> LoadFutureBuildsAsync()
    {
        var results = new List<FutureBuild>();

        // Note: PRODTABLE_Public join for QTY_SCHEDULED times out under Windows auth.
        // QTY shown as 0 until we resolve the PRODTABLE access issue.
        const string sql = @"
SELECT
  uics.ProdId,
  uics.ITEMID,
  uics.CurrentStatus,
  0 AS QTY
FROM SMT_UI_CheatSheet uics WITH (NOLOCK)
WHERE uics.CurrentStatus NOT LIKE 'Complete'
  AND uics.CurrentStatus NOT LIKE 'Production'";

        _logger.LogInformation("Loading future builds...");
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.CommandTimeout = 60;
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            results.Add(new FutureBuild
            {
                ProdId = reader.IsDBNull(0) ? "" : reader.GetString(0),
                ItemId = reader.IsDBNull(1) ? "" : reader.GetString(1),
                CurrentStatus = reader.IsDBNull(2) ? "" : reader.GetString(2),
                QtyScheduled = reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetValue(3))
            });
        }

        _logger.LogInformation("Loaded {Count} future builds", results.Count);
        return results;
    }

    private async Task<List<ProcessNote>> LoadNotesAsync()
    {
        var results = new List<ProcessNote>();

        const string sql = @"
SELECT
  n.[PRODID],
  pt.ITEMID,
  pt.PDS_PART_REVISION,
  [ProcessNum],
  [ProcessName],
  [Note],
  [LastModifiedBy],
  [LastModifiedDate]
FROM [NAI_APPLICATION].[dbo].[Reports_ProductStatusDashboard_ProcessNotes] n
JOIN PRODTABLE pt ON n.PRODID = pt.PRODID";

        _logger.LogInformation("Loading process notes...");
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.CommandTimeout = 30;
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            results.Add(new ProcessNote
            {
                ProdId = reader.IsDBNull(0) ? "" : reader.GetString(0),
                ItemId = reader.IsDBNull(1) ? "" : reader.GetString(1),
                PartRevision = reader.IsDBNull(2) ? null : reader.GetString(2),
                ProcessNum = reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetValue(3)),
                ProcessName = reader.IsDBNull(4) ? "" : reader.GetString(4),
                Note = reader.IsDBNull(5) ? "" : reader.GetString(5),
                LastModifiedBy = reader.IsDBNull(6) ? null : reader.GetString(6),
                LastModifiedDate = reader.IsDBNull(7) ? DateTime.MinValue : reader.GetDateTime(7)
            });
        }

        _logger.LogInformation("Loaded {Count} process notes", results.Count);
        return results;
    }

    private async Task<List<McabIssue>> LoadMcabAsync()
    {
        var results = new List<McabIssue>();

        const string sql = @"
SELECT
  IssueId,
  ISNULL(Assembly, '') AS Assembly,
  ISNULL(PartNumber, '') AS PartNumber,
  ISNULL([References], '') AS [References],
  DateOpened,
  DateClosed,
  Owner,
  ISNULL(LEFT(ProblemDescription, 500), '') AS ProblemDescription,
  LEFT(Containment, 500) AS Containment,
  LEFT(CorrectiveAction, 500) AS CorrectiveAction,
  Active,
  Type,
  Area,
  TroubleshootReportId,
  StartingDPMO,
  EndingDPMO
FROM MCAB.dbo.MCABTABLE
WHERE Area = 'SMT' OR Type = 'escape'
ORDER BY DateOpened DESC";

        _logger.LogInformation("Loading MCAB issues...");
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.CommandTimeout = 30;
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            results.Add(new McabIssue
            {
                IssueId = reader.GetInt64(0),
                Assembly = reader.GetString(1),
                PartNumber = reader.GetString(2),
                References = reader.GetString(3),
                DateOpened = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                DateClosed = reader.IsDBNull(5) ? null : reader.GetDateTime(5),
                Owner = reader.IsDBNull(6) ? null : reader.GetString(6),
                ProblemDescription = reader.GetString(7),
                Containment = reader.IsDBNull(8) ? null : reader.GetString(8),
                CorrectiveAction = reader.IsDBNull(9) ? null : reader.GetString(9),
                Active = reader.GetBoolean(10),
                Type = reader.IsDBNull(11) ? null : reader.GetString(11),
                Area = reader.IsDBNull(12) ? null : reader.GetString(12),
                TroubleshootReportId = reader.IsDBNull(13) ? null : reader.GetInt64(13),
                StartingDpmo = reader.IsDBNull(14) ? null : reader.GetDecimal(14),
                EndingDpmo = reader.IsDBNull(15) ? null : reader.GetDecimal(15)
            });
        }

        _logger.LogInformation("Loaded {Count} MCAB issues", results.Count);
        return results;
    }

    public async Task<PlacementResult> GetPlacementsAsync(string batch, string barcode)
    {
        var result = new PlacementResult { Batch = batch, Barcode = barcode };

        const string sql = @"
-- Find panel SN for this board via ContainmentHistories
-- Only use it if it looks like a panel SN (starts with N{batch}P)
DECLARE @PanelSN NVARCHAR(100);
SELECT TOP 1 @PanelSN = ii2.Identifier
FROM db01.aegis.dbo.ContainmentHistories ch
JOIN db01.aegis.dbo.ItemInventories ii ON ii.ID = ch.ChildItemInventoryID
JOIN db01.aegis.dbo.ItemInventories ii2 ON ii2.ID = ch.ParentItemInventoryID
WHERE ii.Identifier = @barcode
  AND ii2.Identifier LIKE 'N' + @batch + 'P%';

-- Use panel SN if found, otherwise the board barcode directly
DECLARE @LookupSN NVARCHAR(100) = ISNULL(@PanelSN, @barcode);

SELECT
    @PanelSN AS PanelSN,
    mc.PartNumber,
    mc.Position,
    CAST(mc.Placements AS INT) AS Placements,
    mc.RecipeName,
    mc.TimePosted_BaseDateTimeUTC,
    f.Name AS Workstation
FROM db01.aegis.dbo.MaterialConsumptions mc WITH (NOLOCK)
JOIN db01.aegis.dbo.FactoryResourceBases f ON f.ID = mc.WorkstationID
WHERE mc.BatchName = @batch
  AND mc.ProductIdentifier = @LookupSN
  AND f.Name NOT LIKE 'My500%'
ORDER BY mc.TimePosted_BaseDateTimeUTC DESC";

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.CommandTimeout = 30;
        cmd.Parameters.AddWithValue("@batch", batch);
        cmd.Parameters.AddWithValue("@barcode", barcode);
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            result.PanelSN ??= reader.IsDBNull(0) ? null : reader.GetString(0);
            result.Placements.Add(new PlacementRecord
            {
                PartNumber = reader.IsDBNull(1) ? "" : reader.GetString(1),
                Slot = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Placements = reader.IsDBNull(3) ? 0 : reader.GetInt32(3),
                RecipeName = reader.IsDBNull(4) ? "" : reader.GetString(4),
                TimePosted = reader.IsDBNull(5) ? DateTime.MinValue : reader.GetDateTime(5),
                Workstation = reader.IsDBNull(6) ? "" : reader.GetString(6)
            });
        }

        return result;
    }
}
