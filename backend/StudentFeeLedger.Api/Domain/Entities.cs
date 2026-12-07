namespace StudentFeeLedger.Api.Domain;

public sealed class Branch
{
    public long Id { get; set; }
    public string Code { get; set; } = string.Empty; // Immutable 3-digit numeric code (001-999)
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public BranchReceiptCounter? ReceiptCounter { get; set; }
}

public sealed class BranchReceiptCounter
{
    public long BranchId { get; set; }
    public long LastNumber { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Branch Branch { get; set; } = null!;
}

public sealed class ProgramEntity
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<Course> Courses { get; set; } = new();
}

public sealed class Course
{
    public long Id { get; set; }
    public long ProgramId { get; set; }
    public string Name { get; set; } = string.Empty;
    public long CurrentFee { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ProgramEntity Program { get; set; } = null!;
}

public sealed class Student
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public long EnrollmentBranchId { get; set; }
    public long ProgramId { get; set; }
    public long TotalFee { get; set; }
    public decimal DiscountPercent { get; set; }
    public long DiscountAmount { get; set; }
    public long TotalPayable { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Branch EnrollmentBranch { get; set; } = null!;
    public ProgramEntity Program { get; set; } = null!;
    public List<EnrollmentCourse> EnrollmentCourses { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
}

public sealed class EnrollmentCourse
{
    public long Id { get; set; }
    public long StudentId { get; set; }
    public long CourseId { get; set; }
    public string CourseName { get; set; } = string.Empty;
    public long FeeSnapshot { get; set; }

    public Student Student { get; set; } = null!;
    public Course Course { get; set; } = null!;
}

public sealed class Payment
{
    public long Id { get; set; }
    public long StudentId { get; set; }
    public long ReceivingBranchId { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty; // Exact 10 digits: 3-digit branch code + 7-digit seq
    public long Amount { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Student Student { get; set; } = null!;
    public Branch ReceivingBranch { get; set; } = null!;
    public PaymentReversal? Reversal { get; set; }
}

public sealed class PaymentReversal
{
    public long Id { get; set; }
    public long PaymentId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset ReversedAt { get; set; } = DateTimeOffset.UtcNow;

    public Payment Payment { get; set; } = null!;
}

public sealed class IdempotencyRecord
{
    public string IdempotencyKey { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string ResponseBody { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
