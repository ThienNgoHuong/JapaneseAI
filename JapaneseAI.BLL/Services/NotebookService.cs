using System.Text;
using System.Text.Json;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Services;
public sealed class NotebookService : StudyService, INotebookService
{
    private readonly INotebookRepository _repository;
    private readonly IStudyDictionaryRepository _dictionary;
    public NotebookService(
        INotebookRepository repository,
        IStudyUnitOfWork unitOfWork,
        ILearningSettingsRepository settings,
        IStudyActivityRepository activities,
        TimeProvider clock,
        IStudyDictionaryRepository dictionary) : base(unitOfWork, settings, activities, clock)
    {
        _repository = repository;
        _dictionary = dictionary;
    }

    public async Task<NotebookPageDto> Notebook(Guid owner, string? q, string? kind, string? status, int offset, CancellationToken ct)
    {
        var page = await _repository.PageAsync(owner, q, kind, status, offset, ct);
        return new(page.Items.Select(x => x.ToDto()).ToArray(), page.Total);
    }

    public async Task<NotebookEntryDto> SaveNotebook(Guid owner, Guid? id, NotebookInput input, CancellationToken ct)
    {
        Check(input.Kind is "manual" or "vocabulary" or "kanji", "Invalid entry type.");
        Check(input.Status is "Learning" or "Known", "Invalid entry status.");
        Check((input.Word + input.Reading + input.Vietnamese + input.English + input.Notes + input.Context).Length <= 16000, "Entry is too long.");
        var candidate = input.Kind == "manual" ? null : await _dictionary.CandidateAsync(input.Kind, input.SourceId ?? "", ct) ?? throw new LearningMissingException();
        var word = (candidate?.Word ?? input.Word).Trim();
        Check(word.Length is > 0 and <= 300, "Enter a word (maximum 300 characters).");
        var key = candidate is null ? "manual:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(word.Normalize(NormalizationForm.FormKC).ToUpperInvariant()))) : candidate.Kind + ":" + candidate.SourceId;
        return await Write(owner, async () =>
        {
            var entry = id.HasValue ? await _repository.GetAsync(owner, id.Value, ct) ?? throw new LearningMissingException() : await _repository.ByKeyAsync(owner, key, ct);
            if (entry is not null && !id.HasValue)
            {
                entry.Notes = input.Notes;
                entry.Context = input.Context;
                if (!string.IsNullOrEmpty(input.SourceLabel))
                    entry.SourceLabel = input.SourceLabel;
                entry.Status = input.Status;
                entry.UpdatedAt = Now;
                entry.Version = Guid.NewGuid();
                return entry.ToDto();
            }
            if (entry is null)
            {
                entry = new()
                {
                    OwnerId = owner,
                    Key = key,
                    Kind = input.Kind,
                    SourceId = candidate?.SourceId
                };
                _repository.Add(entry);
            }
            else
            {
                Version(input.Version, entry.Version);
                Check(entry.Kind == input.Kind, "Entry type cannot change.");
                var duplicate = await _repository.ByKeyAsync(owner, key, ct);
                Check(duplicate is null || duplicate.Id == id, "This word is already saved.");
            }

            entry.Key = key;
            entry.Word = word;
            entry.Reading = candidate?.Reading ?? input.Reading;
            entry.Vietnamese = candidate is null ? input.Vietnamese : string.Join("; ", candidate.Vietnamese);
            entry.English = candidate is null ? input.English : string.Join("; ", candidate.English);
            entry.Notes = input.Notes;
            entry.Context = input.Context;
            entry.SourceLabel = input.SourceLabel;
            entry.Status = input.Status;
            entry.UpdatedAt = Now;
            entry.Version = Guid.NewGuid();
            return entry.ToDto();
        }, ct);
    }

    public Task<DeletedDto> DeleteNotebook(Guid owner, Guid id, Guid version, CancellationToken ct) => Write(owner, async () =>
    {
        var entry = await _repository.GetAsync(owner, id, ct) ?? throw new LearningMissingException();
        Version(version, entry.Version);
        _repository.Remove(entry);
        return new DeletedDto(true);
    }, ct);
}
