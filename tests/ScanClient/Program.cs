using Archery.App.Services;
using OpenCvSharp;

int passed = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    passed++;
}

var ring = new Ring(new(0, 0), 100, 100, 0);
Check(ColorTarget.Score(ring, 1, new(0, 0)) is { Direction: "Center", Score: 10 }, "center");
for (int i = 1; i <= 10; i++)
{
    Check(ColorTarget.Score(ring, 1, new(10 * i, 0)) is { Direction: "Clock3" } s && s.Score == 11 - i, $"boundary {i}");
    Check(ColorTarget.Score(ring, 1, new(10 * i + .001, 0))?.Score == 10 - i, $"outside {i}");
}
Check(ColorTarget.Score(ring, 2, new(double.NaN, 5)) is null, "invalid");
var service = new TargetScanService();
var path = Path.Combine(AppContext.BaseDirectory, "mock-target.png");
using var mock = Cv2.ImRead(path);
using var prepared = TargetPreprocessor.Prepare(mock, default) ?? throw new Exception("missing rings");
using var hsv = new Mat();
Cv2.CvtColor(prepared, hsv, ColorConversionCodes.BGR2HSV);
var target = ColorTarget.Detect(hsv) ?? throw new Exception("missing color bands");
for (int i = 0; i <= 10; i++)
    Check(ColorTarget.Score(target, 1, target.Center + new Pixel(20 * i + 10, 0))?.Score == 10 - i, $"sample zone {i}");

async Task<Archery.App.Contracts.TargetScanResult> Scan(byte[] bytes, int count = 4)
{
    using var stream = new MemoryStream(bytes);
    return await service.AnalyzeAsync(stream, count);
}

Check((await Scan([])).Notice.StartsWith("Cannot read"), "empty");
Check((await Scan([1, 2, 3])).Shots.Count == 0, "invalid image");
Check((await Scan(new byte[10485761])).Notice.Contains("10 MB"), "size");
Check((await Scan([], 7)).Notice.Contains("2 to 6"), "count");
Check((await Scan(File.ReadAllBytes(path))).Notice.StartsWith("No arrows"), "no arrows");
using var blank = new Mat(100, 200, MatType.CV_8UC3, Scalar.White);
Check((await Scan(blank.ToBytes(".jpg"))).Notice.StartsWith("Target not"), "no target");
using var chart = new Mat();
Cv2.Resize(mock, chart, new Size(1200, 1600));
foreach (int sign in new[] { -1, 1 })
{
    var tail = new Point(600 + 400 * sign, 800);
    Cv2.Line(chart, tail, new Point(600 + 125 * sign, 800), new Scalar(65, 65, 65), 9);
    Cv2.Rectangle(chart, new Rect(tail.X - 26, tail.Y - 12, 52, 24), new Scalar(0, 128, 255), -1);
}
var png = chart.ToBytes(".png");
File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "two-arrows.png"), png);
var full = await Scan(png, 2);
Console.WriteLine(full.Notice);
foreach (var shot in full.Shots) Console.WriteLine(shot);
Check(full.Shots.Count == 2 && full.Shots.All(s => s.Score == 8), "2 confirmed");
Check((await Scan(png, 4)).Notice.Contains("2/4"), "partial");

using var tilted = new Mat();
Cv2.Resize(chart, tilted, new Size(960, 1600));
var angled = await Scan(tilted.ToBytes(".png"), 2);
Console.WriteLine($"Tilted: {angled.Notice} {string.Join(",", angled.Shots.Select(s => s.Score))}");
Check(angled.Shots.Count == 2 && angled.Shots.All(s => s.Score == 8), "ellipse correction");
var jpeg = await Scan(chart.ToBytes(".jpg"), 2);
foreach (var s in jpeg.Shots) Console.WriteLine(s);
Console.WriteLine($"JPEG: {jpeg.Notice} {string.Join(",", jpeg.Shots.Select(s => s.Score))}");
Check(jpeg.Shots.Count == 2 && jpeg.Shots.All(s => s.Score == 8), "JPEG");
using var cancel = new CancellationTokenSource();
cancel.Cancel();
try
{
    using var stream = new MemoryStream(png);
    await service.AnalyzeAsync(stream, 2, cancel.Token);
    throw new Exception("not cancelled");
}
catch (OperationCanceledException) { passed++; }
Cv2.Rectangle(chart, new Rect(574, 388, 52, 24), new Scalar(0, 128, 255), -1);
Check((await Scan(chart.ToBytes(".png"), 2)).Shots.Count == 0, "too many tails");
Console.WriteLine($"PASS {passed}");
