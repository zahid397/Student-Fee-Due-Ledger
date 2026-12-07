using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.DTOs;
using StudentFeeLedger.Api.Services;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
[Route("branches")]
public sealed class BranchesController : ControllerBase
{
    private readonly CatalogService _catalog;
    private readonly PaymentLedgerService _ledger;

    public BranchesController(CatalogService catalog, PaymentLedgerService ledger)
    {
        _catalog = catalog;
        _ledger = ledger;
    }

    [HttpPost]
    public async Task<ActionResult<BranchDto>> Create([FromBody] CreateBranchRequest request, CancellationToken ct)
    {
        var branch = await _catalog.CreateBranchAsync(request, ct);
        return Created($"/branches/{branch.Id}", branch);
    }

    [HttpGet]
    public async Task<ActionResult<List<BranchDto>>> List(CancellationToken ct)
    {
        return Ok(await _catalog.GetBranchesAsync(ct));
    }

    [HttpGet("{branchId:long}/collections")]
    public async Task<ActionResult<DailyCollectionReportDto>> DailyCollections(
        long branchId,
        [FromQuery] string date,
        CancellationToken ct)
    {
        return Ok(await _ledger.GetDailyCollectionReportAsync(branchId, date, ct));
    }

    [HttpGet("{branchId:long}/dues")]
    public async Task<ActionResult<BranchDueReportDto>> BranchDues(long branchId, CancellationToken ct)
    {
        return Ok(await _ledger.GetBranchDueReportAsync(branchId, ct));
    }
}
