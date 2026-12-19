namespace Archery.App.Contracts;

public static class ArrowCount
{
    public const int Min = 2;
    public const int Max = 6;
    public const int Default = 4;
}

public sealed record TargetShot(int ArrowOrder, string Direction, double NormalizedX, double NormalizedY, int Score)
{
    public string ResultText => $"Score: {Score}";
}

public sealed record TargetScanResult(string Notice, IReadOnlyList<TargetShot> Shots)
{
    public TargetScanResult(string notice) : this(notice, []) { }
}
