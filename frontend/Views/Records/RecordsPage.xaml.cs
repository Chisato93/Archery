using Archery.App.Models;
using Archery.App.ViewModels;

namespace Archery.App.Views.Records;

public partial class RecordsPage : ContentPage
{
    private readonly RecordsViewModel _vm;
    private readonly IServiceProvider _services;

    public RecordsPage(RecordsViewModel viewModel, IServiceProvider services)
    {
        InitializeComponent();
        _vm = viewModel;
        _services = services;
        BindingContext = _vm;

        _vm.OpenShotDetailRequested += OnOpenShotDetailAsync;
        _vm.InfoNoticeRequested += message => DisplayAlertAsync("Target Scan", message, "OK");
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadAsync();
    }

    private void OnCalendarCellTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: CalendarCellItem cell })
            _vm.SelectDayCommand.Execute(cell);
    }

    private void OnRoundItemTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: RoundListItem item })
            _vm.OpenRoundDetailCommand.Execute(item);
    }

    private async Task OnOpenShotDetailAsync(
        List<ShotEntry> shots,
        bool isNewRound,
        Func<List<ShotEntry>, Task> onConfirm)
    {
        var modal = _services.GetRequiredService<ShotDetailModalPage>();
        modal.Configure(
            shots,
            isNewRound,
            async confirmed =>
            {
                await Navigation.PopModalAsync();
                await onConfirm(confirmed);
            },
            async () => await Navigation.PopModalAsync());

        await Navigation.PushModalAsync(modal);
    }
}
