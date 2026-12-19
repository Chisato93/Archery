using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Archery.App.Models;
using Archery.App.Services;

namespace Archery.App.ViewModels;

public sealed class CalendarCellItem
{
    public DateOnly? Date { get; init; }
    public string DayText => Date?.Day.ToString() ?? string.Empty;
    public bool IsEmpty => Date is null;
    public bool IsSelected { get; init; }
    public bool HasRecords { get; init; }
    public bool HasEvent { get; init; }
}

public sealed class ShotBadgeItem
{
    public bool IsHit { get; init; }
    public string Symbol => IsHit ? "○" : "×";
}

public sealed class RoundListItem
{
    public required RoundRecord Source { get; init; }
    public string Label => $"Round {Source.RoundIndex}";
    public IReadOnlyList<ShotBadgeItem> Badges { get; init; } = [];
    public string SummaryText => $"{Source.HitCount}/{Source.TotalCount}";
    public bool IsAllHit => Source.IsAllHit;
}

public sealed class RecordsViewModel : INotifyPropertyChanged
{
    private readonly IRecordsRepository _repo;

    private DateOnly _displayMonth;
    private DateOnly _selectedDate;
    private string _monthTitle = string.Empty;
    private string _selectedDateLabel = string.Empty;
    private string _selectedEventTag = string.Empty;
    private bool _hasEventTag;
    private string _dayHitRateText = "0.0%";
    private string _dayShotsText = "0 / 0 shots";
    private string _dayMemo = string.Empty;
    private string _statusMessage = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Func<List<ShotEntry>, bool, Func<List<ShotEntry>, Task>, Task>? OpenShotDetailRequested;
    public event Func<string, Task>? InfoNoticeRequested;

    public ObservableCollection<CalendarCellItem> CalendarCells { get; } = [];
    public ObservableCollection<RoundListItem> SelectedDayRounds { get; } = [];

    public string MonthTitle
    {
        get => _monthTitle;
        private set => SetProperty(ref _monthTitle, value);
    }

    public string SelectedDateLabel
    {
        get => _selectedDateLabel;
        private set => SetProperty(ref _selectedDateLabel, value);
    }

    public string SelectedEventTag
    {
        get => _selectedEventTag;
        private set => SetProperty(ref _selectedEventTag, value);
    }

    public bool HasEventTag
    {
        get => _hasEventTag;
        private set => SetProperty(ref _hasEventTag, value);
    }

    public string DayHitRateText
    {
        get => _dayHitRateText;
        private set => SetProperty(ref _dayHitRateText, value);
    }

    public string DayShotsText
    {
        get => _dayShotsText;
        private set => SetProperty(ref _dayShotsText, value);
    }

