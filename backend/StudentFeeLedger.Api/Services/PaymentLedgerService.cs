using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentFeeLedger.Api.Data;
using StudentFeeLedger.Api.Domain;
using StudentFeeLedger.Api.DTOs;

namespace StudentFeeLedger.Api.Services;

/// <summary>
/// Authoritative transactional financial ledger service.
/// Enforces consistent PostgreSQL row-level locking order:
///   1. students (FOR UPDATE)
///   2. branch_receipt_counters (FOR UPDATE)
/// Guarantees gapless 10-digit branch receipts, overpayment prevention, one-time reversals,
/// and idempotent retries across multiple backend instances.
/// </summary>
public sealed class PaymentLedgerService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly LedgerDbContext _db;

    public PaymentLedgerService(LedgerDbContext db)
    {
        _db = db;
    }

    public async Task<(PaymentDto Payment, int StatusCode)> RecordPaymentAsync(
        long studentId,
        CreatePaymentRequest request,
        string? idempotencyKey,
        CancellationToken ct = default)
    {
        if (request.Amount <= 0)
            throw new DomainValidationException("Payment amount must be a positive whole Taka amount.");

        var nowUtc = DateTimeOffset.UtcNow;
        var receivedAtUtc = (request.ReceivedAt ?? nowUtc).ToUniversalTime();
        if (receivedAtUtc > nowUtc.AddSeconds(5))
            throw new DomainValidationException("Payment timestamp (receivedAt) cannot be in the future.");

        var operation = $"PAYMENT:STUDENT:{studentId}";
        var requestHash = ComputeRequestHash(new { studentId, request.ReceivingBranchId, request.Amount, request.ReceivedAt });
        var normalizedKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();

        // Explicit READ COMMITTED transaction with PostgreSQL FOR UPDATE row locks
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        // Lock Order #1: Lock the student ledger row to serialize all payments & reversals for this student
        var lockedStudent = await _db.Students
            .FromSqlInterpolated($"SELECT * FROM students WHERE id = {studentId} FOR UPDATE")
            .FirstOrDefaultAsync(ct);

        if (lockedStudent is null)
            throw new DomainNotFoundException($"Student {studentId} not found.");

        // Check idempotency inside the locked transaction to prevent concurrent duplicate retries
        if (normalizedKey is not null)
        {
            var existingIdem = await _db.IdempotencyRecords
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.IdempotencyKey == normalizedKey && r.Operation == operation, ct);

            if (existingIdem is not null)
            {
                if (existingIdem.RequestHash != requestHash)
                    throw new DomainConflictException("Idempotency-Key was already used with a different payment payload.");

                var cachedDto = JsonSerializer.Deserialize<PaymentDto>(existingIdem.ResponseBody, JsonOptions)!;
                await tx.CommitAsync(ct);
                return (cachedDto, existingIdem.StatusCode);
            }
        }

        // Compute latest committed non-reversed paid amount under the student lock
        var totalPaid = await _db.Payments
            .Where(p => p.StudentId == studentId && p.Reversal == null)
            .SumAsync(p => (long?)p.Amount, ct) ?? 0L;

        var currentDue = FinancialCalculator.CalculateDue(lockedStudent.TotalPayable, totalPaid);
        if (request.Amount > currentDue)
        {
            throw new DomainValidationException(
                $"Overpayment rejected: requested {request.Amount} BDT exceeds current due of {currentDue} BDT.");
        }

        // Verify receiving branch exists before acquiring counter lock
        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == request.ReceivingBranchId, ct)
            ?? throw new DomainNotFoundException($"Receiving branch {request.ReceivingBranchId} not found.");

        // Lock Order #2: Lock the branch receipt counter row FOR UPDATE inside the SAME transaction.
        // If this transaction fails or rolls back at any later point, the counter update rolls back too (ZERO gaps).
        var counter = await _db.BranchReceiptCounters
            .FromSqlInterpolated($"SELECT * FROM branch_receipt_counters WHERE branch_id = {branch.Id} FOR UPDATE")
            .FirstOrDefaultAsync(ct)
            ?? throw new DomainConflictException($"Receipt counter missing for branch {branch.Id}.");

        var nextSeq = counter.LastNumber + 1;
        var receiptNumber = FinancialCalculator.FormatReceiptNumber(branch.Code, nextSeq);

        counter.LastNumber = nextSeq;
        counter.UpdatedAt = nowUtc;

        var payment = new Payment
        {
            StudentId = studentId,
            ReceivingBranchId = branch.Id,
            ReceiptNumber = receiptNumber,
            Amount = request.Amount,
            ReceivedAt = receivedAtUtc,
            CreatedAt = nowUtc
        };

        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(ct);

        var dto = new PaymentDto(
            payment.Id,
            payment.StudentId,
            branch.Id,
            branch.Name,
            payment.ReceiptNumber,
            payment.Amount,
            payment.ReceivedAt,
            DhakaClock.ToDhaka(payment.ReceivedAt),
            IsReversed: false,
            Reversal: null);

        if (normalizedKey is not null)
        {
            _db.IdempotencyRecords.Add(new IdempotencyRecord
            {
                IdempotencyKey = normalizedKey,
                Operation = operation,
                RequestHash = requestHash,
                StatusCode = StatusCodes.Status201Created,
                ResponseBody = JsonSerializer.Serialize(dto, JsonOptions),
                CreatedAt = nowUtc
            });
            await _db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        return (dto, StatusCodes.Status201Created);
    }

    public async Task<(PaymentDto Payment, int StatusCode)> ReversePaymentAsync(
        long paymentId,
        ReversePaymentRequest request,
        string? idempotencyKey,
        CancellationToken ct = default)
    {
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainValidationException("A reversal reason is required.");

        var operation = $"REVERSAL:PAYMENT:{paymentId}";
        var requestHash = ComputeRequestHash(new { paymentId, reason });
        var normalizedKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        // Locate studentId for consistent lock ordering (always lock students row first)
        var paymentRef = await _db.Payments.AsNoTracking()
            .Where(p => p.Id == paymentId)
            .Select(p => new { p.Id, p.StudentId })
            .FirstOrDefaultAsync(ct);

        if (paymentRef is null)
            throw new DomainNotFoundException($"Payment {paymentId} not found.");

        // Lock Order #1: Lock the student row FOR UPDATE to serialize against concurrent payments/reversals
        await _db.Students
            .FromSqlInterpolated($"SELECT * FROM students WHERE id = {paymentRef.StudentId} FOR UPDATE")
            .FirstAsync(ct);

        // Check idempotency inside the locked transaction
        if (normalizedKey is not null)
        {
            var existingIdem = await _db.IdempotencyRecords
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.IdempotencyKey == normalizedKey && r.Operation == operation, ct);

            if (existingIdem is not null)
            {
                if (existingIdem.RequestHash != requestHash)
                    throw new DomainConflictException("Idempotency-Key was already used with a different reversal payload.");

                var cachedDto = JsonSerializer.Deserialize<PaymentDto>(existingIdem.ResponseBody, JsonOptions)!;
                await tx.CommitAsync(ct);
                return (cachedDto, existingIdem.StatusCode);
            }
        }

        var payment = await _db.Payments
            .Include(p => p.ReceivingBranch)
            .Include(p => p.Reversal)
            .FirstOrDefaultAsync(p => p.Id == paymentId, ct)
            ?? throw new DomainNotFoundException($"Payment {paymentId} not found.");

        if (payment.Reversal is not null)
            throw new DomainConflictException($"Payment {paymentId} (receipt {payment.ReceiptNumber}) has already been reversed.");

        var nowUtc = DateTimeOffset.UtcNow;
        var reversal = new PaymentReversal
        {
            PaymentId = payment.Id,
            Reason = reason,
            ReversedAt = nowUtc
        };

        _db.PaymentReversals.Add(reversal);
        await _db.SaveChangesAsync(ct);

        var dto = new PaymentDto(
            payment.Id,
            payment.StudentId,
            payment.ReceivingBranchId,
            payment.ReceivingBranch.Name,
            payment.ReceiptNumber,
            payment.Amount,
            payment.ReceivedAt,
            DhakaClock.ToDhaka(payment.ReceivedAt),
            IsReversed: true,
            Reversal: new ReversalDto(
                reversal.Id,
                reversal.PaymentId,
                reversal.Reason,
                reversal.ReversedAt,
                DhakaClock.ToDhaka(reversal.ReversedAt)));

        if (normalizedKey is not null)
        {
            _db.IdempotencyRecords.Add(new IdempotencyRecord
            {
                IdempotencyKey = normalizedKey,
                Operation = operation,
                RequestHash = requestHash,
                StatusCode = StatusCodes.Status200OK,
                ResponseBody = JsonSerializer.Serialize(dto, JsonOptions),
                CreatedAt = nowUtc
            });
            await _db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        return (dto, StatusCodes.Status200OK);
    }

    public async Task<DailyCollectionReportDto> GetDailyCollectionReportAsync(
        long branchId,
        string dateText,
        CancellationToken ct = default)
    {
        if (!DateOnly.TryParseExact(dateText, "yyyy-MM-dd", out var dhakaDate))
            throw new DomainValidationException("Query parameter 'date' must be in YYYY-MM-DD format.");

        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == branchId, ct)
            ?? throw new DomainNotFoundException($"Branch {branchId} not found.");

        var (startUtc, endUtc) = DhakaClock.GetDhakaDayUtcRange(dhakaDate);

        // Gross payments received at this branch on this Asia/Dhaka date (regardless of later reversals)
        var dayPayments = await _db.Payments
            .AsNoTracking()
            .Include(p => p.Student)
            .Where(p => p.ReceivingBranchId == branchId && p.ReceivedAt >= startUtc && p.ReceivedAt < endUtc)
            .OrderBy(p => p.ReceivedAt)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);

        // Reversals performed on this Asia/Dhaka date, attributed to the original payment's receiving branch
        var dayReversals = await _db.PaymentReversals
            .AsNoTracking()
            .Include(r => r.Payment)
                .ThenInclude(p => p.Student)
            .Where(r => r.Payment.ReceivingBranchId == branchId && r.ReversedAt >= startUtc && r.ReversedAt < endUtc)
            .OrderBy(r => r.ReversedAt)
            .ThenBy(r => r.Id)
            .ToListAsync(ct);

        long grossTotal = dayPayments.Sum(p => p.Amount);
        long reversalsTotal = dayReversals.Sum(r => r.Payment.Amount);
        long netCollection = grossTotal - reversalsTotal;

        var transactions = new List<CollectionTransactionDto>();
        transactions.AddRange(dayPayments.Select(p => new CollectionTransactionDto(
            Type: "PAYMENT",
            PaymentId: p.Id,
            ReceiptNumber: p.ReceiptNumber,
            StudentId: p.StudentId,
            StudentName: p.Student.Name,
            Amount: p.Amount,
            OccurredAt: p.ReceivedAt,
            OccurredAtDhaka: DhakaClock.ToDhaka(p.ReceivedAt),
            Reason: null)));

        transactions.AddRange(dayReversals.Select(r => new CollectionTransactionDto(
            Type: "REVERSAL",
            PaymentId: r.PaymentId,
            ReceiptNumber: r.Payment.ReceiptNumber,
            StudentId: r.Payment.StudentId,
            StudentName: r.Payment.Student.Name,
            Amount: -r.Payment.Amount,
            OccurredAt: r.ReversedAt,
            OccurredAtDhaka: DhakaClock.ToDhaka(r.ReversedAt),
            Reason: r.Reason)));

        transactions = transactions.OrderBy(t => t.OccurredAt).ThenBy(t => t.PaymentId).ToList();

        return new DailyCollectionReportDto(
            branch.Id,
            branch.Code,
            branch.Name,
            dhakaDate.ToString("yyyy-MM-dd"),
            grossTotal,
            dayPayments.Count,
            reversalsTotal,
            dayReversals.Count,
            netCollection,
            transactions);
    }

    /// <summary>
    /// Bonus A: Total due for students enrolled at a given branch, grouped by program.
    /// Uses enrollment_branch_id (not payment receiving branch).
    /// </summary>
    public async Task<BranchDueReportDto> GetBranchDueReportAsync(long branchId, CancellationToken ct = default)
    {
        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == branchId, ct)
            ?? throw new DomainNotFoundException($"Branch {branchId} not found.");

        var students = await _db.Students
            .AsNoTracking()
            .Include(s => s.Program)
            .Include(s => s.Payments)
                .ThenInclude(p => p.Reversal)
            .Where(s => s.EnrollmentBranchId == branchId)
            .ToListAsync(ct);

        var programBreakdowns = students
            .GroupBy(s => new { s.ProgramId, s.Program.Name })
            .OrderBy(g => g.Key.Name)
            .Select(g =>
            {
                long totalPayable = g.Sum(s => s.TotalPayable);
                long totalPaid = g.Sum(s => s.Payments.Where(p => p.Reversal is null).Sum(p => p.Amount));
                long totalDue = totalPayable - totalPaid;
                return new ProgramDueBreakdownDto(
                    g.Key.ProgramId,
                    g.Key.Name,
                    g.Count(),
                    totalPayable,
                    totalPaid,
                    totalDue);
            })
            .ToList();

        return new BranchDueReportDto(
            branch.Id,
            branch.Code,
            branch.Name,
            students.Count,
            programBreakdowns.Sum(p => p.TotalDue),
            programBreakdowns);
    }

    private static string ComputeRequestHash(object payload)
    {
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes);
    }
}
