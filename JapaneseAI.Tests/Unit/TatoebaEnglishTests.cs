using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.Tests.Unit;
[Trait("Category", "Unit")]
public class TatoebaEnglishTests
{
    private static JapaneseAIDbContext Db() =>
        new(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    [Fact]
    public async Task ImportUsesDirectEnglishLinksAndIsIdempotent()
    {
        await using var db = Db();
        db.ExampleSentences.Add(new ExampleSentence { TatoebaId = 4702, JapaneseText = "学校です。", FuriganaJson = "[]", Translations = new List<ExampleTranslation> { new() { TatoebaId = 99, Text = "Đây là trường học。" } } });
        await db.SaveChangesAsync();
        var path = Path.Combine(Path.GetTempPath(), "tatoeba-test-" + Guid.NewGuid());
        Directory.CreateDirectory(path);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(path, "eng_sentences.tsv"), "1276\teng\tIt is a school.\n1277\teng\tAnother translation.\n1278\tvie\tWrong language\n");
            await File.WriteAllTextAsync(Path.Combine(path, "eng-jpn_links.tsv"), "1276\t4702\n1276\t4702\n1277\t4702\n1278\t4702\n1276\t999999\n4702\t1276\ninvalid\n");
            var service = new TatoebaImportService(new ExampleSentenceImportRepository(db));
            await service.ImportEnglishAsync(path);
            Assert.Equal(3, await db.ExampleTranslations.CountAsync());
            await service.ImportEnglishAsync(path);
            Assert.Equal(3, await db.ExampleTranslations.CountAsync());
            await File.WriteAllTextAsync(Path.Combine(path, "eng_sentences.tsv"), "1276\teng\tUpdated school.\n1277\teng\tAnother translation.\n");
            await service.ImportEnglishAsync(path);
            Assert.Equal("Updated school.", (await db.ExampleTranslations.SingleAsync(t => t.TatoebaId == 1276)).Text);
            Assert.Equal("Đây là trường học。", (await db.ExampleTranslations.SingleAsync(t => t.Language == "vie")).Text);
            Assert.Equal("[]", (await db.ExampleSentences.SingleAsync()).FuriganaJson);
            Assert.Single(await db.ExampleSentences.ToListAsync());
        }
        finally
        {
            Directory.Delete(path, true);
        }
    }

    [Fact]
    public async Task SearchSeparatesLanguagesDeduplicatesAndPreservesHighlight()
    {
        var sentence = new ExampleSentence
        {
            JapaneseText = "学校です。",
            TatoebaId = 4702,
            Translations = new List<ExampleTranslation>
            {
                new()
                {
                    TatoebaId = 3,
                    Language = "eng",
                    Text = "School."
                },
                new()
                {
                    TatoebaId = 2,
                    Language = "eng",
                    Text = " School. "
                },
                new()
                {
                    TatoebaId = 1,
                    Language = "vie",
                    Text = "Trường học."
                },
                new()
                {
                    TatoebaId = 4,
                    Language = "eng",
                    Text = " "
                }
            }
        };
        var result = Assert.Single(await new ExampleSentenceService(new SearchRepository(sentence)).SearchAsync("学校"));
        Assert.Equal(new[] { "School." }, result.EnglishTranslations);
        Assert.Equal(new[] { "Trường học." }, result.VietnameseTranslations);
        Assert.Equal("学校", result.MatchedText);
    }

    private sealed class SearchRepository(ExampleSentence sentence) : IExampleSentenceRepository
    {
        public Task<List<ExampleSentence>> SearchAsync(string keyword, int limit, CancellationToken cancellationToken = default) => Task.FromResult(new List<ExampleSentence> { sentence });
    }
}
