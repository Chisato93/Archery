using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/v1/scan")]
[GlobalExceptionHandler]
public class ScanController(IScanService scanService) : ControllerBase
{
    [HttpPost("target")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<ScanResponseDto>> AnalyzeTarget(
        [FromForm] ScanRequestDto request,
        CancellationToken cancellationToken)
    {
        return Ok(await scanService.AnalyzeAsync(request, cancellationToken));
    }
}
