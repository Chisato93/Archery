using Archery.App.Contracts;

namespace Archery.App.Services;

public interface ITargetScanApiClient
{
    Task<TargetScanResult> AnalyzeTargetAsync(
        Stream? imageStream,
        string? fileName,
        TargetScanRequestOptions options,
        CancellationToken ct = default);
}
