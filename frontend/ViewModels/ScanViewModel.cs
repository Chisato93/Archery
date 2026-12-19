using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Archery.App.Contracts;
using Archery.App.Services;
using Archery.App.Views.Controls;

namespace Archery.App.ViewModels;

public sealed class EditableScanShotItem : INotifyPropertyChanged
{
    public static readonly IReadOnlyList<string> DirectionOptions =
    [
        "Center", "Clock1", "Clock2", "Clock3", "Clock4", "Clock5", "Clock6",
        "Clock7", "Clock8", "Clock9", "Clock10", "Clock11", "Clock12"
    ];

    private bool _isHit;
    private string _direction;
    private readonly Action _onChanged;

    public event PropertyChangedEventHandler? PropertyChanged;

    public int ArrowOrder { get; }
    public double NormalizedX { get; }
    public double NormalizedY { get; }
    public IReadOnlyList<string> AllDirections => DirectionOptions;

    public bool IsHit
    {
        get => _isHit;
        set
        {
            if (_isHit == value) return;
            _isHit = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HitSymbol));
            _onChanged();
        }
    }

    public string Direction
    {
        get => _direction;
        set
        {
            if (_direction == value) return;
            _direction = value;
            OnPropertyChanged();
            _onChanged();
        }
    }

    public string HitSymbol => IsHit ? "○" : "×";
    public ICommand ToggleHitCommand { get; }

    public EditableScanShotItem(TargetScanShotDto dto, Action onChanged)
    {
        ArrowOrder = dto.ArrowOrder;
        NormalizedX = dto.NormalizedX;
        NormalizedY = dto.NormalizedY;
        _isHit = dto.IsHit;
        _direction = DirectionOptions.Contains(dto.Direction) ? dto.Direction : "Center";
        _onChanged = onChanged;
        ToggleHitCommand = new Command(() => IsHit = !IsHit);
    }

    public TargetScanShotDto ToDto() => new(ArrowOrder, IsHit, Direction, NormalizedX, NormalizedY);

    private void OnPropertyChanged([CallerMemberName] string name = "") =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class ScanViewModel : INotifyPropertyChanged
{
    private readonly ITargetScanApiClient _apiClient;

    private int _selectedArrowCount = TargetScanEndpoints.DefaultArrows;
    private bool _isAnalyzing;
    private string _statusMessage = "Align the circular target inside the guide frame, then capture or pick a photo.";
    private bool _hasResult;
    private string _resultSummaryText = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? TargetRedrawRequested;
    public event Func<string, Task>? RegisterCompletedRequested;

    public ObservableCollection<EditableScanShotItem> DetectedShots { get; } = [];
    public ScanTargetDrawable TargetDrawable { get; } = new();

    public int SelectedArrowCount
    {
        get => _selectedArrowCount;
        set
        {
            if (SetProperty(ref _selectedArrowCount, value))
            {
                OnPropertyChanged(nameof(SelectedArrowCountText));
                OnPropertyChanged(nameof(IsArrow2Selected));
                OnPropertyChanged(nameof(IsArrow4Selected));
                OnPropertyChanged(nameof(IsArrow6Selected));
            }
        }
    }

    public string SelectedArrowCountText => $"Selected: {SelectedArrowCount} arrows";
    public bool IsArrow2Selected => SelectedArrowCount == 2;
    public bool IsArrow4Selected => SelectedArrowCount == 4;
    public bool IsArrow6Selected => SelectedArrowCount == 6;

    public bool IsAnalyzing
    {
        get => _isAnalyzing;
        private set => SetProperty(ref _isAnalyzing, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool HasResult
    {
        get => _hasResult;
        private set
        {
            if (SetProperty(ref _hasResult, value))
                OnPropertyChanged(nameof(IsCameraStepVisible));
        }
    }

    public bool IsCameraStepVisible => !HasResult;

    public string ResultSummaryText
    {
        get => _resultSummaryText;
        private set => SetProperty(ref _resultSummaryText, value);
    }

    public ICommand SelectArrowCountCommand { get; }
    public ICommand CaptureFromCameraCommand { get; }
    public ICommand PickFromGalleryCommand { get; }
    public ICommand RetakeCommand { get; }
    public ICommand RegisterCommand { get; }

    public ScanViewModel(ITargetScanApiClient apiClient)
    {
        _apiClient = apiClient;

        SelectArrowCountCommand = new Command<string>(SelectArrowCount);
        CaptureFromCameraCommand = new Command(async () => await CaptureFromCameraAsync(), () => !IsAnalyzing);
        PickFromGalleryCommand = new Command(async () => await PickFromGalleryAsync(), () => !IsAnalyzing);
        RetakeCommand = new Command(ResetToCamera);
        RegisterCommand = new Command(async () => await RegisterAsync());
    }

    private void SelectArrowCount(string? countText)
    {
        if (int.TryParse(countText, out int count))
        {
            SelectedArrowCount = Math.Clamp(count, TargetScanEndpoints.MinArrows, TargetScanEndpoints.MaxArrows);
        }
    }

    private async Task CaptureFromCameraAsync()
    {
        Stream? stream = null;
        string? fileName = null;
        try
        {
            if (MediaPicker.Default.IsCaptureSupported)
            {
                var photo = await MediaPicker.Default.CapturePhotoAsync();
                if (photo is null)
                {
                    StatusMessage = "Capture cancelled.";
                    return;
                }

                fileName = photo.FileName;
                stream = await photo.OpenReadAsync();
            }
        }
        catch (Exception)
        {
            // Fall back to mock preview analysis when camera is unavailable.
        }

        await AnalyzeAsync(stream, fileName);
    }

    private async Task PickFromGalleryAsync()
    {
        Stream? stream = null;
        string? fileName = null;
        try
        {
            var photos = await MediaPicker.Default.PickPhotosAsync();
            var photo = photos?.FirstOrDefault();
            if (photo is null)
            {
                StatusMessage = "Photo selection cancelled.";
                return;
            }

            fileName = photo.FileName;
            stream = await photo.OpenReadAsync();
        }
        catch (Exception)
        {
            // Fall back to mock preview analysis when gallery picker is unavailable.
        }

        await AnalyzeAsync(stream, fileName);
    }

    private async Task AnalyzeAsync(Stream? stream, string? fileName)
    {
        if (IsAnalyzing) return;

        IsAnalyzing = true;
        StatusMessage = "Analyzing target impacts...";

        try
        {
            var options = new TargetScanRequestOptions(ExpectedArrowCount: SelectedArrowCount);
            var result = await _apiClient.AnalyzeTargetAsync(stream, fileName, options);

            DetectedShots.Clear();
            foreach (var shot in result.Payload.Shots)
                DetectedShots.Add(new EditableScanShotItem(shot, RefreshTargetPreview));

            RefreshTargetPreview();
            HasResult = DetectedShots.Count > 0;

            int hits = DetectedShots.Count(s => s.IsHit);
            StatusMessage = result.IsFromFallback
                ? $"{result.Notice} ({hits}/{DetectedShots.Count} hits)"
                : $"Analysis complete (confidence {result.Payload.Confidence:P0}, {hits}/{DetectedShots.Count} hits)";
        }
        finally
        {
            if (stream is not null)
                await stream.DisposeAsync();
            IsAnalyzing = false;
        }
    }

    private void RefreshTargetPreview()
    {
        var dtos = DetectedShots.Select(s => s.ToDto()).ToList();
        TargetDrawable.Shots = dtos;
        int hits = dtos.Count(s => s.IsHit);
        ResultSummaryText = $"{hits} / {dtos.Count} Hits";
        TargetRedrawRequested?.Invoke();
    }

    private void ResetToCamera()
    {
        DetectedShots.Clear();
        HasResult = false;
        StatusMessage = "Align the circular target inside the guide frame, then capture or pick a photo.";
    }

    private async Task RegisterAsync()
    {
        int hits = DetectedShots.Count(s => s.IsHit);
        string message = $"Confirmed {hits}/{DetectedShots.Count} hits. Record saving connects to SE-003 once tabs are integrated.";
        if (RegisterCompletedRequested is not null)
            await RegisterCompletedRequested.Invoke(message);

        ResetToCamera();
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
