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
    [property: JsonPropertyName("id")] Guid? Id,
    string? Status,
    List<TargetScanShotDto>? Shots,
    int? ExpectedCount,
    int? DetectedCount);

public sealed record TargetScanShotDto(
    [property: JsonRequired] int ArrowOrder,
    [property: JsonRequired] string Direction,
    [property: JsonRequired] double NormalizedX,
    [property: JsonRequired] double NormalizedY,
    int? Score = null,
    bool? IsHit = null)
{
    public string ResultText => Score is int score ? $"Score: {score}" : IsHit switch
    {
        true => "Hit",
        false => "Miss",
        null => ""
    };
}

public sealed record TargetScanError(string? Code);

public sealed record TargetScanResult(string Notice, IReadOnlyList<TargetScanShotDto>? Shots = null);
