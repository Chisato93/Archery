using System.Text.Json.Serialization;

namespace Archery.App.Contracts;

/// <summary>
/// SE-001 과녁 스캔 API 계약 (POST /api/v1/scan/target).
/// </summary>
public static class TargetScanEndpoints
{
    public const string ScanTarget = "api/v1/scan/target";
    public const int MinArrows = 2;
    public const int MaxArrows = 6;
    public const int DefaultArrows = 4;
    public const int DefaultDistanceMeters = 28;
}

public sealed record TargetScanRequestOptions(
    int ExpectedArrowCount = TargetScanEndpoints.DefaultArrows,
    int DistanceMeters = TargetScanEndpoints.DefaultDistanceMeters);

public sealed record TargetScanResponse(
    [property: JsonPropertyName("analysisId")] string AnalysisId,
    [property: JsonPropertyName("confidence")] double Confidence,
    [property: JsonPropertyName("shots")] List<TargetScanShotDto> Shots);

public sealed record TargetScanShotDto(
    [property: JsonPropertyName("arrowOrder")] int ArrowOrder,
    [property: JsonPropertyName("isHit")] bool IsHit,
    [property: JsonPropertyName("direction")] string Direction,
    [property: JsonPropertyName("normalizedX")] double NormalizedX,
    [property: JsonPropertyName("normalizedY")] double NormalizedY,
    [property: JsonPropertyName("score")] int? Score = null);

public sealed record TargetScanResult(
    TargetScanResponse Payload,
    bool IsFromFallback,
    string? Notice = null);
