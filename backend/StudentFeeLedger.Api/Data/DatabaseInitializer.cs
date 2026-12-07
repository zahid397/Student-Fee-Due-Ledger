using Microsoft.EntityFrameworkCore;

namespace StudentFeeLedger.Api.Data;

public static class DatabaseInitializer
{
    public static async Task EnsureSchemaAsync(LedgerDbContext db, ILogger logger, CancellationToken ct = default)
    {
        var candidatePaths = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Migrations", "001_InitialSchema.sql"),
            Path.Combine(Directory.GetCurrentDirectory(), "Migrations", "001_InitialSchema.sql"),
            Path.Combine(Directory.GetCurrentDirectory(), "..", "Migrations", "001_InitialSchema.sql")
        };

        var sqlPath = candidatePaths.FirstOrDefault(File.Exists);
        if (sqlPath is null)
        {
            logger.LogWarning("SQL migration file 001_InitialSchema.sql not found; falling back to EnsureCreatedAsync.");
            await db.Database.EnsureCreatedAsync(ct);
            return;
        }

        var sql = await File.ReadAllTextAsync(sqlPath, ct);
        await db.Database.ExecuteSqlRawAsync(sql, ct);
        logger.LogInformation("PostgreSQL schema ensured from {MigrationPath}", sqlPath);
    }
}
