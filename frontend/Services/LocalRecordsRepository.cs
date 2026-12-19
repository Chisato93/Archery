using System.Text.Json;
using Archery.App.Models;

namespace Archery.App.Services;

public sealed class LocalRecordsRepository : IRecordsRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _filePath;
    private Dictionary<string, DailyRecord>? _cache;

    public LocalRecordsRepository()
    {
        _filePath = Path.Combine(FileSystem.AppDataDirectory, "archery_records_v1.json");
    }

    public async Task<IReadOnlyList<DailyRecord>> GetMonthRecordsAsync(int year, int month, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var store = await LoadStoreAsync(ct);
            string prefix = $"{year:D4}-{month:D2}-";
            return store.Values
                .Where(d => d.DateKey.StartsWith(prefix, StringComparison.Ordinal))
                .OrderBy(d => d.DateKey, StringComparer.Ordinal)
                .ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<DailyRecord> GetDayRecordAsync(DateOnly date, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var store = await LoadStoreAsync(ct);
            string key = FormatKey(date);
            if (store.TryGetValue(key, out var existing))
                return existing;

            return new DailyRecord { DateKey = key };
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveMemoAsync(DateOnly date, string memo, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var store = await LoadStoreAsync(ct);
            string key = FormatKey(date);
            if (!store.TryGetValue(key, out var day))
            {
                day = new DailyRecord { DateKey = key };
                store[key] = day;
            }

            day.Memo = memo.Trim();
            await PersistStoreAsync(store, ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<RoundRecord> AddRoundAsync(DateOnly date, List<ShotEntry> shots, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var store = await LoadStoreAsync(ct);
            string key = FormatKey(date);
            if (!store.TryGetValue(key, out var day))
            {
                day = new DailyRecord { DateKey = key };
                store[key] = day;
            }

            var round = new RoundRecord
            {
                RoundIndex = day.Rounds.Count + 1,
                RecordedAt = DateTimeOffset.Now,
                Shots = shots.Select((s, idx) => new ShotEntry
                {
                    ArrowOrder = idx + 1,
                    IsHit = s.IsHit,
                    Direction = s.Direction
                }).ToList()
            };

            day.Rounds.Add(round);
            await PersistStoreAsync(store, ct);
            return round;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpdateRoundAsync(DateOnly date, string roundId, List<ShotEntry> shots, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var store = await LoadStoreAsync(ct);
            string key = FormatKey(date);
            if (!store.TryGetValue(key, out var day))
                return;

            var round = day.Rounds.FirstOrDefault(r => r.Id == roundId);
            if (round is null)
                return;

            round.Shots = shots.Select((s, idx) => new ShotEntry
            {
                ArrowOrder = idx + 1,
                IsHit = s.IsHit,
                Direction = s.Direction
            }).ToList();

            await PersistStoreAsync(store, ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Dictionary<string, DailyRecord>> LoadStoreAsync(CancellationToken ct)
    {
        if (_cache is not null)
            return _cache;

        if (File.Exists(_filePath))
        {
            try
            {
                await using var stream = File.OpenRead(_filePath);
                var loaded = await JsonSerializer.DeserializeAsync<List<DailyRecord>>(stream, JsonOptions, ct);
                if (loaded is not null)
                {
                    _cache = loaded.ToDictionary(d => d.DateKey, StringComparer.Ordinal);
                    return _cache;
                }
            }
            catch (Exception)
            {
                // Fall back to fresh seed if local JSON is corrupted.
            }
        }

        _cache = BuildInitialSeed();
        await PersistStoreAsync(_cache, ct);
        return _cache;
    }

    private async Task PersistStoreAsync(Dictionary<string, DailyRecord> store, CancellationToken ct)
    {
        string? dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        await using var stream = File.Create(_filePath);
        await JsonSerializer.SerializeAsync(stream, store.Values.OrderBy(d => d.DateKey, StringComparer.Ordinal).ToList(), JsonOptions, ct);
    }

    private static Dictionary<string, DailyRecord> BuildInitialSeed()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var yesterday = today.AddDays(-1);
        var upcoming = today.AddDays(3);

        var todayRecord = new DailyRecord
        {
            DateKey = FormatKey(today),
            EventTag = "Practice · Dojo",
            Memo = "Focused on steady Kai and clean release. All-hit on Round 2.",
            Rounds =
            [
                new RoundRecord
                {
                    RoundIndex = 1,
                    RecordedAt = DateTimeOffset.Now.AddHours(-2),
                    Shots =
                    [
                        new ShotEntry { ArrowOrder = 1, IsHit = true, Direction = ShotDirection.Center },
                        new ShotEntry { ArrowOrder = 2, IsHit = true, Direction = ShotDirection.Clock11 },
                        new ShotEntry { ArrowOrder = 3, IsHit = false, Direction = ShotDirection.Clock7 },
                        new ShotEntry { ArrowOrder = 4, IsHit = true, Direction = ShotDirection.Clock2 }
                    ]
                },
                new RoundRecord
                {
                    RoundIndex = 2,
                    RecordedAt = DateTimeOffset.Now.AddHours(-1),
                    Shots =
                    [
                        new ShotEntry { ArrowOrder = 1, IsHit = true, Direction = ShotDirection.Center },
                        new ShotEntry { ArrowOrder = 2, IsHit = true, Direction = ShotDirection.Clock1 },
                        new ShotEntry { ArrowOrder = 3, IsHit = true, Direction = ShotDirection.Clock10 },
                        new ShotEntry { ArrowOrder = 4, IsHit = true, Direction = ShotDirection.Center }
                    ]
                }
            ]
        };

        var yesterdayRecord = new DailyRecord
        {
            DateKey = FormatKey(yesterday),
            EventTag = "Practice · Dojo",
            Memo = "Slight drift toward 7 o'clock on the 3rd arrow.",
            Rounds =
            [
                new RoundRecord
                {
                    RoundIndex = 1,
                    RecordedAt = DateTimeOffset.Now.AddDays(-1),
                    Shots =
                    [
                        new ShotEntry { ArrowOrder = 1, IsHit = true, Direction = ShotDirection.Clock12 },
                        new ShotEntry { ArrowOrder = 2, IsHit = false, Direction = ShotDirection.Clock7 },
                        new ShotEntry { ArrowOrder = 3, IsHit = false, Direction = ShotDirection.Clock8 },
                        new ShotEntry { ArrowOrder = 4, IsHit = true, Direction = ShotDirection.Center }
                    ]
                }
            ]
        };

        var upcomingEvent = new DailyRecord
        {
            DateKey = FormatKey(upcoming),
            EventTag = "Club Scoring Meet",
            Memo = "Scheduled club competition. Check bow and arrows beforehand.",
            Rounds = []
        };

        return new Dictionary<string, DailyRecord>(StringComparer.Ordinal)
        {
            [todayRecord.DateKey] = todayRecord,
            [yesterdayRecord.DateKey] = yesterdayRecord,
            [upcomingEvent.DateKey] = upcomingEvent
        };
    }

    private static string FormatKey(DateOnly date) => date.ToString("yyyy-MM-dd");
}
