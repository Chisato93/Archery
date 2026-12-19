using Archery.App.Contracts;
using OpenCvSharp;
using static System.Math;

namespace Archery.App.Services;

internal readonly record struct Pixel(double X, double Y)
{
    public double Length => Sqrt(X * X + Y * Y);
    public double Dot(Pixel b) => X * b.X + Y * b.Y;
    public Pixel Normal => new(-Y, X);
    public static Pixel operator +(Pixel a, Pixel b) => new(a.X + b.X, a.Y + b.Y);
    public static Pixel operator -(Pixel a, Pixel b) => new(a.X - b.X, a.Y - b.Y);
    public static Pixel operator *(Pixel a, double k) => new(a.X * k, a.Y * k);
}

internal readonly record struct Ring(Pixel Center, double A, double B, double Angle)
{
    public double Radius => (A + B) / 2;
    public Pixel Axis => new(Cos(Angle), Sin(Angle));

    public static Ring Fit(OpenCvSharp.Point[] points)
    {
        var e = Cv2.FitEllipse(points);
        return new(new(e.Center.X, e.Center.Y), e.Size.Width / 2, e.Size.Height / 2, e.Angle * PI / 180);
    }

    public Pixel Normalize(Pixel p)
    {
        var delta = p - Center;
        return new(delta.Dot(Axis) / A, delta.Dot(Axis.Normal) / B);
    }

    public Pixel Offset(double theta) => Axis * (A * Cos(theta)) + Axis.Normal * (B * Sin(theta));
}

internal static class ColorTarget
{
    public static Ring? Detect(Mat hsv)
    {
        using var blue = new Mat();
        Cv2.InRange(hsv, new Scalar(85, 70, 60), new Scalar(135, 255, 255), blue);
        if (FindBands(blue, hsv) is Ring target) return target;
        int width = 2 * Math.Clamp(Min(hsv.Width, hsv.Height) / 120, 2, 12) + 1;
        using var kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new OpenCvSharp.Size(width, width));
        Cv2.MorphologyEx(blue, blue, MorphTypes.Close, kernel);
        return FindBands(blue, hsv);
    }

    // Fit the blue perimeter and always validate against the unmodified color image.
    // A thin shaft may split the mask, while a solid blue disk still fails band checks.
    private static Ring? FindBands(Mat blue, Mat hsv)
    {
        var contours = Cv2.FindContoursAsArray(blue, RetrievalModes.External, ContourApproximationModes.ApproxNone);
        foreach (var points in contours.Where(p => p.Length >= 5).OrderByDescending(p => Cv2.ContourArea(p)))
        {
            if (Cv2.ContourArea(points) < .05 * hsv.Width * hsv.Height) break;
            var ring = Ring.Fit(points);
            if (!(ring.A > 0 && ring.B > 0) || Max(ring.A, ring.B) > 1.3 * Min(ring.A, ring.B)) continue;
            // The outer edge of blue is at six tenths of the target radius.
            var target = ring with { A = ring.A / .6, B = ring.B / .6 };
            if (MatchesBands(hsv, target)) return target;
        }
        return null;
    }

    // Check paired scoring zones along 48 rays to reject unrelated blue disks.
    // At least 34 of 96 samples in each pair must match its color.
    private static bool MatchesBands(Mat hsv, Ring target)
    {
        int[] matches = new int[5];
        for (int ray = 0; ray < 48; ray++)
        {
            var offset = target.Offset(ray * Tau / 48);
            for (int zone = 0; zone < 10; zone++)
            {
                var p = target.Center + offset * ((zone + .5) / 10);
                int x = (int)Round(p.X), y = (int)Round(p.Y);
                if (x < 0 || x >= hsv.Width || y < 0 || y >= hsv.Height) continue;
                var color = hsv.At<Vec3b>(y, x);
                var h = color.Item0;
                var s = color.Item1;
                var v = color.Item2;
                bool vivid = s >= 70 && v >= 60;
                bool ok = (zone / 2) switch
                {
                    0 => vivid && h is >= 15 and <= 40,
                    1 => vivid && h is <= 12 or >= 165,
                    2 => vivid && h is >= 85 and <= 135,
                    3 => v <= 95,
                    _ => s <= 80 && v >= 140
                };
                if (ok) matches[zone / 2]++;
            }
        }
        return matches.All(n => n >= 34);
    }

    public static TargetShot? Score(Ring target, int order, Pixel tip)
    {
        var p = target.Normalize(tip);
        double d = p.Length;
        if (!double.IsFinite(d) || d > 1.1) return null;
        int score = d > 1 + 1e-12 ? 0 : 11 - Max(1, (int)Ceiling((d - 1e-12) * 10));
        int hour = (int)Floor((Atan2(p.X, -p.Y) * 180 / PI + 15) / 30 + 12) % 12;
        string direction = d * target.Radius <= .5 ? "Center" : $"Clock{(hour == 0 ? 12 : hour)}";
        return new(order, direction, p.X, p.Y, score);
    }
}
