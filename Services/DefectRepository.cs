using Microsoft.Data.SqlClient;
using DefectDashboard.Models;

namespace DefectDashboard.Services;

public class DefectRepository
{
    private readonly string _connectionString;
    private const string Table = "db01.public_data.dbo.flxandrouterdefectsandsymptomsallhistory";

    public DefectRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefectDb")
            ?? throw new InvalidOperationException("DefectDb connection string not configured.");
    }

    public async Task<List<AoiXrayRepeat>> GetTodaysAoiXrayRepeatsAsync()
    {
        var results = new List<AoiXrayRepeat>();

        var sql = $@"
            WITH TodayDefects AS (
                SELECT partnumber, defectname, locationID, COUNT(*) AS TodayCount
                FROM {Table}
                WHERE CAST(currenttime AS DATE) = CAST(GETDATE() AS DATE)
                  AND (locationID LIKE '%AOI%' OR locationID LIKE '%x-ray%')
                GROUP BY partnumber, defectname, locationID
            ),
            PastYearDefects AS (
                SELECT partnumber, defectname, COUNT(*) AS PastYearCount
                FROM {Table}
                WHERE currenttime >= DATEADD(YEAR, -1, GETDATE())
                  AND CAST(currenttime AS DATE) < CAST(GETDATE() AS DATE)
                  AND (locationID LIKE '%AOI%' OR locationID LIKE '%x-ray%')
                GROUP BY partnumber, defectname
            )
            SELECT t.partnumber, t.defectname, t.locationID, t.TodayCount, ISNULL(p.PastYearCount, 0) AS PastYearCount
            FROM TodayDefects t
            LEFT JOIN PastYearDefects p ON t.partnumber = p.partnumber AND t.defectname = p.defectname
            WHERE ISNULL(p.PastYearCount, 0) > 10
            ORDER BY p.PastYearCount DESC";

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.CommandTimeout = 120;
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            results.Add(new AoiXrayRepeat
            {
                PartNumber = reader.GetString(0),
                DefectName = reader.GetString(1),
                LocationID = reader.GetString(2),
                TodayCount = reader.GetInt32(3),
                PastYearCount = reader.GetInt32(4)
            });
        }

        return results;
    }

    public async Task<List<TodayTestDefect>> GetTodaysTestDefectsAsync()
    {
        var results = new List<TodayTestDefect>();

        var sql = $@"
            SELECT barcode, Assembly, defectname, locationID, ISNULL(comment1, '') AS comment1
            FROM {Table}
            WHERE CAST(currenttime AS DATE) = CAST(GETDATE() AS DATE)
              AND (locationID LIKE '%ESS%'
                OR locationID LIKE '%temp%'
                OR locationID LIKE '%ATP%'
                OR locationID LIKE '%burn-in%'
                OR locationID LIKE '%functional test%')";

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.CommandTimeout = 120;
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            results.Add(new TodayTestDefect
            {
                Barcode = reader.GetString(0),
                Assembly = reader.GetString(1),
                DefectName = reader.GetString(2),
                LocationID = reader.GetString(3),
                Comment = reader.GetString(4)
            });
        }

        return results;
    }

    public async Task<List<HistoricalTestDefect>> GetHistoricalTestDefectsAsync(string assembly, string defectName)
    {
        var results = new List<HistoricalTestDefect>();

        var sql = $@"
            SELECT TOP 50 barcode, currenttime, ISNULL(comment1, '') AS comment1
            FROM {Table}
            WHERE Assembly = @assembly
              AND defectname = @defectName
              AND currenttime >= DATEADD(YEAR, -1, GETDATE())
              AND CAST(currenttime AS DATE) < CAST(GETDATE() AS DATE)
            ORDER BY currenttime DESC";

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.CommandTimeout = 120;
        cmd.Parameters.AddWithValue("@assembly", assembly);
        cmd.Parameters.AddWithValue("@defectName", defectName);
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            results.Add(new HistoricalTestDefect
            {
                Barcode = reader.GetString(0),
                CurrentTime = reader.GetDateTime(1),
                Comment = reader.GetString(2)
            });
        }

        return results;
    }
}
