using Archery.App.Views.Scan;

namespace Archery.App;

public sealed class App : Application
{
    private readonly ScanPage _scanPage;

    public App(ScanPage scanPage)
    {
        _scanPage = scanPage;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
#if OPENCV_PROBE
        return new Window(new NavigationPage(new OpenCvProbePage()));
#else
        return new Window(new NavigationPage(_scanPage));
#endif
    }
}
