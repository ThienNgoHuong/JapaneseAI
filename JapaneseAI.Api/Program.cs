using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Repositories;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);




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

builder.Services.AddDbContext<GrammarDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("GrammarConnection")
        ?? builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsql => npgsql.MigrationsHistoryTable("__GrammarMigrationsHistory")));
builder.Services.AddScoped<IGrammarRepository, GrammarRepository>();
builder.Services.AddScoped<IGrammarService, GrammarService>();

builder.Services.AddDbContext<ReadingDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("ReadingConnection")
        ?? throw new InvalidOperationException("Configure ConnectionStrings:ReadingConnection for Reading Practice."),
        npgsql => npgsql.MigrationsHistoryTable("__ReadingMigrationsHistory")));
builder.Services.AddScoped<IReadingRepository, ReadingRepository>();
builder.Services.AddScoped<IReadingService, ReadingService>();

builder.Services.AddDbContext<ScriptsDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("ScriptsConnection")
        ?? throw new InvalidOperationException("Configure ConnectionStrings:ScriptsConnection."),
        npgsql => npgsql.MigrationsHistoryTable("__ScriptsMigrationsHistory")));
builder.Services.AddScoped<IScriptRepository, ScriptRepository>();
builder.Services.AddScoped<IScriptService, ScriptService>();

builder.Services.AddScoped<IKanjiStudyRepository, KanjiStudyRepository>();
builder.Services.AddScoped<KanjiStudyService>();

builder.Services.AddDbContext<FlashcardsDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("FlashcardsConnection")
        ?? throw new InvalidOperationException("Configure ConnectionStrings:FlashcardsConnection."),
        x => x.MigrationsHistoryTable("__FlashcardsMigrationsHistory")));
builder.Services.AddScoped<FlashcardService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<JapaneseAIDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi


var app = builder.Build();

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
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{

    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
