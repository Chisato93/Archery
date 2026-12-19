using Archery.App.Views.Records;

namespace Archery.App;

public sealed class App : Application
{
    private readonly RecordsPage _recordsPage;

    public App(RecordsPage recordsPage)
    {
        _recordsPage = recordsPage;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new NavigationPage(_recordsPage));
    }
}
