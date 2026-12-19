using Archery.App.ViewModels;

namespace Archery.App.Views.Scan;

public partial class ScanPage : ContentPage
{
    public ScanPage(ScanViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;

        viewModel.TargetRedrawRequested += () => ScanTargetCanvas.Invalidate();
        viewModel.RegisterCompletedRequested += message => DisplayAlertAsync("Scan Registered", message, "OK");
    }
}
