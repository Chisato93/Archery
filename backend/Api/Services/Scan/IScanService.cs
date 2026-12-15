public interface IScanService
{
    Task<ScanResponseDto> AnalyzeAsync(ScanRequestDto request, CancellationToken cancellationToken);
}
