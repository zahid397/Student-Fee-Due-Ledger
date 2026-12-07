using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.DTOs;
using StudentFeeLedger.Api.Services;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
[Route("programs")]
public sealed class ProgramsController : ControllerBase
{
    private readonly CatalogService _catalog;

    public ProgramsController(CatalogService catalog)
    {
        _catalog = catalog;
    }

    [HttpPost]
    public async Task<ActionResult<ProgramDto>> Create([FromBody] CreateProgramRequest request, CancellationToken ct)
    {
        var program = await _catalog.CreateProgramAsync(request, ct);
        return Created($"/programs/{program.Id}", program);
    }

    [HttpGet]
    public async Task<ActionResult<List<ProgramDto>>> List(CancellationToken ct)
    {
        return Ok(await _catalog.GetProgramsAsync(ct));
    }
}