    public string DayMemo
    {
        get => _dayMemo;
        set => SetProperty(ref _dayMemo, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public ICommand PreviousMonthCommand { get; }
    public ICommand NextMonthCommand { get; }
    public ICommand SelectDayCommand { get; }
    public ICommand SaveMemoCommand { get; }
    public ICommand AddManualRoundCommand { get; }
    public ICommand OpenRoundDetailCommand { get; }
    public ICommand QuickScanCommand { get; }

    public RecordsViewModel(IRecordsRepository repo)
    {
        _repo = repo;
        _selectedDate = DateOnly.FromDateTime(DateTime.Today);
        _displayMonth = new DateOnly(_selectedDate.Year, _selectedDate.Month, 1);

        PreviousMonthCommand = new Command(async () => await ChangeMonthAsync(-1));
        NextMonthCommand = new Command(async () => await ChangeMonthAsync(1));
        SelectDayCommand = new Command<CalendarCellItem>(async cell => await SelectDayAsync(cell));
        SaveMemoCommand = new Command(async () => await SaveMemoAsync());
        AddManualRoundCommand = new Command(async () => await AddManualRoundAsync());
        OpenRoundDetailCommand = new Command<RoundListItem>(async item => await OpenRoundDetailAsync(item));
        QuickScanCommand = new Command(async () =>
        {
            if (InfoNoticeRequested is not null)
                await InfoNoticeRequested.Invoke("Target Scan (SE-001) will open here once tabs are integrated.");
        });
    }

    public async Task LoadAsync()
    {
        MonthTitle = _displayMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

        var monthRecords = await _repo.GetMonthRecordsAsync(_displayMonth.Year, _displayMonth.Month);
        var datesWithRecords = monthRecords
            .Where(d => d.Rounds.Count > 0)
            .Select(d => d.DateKey)
            .ToHashSet(StringComparer.Ordinal);
        var datesWithEvents = monthRecords
            .Where(d => !string.IsNullOrWhiteSpace(d.EventTag))
            .Select(d => d.DateKey)
            .ToHashSet(StringComparer.Ordinal);

        CalendarCells.Clear();
        int firstDayOffset = (int)_displayMonth.DayOfWeek;
        for (int i = 0; i < firstDayOffset; i++)
            CalendarCells.Add(new CalendarCellItem());

        int daysInMonth = DateTime.DaysInMonth(_displayMonth.Year, _displayMonth.Month);
        for (int day = 1; day <= daysInMonth; day++)
        {
            var date = new DateOnly(_displayMonth.Year, _displayMonth.Month, day);
            string key = date.ToString("yyyy-MM-dd");
            CalendarCells.Add(new CalendarCellItem
            {
                Date = date,
                IsSelected = date == _selectedDate,
                HasRecords = datesWithRecords.Contains(key),
                HasEvent = datesWithEvents.Contains(key)
            });
        }

        await LoadSelectedDayAsync();
    }

    private async Task LoadSelectedDayAsync()
    {
        SelectedDateLabel = _selectedDate.ToString("MMM d (ddd)", CultureInfo.InvariantCulture);
        var dayRecord = await _repo.GetDayRecordAsync(_selectedDate);

        SelectedEventTag = dayRecord.EventTag;
        HasEventTag = !string.IsNullOrWhiteSpace(dayRecord.EventTag);

        SelectedDayRounds.Clear();
        foreach (var round in dayRecord.Rounds.OrderBy(r => r.RoundIndex))
        {
            SelectedDayRounds.Add(new RoundListItem
            {
                Source = round,
                Badges = round.Shots.Select(s => new ShotBadgeItem { IsHit = s.IsHit }).ToList()
            });
        }

        int totalShots = dayRecord.Rounds.Sum(r => r.TotalCount);
        int totalHits = dayRecord.Rounds.Sum(r => r.HitCount);
        double rate = totalShots == 0 ? 0.0 : (double)totalHits / totalShots * 100.0;

        DayHitRateText = $"{rate:0.0}%";
        DayShotsText = $"{totalHits} / {totalShots} shots";
        DayMemo = dayRecord.Memo;
    }

    private async Task ChangeMonthAsync(int deltaMonths)
    {
        _displayMonth = _displayMonth.AddMonths(deltaMonths);
        await LoadAsync();
    }

    private async Task SelectDayAsync(CalendarCellItem? cell)
    {
        if (cell?.Date is null) return;
        _selectedDate = cell.Date.Value;
        StatusMessage = string.Empty;
        await LoadAsync();
    }

    private async Task SaveMemoAsync()
    {
        await _repo.SaveMemoAsync(_selectedDate, DayMemo);
        StatusMessage = "Memo saved.";
    }

    private async Task AddManualRoundAsync()
    {
        var defaultShots = new List<ShotEntry>
        {
            new() { ArrowOrder = 1, IsHit = true, Direction = ShotDirection.Center },
            new() { ArrowOrder = 2, IsHit = true, Direction = ShotDirection.Clock12 },
            new() { ArrowOrder = 3, IsHit = false, Direction = ShotDirection.Clock7 },
            new() { ArrowOrder = 4, IsHit = true, Direction = ShotDirection.Clock3 }
        };

        if (OpenShotDetailRequested is not null)
        {
            await OpenShotDetailRequested.Invoke(defaultShots, true, async confirmed =>
            {
                await _repo.AddRoundAsync(_selectedDate, confirmed);
                StatusMessage = "New round added.";
                await LoadAsync();
            });
        }
    }

    private async Task OpenRoundDetailAsync(RoundListItem? item)
    {
        if (item is null || OpenShotDetailRequested is null) return;

        var existingShots = item.Source.Shots.Select(s => s.Clone()).ToList();
        await OpenShotDetailRequested.Invoke(existingShots, false, async confirmed =>
        {
            await _repo.UpdateRoundAsync(_selectedDate, item.Source.Id, confirmed);
            StatusMessage = $"{item.Label} updated.";
            await LoadAsync();
        });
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
