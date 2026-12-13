using Archery.App.Services;
using Archery.App.ViewModels;
using Archery.App.Views.Scan;

namespace Archery.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddSingleton<ITargetScanApiClient, TargetScanApiClient>();
        builder.Services.AddTransient<ScanViewModel>();
        builder.Services.AddTransient<ScanPage>();

        return builder.Build();
    }
}
