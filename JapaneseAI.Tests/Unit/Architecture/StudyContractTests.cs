using System.Text.Json;
using JapaneseAI.BLL.DTOs.Learning;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;

namespace JapaneseAI.Tests.Unit.Architecture;
[Trait("Category", "Unit")]
public sealed class StudyContractTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
    [Fact]
    public void TypedQuizVariantsPreserveTheirWireShapeWithoutDiscriminators()
    {
        QuizResult active = new NoActiveQuizDto();
        var json = JsonSerializer.SerializeToElement(active, Json);
        Assert.False(json.GetProperty("active").GetBoolean());
        Assert.Single(json.EnumerateObject());
        QuizResult insufficient = new QuizAvailabilityDto(3, 10);
        json = JsonSerializer.SerializeToElement(insufficient, Json);
        Assert.Equal(3, json.GetProperty("available").GetInt32());
        Assert.Equal(10, json.GetProperty("requested").GetInt32());
        Assert.False(json.TryGetProperty("$type", out _));
    }

    [Fact]
    public void MissingReadingStillContainsOnlyArticleId()
    {
        ReadingResult result = new MissingReadingDto(7);
        var json = JsonSerializer.SerializeToElement(result, Json);
        Assert.Equal(7, json.GetProperty("articleId").GetInt32());
        Assert.Single(json.EnumerateObject());
    }

    [Fact]
    public void FeatureContractsAreTypedAndRepositoriesDoNotInheritAggregateWrappers()
    {
        foreach (var name in new[]
        {
            "Dashboard",
            "LearningSettings",
            "Notebook",
            "PersonalReading",
            "Srs",
            "Quiz"
        }

        )
        {
            var bll = typeof(AccountService).Assembly;
            var contract = bll.GetType("JapaneseAI.BLL.Interfaces.I" + name + "Service")!;
            foreach (var method in contract.GetMethods())
            {
                Assert.True(method.ReturnType.IsGenericType);
                Assert.NotEqual(typeof(object), method.ReturnType.GetGenericArguments()[0]);
            }

            var implementation = bll.GetType("JapaneseAI.BLL.Services." + name + "Service")!;
            var field = implementation.GetField("_repository", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            Assert.True(field.IsInitOnly);
            Assert.True(field.FieldType.IsInterface);
            var repo = typeof(JapaneseAIDbContext).Assembly.GetType("JapaneseAI.DAL.Repositories." + name + "Repository")!;
            Assert.Equal(typeof(object), repo.BaseType);
        }

        Assert.Null(typeof(AccountService).Assembly.GetType("JapaneseAI.BLL.Services.LearningService"));
        Assert.Null(typeof(JapaneseAIDbContext).Assembly.GetType("JapaneseAI.DAL.Repositories.LearningRepository"));
    }
}
