
using JapaneseAI.DAL.Context;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiCurrentMeaningsReader
{
    public static async Task<(
        List<string> English,
        List<string> Vietnamese)> ReadAsync(
        JapaneseAIDbContext db,
        int kanjiId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        if (kanjiId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(kanjiId));
        }

        var meanings = await db.Set<
                JapaneseAI.DAL.Entities.KanjiMeaning>()
            .AsNoTracking()
            .Where(x => x.KanjiId == kanjiId &&
                (x.Language == "eng" ||
                 x.Language == "vie"))
            .OrderBy(x => x.Id)
            .Select(x => new
            {
                x.Language,
                x.Meaning
            })
            .ToListAsync(cancellationToken);

        var english = meanings
            .Where(x => x.Language == "eng")
            .Select(x => x.Meaning)
            .ToList();

        var vietnamese = meanings
            .Where(x => x.Language == "vie")
            .Select(x => x.Meaning)
            .ToList();

        return (english, vietnamese);
    }
}
