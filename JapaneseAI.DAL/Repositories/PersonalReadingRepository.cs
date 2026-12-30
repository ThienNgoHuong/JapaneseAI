using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class PersonalReadingRepository : IPersonalReadingRepository
{
    private readonly JapaneseAIDbContext db;
    public PersonalReadingRepository(JapaneseAIDbContext context)
    {
        db = context;
    }

    public Task<List<PersonalReading>> ListAsync(Guid owner, string? filter, CancellationToken ct) =>
        db.Set<PersonalReading>().AsNoTracking().Where(x => x.OwnerId == owner && (filter == "Bookmarked" ? x.Bookmarked : filter == null || x.Status == filter)).OrderByDescending(x => x.UpdatedAt).ToListAsync(ct);
    public Task<PersonalReading?> GetAsync(Guid owner, int articleId, CancellationToken ct) =>
        db.Set<PersonalReading>().SingleOrDefaultAsync(x => x.OwnerId == owner && x.ArticleId == articleId, ct);
    public Task<ReadingArticle?> ArticleAsync(int id, CancellationToken ct) =>
        db.ReadingArticles.AsNoTracking().Include(x => x.Source).Include(x => x.Sections).SingleOrDefaultAsync(x => x.Id == id, ct);
    public void Add(PersonalReading reading) => db.Add(reading);
}
