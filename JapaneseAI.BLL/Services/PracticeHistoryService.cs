using System.Text.Json;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;
public sealed class PracticeHistoryService : IPracticeHistoryService
{
    private readonly IPracticeHistoryRepository _repository;
    public PracticeHistoryService(IPracticeHistoryRepository repository)
    {
        _repository = repository;
    }

    public async Task<PracticeHistoryPage> Get(Guid owner, string kind, string status, int page, int pageSize, CancellationToken ct)
    {
        if (kind is not ("all" or "dokkai" or "quiz") || status is not ("all" or "InProgress" or "Completed" or "Ended") || page < 1 || pageSize < 1 || pageSize > 50)
            throw new ArgumentException("Invalid history filters.");
        var result = new List<PracticeHistoryItem>();
        if (kind != "quiz")
        {
            var dokkaiAttempts = await _repository.Dokkai(owner, ct);
            if (dokkaiAttempts.Count > 0)
            {
                var articles = (await _repository.Articles(owner, ct)).ToDictionary(x => x.Id);
                foreach (var a in dokkaiAttempts)
                {
                    if (!articles.TryGetValue(a.ArticleId, out var article))
                        continue;
                    using var content = JsonDocument.Parse(article.ContentJson);
                    using var answers = JsonDocument.Parse(a.AnswersJson);
                    var total = content.RootElement.GetProperty("questions").GetArrayLength();
                    result.Add(new(a.Id, "dokkai", article.Title, article.Level, a.SubmittedAt == null ? "InProgress" : "Completed", answers.RootElement.EnumerateArray().Count(x => x.ValueKind != JsonValueKind.Null), total, a.SubmittedAt == null ? null : a.Score, a.SubmittedAt ?? a.CreatedAt));
                }
            }
        }

        if (kind != "dokkai")
        {
            foreach (var q in await _repository.Quizzes(owner, ct))
            {
                using var content = JsonDocument.Parse(q.QuestionsJson);
                var questions = content.RootElement.EnumerateArray().ToArray();
                int? Value(JsonElement e, string name)
                {
                    if (!e.TryGetProperty(name, out var v) && !e.TryGetProperty(char.ToLowerInvariant(name[0]) + name[1..], out v))
                        return null;
                    return v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
                }

                var answered = questions.Count(x => Value(x, "Answer") != null);
                var score = questions.Count(x => Value(x, "Answer") is int answer && answer == Value(x, "Correct"));
                result.Add(new(q.Id, "quiz", q.Subject + " · " + q.Mode, q.Level, q.Status == "Active" ? "InProgress" : q.Status == "Completed" ? "Completed" : "Ended", answered, questions.Length, q.Status == "Completed" ? score : null, q.CompletedAt ?? q.CreatedAt));
            }
        }

        var ordered = result.OrderByDescending(x => x.At).ThenBy(x => x.Id).ToArray();
        var filtered = ordered.Where(x => (kind == "all" || x.Kind == kind) && (status == "all" || x.Status == status)).ToArray();
        return new(filtered.Skip((page - 1) * pageSize).Take(pageSize).ToArray(), filtered.Length, page, pageSize, ordered.Count(x => x.Status == "Completed"), ordered.Count(x => x.Status == "InProgress"), ordered.Where(x => x.Status == "InProgress").Take(3).ToArray());
    }
}
