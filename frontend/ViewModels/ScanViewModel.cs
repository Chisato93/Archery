using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Archery.App.Contracts;
using Archery.App.Services;

namespace Archery.App.ViewModels;

public sealed class ScanViewModel : INotifyPropertyChanged
{
    private readonly ITargetScanService _scanService;

    private CancellationTokenSource? _analysis;
    private int _selectedArrowCount = ArrowCount.Default;
    private bool _isAnalyzing;
    private string _statusMessage = "Align the target inside the circular guide, then capture or pick a photo.";
    private bool _hasResult;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<TargetShot> DetectedShots { get; } = [];

    public IReadOnlyList<int> Counts { get; } = Enumerable.Range(ArrowCount.Min, ArrowCount.Max - ArrowCount.Min + 1).ToArray();

    public int SelectedArrowCount
    {
        get => _selectedArrowCount;
        set
        {
            if (value is < ArrowCount.Min or > ArrowCount.Max) return;
            SetProperty(ref _selectedArrowCount, value);
        }
    }

    public bool CanSelect => !IsAnalyzing;
    public bool CanCancel => _analysis is not null;

    public bool IsAnalyzing
    {
        get => _isAnalyzing;
        private set
        {
            if (!SetProperty(ref _isAnalyzing, value)) return;
            OnPropertyChanged(nameof(CanSelect));
            ((Command)CaptureFromCameraCommand).ChangeCanExecute();
            ((Command)PickFromGalleryCommand).ChangeCanExecute();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool HasResult
    {
        get => _hasResult;
        private set => SetProperty(ref _hasResult, value);
    }

    public ICommand CancelCommand { get; }
    public ICommand CaptureFromCameraCommand { get; }
    public ICommand PickFromGalleryCommand { get; }

    public ScanViewModel(ITargetScanService scanService)
    {
        _scanService = scanService;

        CancelCommand = new Command(() => _analysis?.Cancel());
        CaptureFromCameraCommand = new Command(async () => await ScanPhotoAsync(true), () => !IsAnalyzing);
        PickFromGalleryCommand = new Command(async () => await ScanPhotoAsync(false), () => !IsAnalyzing);
    }

    // Clear previous results before opening the picker and keep one scan active.
    // Example: cancelling a second photo hides the first scan's results.
    private async Task ScanPhotoAsync(bool camera)
    {
        if (IsAnalyzing) return;
        IsAnalyzing = true;
        HasResult = false;
        DetectedShots.Clear();
        StatusMessage = camera ? "Opening camera..." : "Opening photos...";
        try
        {
            if (camera && !MediaPicker.Default.IsCaptureSupported)
            {
                StatusMessage = "Camera unavailable. Choose a photo from the gallery.";
                return;
            }

            var photo = camera
                ? await MediaPicker.Default.CapturePhotoAsync()
                : (await MediaPicker.Default.PickPhotosAsync())?.FirstOrDefault();
            if (photo is null)
            {
                StatusMessage = camera ? "Capture cancelled." : "Photo selection cancelled.";
                return;
            }

            await using var stream = await photo.OpenReadAsync();
            StatusMessage = "Analyzing image...";
            using var cancellation = new CancellationTokenSource();
            _analysis = cancellation;
            OnPropertyChanged(nameof(CanCancel));
            var result = await _scanService.AnalyzeAsync(stream, SelectedArrowCount, cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            foreach (var shot in result.Shots)
                DetectedShots.Add(shot);

            HasResult = DetectedShots.Count > 0;
            StatusMessage = result.Notice;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Scan cancelled.";
        }
        catch (PermissionException)
        {
            StatusMessage = "Allow camera or photo access in settings and try again.";
        }
        catch (Exception)
        {
            StatusMessage = "Could not scan the photo. Please try again.";
        }
        finally
        {
            _analysis = null;
            OnPropertyChanged(nameof(CanCancel));
            IsAnalyzing = false;
        }
    }

    private bool SetProperty<T>(ref T backingStore, T value, [CallerMemberName] string propertyName = "")
    {
        if (EqualityComparer<T>.Default.Equals(backingStore, value))
            return false;

        backingStore = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string propertyName = "") =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
