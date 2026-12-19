using Archery.App.Contracts;
using OpenCvSharp;
using static System.Math;

namespace Archery.App.Services;

internal static class ArrowDetector
{
    private readonly record struct Segment(Pixel Start, Pixel End)
    {
        public double Length => (End - Start).Length;
        public Pixel Direction => (End - Start) * (1 / Length);
        public (double Low, double High) Project(Pixel origin, Pixel axis)
        {
            double a = (Start - origin).Dot(axis), b = (End - origin).Dot(axis);
            return (Min(a, b), Max(a, b));
        }
    }

    public static List<TargetShot> Detect(Mat image, Mat hsv, Ring target, int expected, CancellationToken ct)
    {
        var tails = FindTails(hsv, target);
        if (tails.Length == 0 || tails.Length > expected) return [];
        ct.ThrowIfCancellationRequested();
        using var blurred = new Mat();
        using var edges = new Mat();
        Cv2.GaussianBlur(image, blurred, new OpenCvSharp.Size(5, 5), 1.2);
        Cv2.Canny(blurred, edges, 45, 130);
        var lines = Cv2.HoughLinesP(edges, 1, PI / 180, 40, 35, 20)
            .Select(l => new Segment(new(l.P1.X, l.P1.Y), new(l.P2.X, l.P2.Y)))
            .Where(l => l.Length >= 35).ToArray();
        List<TargetShot> shots = [];
        for (int i = 0; i < tails.Length; i++)
        {
            ct.ThrowIfCancellationRequested();
            if (FindTip(hsv, lines, tails[i], target) is Pixel tip && ColorTarget.Score(target, i + 1, tip) is { } shot)
                shots.Add(shot);
        }
        return shots;
    }

    // Merge adjacent orange and red fletching components by area.
    // Two overlapping masks for one tail yield one weighted center.
    private static Pixel[] FindTails(Mat hsv, Ring target)
    {
        List<(Pixel Center, double Area)> groups = [];
        using var mask = new Mat();
        using var labels = new Mat();
        using var stats = new Mat();
        using var centers = new Mat();
        foreach (var (low, high) in new[] { (new Scalar(5, 120, 90), 27), (new Scalar(0, 100, 70), 12) })
        {
            Cv2.InRange(hsv, low, new Scalar(high, 255, 255), mask);
            int count = Cv2.ConnectedComponentsWithStats(mask, labels, stats, centers, PixelConnectivity.Connectivity8);
            for (int i = 1; i < count; i++)
            {
                double area = stats.At<int>(i, 4);
                if (area is < 250 or > 8000 || Max(stats.At<int>(i, 2), stats.At<int>(i, 3)) < 20) continue;
                var p = new Pixel(centers.At<double>(i, 0), centers.At<double>(i, 1));
                int index = groups.FindIndex(g => (g.Center - p).Length < 85);
                if (index < 0) groups.Add((p, area));
                else
                {
                    var g = groups[index];
                    groups[index] = ((g.Center * g.Area + p * area) * (1 / (g.Area + area)), g.Area + area);
                }
            }
        }
        return groups.Where(g => g.Area >= 700 && (g.Center - target.Center).Length / target.Radius is >= .25 and <= 1.1)
            .Select(g => g.Center).OrderBy(p => p.Y).ThenBy(p => p.X).ToArray();
    }

    // Pick the longest well-aligned shaft near the tail, then join nearby collinear edges.
    // A gap larger than 35 pixels stops the shaft before an unrelated printed line.
    private static Pixel? FindTip(Mat hsv, Segment[] lines, Pixel origin, Ring target)
    {
        var delta = target.Center - origin;
        var inward = delta * (1 / delta.Length);
        Segment seed = default;
        double best = 0;
        foreach (var line in lines)
        {
            double alignment = Abs(line.Direction.Dot(inward));
            double offset = Abs(line.Direction.Normal.Dot(origin - line.Start));
            var range = line.Project(origin, inward);
            if (alignment < Cos(35 * PI / 180) || offset > 65 || range.High < 40 || range.Low > 220) continue;
            double weight = line.Length * alignment / (1 + offset * .02);
            if (weight > best) (seed, best) = (line, weight);
        }
        if (best == 0) return null;
        var axis = seed.Direction.Dot(inward) < 0 ? seed.Direction * -1 : seed.Direction;
        var normal = axis.Normal;
        var baseline = origin + normal * (seed.Start - origin).Dot(normal);
        var initial = seed.Project(baseline, axis);
        List<(double Low, double High)> intervals = [];
        double endpoint = -1;
        foreach (var line in lines)
        {
            if (Abs(line.Direction.Dot(axis)) < Cos(8 * PI / 180)) continue;
            var offset = line.Project(baseline, normal);
            if (offset.Low < -30 || offset.High > 30) continue;
            var range = line.Project(baseline, axis);
            if (range.High < 0 || range.High > delta.Length + target.Radius * .1) continue;
            intervals.Add(range);
            if (range.Low <= initial.High + 25 && range.High >= initial.Low - 25) endpoint = Max(endpoint, range.High);
        }
        if (endpoint < 0) return null;
        intervals.Sort();
        foreach (var range in intervals)
        {
            if (range.Low > endpoint + 35) break;
            endpoint = Max(endpoint, range.High);
        }
        return RefineTip(hsv, origin, axis, endpoint) ?? baseline + axis * endpoint;
    }

    // Confirm the end of a dark shaft against the colored paper near the line estimate.
    // A printed ring beyond the tip can otherwise extend a line across a score boundary.
    private static Pixel? RefineTip(Mat hsv, Pixel origin, Pixel axis, double endpoint)
    {
        int run = 0, gap = 0;
        Pixel? end = null;
        for (double t = Max(0, endpoint - 55); t <= endpoint + 35; t++)
        {
            var center = origin + axis * t;
            int dark = 0;
            double offset = 0;
            for (int k = -16; k <= 16; k++)
            {
                var p = center + axis.Normal * k;
                int x = (int)Round(p.X), y = (int)Round(p.Y);
                if (x < 0 || x >= hsv.Width || y < 0 || y >= hsv.Height) continue;
                var pixel = hsv.At<Vec3b>(y, x);
                if (pixel.Item1 > 85 || pixel.Item2 > 140) continue;
                dark++;
                offset += k;
            }
            if (dark is >= 3 and <= 24)
            {
                gap = 0;
                if (++run >= 12) end = center + axis.Normal * (offset / dark);
            }
            else if (++gap >= 4)
            {
                if (end is not null) return end;
                run = 0;
            }
        }
        return null;
    }
}
