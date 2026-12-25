using JapaneseAI.Api.Auth;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Repositories;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

var checkingMigrations = args.Length == 1 && args[0] == "--check-migrations";
var builder = WebApplication.CreateBuilder(args);
if (checkingMigrations) builder.Logging.ClearProviders();
builder.AddJapaneseAuth();




// Add services to the container.

builder.Services.AddScoped<IVocabularyRepository, VocabularyRepository>();
builder.Services.AddScoped<IVocabularyService, VocabularyService>();

builder.Services.AddScoped<IJmdictImportRepository, JmdictImportRepository>();
builder.Services.AddScoped<IJmdictImportService, JmdictImportService>();

builder.Services.AddScoped<IKanjiImportRepository, KanjiImportRepository>();
builder.Services.AddScoped<IKanjiDicImportService, KanjiDicImportService>();

builder.Services.AddScoped<IKanjiRepository, KanjiRepository>();
builder.Services.AddScoped<IKanjiService, KanjiService>();

builder.Services.AddScoped<IExampleSentenceImportRepository, ExampleSentenceImportRepository>();
builder.Services.AddScoped<ITatoebaImportService, TatoebaImportService>();

builder.Services.AddScoped<IExampleSentenceRepository, ExampleSentenceRepository>();
builder.Services.AddScoped<IExampleSentenceService, ExampleSentenceService>();

builder.Services.AddScoped<IExampleSentenceIndexImportRepository, ExampleSentenceIndexImportRepository>();
builder.Services.AddScoped<IJapaneseIndexImportService, JapaneseIndexImportService>();

builder.Services.AddScoped<IGrammarRepository, GrammarRepository>();
builder.Services.AddScoped<IGrammarService, GrammarService>();

builder.Services.AddScoped<IReadingRepository, ReadingRepository>();
builder.Services.AddScoped<IReadingService, ReadingService>();

builder.Services.AddScoped<IScriptRepository, ScriptRepository>();
builder.Services.AddScoped<IScriptService, ScriptService>();

builder.Services.AddScoped<IKanjiStudyRepository, KanjiStudyRepository>();
builder.Services.AddScoped<IKanjiStudyService,KanjiStudyService>();

builder.Services.AddScoped<IFlashcardRepository,FlashcardRepository>();
builder.Services.AddScoped<IFlashcardService,FlashcardService>();
builder.Services.AddScoped<IReviewRepository,ReviewRepository>();
builder.Services.AddScoped<IReviewService,ReviewService>();
builder.Services.AddScoped<IAccountRepository,AccountRepository>();
builder.Services.AddScoped<IAccountService,AccountService>();
builder.Services.AddScoped<IAccountEmailSender,JapaneseAI.Api.Auth.AuthEmailSender>();
builder.Services.AddScoped<JapaneseAI.Api.Auth.CookieAccountSession>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IStudyUnitOfWork,StudyUnitOfWork>();
builder.Services.AddScoped<IStudyActivityRepository,StudyActivityRepository>();
builder.Services.AddScoped<IStudyDictionaryRepository,StudyDictionaryRepository>();
builder.Services.AddScoped<ILearningSettingsRepository,LearningSettingsRepository>();
builder.Services.AddScoped<ILearningSettingsService,LearningSettingsService>();
builder.Services.AddScoped<INotebookRepository,NotebookRepository>();
builder.Services.AddScoped<INotebookService,NotebookService>();
builder.Services.AddScoped<IPersonalReadingRepository,PersonalReadingRepository>();
builder.Services.AddScoped<IPersonalReadingService,PersonalReadingService>();
builder.Services.AddScoped<ISrsRepository,SrsRepository>();
builder.Services.AddScoped<ISrsService,SrsService>();
builder.Services.AddScoped<IQuizRepository,QuizRepository>();
builder.Services.AddScoped<IQuizService,QuizService>();
builder.Services.AddScoped<IDashboardRepository,DashboardRepository>();
builder.Services.AddScoped<IDashboardService,DashboardService>();
builder.Services.AddScoped<IWritingPracticeRepository,WritingPracticeRepository>();
builder.Services.AddScoped<IWritingPracticeService,WritingPracticeService>();
builder.Services.AddScoped<IAdminUserRepository,AdminUserRepository>();
builder.Services.AddScoped<IAdminUserService,AdminUserService>();
builder.Services.AddScoped<ITranslationQueueRepository,TranslationQueueRepository>();
builder.Services.AddScoped<ITranslationQueueService,TranslationQueueService>();

