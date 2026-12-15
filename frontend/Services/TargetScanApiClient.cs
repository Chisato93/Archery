using System.Text.Json;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using Archery.App.Contracts;

namespace Archery.App.Services;

public sealed class TargetScanApiClient : ITargetScanApiClient
{
    private readonly HttpClient _httpClient;
    private readonly Uri? _baseUri;

    public TargetScanApiClient() : this(new HttpClient()) { }

    internal TargetScanApiClient(HttpClient client)
    {
        _httpClient = client;
        _httpClient.Timeout = TimeSpan.FromSeconds(35);

        string? address = typeof(TargetScanApiClient).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attr => attr.Key == "ArcheryApiUrl")?.Value;

        if (Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            _baseUri = new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
        }
    }

    public async Task<TargetScanResult> AnalyzeTargetAsync(
        Stream? imageStream,
        string? fileName,
        TargetScanRequestOptions options,
        CancellationToken ct = default)
    {
        int arrowCount = Math.Clamp(options.ExpectedArrowCount, TargetScanEndpoints.MinArrows, TargetScanEndpoints.MaxArrows);

        if (imageStream is null)
            return new("Could not open the photo. Choose another image.");
        if (_baseUri is null)
            return new("The scan server address is not configured.");

        try
        {
            using var form = new MultipartFormDataContent();
            using var streamContent = new StreamContent(imageStream);
            streamContent.Headers.ContentType = new MediaTypeHeaderValue(
                string.Equals(Path.GetExtension(fileName), ".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg");

            form.Add(streamContent, "image", string.IsNullOrWhiteSpace(fileName) ? "target.jpg" : fileName);
            form.Add(new StringContent(arrowCount.ToString()), "expectedArrowCount");
            form.Add(new StringContent(options.DistanceMeters.ToString()), "distanceMeters");

            var endpoint = new Uri(_baseUri, TargetScanEndpoints.ScanTarget);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = form };
            request.Headers.Add("X-App-Version", "1.0.0");

            using var response = await _httpClient.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                return new(await ReadErrorAsync(response, ct));

            var payload = await response.Content.ReadFromJsonAsync<TargetScanResponse>(cancellationToken: ct);
            return Present(payload, arrowCount);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new("The scan timed out. Please try again.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return new("Cannot reach the scan server. Check your connection and try again.");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            return new("The scan server returned an invalid response. Please try again.");
        }
    }

    // Only accept confirmed results consistent with the requested count.
    // Example: a success response with an empty list is invalid.
    private static TargetScanResult Present(TargetScanResponse? payload, int expected)
    {
        var invalid = new TargetScanResult("The scan server returned an invalid response. Please try again.");
        if (payload is not { Shots: { } shots } || payload.ExpectedCount != expected
            || payload.DetectedCount != shots.Count || shots.Count > expected)
            return invalid;

        if (shots.Count == 0 || payload.Status != (shots.Count == expected ? "completed" : "partial")
            || !shots.All(s => s is { ArrowOrder: > 0, Score: >= 0 and <= 10 } && s.ArrowOrder <= expected
                && !string.IsNullOrWhiteSpace(s.Direction) && double.IsFinite(s.NormalizedX) && double.IsFinite(s.NormalizedY))
            || shots.DistinctBy(s => s.ArrowOrder).Count() != shots.Count)
            return invalid;

        var missing = expected - shots.Count;
        var summary = $"{shots.Count}/{expected} confirmed.";
        return new(missing == 0 ? $"Analysis complete. {summary}" : $"{summary} Unconfirmed: {missing}. Please review.", shots);
    }

    // Match trusted codes to HTTP status and keep raw server details out of the UI.
    // Example: ANALYSIS_FAILED with HTTP 422 asks the user to retake the photo.
    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        string? code = null;
        try
        {
            code = (await response.Content.ReadFromJsonAsync<TargetScanError>(cancellationToken: ct))?.Code;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            // Proxies may return an empty or HTML error page. Use the HTTP status.
        }

        return ((int)response.StatusCode, code) switch
        {
            (400, "MISSING_FIELD") => "Choose a photo before scanning.",
            (400, "INVALID_FORMAT") => "Cannot read this image. Choose a valid JPEG or PNG.",
            (413, _) => "Choose an image no larger than 10 MB.",
            (415, _) => "Choose a JPEG or PNG image.",
            (422, "ANALYSIS_FAILED") => "Target not detected. Retake the photo with the full target in view.",
            (500, _) => "The server could not process the image. Please try again.",
            (502, _) => "The analysis service returned an invalid response. Please try again.",
            (503, "SCORER_UNAVAILABLE") => "Scoring is not configured on the server. Contact the administrator.",
            (503, _) => "The analysis service is unavailable. Try again later.",
            (504, _) => "The scan timed out. Please try again.",
            _ => "The scan failed. Please try again."
        };
    }
}
