using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Data;
using StudentFeeLedger.Api.Domain;
using StudentFeeLedger.Api.DTOs;

namespace StudentFeeLedger.Api.Services;

public sealed class StudentEnrollmentService
{
    private readonly LedgerDbContext _db;

    public StudentEnrollmentService(LedgerDbContext db)
    {
        _db = db;
    }

    public async Task<StudentDetailDto> EnrollStudentAsync(EnrollStudentRequest request, CancellationToken ct = default)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        var mobile = request.Mobile?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainValidationException("Student name is required.");
        if (string.IsNullOrWhiteSpace(mobile))
            throw new DomainValidationException("Student mobile number is required.");
        if (request.CourseIds is null || request.CourseIds.Count == 0)
            throw new DomainValidationException("At least one course must be selected for enrollment.");

        var distinctCourseIds = request.CourseIds.Distinct().ToList();

        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == request.EnrollmentBranchId, ct)
            ?? throw new DomainNotFoundException($"Enrollment branch {request.EnrollmentBranchId} not found.");

        var program = await _db.Programs.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.ProgramId, ct)
            ?? throw new DomainNotFoundException($"Program {request.ProgramId} not found.");

        var courses = await _db.Courses.AsNoTracking()
            .Where(c => c.ProgramId == request.ProgramId && distinctCourseIds.Contains(c.Id))
            .OrderBy(c => c.Id)
            .ToListAsync(ct);

        if (courses.Count != distinctCourseIds.Count)
            throw new DomainValidationException("One or more selected courses do not belong to the chosen program.");

        var (totalFee, discountAmount, totalPayable) = FinancialCalculator.CalculateEnrollmentTotals(
            courses.Select(c => c.CurrentFee),
            request.DiscountPercent);

        var student = new Student
        {
            Name = name,
            Mobile = mobile,
            EnrollmentBranchId = branch.Id,
            ProgramId = program.Id,
            TotalFee = totalFee,
            DiscountPercent = request.DiscountPercent,
            DiscountAmount = discountAmount,
            TotalPayable = totalPayable,
            CreatedAt = DateTimeOffset.UtcNow,
            EnrollmentCourses = courses.Select(c => new EnrollmentCourse
            {
                CourseId = c.Id,
                CourseName = c.Name,
                FeeSnapshot = c.CurrentFee
            }).ToList()
        };

        _db.Students.Add(student);
        await _db.SaveChangesAsync(ct);

        return new StudentDetailDto(
            student.Id,
            student.Name,
            student.Mobile,
            branch.Id,
            branch.Name,
            program.Id,
            program.Name,
            student.TotalFee,
            student.DiscountPercent,
            student.DiscountAmount,
            student.TotalPayable,
            TotalPaid: 0,
            Due: student.TotalPayable,
            student.CreatedAt,
            student.EnrollmentCourses.Select(ec => new EnrollmentCourseSnapshotDto(ec.CourseId, ec.CourseName, ec.FeeSnapshot)).ToList(),
            new List<PaymentDto>());
    }

    public async Task<List<StudentSummaryDto>> GetStudentsAsync(string? search, CancellationToken ct = default)
    {
        var query = _db.Students
            .AsNoTracking()
            .Include(s => s.EnrollmentBranch)
            .Include(s => s.Program)
            .Include(s => s.Payments)
                .ThenInclude(p => p.Reversal)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(s => s.Name.ToLower().Contains(term) || s.Mobile.ToLower().Contains(term));
        }

        var students = await query.OrderByDescending(s => s.Id).ToListAsync(ct);

        return students.Select(s =>
        {
            long totalPaid = s.Payments.Where(p => p.Reversal is null).Sum(p => p.Amount);
            long due = FinancialCalculator.CalculateDue(s.TotalPayable, totalPaid);
            return new StudentSummaryDto(
                s.Id,
                s.Name,
                s.Mobile,
                s.EnrollmentBranchId,
                s.EnrollmentBranch.Name,
                s.ProgramId,
                s.Program.Name,
                s.TotalFee,
                s.DiscountPercent,
                s.DiscountAmount,
                s.TotalPayable,
                totalPaid,
                due,
                s.CreatedAt);
        }).ToList();
    }

    public async Task<StudentDetailDto> GetStudentDetailAsync(long studentId, CancellationToken ct = default)
    {
        var student = await _db.Students
            .AsNoTracking()
            .Include(s => s.EnrollmentBranch)
            .Include(s => s.Program)
            .Include(s => s.EnrollmentCourses)
            .Include(s => s.Payments)
                .ThenInclude(p => p.ReceivingBranch)
            .Include(s => s.Payments)
                .ThenInclude(p => p.Reversal)
            .FirstOrDefaultAsync(s => s.Id == studentId, ct)
            ?? throw new DomainNotFoundException($"Student {studentId} not found.");

        long totalPaid = student.Payments.Where(p => p.Reversal is null).Sum(p => p.Amount);
        long due = FinancialCalculator.CalculateDue(student.TotalPayable, totalPaid);

        var paymentDtos = student.Payments
            .OrderByDescending(p => p.ReceivedAt)
            .ThenByDescending(p => p.Id)
            .Select(p => new PaymentDto(
                p.Id,
                p.StudentId,
                p.ReceivingBranchId,
                p.ReceivingBranch.Name,
                p.ReceiptNumber,
                p.Amount,
                p.ReceivedAt,
                DhakaClock.ToDhaka(p.ReceivedAt),
                p.Reversal is not null,
                p.Reversal is null
                    ? null
                    : new ReversalDto(
                        p.Reversal.Id,
                        p.Reversal.PaymentId,
                        p.Reversal.Reason,
                        p.Reversal.ReversedAt,
                        DhakaClock.ToDhaka(p.Reversal.ReversedAt))))
            .ToList();

        return new StudentDetailDto(
            student.Id,
            student.Name,
            student.Mobile,
            student.EnrollmentBranchId,
            student.EnrollmentBranch.Name,
            student.ProgramId,
            student.Program.Name,
            student.TotalFee,
            student.DiscountPercent,
            student.DiscountAmount,
            student.TotalPayable,
            totalPaid,
            due,
            student.CreatedAt,
            student.EnrollmentCourses.OrderBy(c => c.Id)
                .Select(c => new EnrollmentCourseSnapshotDto(c.CourseId, c.CourseName, c.FeeSnapshot))
                .ToList(),
            paymentDtos);
    }
}
