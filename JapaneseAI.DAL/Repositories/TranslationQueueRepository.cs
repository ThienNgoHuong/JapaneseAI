using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class TranslationQueueRepository : ITranslationQueueRepository
{
    private readonly JapaneseAIDbContext _context;
    public TranslationQueueRepository(JapaneseAIDbContext context)
    {
        _context = context;
    }

    private IQueryable<AITranslationRecord> Pending =>
        _context.AITranslationRecords.AsNoTracking().Where(x => (x.EntityType == "Kanji" || x.EntityType == "VocabularySense") && x.TargetLanguage == "vie" && x.Status == "Completed" && x.ReviewStatus == "PendingReview");

    public async Task<(List<AITranslationRecord> Items, int Total)> ListAsync(string type, long after, int limit, CancellationToken ct)
    {
        var query = Pending.Where(x => x.EntityType == type);
        return (await query.Where(x => x.Id > after).OrderBy(x => x.Id).Take(limit).ToListAsync(ct), await query.CountAsync(ct));
    }

    public Task<AITranslationRecord?> FindAsync(long id, CancellationToken ct) => Pending.SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<List<TranslationQueueSource>> SourcesAsync(string type, int[] ids, CancellationToken ct) =>
        type == "Kanji" ? _context.Kanjis.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new TranslationQueueSource(x.Id, x.Id, x.Literal, "", 0, x.Meanings.Where(m => m.Language == "eng").OrderBy(m => m.Id).Select(m => m.Meaning).ToList(), x.Meanings.Where(m => m.Language == "vie").OrderBy(m => m.Id).Select(m => m.Meaning).ToList())).ToListAsync(ct) : _context.VocabularySenses.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new TranslationQueueSource(x.Id, x.VocabularyId, x.Vocabulary.Word, x.Vocabulary.Reading, x.Order, x.Glosses.Where(g => g.Language == "eng").OrderBy(g => g.SortOrder).Select(g => g.Meaning).ToList(), x.Glosses.Where(g => g.Language == "vie").OrderBy(g => g.SortOrder).Select(g => g.Meaning).ToList())).ToListAsync(ct);
}
