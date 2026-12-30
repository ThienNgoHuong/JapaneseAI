using System.Text;
using System.Text.Json;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Services;
public sealed class SrsService : StudyService, ISrsService
{
    private readonly ISrsRepository _repository;
    public SrsService(
        ISrsRepository repository,
        IStudyUnitOfWork unitOfWork,
        ILearningSettingsRepository settings,
        IStudyActivityRepository activities,
        TimeProvider clock) : base(unitOfWork, settings, activities, clock)
    {
        _repository = repository;
    }

    public async Task<ReviewQueueDto> ReviewQueue(Guid owner, Guid? deck, CancellationToken ct)
    {
        var settings = await SettingsAsync(owner, ct);
        var today = LocalDate(Now, settings.TimeZone);
        var allowance = Math.Max(0, settings.NewCardsPerDay - await _repository.NewCountAsync(owner, today, ct));
        var states = (await _repository.StatesAsync(owner, ct)).ToDictionary(x => x.CardId);
        var cards = (await _repository.CardsAsync(owner, deck, ct)).Select(c => (Card: c, State: states.GetValueOrDefault(c.Id))).Where(x => x.State?.Paused != true).ToArray();
        var queue = cards.Where(x => x.State is not null && x.State.Stage != "New" && x.State.DueAt <= Now).OrderBy(x => x.State!.Stage == "Review" ? 1 : 0).ThenBy(x => x.State!.DueAt).Concat(cards.Where(x => x.State is null || x.State.Stage == "New").OrderBy(x => x.Card.CreatedAt).Take(allowance)).ToArray();
        return new(queue.Length, queue.Count(x => x.State is not null && x.State.Stage != "New"), queue.Count(x => x.State is null || x.State.Stage == "New"), queue.Take(20).Select(x => new ReviewCardDto(x.Card.Id, x.Card.Front, x.Card.Back, x.Card.Reading, x.Card.Example, x.Card.Version, x.State?.Version, x.State?.Stage ?? "New", new[] { "Again", "Hard", "Good", "Easy" }.Select(g => new ReviewIntervalDto(g, SimpleSrs.Next(x.State?.Stage ?? "New", x.State?.IntervalDays ?? 0, g).Delay.TotalSeconds)).ToArray())).ToArray());
    }

    public async Task<SrsReviewDto> Grade(Guid owner, GradeInput input, CancellationToken ct)
    {
        var recorded = await _repository.ReviewAsync(owner, input.OperationId, ct);
        if (recorded is not null)
        {
            Check(recorded.CardId == input.CardId && recorded.Grade == input.Grade, "Operation ID already used.");
            return recorded.ToDto();
        }

        return await Write(owner, async () =>
        {
            Check(input.OperationId != Guid.Empty, "Operation ID is required.");
            var previous = await _repository.ReviewAsync(owner, input.OperationId, ct);
            if (previous is not null)
            {
                Check(previous.CardId == input.CardId && previous.Grade == input.Grade, "Operation ID already used.");
                return previous.ToDto();
            }

            var card = await _repository.CardForUpdateAsync(owner, input.CardId, ct) ?? throw new LearningMissingException();
            Version(input.CardVersion, card.Version);
            var state = await _repository.StateAsync(owner, card.Id, ct);
            if (state is not null)
                Version(input.StateVersion, state.Version);
            else
                Check(input.StateVersion is null, "State changed. Reload.");
            var settings = await SettingsAsync(owner, ct);
            var isNew = state is null || state.Stage == "New";
            var today = LocalDate(Now, settings.TimeZone);
            Check(state?.Paused != true && (isNew ? await _repository.NewCountAsync(owner, today, ct) < settings.NewCardsPerDay : state!.DueAt <= Now), "Card is not currently due or daily new-card limit reached.");
            var wasNew = state is null || state.Stage == "New";
            if (state is null)
            {
                state = new()
                {
                    OwnerId = owner,
                    CardId = card.Id
                };
                _repository.Add(state);
            }

            var next = SimpleSrs.Next(state.Stage, state.IntervalDays, input.Grade);
            state.Stage = next.Stage;
            state.IntervalDays = next.IntervalDays;
            state.DueAt = Now + next.Delay;
            state.Version = Guid.NewGuid();
            var review = new SrsReview
            {
                Id = input.OperationId,
                OwnerId = owner,
                CardId = card.Id,
                Front = card.Front,
                Back = card.Back,
                Grade = input.Grade,
                ReviewedAt = Now,
                LocalDate = LocalDate(Now, settings.TimeZone),
                WasNew = wasNew,
                Stage = state.Stage,
                IntervalDays = state.IntervalDays,
                DueAt = state.DueAt,
                ResultVersion = state.Version
            };
            _repository.Add(review);
            await ActivityAsync(owner, "review:" + input.OperationId, "SRS", card.Id.ToString(), card.Front, ct);
            return review.ToDto();
        }, ct);
    }

    public async Task<List<ReviewStateDto>> ReviewStates(Guid owner, Guid? deck, CancellationToken ct)
    {
        var states = (await _repository.StatesAsync(owner, ct)).ToDictionary(x => x.CardId);
        return (await _repository.CardsAsync(owner, deck, ct)).Select(x => new ReviewStateDto(x.Id, x.Front, states.GetValueOrDefault(x.Id)?.ToDto())).ToList();
    }

    public Task<SrsStateDto> ChangeState(Guid owner, Guid id, StateInput input, CancellationToken ct) => Write(owner, async () =>
    {
        Check(input.Action is "pause" or "resume" or "reset", "Invalid action.");
        _ = await _repository.CardForUpdateAsync(owner, id, ct) ?? throw new LearningMissingException();
        var state = await _repository.StateAsync(owner, id, ct);
        if (state is null)
        {
            Check(input.Version is null, "State changed.");
            state = new()
            {
                OwnerId = owner,
                CardId = id
            };
            _repository.Add(state);
        }
        else
            Version(input.Version, state.Version);
        if (input.Action == "reset")
        {
            state.Stage = "New";
            state.IntervalDays = 0;
            state.DueAt = Now;
        }
        else
            state.Paused = input.Action == "pause";
        state.Version = Guid.NewGuid();
        return state.ToDto();
    }, ct);
}
