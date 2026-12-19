using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Archery.App.Models;
using Archery.App.Views.Controls;

namespace Archery.App.ViewModels;

public sealed class EditableShotItem : INotifyPropertyChanged
{
    private bool _isHit;
    private ShotDirection _direction;
    private readonly Action _onChanged;

    public event PropertyChangedEventHandler? PropertyChanged;

    public int ArrowOrder { get; }
    public IReadOnlyList<ShotDirection> AllDirections { get; } = Enum.GetValues<ShotDirection>();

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

    public ShotDirection Direction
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

    public EditableShotItem(ShotEntry source, Action onChanged)
    {
        ArrowOrder = source.ArrowOrder;
        _isHit = source.IsHit;
        _direction = source.Direction;
        _onChanged = onChanged;
        ToggleHitCommand = new Command(() => IsHit = !IsHit);
    }

    public ShotEntry ToShotEntry() => new()
    {
        ArrowOrder = ArrowOrder,
        IsHit = IsHit,
        Direction = Direction
    };

    private void OnPropertyChanged([CallerMemberName] string name = "") =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class ShotDetailViewModel : INotifyPropertyChanged
{
    private Func<List<ShotEntry>, Task>? _onConfirm;
    private Func<Task>? _onCancel;
    private string _summaryText = string.Empty;
    private string _confirmButtonText = "Save";

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? TargetRedrawRequested;

    public ObservableCollection<EditableShotItem> Shots { get; } = [];
    public TargetCanvasDrawable TargetDrawable { get; } = new();

    public string SummaryText
    {
        get => _summaryText;
        private set
        {
            if (_summaryText == value) return;
            _summaryText = value;
            OnPropertyChanged();
        }
    }

    public string ConfirmButtonText
    {
        get => _confirmButtonText;
        private set
        {
            if (_confirmButtonText == value) return;
            _confirmButtonText = value;
            OnPropertyChanged();
        }
    }

    public ICommand ConfirmCommand { get; }
    public ICommand CancelCommand { get; }

    public ShotDetailViewModel()
    {
        ConfirmCommand = new Command(async () =>
        {
            if (_onConfirm is not null)
                await _onConfirm(Shots.Select(s => s.ToShotEntry()).ToList());
        });

        CancelCommand = new Command(async () =>
        {
            if (_onCancel is not null)
                await _onCancel();
        });
    }

    public void Configure(
        IEnumerable<ShotEntry> shots,
        bool isNewRound,
        Func<List<ShotEntry>, Task> onConfirm,
        Func<Task> onCancel)
    {
        _onConfirm = onConfirm;
        _onCancel = onCancel;
        ConfirmButtonText = isNewRound ? "Register" : "Save";

        Shots.Clear();
        foreach (var shot in shots)
            Shots.Add(new EditableShotItem(shot.Clone(), RefreshPreview));

        RefreshPreview();
    }

    private void RefreshPreview()
    {
        var list = Shots.Select(s => s.ToShotEntry()).ToList();
        TargetDrawable.Shots = list;

        int hits = list.Count(s => s.IsHit);
        SummaryText = $"{hits}/{list.Count} Hits";
        TargetRedrawRequested?.Invoke();
    }

    private void OnPropertyChanged([CallerMemberName] string name = "") =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
