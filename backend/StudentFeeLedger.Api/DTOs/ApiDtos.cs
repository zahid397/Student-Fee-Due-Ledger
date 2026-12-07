namespace StudentFeeLedger.Api.DTOs;

// --- Branches ---
public sealed record CreateBranchRequest(string Name, string? Code);
public sealed record BranchDto(long Id, string Code, string Name, DateTimeOffset CreatedAt);

// --- Programs & Courses ---
public sealed record CreateCourseInput(string Name, long CurrentFee);
public sealed record CreateProgramRequest(string Name, List<CreateCourseInput> Courses);
public sealed record UpdateCourseFeeRequest(long CurrentFee);

public sealed record CourseDto(long Id, long ProgramId, string Name, long CurrentFee, DateTimeOffset UpdatedAt);
public sealed record ProgramDto(long Id, string Name, List<CourseDto> Courses, DateTimeOffset CreatedAt);

// --- Students & Enrollments ---
public sealed record EnrollStudentRequest(
    string Name,
    string Mobile,
    long EnrollmentBranchId,
    long ProgramId,
    List<long> CourseIds,
    decimal DiscountPercent = 0m);

public sealed record EnrollmentCourseSnapshotDto(long CourseId, string CourseName, long FeeSnapshot);

public sealed record StudentSummaryDto(
    long Id,
    string Name,
    string Mobile,
    long EnrollmentBranchId,
    string EnrollmentBranchName,
    long ProgramId,
    string ProgramName,
    long TotalFee,
    decimal DiscountPercent,
    long DiscountAmount,
    long TotalPayable,
    long TotalPaid,
    long Due,
    DateTimeOffset CreatedAt);

public sealed record ReversalDto(
    long Id,
    long PaymentId,
    string Reason,
    DateTimeOffset ReversedAt,
    DateTimeOffset ReversedAtDhaka);

public sealed record PaymentDto(
    long Id,
    long StudentId,
    long ReceivingBranchId,
    string ReceivingBranchName,
    string ReceiptNumber,
    long Amount,
    DateTimeOffset ReceivedAt,
    DateTimeOffset ReceivedAtDhaka,
    bool IsReversed,
    ReversalDto? Reversal);

public sealed record StudentDetailDto(
    long Id,
    string Name,
    string Mobile,
    long EnrollmentBranchId,
    string EnrollmentBranchName,
    long ProgramId,
    string ProgramName,
    long TotalFee,
    decimal DiscountPercent,
    long DiscountAmount,
    long TotalPayable,
    long TotalPaid,
    long Due,
    DateTimeOffset CreatedAt,
    List<EnrollmentCourseSnapshotDto> Courses,
    List<PaymentDto> Payments);

// --- Payments & Reversals ---
public sealed record CreatePaymentRequest(
    long ReceivingBranchId,
    long Amount,
    DateTimeOffset? ReceivedAt = null);

public sealed record ReversePaymentRequest(string Reason);

// --- Daily Collections ---
public sealed record CollectionTransactionDto(
    string Type, // "PAYMENT" or "REVERSAL"
    long PaymentId,
    string ReceiptNumber,
    long StudentId,
    string StudentName,
    long Amount, // Positive for PAYMENT, negative for REVERSAL
    DateTimeOffset OccurredAt,
    DateTimeOffset OccurredAtDhaka,
    string? Reason);

public sealed record DailyCollectionReportDto(
    long BranchId,
    string BranchCode,
    string BranchName,
    string Date, // YYYY-MM-DD in Asia/Dhaka
    long GrossPaymentsTotal,
    int PaymentCount,
    long ReversalsTotal,
    int ReversalCount,
    long NetCollection,
    List<CollectionTransactionDto> Transactions);

// --- Bonus A: Branch Due Report ---
public sealed record ProgramDueBreakdownDto(
    long ProgramId,
    string ProgramName,
    int StudentCount,
    long TotalPayable,
    long TotalPaid,
    long TotalDue);

public sealed record BranchDueReportDto(
    long BranchId,
    string BranchCode,
    string BranchName,
    int TotalStudents,
    long TotalDue,
    List<ProgramDueBreakdownDto> Programs);
