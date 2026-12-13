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
    private string _statusMessage = "과녁을 원형 가이드 안에 맞춰 촬영하거나 사진을 선택해 주세요.";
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

    public string SelectedArrowCountText => $"선택된 화살 수: {SelectedArrowCount}발";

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
                    StatusMessage = "촬영이 취소되었습니다.";
                    return;
                }

                fileName = photo.FileName;
                stream = await photo.OpenReadAsync();
            }
        }
        catch (Exception)
        {
            // 카메라 권한 미허용 또는 에뮬레이터 환경에서는 Fallback 분석으로 이어집니다.
        }

        await AnalyzeAsync(stream, fileName);
    }

    private async Task PickFromGalleryAsync()
    {
        Stream? stream = null;
        string? fileName = null;
        try
        {
            var photo = await MediaPicker.Default.PickPhotoAsync();
            if (photo is null)
            {
                StatusMessage = "사진 선택이 취소되었습니다.";
                return;
            }

            fileName = photo.FileName;
            stream = await photo.OpenReadAsync();
        }
        catch (Exception)
        {
            // 갤러리 접근 불가 환경에서는 Fallback 분석으로 이어집니다.
        }

        await AnalyzeAsync(stream, fileName);
    }

    private async Task AnalyzeAsync(Stream? stream, string? fileName)
    {
        if (IsAnalyzing) return;

        IsAnalyzing = true;
        StatusMessage = "과녁 탄착 분석 중...";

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
                ? $"{result.Notice} ({hits}/{DetectedShots.Count} 적중)"
                : $"분석 완료 (신뢰도 {result.Payload.Confidence:P0}, {hits}/{DetectedShots.Count} 적중)";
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
