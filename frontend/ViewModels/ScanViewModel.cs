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
        private set
        {
            if (!SetProperty(ref _isAnalyzing, value)) return;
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

    public ICommand SelectArrowCountCommand { get; }
    public ICommand CaptureFromCameraCommand { get; }
    public ICommand PickFromGalleryCommand { get; }

    public ScanViewModel(ITargetScanApiClient apiClient)
    {
        _apiClient = apiClient;

        SelectArrowCountCommand = new Command<string>(SelectArrowCount);
        CaptureFromCameraCommand = new Command(async () => await ScanPhotoAsync(true), () => !IsAnalyzing);
        PickFromGalleryCommand = new Command(async () => await ScanPhotoAsync(false), () => !IsAnalyzing);
    }

    private void SelectArrowCount(string? countText)
    {
        if (int.TryParse(countText, out int count))
        {
            SelectedArrowCount = Math.Clamp(count, TargetScanEndpoints.MinArrows, TargetScanEndpoints.MaxArrows);
        }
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
            var options = new TargetScanRequestOptions(ExpectedArrowCount: SelectedArrowCount);
            var result = await _apiClient.AnalyzeTargetAsync(stream, photo.FileName, options);
            if (result.Shots is not null)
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
