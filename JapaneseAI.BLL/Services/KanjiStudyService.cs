using System.Text;
using JapaneseAI.BLL.DTOs;
using JapaneseAI.DAL.Repositories.Interfaces;
namespace JapaneseAI.BLL.Services;

public sealed class KanjiStudyService:JapaneseAI.BLL.Interfaces.IKanjiStudyService

{
    private readonly IKanjiStudyRepository _repository;
    public KanjiStudyService(IKanjiStudyRepository repository)
    {
        _repository = repository;
    }

    public async Task<KanjiStudyPage> PageAsync(int level, string? query, string sort, int offset, int limit, CancellationToken token)
    {
        if (level is < 0 or > 5 || sort is not ("common" or "strokes"))
            throw new ArgumentException("Invalid JLPT level or sort order.");
        offset = Math.Max(offset, 0); limit = Math.Clamp(limit, 1, 100);
        query = (query ?? "").Trim().Normalize(NormalizationForm.FormKC);
        if (query.Length > 100) throw new ArgumentException("Search is too long.");
        var page = await _repository.PageAsync(level, query, sort, offset, limit, token);
        return new(level, page.Total, offset, (long)offset + page.Items.Count < page.Total,
            new[] {5,4,3,2,1,0}.Select(n => new KanjiStudyLevel(n, page.Counts.GetValueOrDefault(n))).ToList(),
            page.Items.Select(k => new KanjiStudyItem(k.Literal, level, k.Id, true, KanjiService.MapToDto(k))).ToList(), "", "");
    }

    public async Task<KanjiStudyWords> VocabularyAsync(string literal, int offset, int limit, CancellationToken token)
    {
        literal = literal.Normalize(NormalizationForm.FormC).Trim();
        var runes = literal.EnumerateRunes().ToArray();
        if (runes.Length != 1 || !((runes[0].Value >= 0x3400 && runes[0].Value <= 0x9fff)
            || (runes[0].Value >= 0x20000 && runes[0].Value <= 0x323af)))
            throw new ArgumentException("Enter one Kanji.");
        offset = Math.Clamp(offset, 0, 10000); limit = Math.Clamp(limit, 1, 10);
        var (items, more) = await _repository.VocabularyAsync(literal, offset, limit, token);
        return new(items.Select(v => new KanjiStudyWord(v.Id, v.Word,
            v.KanjiForms.OrderBy(f => f.SortOrder).Select(f => f.Text).Distinct().ToList(),
            v.Readings.Select(r => r.Reading).Prepend(v.Reading).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList(),
            v.Senses.Where(s => s.Language == "eng").Select(s => s.Meaning)
                .Concat(v.Senses.SelectMany(s => s.Glosses).Where(g => g.Language == "eng").Select(g => g.Meaning))
                .Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().Take(6).ToList(),
            v.Senses.Where(s => s.Language == "vie").Select(s => s.Meaning)
                .Concat(v.Senses.SelectMany(s => s.Glosses).Where(g => g.Language == "vie").Select(g => g.Meaning))
                .Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().Take(6).ToList(), v.JlptLevel)).ToList(), offset, more);
    }
}
