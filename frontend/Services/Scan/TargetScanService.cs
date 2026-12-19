using Archery.App.Contracts;
using OpenCvSharp;

namespace Archery.App.Services;

public interface ITargetScanService
{
    Task<TargetScanResult> AnalyzeAsync(Stream image, int expected, CancellationToken ct = default);
}

public sealed class TargetScanService : ITargetScanService
{
    private const int MaxBytes = 10 * 1024 * 1024;
    private const string Invalid = "Cannot read this image. Choose a valid JPEG or PNG.";
    private const string NoTarget = "Target not detected. Retake the photo with the full target in view.";

    public Task<TargetScanResult> AnalyzeAsync(Stream image, int expected, CancellationToken ct = default)
        => Task.Run(() => Analyze(image, expected, ct), ct);

    // Bound reads even when the gallery supplies a non-seekable stream.
    // The first byte beyond 10 MiB rejects the image before decoding.
    private static TargetScanResult Analyze(Stream image, int expected, CancellationToken ct)
    {
        if (expected is < ArrowCount.Min or > ArrowCount.Max) return new("Select 2 to 6 arrows.");
        using var data = new MemoryStream();
        byte[] buffer = new byte[65536];
        int read;
        while ((read = image.Read(buffer, 0, buffer.Length)) > 0)
        {
            ct.ThrowIfCancellationRequested();
            if (data.Length + read > MaxBytes) return new("Choose an image no larger than 10 MB.");
            data.Write(buffer, 0, read);
        }
        var bytes = data.ToArray();
        if (bytes is not [255, 216, 255, ..] and not [137, 80, 78, 71, 13, 10, 26, 10, ..]) return new(Invalid);
#if ANDROID
        using var bounds = new Android.Graphics.BitmapFactory.Options { InJustDecodeBounds = true };
        using var header = Android.Graphics.BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, bounds);
        if (bounds.OutWidth <= 0 || bounds.OutHeight <= 0) return new(Invalid);
        if ((long)bounds.OutWidth * bounds.OutHeight > 24_000_000)
            return new("Choose a photo up to 24 megapixels.");
#endif
        ct.ThrowIfCancellationRequested();
        using var original = Cv2.ImDecode(bytes, ImreadModes.Color);
        if (original.Empty()) return new(Invalid);
        using var prepared = TargetPreprocessor.Prepare(original, ct);
        if (prepared is null) return new(NoTarget);
        ct.ThrowIfCancellationRequested();
        using var hsv = new Mat();
        Cv2.CvtColor(prepared, hsv, ColorConversionCodes.BGR2HSV);
        if (ColorTarget.Detect(hsv) is not Ring target) return new(NoTarget);
        var shots = ArrowDetector.Detect(prepared, hsv, target, expected, ct);
        ct.ThrowIfCancellationRequested();
        if (shots.Count == 0) return new("No arrows confirmed. Check the arrow count and retake the photo.");
        var summary = $"{shots.Count}/{expected} confirmed.";
        return new(shots.Count == expected ? $"Analysis complete. {summary}" : $"{summary} Unconfirmed: {expected - shots.Count}. Please review.", shots);
    }
}
