using Archery.App.Models;
using Archery.App.ViewModels;

namespace Archery.App.Views.Records;

public partial class ShotDetailModalPage : ContentPage
{
    private readonly ShotDetailViewModel _vm;

    public ShotDetailModalPage(ShotDetailViewModel viewModel)
    {
        InitializeComponent();
        _vm = viewModel;
        BindingContext = _vm;

        _vm.TargetRedrawRequested += () => TargetCanvasView.Invalidate();
    }

    public void Configure(
        IEnumerable<ShotEntry> shots,
        bool isNewRound,
        Func<List<ShotEntry>, Task> onConfirm,
        Func<Task> onCancel)
    {
        _vm.Configure(shots, isNewRound, onConfirm, onCancel);
        TargetCanvasView.Invalidate();
    }
}
