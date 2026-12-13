using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Archery.App.Contracts;
using Archery.App.Services;

namespace Archery.App.ViewModels;

public sealed class ScanViewModel : INotifyPropertyChanged
{
    private readonly ITargetScanApiClient _apiClient;

    private int _selectedArrowCount = TargetScanEndpoints.DefaultArrows;
    private bool _isAnalyzing;
    private string _statusMessage = "Align the target inside the circular guide, then capture or pick a photo.";
    private bool _hasResult;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<TargetScanShotDto> DetectedShots { get; } = [];

    public int SelectedArrowCount
    {
        get => _selectedArrowCount;
        set
        {
            if (SetProperty(ref _selectedArrowCount, value))
                OnPropertyChanged(nameof(SelectedArrowCountText));
        }
    }

    public string SelectedArrowCountText => $"Selected: {SelectedArrowCount} arrows";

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
        private set => SetProperty(ref _hasResult, value);
    }

    public ICommand SelectArrowCountCommand { get; }
    public ICommand CaptureFromCameraCommand { get; }
    public ICommand PickFromGalleryCommand { get; }

    public ScanViewModel(ITargetScanApiClient apiClient)
    {
        _apiClient = apiClient;

        SelectArrowCountCommand = new Command<string>(SelectArrowCount);
        CaptureFromCameraCommand = new Command(async () => await CaptureFromCameraAsync(), () => !IsAnalyzing);
        PickFromGalleryCommand = new Command(async () => await PickFromGalleryAsync(), () => !IsAnalyzing);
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
                DetectedShots.Add(shot);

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
