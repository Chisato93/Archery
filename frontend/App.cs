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
        return new Window(new NavigationPage(_scanPage));
    }
}
