using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.DTOs;
using StudentFeeLedger.Api.Services;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
[Route("courses")]
public sealed class CoursesController : ControllerBase
{
    private readonly CatalogService _catalog;

    public CoursesController(CatalogService catalog)
    {
        _catalog = catalog;
    }

    [HttpPatch("{courseId:long}")]
    public async Task<ActionResult<CourseDto>> UpdateFee(
        long courseId,
        [FromBody] UpdateCourseFeeRequest request,
        CancellationToken ct)
    {
        return Ok(await _catalog.UpdateCourseFeeAsync(courseId, request, ct));
    }
}
