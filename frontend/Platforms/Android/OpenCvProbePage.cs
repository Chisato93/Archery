#if OPENCV_PROBE
using OpenCvSharp;

namespace Archery.App;

internal sealed class OpenCvProbePage : ContentPage
{
    public OpenCvProbePage()
    {
        Title = "OpenCV test";
        var result = new Label { Text = "Running offline test…", FontSize = 20, Margin = 24 };
        Content = result;
        Loaded += async (_, _) =>
        {
            try
            {
                result.Text = await Task.Run(CheckImage);
                Android.Util.Log.Info("ArcheryCV", result.Text);
            }
            catch (Exception error)
            {
                result.Text = $"FAIL · {error.GetBaseException().Message}";
                Android.Util.Log.Error("ArcheryCV", error.ToString());
            }
        };
    }

    // Verify decoding, color conversion and contour extraction using a generated PNG.
    // A red 32 × 32 square has grayscale value 76 and one external contour.
    private static string CheckImage()
    {
        using var source = new Mat(64, 64, MatType.CV_8UC3, Scalar.Black);
        Cv2.Rectangle(source, new OpenCvSharp.Rect(16, 16, 32, 32), new Scalar(0, 0, 255), -1);
        using var decoded = Cv2.ImDecode(source.ToBytes(".png"), ImreadModes.Color);
        using var gray = new Mat();
        Cv2.CvtColor(decoded, gray, ColorConversionCodes.BGR2GRAY);
        var pixel = gray.At<byte>(32, 32);
        var contours = Cv2.FindContoursAsArray(gray, RetrievalModes.External, ContourApproximationModes.ApproxSimple);
        if (pixel != 76 || contours.Length != 1 || Cv2.ContourArea(contours[0]) != 961)
            throw new InvalidOperationException($"Gray {pixel}, contours {contours.Length}. Unexpected square.");

        return $"PASS · OpenCV {Cv2.GetVersionString()}\nPNG 64 × 64 · Gray {pixel}\n1 contour · Area 961";
    }
}
#endif
