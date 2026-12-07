using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Data;
using StudentFeeLedger.Api.Infrastructure;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
[Route("health")]
public sealed class HealthController : ControllerBase
{
    private readonly LedgerDbContext _db;
    private readonly IReferenceCache _cache;

    public HealthController(LedgerDbContext db, IReferenceCache cache)
    {
        _db = db;
        _cache = cache;
    }

    [HttpGet]
    public async Task<ActionResult> Check(CancellationToken ct)
    {
        var dbOk = await _db.Database.CanConnectAsync(ct);
        var redisOk = await _cache.IsHealthyAsync();
        if (!dbOk)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { status = "degraded", postgres = false, redis = redisOk });

        return Ok(new { status = "ok", postgres = true, redis = redisOk });
    }
}
