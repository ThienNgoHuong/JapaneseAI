using System.Text;
using System.Text.Json;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Services;
public sealed class PersonalReadingService : StudyService, IPersonalReadingService
{
    private readonly IPersonalReadingRepository _repository;
    public PersonalReadingService(
        IPersonalReadingRepository repository,
        IStudyUnitOfWork unitOfWork,
        ILearningSettingsRepository settings,
        IStudyActivityRepository activities,
        TimeProvider clock) : base(unitOfWork, settings, activities, clock)
    {
        _repository = repository;
    }

    public async Task<List<PersonalReadingDto>> Readings(Guid owner, string? filter, CancellationToken ct) => (await _repository.ListAsync(owner, filter, ct)).Select(x => x.ToDto()).ToList();
    public async Task<ReadingResult> Reading(Guid owner, int id, CancellationToken ct)
    {
        var entry = await _repository.GetAsync(owner, id, ct);
        return entry is null ? new MissingReadingDto(id) : entry.ToDto();
    }

    public async Task<PersonalReadingDto> SaveReading(Guid owner, int id, ReadingInput input, CancellationToken ct)
    {
        var article = await _repository.ArticleAsync(id, ct) ?? throw new LearningMissingException();
        Check(double.IsFinite(input.Progress) && input.Progress is >= 0 and <= 100 && double.IsFinite(input.Offset) && input.Offset is >= 0 and <= 1, "Invalid reading position.");
        Check(input.Action is null or "complete" or "restart", "Invalid reading action.");
        if (input.SectionId.HasValue)
        {
            var section = article.Sections.SingleOrDefault(x => x.Id == input.SectionId) ?? throw new ArgumentException("Unknown section.");
            using var blocks = JsonDocument.Parse(section.BlocksJson);
            Check(input.BlockIndex >= 0 && input.BlockIndex < blocks.RootElement.GetArrayLength(), "Invalid block.");
        }

        return await Write(owner, async () =>
        {
            var x = await _repository.GetAsync(owner, id, ct);
            if (x is null)
            {
                Check(input.Version is null, "Reading changed. Reload.");
                x = new()
                {
                    OwnerId = owner,
                    ArticleId = id,
                    Title = article.Title,
                    Source = article.Source.Key
                };
                _repository.Add(x);
            }
            else
                Version(input.Version, x.Version);
            if (input.Bookmarked.HasValue)
                x.Bookmarked = input.Bookmarked.Value;
            if (input.Action == "restart")
            {
                x.Cycle++;
                x.Status = "InProgress";
                x.Progress = x.MaxProgress = 0;
                x.SectionId = null;
                x.BlockIndex = 0;
                x.Offset = 0;
            }
            else if (input.Action == "complete")
            {
                x.Status = "Completed";
                x.Progress = x.MaxProgress = 100;
                await ActivityAsync(owner, $"reading:{id}:{x.Cycle}", "Reading", id.ToString(), article.Title, ct);
            }
            else if (input.SectionId.HasValue)
            {
                Check(input.Revision == article.Revision, "Article changed. Reload before saving.");
                x.SectionId = input.SectionId;
                x.BlockIndex = input.BlockIndex;
                x.Offset = input.Offset;
                x.Progress = input.Progress;
                x.MaxProgress = Math.Max(x.MaxProgress, input.Progress);
            }

            if (input.Action is not null || input.SectionId.HasValue || x.SectionId is null)
                x.Revision = article.Revision;
            x.UpdatedAt = Now;
            x.Version = Guid.NewGuid();
            return x.ToDto();
        }, ct);
    }
}
