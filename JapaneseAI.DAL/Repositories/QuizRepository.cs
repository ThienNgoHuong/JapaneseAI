using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class QuizRepository : IQuizRepository
{
    private readonly JapaneseAIDbContext db;
    public QuizRepository(JapaneseAIDbContext context)
    {
        db = context;
    }

    public Task<QuizSession?> ActiveAsync(Guid owner, CancellationToken ct) =>
        db.Set<QuizSession>().SingleOrDefaultAsync(x => x.OwnerId == owner && x.Status == "Active", ct);
    public Task<QuizSession?> GetAsync(Guid owner, Guid id, CancellationToken ct) => db.Set<QuizSession>().SingleOrDefaultAsync(x => x.OwnerId == owner && x.Id == id, ct);
    public void Add(QuizSession session) => db.Add(session);
}
