using Archery.App.Contracts;

namespace Archery.App.Views.Controls;

/// <summary>
/// Renders the circular archery target matching preview.css (.shot-target).
/// </summary>
public sealed class ScanTargetDrawable : IDrawable
{
    private static readonly Color InkPrimary = Color.FromArgb("#162238");
    private static readonly Color RingLine = Color.FromArgb("#E2E6EE");
    private static readonly Color Gold = Color.FromArgb("#FFDC5A");
    private static readonly Color GoldLine = Color.FromArgb("#D78E18");
    private static readonly Color Red = Color.FromArgb("#C83E37");
    private static readonly Color Blue = Color.FromArgb("#4E9FD8");
    private static readonly Color BlackRing = Color.FromArgb("#202A38");
    private static readonly Color Muted = Color.FromArgb("#8E98A8");

    public IReadOnlyList<TargetScanShotDto> Shots { get; set; } = [];

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float cx = dirtyRect.Width / 2f;
        float cy = dirtyRect.Height / 2f;
        float maxR = Math.Min(cx, cy) - 16f;

        // Outer white ring
        canvas.FillColor = Colors.White;
        canvas.FillCircle(cx, cy, maxR);
        canvas.StrokeColor = RingLine;
        canvas.StrokeSize = 1.5f;
        canvas.DrawCircle(cx, cy, maxR);

        // Inner white divider
        canvas.StrokeColor = Color.FromArgb("#D8DCE3");
        canvas.StrokeSize = 1f;
        canvas.DrawCircle(cx, cy, maxR * 0.86f);

        // Black ring
        canvas.FillColor = BlackRing;
        canvas.FillCircle(cx, cy, maxR * 0.72f);

        // Blue ring
        canvas.FillColor = Blue;
        canvas.FillCircle(cx, cy, maxR * 0.58f);

        // Red ring
        canvas.FillColor = Red;
        canvas.FillCircle(cx, cy, maxR * 0.44f);
        canvas.StrokeColor = Color.FromArgb("#A62D29");
        canvas.StrokeSize = 1f;
        canvas.DrawCircle(cx, cy, maxR * 0.36f);

        // Gold bullseye
        canvas.FillColor = Gold;
        canvas.FillCircle(cx, cy, maxR * 0.28f);
        canvas.StrokeColor = GoldLine;
        canvas.StrokeSize = 1f;
        canvas.DrawCircle(cx, cy, maxR * 0.14f);

        // Clock labels
        canvas.FontSize = 10;
        canvas.FontColor = Muted;
        canvas.DrawString("12", cx - 10, cy - maxR - 14, 20, 12, HorizontalAlignment.Center, VerticalAlignment.Center);
        canvas.DrawString("6", cx - 10, cy + maxR + 2, 20, 12, HorizontalAlignment.Center, VerticalAlignment.Center);
        canvas.DrawString("9", cx - maxR - 15, cy - 6, 12, 12, HorizontalAlignment.Center, VerticalAlignment.Center);
        canvas.DrawString("3", cx + maxR + 3, cy - 6, 12, 12, HorizontalAlignment.Center, VerticalAlignment.Center);

        // Shot number markers (.shot-number)
        canvas.FontSize = 10;
        for (int i = 0; i < Shots.Count; i++)
        {
            var shot = Shots[i];
            var (nx, ny) = ResolvePoint(shot);
            float px = cx + (float)(nx * maxR * 0.90);
            float py = cy + (float)(ny * maxR * 0.90);

            canvas.FillColor = InkPrimary;
            canvas.FillCircle(px, py, 10f);
            canvas.StrokeColor = Colors.White;
            canvas.StrokeSize = 1.5f;
            canvas.DrawCircle(px, py, 10f);

            canvas.FontColor = Colors.White;
            canvas.DrawString(shot.ArrowOrder.ToString(), px - 10, py - 8, 20, 16, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }

    private static (double X, double Y) ResolvePoint(TargetScanShotDto shot)
    {
        if (string.Equals(shot.Direction, "Center", StringComparison.OrdinalIgnoreCase))
            return (0.0, 0.0);

        double radius = shot.IsHit ? 0.34 : 0.78;
        int hour = shot.Direction switch
        {
            "Clock12" => 0,
            "Clock1" => 1,
            "Clock2" => 2,
            "Clock3" => 3,
            "Clock4" => 4,
            "Clock5" => 5,
            "Clock6" => 6,
            "Clock7" => 7,
            "Clock8" => 8,
            "Clock9" => 9,
            "Clock10" => 10,
            "Clock11" => 11,
            _ => -1
        };

        if (hour < 0)
            return (Math.Clamp(shot.NormalizedX, -0.95, 0.95), Math.Clamp(shot.NormalizedY, -0.95, 0.95));

        double angleRad = (hour * 30.0 - 90.0) * Math.PI / 180.0;
        return (Math.Cos(angleRad) * radius, Math.Sin(angleRad) * radius);
    }
}
