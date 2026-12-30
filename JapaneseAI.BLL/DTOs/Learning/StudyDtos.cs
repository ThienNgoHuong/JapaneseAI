using JapaneseAI.DAL.Entities;

namespace JapaneseAI.BLL.DTOs.Learning;
[System.Text.Json.Serialization.JsonDerivedType(typeof(PersonalReadingDto))]
[System.Text.Json.Serialization.JsonDerivedType(typeof(MissingReadingDto))]
public abstract record ReadingResult;
[System.Text.Json.Serialization.JsonDerivedType(typeof(QuizSessionDto))]
[System.Text.Json.Serialization.JsonDerivedType(typeof(NoActiveQuizDto))]
[System.Text.Json.Serialization.JsonDerivedType(typeof(QuizAvailabilityDto))]
public abstract record QuizResult;
public sealed record LearningSettingsDto(Guid OwnerId, int DailyGoal, int NewCardsPerDay, string TimeZone, Guid Version);
public sealed record NotebookEntryDto(
    Guid Id,
    Guid OwnerId,
    string Key,
    string Kind,
    string? SourceId,
    string Word,
    string Reading,
    string Vietnamese,
    string English,
    string Notes,
    string Context,
    string SourceLabel,
    string Status,
    DateTimeOffset UpdatedAt,
    Guid Version);
public sealed record PersonalReadingDto(
    Guid Id,
    Guid OwnerId,
    int ArticleId,
    string Title,
    string Source,
    bool Bookmarked,
    string Status,
    int? SectionId,
    int BlockIndex,
    double Offset,
    double Progress,
    double MaxProgress,
    string Revision,
    int Cycle,
    DateTimeOffset UpdatedAt,
    Guid Version) : ReadingResult;
public sealed record SrsStateDto(
    Guid Id,
    Guid OwnerId,
    Guid CardId,
    string Stage,
    int IntervalDays,
    DateTimeOffset DueAt,
    bool Paused,
    Guid Version);
public sealed record SrsReviewDto(
    Guid Id,
    Guid OwnerId,
    Guid CardId,
    string Front,
    string Back,
    string Grade,
    DateTimeOffset ReviewedAt,
    DateOnly LocalDate,
    bool WasNew,
    string Stage,
    int IntervalDays,
    DateTimeOffset DueAt,
    Guid ResultVersion);
public sealed record StudyActivityDto(
    Guid Id,
    Guid OwnerId,
    string Key,
    string Kind,
    string EntityId,
    string Title,
    DateTimeOffset OccurredAt,
    DateOnly LocalDate);
public sealed record MissingReadingDto(int ArticleId) : ReadingResult;
public sealed record NotebookPageDto(IEnumerable<NotebookEntryDto> Items, int Total);
public sealed record DeletedDto(bool Deleted);
public sealed record ReviewIntervalDto(string Grade, double Seconds);
public sealed record ReviewCardDto(
    Guid Card,
    string Front,
    string Back,
    string Reading,
    string Example,
    Guid CardVersion,
    Guid? StateVersion,
    string Stage,
    IEnumerable<ReviewIntervalDto> Intervals);
public sealed record ReviewQueueDto(int Total, int Due, int NewAvailable, IEnumerable<ReviewCardDto> Items);
public sealed record ReviewStateDto(Guid CardId, string Front, SrsStateDto? State);
public sealed record NoActiveQuizDto(bool Active = false) : QuizResult;
public sealed record QuizAvailabilityDto(int Available, int Requested) : QuizResult;
public sealed record QuizQuestionDto(string Prompt, string Kind, string SourceId, string[] Options, int? Answer, int? Correct);
public sealed record QuizSessionDto(
    Guid Id,
    string Subject,
    string Mode,
    int Level,
    string Source,
    string Language,
    string Status,
    Guid Version,
    int Total,
    int Score,
    IEnumerable<QuizQuestionDto> Questions) : QuizResult;
public sealed record ActivityDayDto(DateOnly Date, int Count);
public sealed record DashboardDto(
    LearningSettingsDto Settings,
    int Due,
    int NewAvailable,
    int Reviewed,
    int Streak,
    int Known,
    IEnumerable<ActivityDayDto> Activity,
    IEnumerable<StudyActivityDto> History,
    IEnumerable<PersonalReadingDto> ContinueReading);
public static class StudyDtoMapping
{
    public static LearningSettingsDto ToDto(this LearningSettings x) => new(x.OwnerId, x.DailyGoal, x.NewCardsPerDay, x.TimeZone, x.Version);
    public static NotebookEntryDto ToDto(this NotebookEntry x) =>
        new(x.Id, x.OwnerId, x.Key, x.Kind, x.SourceId, x.Word, x.Reading, x.Vietnamese, x.English, x.Notes, x.Context, x.SourceLabel, x.Status, x.UpdatedAt, x.Version);
    public static PersonalReadingDto ToDto(this PersonalReading x) =>
        new(x.Id, x.OwnerId, x.ArticleId, x.Title, x.Source, x.Bookmarked, x.Status, x.SectionId, x.BlockIndex, x.Offset, x.Progress, x.MaxProgress, x.Revision, x.Cycle, x.UpdatedAt, x.Version);
    public static SrsStateDto ToDto(this SrsState x) => new(x.Id, x.OwnerId, x.CardId, x.Stage, x.IntervalDays, x.DueAt, x.Paused, x.Version);
    public static SrsReviewDto ToDto(this SrsReview x) =>
        new(x.Id, x.OwnerId, x.CardId, x.Front, x.Back, x.Grade, x.ReviewedAt, x.LocalDate, x.WasNew, x.Stage, x.IntervalDays, x.DueAt, x.ResultVersion);
    public static StudyActivityDto ToDto(this StudyActivity x) => new(x.Id, x.OwnerId, x.Key, x.Kind, x.EntityId, x.Title, x.OccurredAt, x.LocalDate);
}
