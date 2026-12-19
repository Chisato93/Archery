using OpenCvSharp;
using static System.Math;

namespace Archery.App.Services;

internal static class Perspective
{
    public static Mat? Rectify(Mat image, Mat edges, Ring outer, Ring inner, double margin, int maxSide)
    {
        var normalize = Circle(outer);
        var relative = Multiply(Circle(inner), Circle(outer, inverse: true));
        double[,] unit = { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, -1 } };
        var conic = Multiply(Multiply(Transpose(relative), unit), relative);
        var pair = Multiply(unit, conic);
        using var matrix = Mat.FromArray(pair);
        using var values = new Mat();
        using var vectors = new Mat();
        Cv2.EigenNonSymmetric(matrix, values, vectors);
        // The smallest eigenvalue gives the projected center inside the outer circle.
        int row = Enumerable.Range(0, 3).MinBy(i => values.At<double>(i));
        double w = vectors.At<double>(row, 2);
        double x = vectors.At<double>(row, 0) / w, y = vectors.At<double>(row, 1) / w;
        if (!(x * x + y * y < 1)) return null;
        var correction = Shift(x, y);
        var inverse = Shift(-x, -y);
        var corrected = Multiply(Multiply(Transpose(inverse), conic), inverse);
        double a = corrected[0, 0], b = corrected[1, 1], c = corrected[0, 1];
        double gap = Sqrt((a - b) * (a - b) + 4 * c * c);
        if (!(a + b > gap && a + b + gap <= (a + b - gap) * 1.12 * 1.12)) return null;

        double sx = (double)edges.Width / image.Width, sy = (double)edges.Height / image.Height;
        int side = Min(maxSide, (int)Round(2 * outer.B * margin / Min(sx, sy)));
        double center = (side - 1) / 2.0, radius = center / margin;
        double[,] resize = { { sx, 0, (sx - 1) / 2 }, { 0, sy, (sy - 1) / 2 }, { 0, 0, 1 } };
        double[,] canvas = { { radius, 0, center }, { 0, radius, center }, { 0, 0, 1 } };
        using var transform = Mat.FromArray(Multiply(Multiply(canvas, correction), Multiply(normalize, resize)));
        return image.WarpPerspective(transform, new OpenCvSharp.Size(side, side));
    }

    // Normalize the ellipse without changing the orientation of the image.
    // The inverse maps the unit origin back to the ellipse center.
    private static double[,] Circle(Ring r, bool inverse = false)
    {
        double a = inverse ? r.A : 1 / r.A, b = inverse ? r.B : 1 / r.B;
        var u = r.Axis;
        double xx = a * u.X * u.X + b * u.Y * u.Y;
        double xy = (a - b) * u.X * u.Y;
        double yy = a * u.Y * u.Y + b * u.X * u.X;
        double x = r.Center.X, y = r.Center.Y;
        return new double[,] { { xx, xy, inverse ? x : -xx * x - xy * y }, { xy, yy, inverse ? y : -xy * x - yy * y }, { 0, 0, 1 } };
    }

    // Move the projected center to zero while preserving the unit circle.
    // Zero displacement yields the identity matrix.
    private static double[,] Shift(double x, double y)
    {
        double g = 1 / Sqrt(1 - x * x - y * y), k = g * g / (g + 1);
        return new double[,] { { 1 + k * x * x, k * x * y, -g * x }, { k * x * y, 1 + k * y * y, -g * y }, { -g * x, -g * y, g } };
    }

    // Transpose the three homogeneous coordinates for conic transformations.
    // Element [1,0] becomes element [0,1].
    private static double[,] Transpose(double[,] m) => new double[,]
    {
        { m[0, 0], m[1, 0], m[2, 0] }, { m[0, 1], m[1, 1], m[2, 1] }, { m[0, 2], m[1, 2], m[2, 2] }
    };

    // Compose two 3 by 3 image transformations in column-vector order.
    // Multiply(canvas, correction) applies the correction first.
    private static double[,] Multiply(double[,] left, double[,] right)
    {
        double[,] result = new double[3, 3];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                for (int k = 0; k < 3; k++)
                    result[i, j] += left[i, k] * right[k, j];
        return result;
    }
}
