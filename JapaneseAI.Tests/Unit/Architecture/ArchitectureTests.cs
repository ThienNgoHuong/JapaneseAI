using JapaneseAI.Api;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace JapaneseAI.Tests.Unit.Architecture;
[Trait("Category","Unit")]
public sealed class ArchitectureTests
{
    [Fact]public void DalAndBllDoNotReferenceHigherLayersOrWorkerExecutable(){
        var dal=typeof(JapaneseAIDbContext).Assembly.GetReferencedAssemblies().Select(x=>x.Name).ToArray();
        Assert.DoesNotContain("JapaneseAI.Api",dal);Assert.DoesNotContain("JapaneseAI.BLL",dal);
        var bll=typeof(AccountService).Assembly.GetReferencedAssemblies().Select(x=>x.Name).ToArray();Assert.DoesNotContain("JapaneseAI.Api",bll);Assert.DoesNotContain("JapaneseAI.TranslationWorker",bll);
        Assert.DoesNotContain("JapaneseAI.TranslationWorker",typeof(ApiAssemblyMarker).Assembly.GetReferencedAssemblies().Select(x=>x.Name));
    }
    [Fact]public void ControllersDoNotInjectPersistenceOrIdentityManagers(){
        var parameters=typeof(ApiAssemblyMarker).Assembly.GetTypes().Where(x=>!x.IsAbstract&&typeof(ControllerBase).IsAssignableFrom(x)).SelectMany(x=>x.GetConstructors()).SelectMany(x=>x.GetParameters()).Select(x=>x.ParameterType);
        Assert.DoesNotContain(parameters,t=>(t.Namespace??"").StartsWith("JapaneseAI.DAL")||typeof(DbContext).IsAssignableFrom(t)||(t.Namespace??"").StartsWith("Microsoft.AspNetCore.Identity"));
    }
    [Fact]public void ThereIsOneProductionContextAndIdentityKeepsItsSchema(){
        var contexts=typeof(JapaneseAIDbContext).Assembly.GetTypes().Where(x=>!x.IsAbstract&&typeof(DbContext).IsAssignableFrom(x));Assert.Single(contexts);
        using var db=new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Assert.Equal("auth",db.Model.FindEntityType(typeof(ApplicationUser))!.GetSchema());
        foreach(var entity in new[]{typeof(Kanji),typeof(Vocabulary),typeof(GrammarPoint),typeof(ReadingArticle),typeof(KanaCharacter),typeof(Flashcard)})Assert.True(db.Model.FindEntityType(entity)!.GetSchema() is null or "public");
        Assert.NotNull(db.Model.FindEntityType(typeof(AITranslationRecord))!.FindProperty("HumanReviewJson"));
    }
    [Fact]public void UnifiedMigrationSnapshotMatchesCurrentModel(){using var db=new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql("Host=localhost;Database=japanese_ai_test_db;Username=unused").Options);Assert.False(db.Database.HasPendingModelChanges());}
}
