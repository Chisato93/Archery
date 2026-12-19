using Archery.App.Services;
using Archery.App.ViewModels;
using Archery.App.Views.Records;

namespace Archery.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddSingleton<IRecordsRepository, LocalRecordsRepository>();
        builder.Services.AddTransient<RecordsViewModel>();
        builder.Services.AddTransient<ShotDetailViewModel>();
        builder.Services.AddTransient<RecordsPage>();
        builder.Services.AddTransient<ShotDetailModalPage>();

        return builder.Build();
    }
}
