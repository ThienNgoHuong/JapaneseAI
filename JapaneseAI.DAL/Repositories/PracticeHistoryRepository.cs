using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public class PracticeHistoryRepository : IPracticeHistoryRepository
{
    private readonly JapaneseAIDbContext _db;
    public PracticeHistoryRepository(JapaneseAIDbContext db)
    {
        _db = db;
    }

    public Task<List<DokkaiAttempt>> Dokkai(Guid owner, CancellationToken ct) => _db.Set<DokkaiAttempt>().AsNoTracking().Where(x => x.OwnerId == owner).ToListAsync(ct);
    public Task<List<DokkaiArticle>> Articles(Guid owner, CancellationToken ct) =>
        _db.Set<DokkaiArticle>().AsNoTracking().Where(x => _db.Set<DokkaiAttempt>().Any(a => a.OwnerId == owner && a.ArticleId == x.Id)).ToListAsync(ct);
    public Task<List<QuizSession>> Quizzes(Guid owner, CancellationToken ct) => _db.Set<QuizSession>().AsNoTracking().Where(x => x.OwnerId == owner).ToListAsync(ct);
}
