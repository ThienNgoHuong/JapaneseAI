using JapaneseAI.BLL.DTOs.Dokkai;

namespace JapaneseAI.BLL.Interfaces;
public interface IDokkaiLlm
{
    Task<LlmDokkaiResult> Generate(string model, LlmDokkaiRequest request, CancellationToken ct);
}

public interface ISplitStageDokkaiLlm : IDokkaiLlm
{
    Task<LlmPassageResult> GeneratePassages(string model, LlmDokkaiRequest request, CancellationToken ct);
    Task<LlmPassageResult> RepairPassages(string model, LlmPassageRepairRequest request, CancellationToken ct);
    Task<LlmQuestionsResult> GenerateQuestions(string model, LlmQuestionsRequest request, CancellationToken ct);
}

public interface IDokkaiService
{
    Task<DokkaiJobView> Generate(Guid owner, bool admin, GenerateDokkai input, CancellationToken ct);
    Task<DokkaiQuota> Quota(Guid owner, bool admin, CancellationToken ct);
    Task<DokkaiJobView[]> Jobs(Guid? owner, CancellationToken ct);
    Task<DokkaiArticleView[]> Library(Guid? owner, CancellationToken ct);
    Task<DokkaiAttemptView> Start(Guid owner, Guid? article, int? level, string? kind, string? topic, CancellationToken ct);
    Task<DokkaiAttemptView> Get(Guid owner, Guid id, CancellationToken ct);
    Task<DokkaiAttemptView> Answer(Guid owner, Guid id, DokkaiAnswerInput input, CancellationToken ct);
    Task<DokkaiAttemptView[]> History(Guid owner, CancellationToken ct);
    Task<bool> Report(Guid owner, Guid article, DokkaiReportInput input, CancellationToken ct);
    Task<DokkaiReportView[]> Reports(CancellationToken ct);
    Task<bool> Resolve(Guid id, string status, CancellationToken ct);
    Task<DokkaiContent> Inspect(Guid id, CancellationToken ct);
    Task<Guid> Edit(Guid owner, Guid id, DokkaiContent input, CancellationToken ct);
    Task<DokkaiJobView> Retry(Guid owner, bool admin, Guid id, CancellationToken ct);
    Task<bool> Hide(Guid id, bool hidden, CancellationToken ct);
    Task<DokkaiConfig> Config(CancellationToken ct);
    Task<DokkaiConfig> Configure(Guid owner, DokkaiConfig input, CancellationToken ct);
    Task<DokkaiUsageView[]> Usage(CancellationToken ct);
    Task<bool> Cancel(Guid owner, bool admin, Guid id, CancellationToken ct);
    Task Process(CancellationToken ct);
}
