using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StudentFeeLedger.Api.Data;
using StudentFeeLedger.Api.Domain;
using StudentFeeLedger.Api.DTOs;
using StudentFeeLedger.Api.Infrastructure;
using StudentFeeLedger.Api.Services;
using Xunit;

namespace StudentFeeLedger.Tests;

/// <summary>
/// Real PostgreSQL integration and synchronized concurrency tests.
/// Requires TEST_POSTGRES_CONNECTION environment variable pointing to a PostgreSQL database.
/// </summary>
public sealed class LedgerIntegrationAndConcurrencyTests
{
    private static string? GetConnectionString() =>
        Environment.GetEnvironmentVariable("TEST_POSTGRES_CONNECTION")
        ?? Environment.GetEnvironmentVariable("ConnectionStrings__PostgreSql");

    private static LedgerDbContext CreateDbContext(string conn)
    {
        var opts = new DbContextOptionsBuilder<LedgerDbContext>().UseNpgsql(conn).Options;
        return new LedgerDbContext(opts);
    }

    private sealed class NoOpCache : IReferenceCache
    {
        public Task<T?> GetAsync<T>(string key, CancellationToken ct = default) => Task.FromResult<T?>(default);
        public Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct = default) => Task.CompletedTask;
        public Task RemoveAsync(string key, CancellationToken ct = default) => Task.CompletedTask;
        public Task<bool> IsHealthyAsync() => Task.FromResult(false);
    }

    [Fact]
    public async Task HistoricalFeeSnapshot_DoesNotChangeAfterCourseFeeUpdate()
    {
        var conn = GetConnectionString();
        if (string.IsNullOrWhiteSpace(conn)) return; // Skipped if PostgreSQL not configured

        await using var db = CreateDbContext(conn);
        await DatabaseInitializer.EnsureSchemaAsync(db, NullLogger.Instance);

        var catalog = new CatalogService(db, new NoOpCache());
        var enrollment = new StudentEnrollmentService(db);

        var suffix = Guid.NewGuid().ToString("N")[..6];
        var branch = await catalog.CreateBranchAsync(new CreateBranchRequest($"SnapBranch-{suffix}", null));
        var program = await catalog.CreateProgramAsync(new CreateProgramRequest(
            $"SnapProg-{suffix}",
            new() { new CreateCourseInput("Backend", 10000), new CreateCourseInput("Database", 5000) }));

        var student = await enrollment.EnrollStudentAsync(new EnrollStudentRequest(
            "Snapshot Student", "01700000001", branch.Id, program.Id,
            program.Courses.Select(c => c.Id).ToList(), 10m));

        Assert.Equal(15000, student.TotalFee);
        Assert.Equal(1500, student.DiscountAmount);
        Assert.Equal(13500, student.TotalPayable);

        // Update course fee after enrollment
        await catalog.UpdateCourseFeeAsync(program.Courses[0].Id, 20000);

        var reloaded = await enrollment.GetStudentDetailAsync(student.Id);
        Assert.Equal(15000, reloaded.TotalFee);
        Assert.Equal(13500, reloaded.TotalPayable);
        Assert.Equal(13500, reloaded.Due);
    }

    [Fact]
    public async Task ConcurrentPayments_CompetingForRemainingDue_NoOverpaymentAndGaplessReceipts()
    {
        var conn = GetConnectionString();
        if (string.IsNullOrWhiteSpace(conn)) return;

        await using var setupDb = CreateDbContext(conn);
        await DatabaseInitializer.EnsureSchemaAsync(setupDb, NullLogger.Instance);

        var catalog = new CatalogService(setupDb, new NoOpCache());
        var enrollment = new StudentEnrollmentService(setupDb);
        var suffix = Guid.NewGuid().ToString("N")[..6];

        var branch = await catalog.CreateBranchAsync(new CreateBranchRequest($"ConcBranch-{suffix}", null));
        var program = await catalog.CreateProgramAsync(new CreateProgramRequest(
            $"ConcProg-{suffix}",
            new() { new CreateCourseInput("Core", 1000) }));

        var student = await enrollment.EnrollStudentAsync(new EnrollStudentRequest(
            "Race Student", "01700000002", branch.Id, program.Id,
            new() { program.Courses[0].Id }, 0m));

        // Launch 8 parallel payment attempts of 400 BDT each against 1000 BDT due.
        // Exactly 2 must succeed (800 BDT paid, 200 BDT due) and 6 must fail with 422.
        // Committed receipts for this branch must be strictly sequential with ZERO gaps: {code}0000001, {code}0000002.
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, 8).Select(async _ =>
        {
            await gate.Task;
            await using var db = CreateDbContext(conn);
            var ledger = new PaymentLedgerService(db);
            try
            {
                var (payment, _) = await ledger.RecordPaymentAsync(
                    student.Id, new CreatePaymentRequest(branch.Id, 400), Guid.NewGuid().ToString());
                return (Success: true, Receipt: payment.ReceiptNumber, Error: (string?)null);
            }
            catch (DomainValidationException ex)
            {
                return (Success: false, Receipt: string.Empty, Error: ex.Message);
            }
        }).ToArray();

        gate.SetResult();
        var results = await Task.WhenAll(tasks);

        var successes = results.Where(r => r.Success).Select(r => r.Receipt).OrderBy(r => r).ToList();
        Assert.Equal(2, successes.Count);
        Assert.Equal(new[] { $"{branch.Code}0000001", $"{branch.Code}0000002" }, successes);

        var detail = await enrollment.GetStudentDetailAsync(student.Id);
        Assert.Equal(800, detail.TotalPaid);
        Assert.Equal(200, detail.Due);
    }

    [Fact]
    public async Task ConcurrentReversals_ExactlyOneSucceedsAndSecondReturnsConflict409()
    {
        var conn = GetConnectionString();
        if (string.IsNullOrWhiteSpace(conn)) return;

        await using var setupDb = CreateDbContext(conn);
        await DatabaseInitializer.EnsureSchemaAsync(setupDb, NullLogger.Instance);

        var catalog = new CatalogService(setupDb, new NoOpCache());
        var enrollment = new StudentEnrollmentService(setupDb);
        var ledger = new PaymentLedgerService(setupDb);
        var suffix = Guid.NewGuid().ToString("N")[..6];

        var branch = await catalog.CreateBranchAsync(new CreateBranchRequest($"RevBranch-{suffix}", null));
        var program = await catalog.CreateProgramAsync(new CreateProgramRequest(
            $"RevProg-{suffix}",
            new() { new CreateCourseInput("Core", 2000) }));

        var student = await enrollment.EnrollStudentAsync(new EnrollStudentRequest(
            "Rev Student", "01700000003", branch.Id, program.Id,
            new() { program.Courses[0].Id }, 0m));

        var (payment, _) = await ledger.RecordPaymentAsync(
            student.Id, new CreatePaymentRequest(branch.Id, 1000), Guid.NewGuid().ToString());

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, 4).Select(async i =>
        {
            await gate.Task;
            await using var db = CreateDbContext(conn);
            var svc = new PaymentLedgerService(db);
            try
            {
                await svc.ReversePaymentAsync(payment.Id, $"Wrong entry #{i}", Guid.NewGuid().ToString());
                return 200;
            }
            catch (DomainConflictException)
            {
                return 409;
            }
        }).ToArray();

        gate.SetResult();
        var codes = await Task.WhenAll(tasks);

        Assert.Equal(1, codes.Count(c => c == 200));
        Assert.Equal(3, codes.Count(c => c == 409));

        // Next payment must receive receipt #0000002 (never reuse reversed #0000001)
        var (nextPayment, _) = await ledger.RecordPaymentAsync(
            student.Id, new CreatePaymentRequest(branch.Id, 500), Guid.NewGuid().ToString());
        Assert.Equal($"{branch.Code}0000002", nextPayment.ReceiptNumber);
    }
}
