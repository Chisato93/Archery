using OpenCvSharp;
using static System.Math;
using Size = OpenCvSharp.Size;
using Point = OpenCvSharp.Point;

namespace Archery.App.Services;

internal static class TargetPreprocessor
{
    private const int MaxSide = 1600;
    private const double Margin = 1.15;

    public static Mat? Prepare(Mat image, CancellationToken ct)
    {
        using var reduced = new Mat();
        Cv2.Resize(image, reduced, Scaled(image));
        using var edges = new Mat();
        Cv2.GaussianBlur(reduced, reduced, new Size(5, 5), 0);
        Cv2.Canny(reduced, edges, 100, 200);
        var contours = Cv2.FindContoursAsArray(edges, RetrievalModes.List, ContourApproximationModes.ApproxSimple);
        Cv2.BitwiseNot(edges, edges);
        using var distance = new Mat();
        Cv2.DistanceTransform(edges, distance, DistanceTypes.L2, DistanceTransformMasks.Mask3);
        List<Ring> rings = [];
        foreach (var points in contours)
        {
            ct.ThrowIfCancellationRequested();
            if (points.Length < 20) continue;
            var ring = Refine(points);
            if (Supported(ring, distance)) rings.Add(ring);
        }

        foreach (var outer in rings.OrderByDescending(r => r.A * r.B))
        {
            ct.ThrowIfCancellationRequested();
            foreach (var inner in rings)
            {
                double x = inner.A / outer.A, y = inner.B / outer.B;
                if (x is <= .2 or >= .85 || y is <= .2 or >= .85 || Abs(x - y) >= .15) continue;
                double offset = (outer.Center - inner.Center).Length / (2 * outer.A);
                if (offset >= .12 || (outer.B / outer.A >= 1.15 && Abs(Cos(outer.Angle - inner.Angle)) <= Cos(PI / 12))) continue;
                return outer.B / outer.A <= 1.01 && offset <= .005
                    ? Crop(image, edges, outer)
                    : Perspective.Rectify(image, edges, outer, inner, Margin, MaxSide);
            }
        }
        return null;
    }

    // Downsample detection and crop images without stretching the target.
    // A 3200 by 2400 photo yields a 1600 by 1200 edge map.
    private static Size Scaled(Mat image)
    {
        double scale = Min(1, (double)MaxSide / Max(image.Width, image.Height));
        return new(Max(1, (int)Round(image.Width * scale)), Max(1, (int)Round(image.Height * scale)));
    }

    // Refit the contour after removing points far from the ellipse.
    // A normalized radius of 1.2 is outside the 12 percent tolerance.
    private static Ring Refine(Point[] points)
    {
        var ring = Ring.Fit(points);
        for (int i = 0; i < 3 && ring.A > 0 && ring.B > 0; i++)
        {
            var keep = points.Where(p => Abs(ring.Normalize(new(p.X, p.Y)).Length - 1) < .12).ToArray();
            if (keep.Length < 20 || keep.Length == points.Length) break;
            points = keep;
            ring = Ring.Fit(keep);
        }
        return ring;
    }

    // Require edge support around the ellipse, including partially occluded targets.
    // Eight of twelve sectors with five supported samples each suffice.
    private static bool Supported(Ring r, Mat distances)
    {
        int w = distances.Width, h = distances.Height;
        if (!(r.A >= 10 && r.B >= r.A && r.B <= 3 * r.A && 4 * r.A * r.B >= w * h * .01 && r.B <= .75 * Max(w, h)
            && r.Center.X >= 0 && r.Center.X < w && r.Center.Y >= 0 && r.Center.Y < h && double.IsFinite(r.Angle))) return false;
        int sectors = 0;
        for (int sector = 0; sector < 12; sector++)
        {
            int hits = 0;
            for (int i = 0; i < 10; i++)
            {
                var p = r.Center + r.Offset((sector * 10 + i) * Tau / 120);
                int x = (int)Round(p.X), y = (int)Round(p.Y);
                if (x >= 0 && x < w && y >= 0 && y < h && distances.At<float>(y, x) <= Max(2, r.A * .01)) hits++;
            }
            if (hits >= 5) sectors++;
        }
        return sectors >= 8;
    }

    // Map the rotated bounding box back to the original photo before cropping.
    // A target near a border is clipped to available pixels.
    private static Mat Crop(Mat image, Mat edges, Ring outer)
    {
        var axis = outer.Axis;
        double dx = Margin * (Abs(axis.X) * outer.A + Abs(axis.Y) * outer.B);
        double dy = Margin * (Abs(axis.Y) * outer.A + Abs(axis.X) * outer.B);
        double sx = (double)image.Width / edges.Width, sy = (double)image.Height / edges.Height;
        int x = Max(0, (int)Floor((outer.Center.X - dx) * sx));
        int y = Max(0, (int)Floor((outer.Center.Y - dy) * sy));
        int right = Min(image.Width, (int)Ceiling((outer.Center.X + dx) * sx));
        int bottom = Min(image.Height, (int)Ceiling((outer.Center.Y + dy) * sy));
        using var crop = new Mat(image, new OpenCvSharp.Rect(x, y, right - x, bottom - y));
        return crop.Resize(Scaled(crop));
    }
}
