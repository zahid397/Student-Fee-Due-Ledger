using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.DTOs;
using StudentFeeLedger.Api.Services;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
[Route("students")]
public sealed class StudentsController : ControllerBase
{
    private readonly StudentEnrollmentService _enrollment;
    private readonly PaymentLedgerService _ledger;

    public StudentsController(StudentEnrollmentService enrollment, PaymentLedgerService ledger)
    {
        _enrollment = enrollment;
        _ledger = ledger;
    }

    [HttpPost]
    public async Task<ActionResult<StudentDetailDto>> Enroll([FromBody] EnrollStudentRequest request, CancellationToken ct)
    {
        var student = await _enrollment.EnrollStudentAsync(request, ct);
        return Created($"/students/{student.Id}", student);
    }

    [HttpGet]
    public async Task<ActionResult<List<StudentSummaryDto>>> List([FromQuery] string? search, CancellationToken ct)
    {
        return Ok(await _enrollment.GetStudentsAsync(search, ct));
    }

    [HttpGet("{studentId:long}")]
    public async Task<ActionResult<StudentDetailDto>> Detail(long studentId, CancellationToken ct)
    {
        return Ok(await _enrollment.GetStudentDetailAsync(studentId, ct));
    }

    [HttpPost("{studentId:long}/payments")]
    public async Task<ActionResult<PaymentDto>> RecordPayment(
        long studentId,
        [FromBody] CreatePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var (payment, statusCode) = await _ledger.RecordPaymentAsync(studentId, request, idempotencyKey, ct);
        return StatusCode(statusCode, payment);
    }
}
