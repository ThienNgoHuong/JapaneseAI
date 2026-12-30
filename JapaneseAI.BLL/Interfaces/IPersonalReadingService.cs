using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Interfaces;
public interface IPersonalReadingService
{
    Task<List<PersonalReadingDto>> Readings(Guid owner, string? filter, CancellationToken ct);
    Task<ReadingResult> Reading(Guid owner, int id, CancellationToken ct);
    Task<PersonalReadingDto> SaveReading(Guid owner, int id, ReadingInput input, CancellationToken ct);
}
