namespace Archery.App.Models;

public enum ShotDirection
{
    Center,
    Clock1,
    Clock2,
    Clock3,
    Clock4,
    Clock5,
    Clock6,
    Clock7,
    Clock8,
    Clock9,
    Clock10,
    Clock11,
    Clock12
}

public static class ShotDirectionExtensions
{
    public static (double X, double Y) ToNormalizedPoint(this ShotDirection direction, bool isHit)
    {
        if (direction == ShotDirection.Center)
            return (0.0, 0.0);

        double radius = isHit ? 0.34 : 0.78;
        int hour = direction switch
        {
            ShotDirection.Clock12 => 0,
            ShotDirection.Clock1 => 1,
            ShotDirection.Clock2 => 2,
            ShotDirection.Clock3 => 3,
            ShotDirection.Clock4 => 4,
            ShotDirection.Clock5 => 5,
            ShotDirection.Clock6 => 6,
            ShotDirection.Clock7 => 7,
            ShotDirection.Clock8 => 8,
            ShotDirection.Clock9 => 9,
            ShotDirection.Clock10 => 10,
            ShotDirection.Clock11 => 11,
            _ => 0
        };

        double angleRad = (hour * 30.0 - 90.0) * Math.PI / 180.0;
        return (Math.Cos(angleRad) * radius, Math.Sin(angleRad) * radius);
    }
}

public sealed class ShotEntry
{
    public int ArrowOrder { get; set; }
    public bool IsHit { get; set; }
    public ShotDirection Direction { get; set; } = ShotDirection.Center;

    public ShotEntry Clone() => new()
    {
        ArrowOrder = ArrowOrder,
        IsHit = IsHit,
        Direction = Direction
    };
}

public sealed class RoundRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public int RoundIndex { get; set; }
    public DateTimeOffset RecordedAt { get; set; } = DateTimeOffset.Now;
    public List<ShotEntry> Shots { get; set; } = [];

    public int HitCount => Shots.Count(s => s.IsHit);
    public int TotalCount => Shots.Count;
    public bool IsAllHit => TotalCount > 0 && HitCount == TotalCount;
}

public sealed class DailyRecord
{
    public string DateKey { get; set; } = string.Empty; // yyyy-MM-dd
    public string EventTag { get; set; } = string.Empty;
    public string Memo { get; set; } = string.Empty;
    public List<RoundRecord> Rounds { get; set; } = [];
}
