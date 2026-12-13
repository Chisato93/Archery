using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using Archery.App.Contracts;

namespace Archery.App.Services;

public sealed class TargetScanApiClient : ITargetScanApiClient
{
    private readonly HttpClient _httpClient;
    private readonly Uri? _baseUri;

    public TargetScanApiClient()
    {
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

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

        if (_baseUri is null || imageStream is null)
            return BuildFallback(arrowCount, "백엔드 미연결 상태 — 미리보기 목업 결과 표시");

        try
        {
            using var form = new MultipartFormDataContent();
            using var streamContent = new StreamContent(imageStream);
            streamContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");

            form.Add(streamContent, "image", string.IsNullOrWhiteSpace(fileName) ? "target.jpg" : fileName);
            form.Add(new StringContent(arrowCount.ToString()), "expectedArrowCount");
            form.Add(new StringContent(options.DistanceMeters.ToString()), "distanceMeters");

            var endpoint = new Uri(_baseUri, TargetScanEndpoints.ScanTarget);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = form };
            request.Headers.Add("X-App-Version", "1.0.0");

            using var response = await _httpClient.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                return BuildFallback(arrowCount, $"API 응답 오류 (HTTP {(int)response.StatusCode}) — 미리보기 목업 결과 표시");

            var payload = await response.Content.ReadFromJsonAsync<TargetScanResponse>(cancellationToken: ct);
            if (payload?.Shots is null || payload.Shots.Count == 0)
                return BuildFallback(arrowCount, "과녁 탄착 미검출 — 미리보기 목업 결과 표시");

            return new TargetScanResult(payload, IsFromFallback: false);
        }
        catch (Exception)
        {
            return BuildFallback(arrowCount, "백엔드 서버 연결 실패 — 미리보기 목업 결과 표시");
        }
    }

    private static TargetScanResult BuildFallback(int arrowCount, string notice)
    {
        string[] sampleDirections = ["Center", "Clock11", "Clock7", "Clock3", "Clock1", "Clock9"];
        var shots = new List<TargetScanShotDto>(arrowCount);

        for (int i = 0; i < arrowCount; i++)
        {
            bool isHit = i % 3 != 2;
            shots.Add(new TargetScanShotDto(
                ArrowOrder: i + 1,
                IsHit: isHit,
                Direction: sampleDirections[i % sampleDirections.Length],
                NormalizedX: Math.Round((i - 1.5) * 0.18, 2),
                NormalizedY: Math.Round((isHit ? -0.15 : 0.65), 2)));
        }

        var response = new TargetScanResponse(
            AnalysisId: $"mock-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}",
            Confidence: 0.90,
            Shots: shots);

        return new TargetScanResult(response, IsFromFallback: true, Notice: notice);
    }
}
