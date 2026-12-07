using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.DTOs;
using StudentFeeLedger.Api.Services;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
[Route("payments")]
public sealed class PaymentsController : ControllerBase
{
    private readonly PaymentLedgerService _ledger;

    public PaymentsController(PaymentLedgerService ledger)
    {
        _ledger = ledger;
    }

    [HttpPost("{paymentId:long}/reversal")]
    public async Task<ActionResult<PaymentDto>> Reverse(
        long paymentId,
        [FromBody] ReversePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var (payment, statusCode) = await _ledger.ReversePaymentAsync(paymentId, request, idempotencyKey, ct);
        return StatusCode(statusCode, payment);
    }
}
