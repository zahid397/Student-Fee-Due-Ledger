using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Domain;

namespace StudentFeeLedger.Api.Data;

public sealed class LedgerDbContext : DbContext
{
    public LedgerDbContext(DbContextOptions<LedgerDbContext> options) : base(options) { }

    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<BranchReceiptCounter> BranchReceiptCounters => Set<BranchReceiptCounter>();
    public DbSet<ProgramEntity> Programs => Set<ProgramEntity>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<EnrollmentCourse> EnrollmentCourses => Set<EnrollmentCourse>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentReversal> PaymentReversals => Set<PaymentReversal>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Branch>(e =>
        {
            e.ToTable("branches");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Code).HasColumnName("code").HasMaxLength(3).IsFixedLength().IsRequired();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<BranchReceiptCounter>(e =>
        {
            e.ToTable("branch_receipt_counters");
            e.HasKey(x => x.BranchId);
            e.Property(x => x.BranchId).HasColumnName("branch_id");
            e.Property(x => x.LastNumber).HasColumnName("last_number");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasOne(x => x.Branch).WithOne(b => b.ReceiptCounter).HasForeignKey<BranchReceiptCounter>(x => x.BranchId);
        });

        modelBuilder.Entity<ProgramEntity>(e =>
        {
            e.ToTable("programs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<Course>(e =>
        {
            e.ToTable("courses");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ProgramId).HasColumnName("program_id");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            e.Property(x => x.CurrentFee).HasColumnName("current_fee");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasOne(x => x.Program).WithMany(p => p.Courses).HasForeignKey(x => x.ProgramId);
            e.HasIndex(x => new { x.ProgramId, x.Name }).IsUnique();
        });

        modelBuilder.Entity<Student>(e =>
        {
            e.ToTable("students");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            e.Property(x => x.Mobile).HasColumnName("mobile").HasMaxLength(30).IsRequired();
            e.Property(x => x.EnrollmentBranchId).HasColumnName("enrollment_branch_id");
            e.Property(x => x.ProgramId).HasColumnName("program_id");
            e.Property(x => x.TotalFee).HasColumnName("total_fee");
            e.Property(x => x.DiscountPercent).HasColumnName("discount_percent").HasPrecision(5, 2);
            e.Property(x => x.DiscountAmount).HasColumnName("discount_amount");
            e.Property(x => x.TotalPayable).HasColumnName("total_payable");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasOne(x => x.EnrollmentBranch).WithMany().HasForeignKey(x => x.EnrollmentBranchId);
            e.HasOne(x => x.Program).WithMany().HasForeignKey(x => x.ProgramId);
        });

        modelBuilder.Entity<EnrollmentCourse>(e =>
        {
            e.ToTable("enrollment_courses");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.StudentId).HasColumnName("student_id");
            e.Property(x => x.CourseId).HasColumnName("course_id");
            e.Property(x => x.CourseName).HasColumnName("course_name").HasMaxLength(200).IsRequired();
            e.Property(x => x.FeeSnapshot).HasColumnName("fee_snapshot");
            e.HasOne(x => x.Student).WithMany(s => s.EnrollmentCourses).HasForeignKey(x => x.StudentId);
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId);
            e.HasIndex(x => new { x.StudentId, x.CourseId }).IsUnique();
        });

        modelBuilder.Entity<Payment>(e =>
        {
            e.ToTable("payments");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.StudentId).HasColumnName("student_id");
            e.Property(x => x.ReceivingBranchId).HasColumnName("receiving_branch_id");
            e.Property(x => x.ReceiptNumber).HasColumnName("receipt_number").HasMaxLength(10).IsFixedLength().IsRequired();
            e.Property(x => x.Amount).HasColumnName("amount");
            e.Property(x => x.ReceivedAt).HasColumnName("received_at");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.ReceiptNumber).IsUnique();
            e.HasOne(x => x.Student).WithMany(s => s.Payments).HasForeignKey(x => x.StudentId);
            e.HasOne(x => x.ReceivingBranch).WithMany().HasForeignKey(x => x.ReceivingBranchId);
        });

        modelBuilder.Entity<PaymentReversal>(e =>
        {
            e.ToTable("payment_reversals");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.PaymentId).HasColumnName("payment_id");
            e.Property(x => x.Reason).HasColumnName("reason").IsRequired();
            e.Property(x => x.ReversedAt).HasColumnName("reversed_at");
            e.HasIndex(x => x.PaymentId).IsUnique();
            e.HasOne(x => x.Payment).WithOne(p => p.Reversal).HasForeignKey<PaymentReversal>(x => x.PaymentId);
        });

        modelBuilder.Entity<IdempotencyRecord>(e =>
        {
            e.ToTable("idempotency_records");
            e.HasKey(x => new { x.IdempotencyKey, x.Operation });
            e.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128);
            e.Property(x => x.Operation).HasColumnName("operation").HasMaxLength(64);
            e.Property(x => x.RequestHash).HasColumnName("request_hash").HasMaxLength(64);
            e.Property(x => x.StatusCode).HasColumnName("status_code");
            e.Property(x => x.ResponseBody).HasColumnName("response_body").HasColumnType("jsonb");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
        });
    }
}