builder.Services.AddScoped<IAiUsageRepository,AiUsageRepository>();
builder.Services.AddScoped<IAiUsageService,AiUsageService>();
builder.Services.AddScoped<IDokkaiRepository,DokkaiRepository>();
builder.Services.AddScoped<IDokkaiService,DokkaiService>();
builder.Services.AddScoped<IDokkaiLlm,JapaneseAI.Api.Dokkai.GeminiDokkaiProvider>();
builder.Services.AddHttpClient("DokkaiGemini",client=>client.Timeout=Timeout.InfiniteTimeSpan);
if (builder.Configuration.GetValue<bool>("DokkaiWorker:Enabled", true))
    builder.Services.AddHostedService<JapaneseAI.Api.Dokkai.DokkaiWorker>();
builder.Services.AddScoped<IPracticeHistoryRepository,PracticeHistoryRepository>();
builder.Services.AddScoped<IPracticeHistoryService,PracticeHistoryService>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<JapaneseAIDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"), x=>x.MigrationsHistoryTable("__JapaneseAIMigrationsHistory")));


// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi


var app = builder.Build();

// Read-only deployment gate. Runs before bootstrap and hosted workers.
if (checkingMigrations)
{
    try
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JapaneseAIDbContext>();
        var pending = (await db.Database.GetPendingMigrationsAsync(timeout.Token)).ToArray();
        var modelChanged = db.Database.HasPendingModelChanges();
        if (pending.Length > 0 || modelChanged)
        {
            Console.Error.WriteLine("Deployment blocked: apply pending migrations manually, or create a migration for model changes.");
            foreach (var migration in pending) Console.Error.WriteLine(migration);
            if (modelChanged) Console.Error.WriteLine("The model differs from the migration snapshot.");
            Environment.ExitCode = 1;
        }
        else Console.WriteLine("Migration check passed. No database writes performed.");
    }
    catch (Exception error)
    {
        Console.Error.WriteLine($"Migration check failed ({error.GetType().Name}); deployment blocked. Connection details are omitted.");
        Environment.ExitCode = 2;
    }
    return;
}

if (args.Length >= 2 && args[0] == "--import-jmdict")
{
    if (!app.Environment.IsDevelopment())
        throw new InvalidOperationException(
            "Import is only enabled in Development.");

    using var scope = app.Services.CreateScope();

    var importer = scope.ServiceProvider
        .GetRequiredService<IJmdictImportService>();

    var count = await importer.ImportAsync(args[1]);

    Console.WriteLine($"Imported {count} vocabulary entries.");

    return;
}

if (args.Length >= 2 && args[0] == "--import-kanjidic")
{
    if (!app.Environment.IsDevelopment())
    {
        Console.Error.WriteLine(
            "Chỉ cho phép import trong Development.");

        return;
    }

    var filePath = args[1];

    using var scope = app.Services.CreateScope();

    var importer = scope.ServiceProvider.GetRequiredService<IKanjiDicImportService>();

    var importedCount = await importer.ImportAsync(filePath);

    Console.WriteLine($"KANJIDIC2 import completed. New Kanji: {importedCount}");

    return;
}

if (args.Length >= 2 && args[0] == "--import-tatoeba-english")
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<JapaneseAIDbContext>();
    var target = db.Database.GetDbConnection().Database;
    if (target is not ("japanese_ai_db" or "japanese_ai_test_db")) throw new InvalidOperationException("Unexpected Tatoeba import database.");
    if ((await db.Database.GetPendingMigrationsAsync()).Any()) throw new InvalidOperationException("Apply migrations before importing Tatoeba.");
    Console.WriteLine("TATOEBA English import target: " + target);
    await scope.ServiceProvider.GetRequiredService<ITatoebaImportService>().ImportEnglishAsync(args[1]);
    return;
}

if (args.Length >= 2 &&
    args[0] == "--import-tatoeba")
{
    using var scope = app.Services.CreateScope();

    var importer = scope.ServiceProvider
        .GetRequiredService<ITatoebaImportService>();

    await importer.ImportAsync(args[1]);

    return;
}

if (args.Length >= 2 && args[0] == "--import-jpn-indices")
{
    using var scope = app.Services.CreateScope();

    var importer = scope.ServiceProvider
        .GetRequiredService<IJapaneseIndexImportService>();

    await importer.ImportAsync(args[1]);

    return;
}
// Configuration-driven, create-once administrator provisioning; no migrations at startup.
using(var bootstrapScope=app.Services.CreateScope())
    await bootstrapScope.ServiceProvider.GetRequiredService<IAdminUserService>().BootstrapAsync(
        builder.Configuration.GetSection("AdminBootstrap").Get<JapaneseAI.BLL.DTOs.Accounts.AdminBootstrapInput>()??new(),CancellationToken.None);
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{

    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program { }
