public sealed class ScanService(ImageAnalysisClient client) : IScanService
{
    public async Task<ScanResponseDto> AnalyzeAsync(ScanRequestDto request, CancellationToken cancellationToken)
    {
        var image = await ScanRequestValidator.ValidateAsync(request, cancellationToken);
        var expectedCount = request.ExpectedArrowCount;
        await using var stream = image.OpenReadStream();
        var shots = await client.AnalyzeAsync(stream, expectedCount, cancellationToken);
        var status = ResultStatus(expectedCount, shots.Count);
        return new ScanResponseDto(Guid.NewGuid(), shots, status, expectedCount, shots.Count);
    }

    internal static string ResultStatus(int expected, int detected) =>
        detected < 1 || detected > expected ? throw new AnalysisServiceException(Errors.BadGateway)
        : detected == expected ? "completed" : "partial";
}
