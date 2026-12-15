using System.Net.Http.Headers;
using System.Text.Json;

public sealed class ImageAnalysisClient(HttpClient http)
{
    private sealed record Reply(string? Status, string? Code, int? ExpectedCount, int? DetectedCount, List<ShotResultDto>? Shots);

    public async Task<List<ShotResultDto>> AnalyzeAsync(Stream image, int expectedCount, CancellationToken cancellationToken)
    {
        using var body = new StreamContent(image);
        body.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        try
        {
            using var response = await http.PostAsync($"internal/scan/preprocess/?expectedCount={expectedCount}", body, cancellationToken);
            if (response.Content.Headers.ContentType?.MediaType != "application/json")
                throw new AnalysisServiceException(Errors.BadGateway);

            var reply = await response.Content.ReadFromJsonAsync<Reply>(cancellationToken: cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.OK && reply is { Code: null, Shots: { Count: > 0 } shots }
                && reply.ExpectedCount == expectedCount && reply.DetectedCount == shots.Count && shots.Count <= expectedCount
                && reply.Status == ScanService.ResultStatus(expectedCount, shots.Count)
                && shots.All(s => s is { Score: >= 0 and <= 10, ArrowOrder: > 0 } && s.ArrowOrder <= expectedCount
                    && !string.IsNullOrWhiteSpace(s.Direction) && double.IsFinite(s.NormalizedX) && double.IsFinite(s.NormalizedY))
                && shots.DistinctBy(s => s.ArrowOrder).Count() == shots.Count)
                return shots;

            throw MapFailure((int)response.StatusCode, reply);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AnalysisServiceException(Errors.GatewayTimeout, ex);
        }
        catch (HttpRequestException ex)
        {
            throw new AnalysisServiceException(Errors.ServiceUnavailable, ex);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            throw new AnalysisServiceException(Errors.BadGateway, ex);
        }
    }

    // 内部のHTTPステータスとコードの組を公開APIの例外に変換する。
    // 例: 422 TARGET_NOT_FOUND は AnalysisFailedException に変換する。
    private static Exception MapFailure(int status, Reply? reply) => (status, reply) switch
    {
        (400, { Code: "INVALID_IMAGE", Status: null }) => new InvalidImageException(),
        (413, { Code: "FILE_SIZE_EXCEEDED", Status: null }) => new FileSizeExceededException(),
        (422, { Code: "TARGET_NOT_FOUND" or "NO_RESULTS", Status: null }) => new AnalysisFailedException(),
        (500, { Code: "PROCESSING_ERROR", Status: null }) => new AnalysisServiceException(Errors.InternalServerError),
        (503, { Code: "SCORER_UNAVAILABLE", Status: null }) => new AnalysisServiceException(Errors.ScorerUnavailable),
        (503, { Code: "BUSY", Status: null }) => new AnalysisServiceException(Errors.ServiceUnavailable),
        _ => new AnalysisServiceException(Errors.BadGateway)
    };
}
