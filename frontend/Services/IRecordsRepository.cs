using Archery.App.Models;

namespace Archery.App.Services;

public interface IRecordsRepository
{
    Task<IReadOnlyList<DailyRecord>> GetMonthRecordsAsync(int year, int month, CancellationToken ct = default);
    Task<DailyRecord> GetDayRecordAsync(DateOnly date, CancellationToken ct = default);
    Task SaveMemoAsync(DateOnly date, string memo, CancellationToken ct = default);
    Task<RoundRecord> AddRoundAsync(DateOnly date, List<ShotEntry> shots, CancellationToken ct = default);
    Task UpdateRoundAsync(DateOnly date, string roundId, List<ShotEntry> shots, CancellationToken ct = default);
}
