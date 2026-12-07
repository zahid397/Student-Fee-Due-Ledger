using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Data;
using StudentFeeLedger.Api.Domain;
using StudentFeeLedger.Api.DTOs;
using StudentFeeLedger.Api.Infrastructure;

namespace StudentFeeLedger.Api.Services;

public sealed class CatalogService
{
    private const string BranchesCacheKey = "catalog:branches:v1";
    private const string ProgramsCacheKey = "catalog:programs:v1";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

    private readonly LedgerDbContext _db;
    private readonly IReferenceCache _cache;

    public CatalogService(LedgerDbContext db, IReferenceCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<BranchDto> CreateBranchAsync(CreateBranchRequest request, CancellationToken ct = default)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainValidationException("Branch name is required.");

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        string code;
        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            code = request.Code.Trim();
            if (code.Length != 3 || !code.All(char.IsDigit) || code == "000")
                throw new DomainValidationException("Branch code must be a 3-digit number between 001 and 999.");
        }
        else
        {
            // Auto-assign next available 3-digit code (001..999)
            var existingCodes = await _db.Branches.Select(b => b.Code).ToListAsync(ct);
            int nextNum = existingCodes
                .Select(c => int.TryParse(c, out var n) ? n : 0)
                .DefaultIfEmpty(0)
                .Max() + 1;
            if (nextNum > 999)
                throw new DomainConflictException("Maximum number of branches (999) reached for 3-digit branch codes.");
            code = nextNum.ToString("D3");
        }

        if (await _db.Branches.AnyAsync(b => b.Name.ToLower() == name.ToLower(), ct))
            throw new DomainConflictException($"Branch '{name}' already exists.");
        if (await _db.Branches.AnyAsync(b => b.Code == code, ct))
            throw new DomainConflictException($"Branch code '{code}' is already in use.");

        var branch = new Branch
        {
            Name = name,
            Code = code,
            CreatedAt = DateTimeOffset.UtcNow
        };
        _db.Branches.Add(branch);
        await _db.SaveChangesAsync(ct);

        _db.BranchReceiptCounters.Add(new BranchReceiptCounter
        {
            BranchId = branch.Id,
            LastNumber = 0,
            UpdatedAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await _cache.RemoveAsync(BranchesCacheKey, ct);
        return new BranchDto(branch.Id, branch.Code, branch.Name, branch.CreatedAt);
    }

    public async Task<List<BranchDto>> GetBranchesAsync(CancellationToken ct = default)
    {
        var cached = await _cache.GetAsync<List<BranchDto>>(BranchesCacheKey, ct);
        if (cached is not null) return cached;

        var branches = await _db.Branches
            .AsNoTracking()
            .OrderBy(b => b.Code)
            .Select(b => new BranchDto(b.Id, b.Code, b.Name, b.CreatedAt))
            .ToListAsync(ct);

        await _cache.SetAsync(BranchesCacheKey, branches, CacheTtl, ct);
        return branches;
    }

    public async Task<ProgramDto> CreateProgramAsync(CreateProgramRequest request, CancellationToken ct = default)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainValidationException("Program name is required.");

        if (request.Courses is null || request.Courses.Count == 0)
            throw new DomainValidationException("A program must include at least one course.");

        var normalizedCourses = new List<(string Name, long Fee)>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var c in request.Courses)
        {
            var cName = c.Name?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(cName))
                throw new DomainValidationException("Every course must have a non-empty name.");
            if (c.CurrentFee < 0)
                throw new DomainValidationException($"Course fee for '{cName}' cannot be negative.");
            if (!seenNames.Add(cName))
                throw new DomainValidationException($"Duplicate course name '{cName}' in program.");
            normalizedCourses.Add((cName, c.CurrentFee));
        }

        if (await _db.Programs.AnyAsync(p => p.Name.ToLower() == name.ToLower(), ct))
            throw new DomainConflictException($"Program '{name}' already exists.");

        var now = DateTimeOffset.UtcNow;
        var program = new ProgramEntity
        {
            Name = name,
            CreatedAt = now,
            Courses = normalizedCourses.Select(c => new Course
            {
                Name = c.Name,
                CurrentFee = c.Fee,
                CreatedAt = now,
                UpdatedAt = now
            }).ToList()
        };

        _db.Programs.Add(program);
        await _db.SaveChangesAsync(ct);
        await _cache.RemoveAsync(ProgramsCacheKey, ct);

        return new ProgramDto(
            program.Id,
            program.Name,
            program.Courses.Select(c => new CourseDto(c.Id, c.ProgramId, c.Name, c.CurrentFee, c.UpdatedAt)).ToList(),
            program.CreatedAt);
    }

    public async Task<List<ProgramDto>> GetProgramsAsync(CancellationToken ct = default)
    {
        var cached = await _cache.GetAsync<List<ProgramDto>>(ProgramsCacheKey, ct);
        if (cached is not null) return cached;

        var programs = await _db.Programs
            .AsNoTracking()
            .Include(p => p.Courses)
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

        var result = programs.Select(p => new ProgramDto(
            p.Id,
            p.Name,
            p.Courses.OrderBy(c => c.Id)
                .Select(c => new CourseDto(c.Id, c.ProgramId, c.Name, c.CurrentFee, c.UpdatedAt))
                .ToList(),
            p.CreatedAt)).ToList();

        await _cache.SetAsync(ProgramsCacheKey, result, CacheTtl, ct);
        return result;
    }

    public async Task<CourseDto> UpdateCourseFeeAsync(long courseId, UpdateCourseFeeRequest request, CancellationToken ct = default)
    {
        if (request.CurrentFee < 0)
            throw new DomainValidationException("Course fee cannot be negative.");

        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, ct);
        if (course is null)
            throw new DomainNotFoundException($"Course {courseId} not found.");

        course.CurrentFee = request.CurrentFee;
        course.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);

        // Invalidate program catalogue cache immediately so new enrollments see updated fee
        await _cache.RemoveAsync(ProgramsCacheKey, ct);

        return new CourseDto(course.Id, course.ProgramId, course.Name, course.CurrentFee, course.UpdatedAt);
    }
}
