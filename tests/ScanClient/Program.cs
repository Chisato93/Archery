using System.Net;
using System.Text.Json;
using Archery.App.Services;

var handler = new Stub();
using var http = new HttpClient(handler);
var api = new TargetScanApiClient(http);
if (http.Timeout != TimeSpan.FromSeconds(35)) throw new Exception("Timeout");

foreach (var (status, code, notice) in new[]
{
    (400, "MISSING_FIELD", "Choose a photo"),
    (400, "INVALID_FORMAT", "Cannot read"),
    (413, "FILE_SIZE_EXCEEDED", "10 MB"),
    (415, "UNSUPPORTED_FORMAT", "JPEG or PNG"),
    (422, "ANALYSIS_FAILED", "Target not detected"),
    (500, "INTERNAL_SERVER_ERROR", "could not process"),
    (502, "BAD_GATEWAY", "invalid response"),
    (503, "SCORER_UNAVAILABLE", "Scoring is not configured on the server"),
    (503, "SERVICE_UNAVAILABLE", "unavailable"),
    (504, "GATEWAY_TIMEOUT", "timed out"),
    (400, "UNKNOWN", "scan failed")
})
{
    handler.Status = status;
    handler.Body = JsonSerializer.Serialize(new { code, message = "private detail" });
    await Check(notice);
}
handler.Body = "<html>private detail</html>";
await Check("scan failed");
handler.Status = 200;
await Check("invalid response");
handler.Body = """{"status":"preprocessed","expectedCount":4,"detectedCount":0,"shots":[]}""";
await Check("invalid response");
handler.Body = """{"status":"partial","expectedCount":4,"detectedCount":0,"shots":[]}""";
await Check("invalid response");
handler.Body = """{"shots":[]}""";
await Check("invalid response");
handler.Body = """{"shots":[{}]}""";
await Check("invalid response");
var scores = new[] { 10, 9, 0, 7 }.Select((score, i) =>
    new { arrowOrder = i + 1, direction = "Center", normalizedX = 0, normalizedY = 0, score }).ToArray();
handler.Body = JsonSerializer.Serialize(new { status = "completed", expectedCount = 4, detectedCount = 4, shots = scores });
await Check("Analysis complete. 4/4 confirmed.", "Score: 10");
var partial = new { status = "partial", expectedCount = 4, detectedCount = 1, shots = new[] { scores[2] } };
handler.Body = JsonSerializer.Serialize(partial);
await Check("1/4 confirmed. Unconfirmed: 3.", "Score: 0");
foreach (var invalid in new[]
{
    partial with { status = "completed" }, partial with { detectedCount = 2 }, partial with { shots = new[] { scores[2] with { score = -1 } } },
    partial with { expectedCount = 3 }, partial with { shots = new[] { scores[2], scores[2] }, detectedCount = 2 },
    partial with { shots = new[] { scores[2] with { score = 11 } } }
})
{
    handler.Body = JsonSerializer.Serialize(invalid);
    await Check("invalid response");
}
handler.Failure = new HttpRequestException();
await Check("Cannot reach");
handler.Failure = new TaskCanceledException();
await Check("timed out");
using var cancel = new CancellationTokenSource();
cancel.Cancel();
try
{
    await api.AnalyzeTargetAsync(new MemoryStream(), "scan.png", new(), cancel.Token);
    throw new Exception("Expected cancellation");
}
catch (OperationCanceledException)
{
    Console.WriteLine("Cancellation propagated");
}

// Check both the visible text and the absence of placeholder results.
// Example: a timeout has no shots and never displays the server message.
async Task Check(string expected, string? shot = null)
{
    var result = await api.AnalyzeTargetAsync(new MemoryStream([1]), "scan.png", new());
    if (result.Notice.Contains("Total score", StringComparison.OrdinalIgnoreCase)) throw new Exception(result.Notice);
    if (!result.Notice.Contains(expected) || result.Notice.Contains("private detail") || result.Shots?.First().ResultText != shot)
        throw new Exception(result.Notice);
    Console.WriteLine(result.Notice);
}

sealed class Stub : HttpMessageHandler
{
    public int Status { get; set; }
    public string Body { get; set; } = "";
    public Exception? Failure { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Failure != null) throw Failure;
        return Task.FromResult(new HttpResponseMessage((HttpStatusCode)Status) { Content = new StringContent(Body) });
    }
}
