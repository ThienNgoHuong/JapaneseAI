using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JapaneseAI.Api.Auth;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using Xunit;

namespace JapaneseAI.Auth.Tests;
[CollectionDefinition("Auth", DisableParallelization = true)]
[Trait("Category", "Integration")]
public class AuthCollection;
[Trait("Category", "Integration")]
public sealed class AuthDatabaseFactAttribute : FactAttribute
{
    public AuthDatabaseFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")))
            Skip = "Set AUTH_TEST_CONNECTION for test database.";
    }
}

[Trait("Category", "Integration")]
public sealed class AuthFactory(bool expireConfirmation = false, bool expireReset = false, bool failMail = false) : WebApplicationFactory<JapaneseAI.Api.ApiAssemblyMarker>
{
    public string Outbox { get; } = Path.Combine(Path.GetTempPath(), "JapaneseAI-auth-test-" + Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connection = Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")!;
        if (new Npgsql.NpgsqlConnectionStringBuilder(connection).Database != "japanese_ai_test_db")
            throw new InvalidOperationException("Test database only.");
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["AdminBootstrap:Enabled"] = "false", ["ConnectionStrings:DefaultConnection"] = connection, ["Mail:Mode"] = failMail ? "DisabledForTest" : "Local", ["Mail:PickupDirectory"] = Outbox, ["Auth:FrontendUrl"] = "http://localhost:5173" }));
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IStartupFilter, LoopbackStartup>();
            services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
            if (expireConfirmation)
                services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromMilliseconds(-1));
            if (expireReset)
                services.Configure<ResetTokenOptions>(o => o.TokenLifespan = TimeSpan.FromMilliseconds(-1));
        });
    }
}

[Collection("Auth")]
[Trait("Category", "Integration")]
public sealed class AuthTests : IAsyncLifetime
{
    private readonly List<AuthFactory> factories = [];
    private readonly List<string> emails = [];
    private const string Password = "JapaneseTest!2026";
    public Task InitializeAsync() => Task.CompletedTask;
    private AuthFactory Factory(bool expireConfirmation = false, bool expireReset = false, bool failMail = false)
    {
        var factory = new AuthFactory(expireConfirmation, expireReset, failMail);
        factories.Add(factory);
        return factory;
    }

    private static HttpClient Client(AuthFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
    private static async Task<HttpResponseMessage> Post(HttpClient client, string path, object input)
    {
        var csrf = await client.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(input)
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString());
        return await client.SendAsync(request);
    }

    private async Task<string> Register(AuthFactory factory, HttpClient client, bool confirm = true)
    {
        var email = "qa-" + Guid.NewGuid().ToString("N") + "@example.test";
        emails.Add(email);
        Assert.Equal(HttpStatusCode.Accepted, (await Post(client, "/api/auth/register", new
        {
            email,
            password = Password,
            displayName = "Học viên QA"
        })).StatusCode);
        if (confirm)
            Assert.Equal(HttpStatusCode.OK, (await Post(client, "/api/auth/confirm-email", new
            {
                email,
                token = MailToken(factory, email, "confirm-email")
            })).StatusCode);
        return email;
    }

    private static string MailToken(AuthFactory factory, string email, string route)
    {
        foreach (var path in Directory.GetFiles(factory.Outbox, "*.eml").OrderByDescending(File.GetLastWriteTimeUtc))
        {
            var mail = MimeMessage.Load(path);
            if (!mail.To.Mailboxes.Any(x => x.Address == email))
                continue;
            var link = mail.TextBody!.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.StartsWith("http://localhost:5173/" + route + "?"));
            if (link is not null)
                return QueryHelpers.ParseQuery(new Uri(link).Query)["token"].ToString();
        }

        throw new InvalidOperationException("Expected local auth mail not found.");
    }

    [AuthDatabaseFact]
    public async Task ConfirmLoginIsolationLogoutAndResetWorkTogether()
    {
        var f = Factory();
        using var a = Client(f);
        using var b = Client(f);
        var email = await Register(f, a, false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(a, "/api/auth/login", new
        {
            email,
            password = Password
        })).StatusCode);
        var confirm = MailToken(f, email, "confirm-email");
        Assert.Equal(HttpStatusCode.OK, (await Post(a, "/api/auth/confirm-email", new
        {
            email,
            token = confirm
        })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(a, "/api/auth/confirm-email", new
        {
            email,
            token = confirm
        })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(a, "/api/auth/login", new
        {
            email,
            password = Password,
            rememberMe = true
        })).StatusCode);
        var me = await a.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.Contains(me.GetProperty("roles").EnumerateArray(), x => x.GetString() == "User");
        Assert.DoesNotContain(me.GetProperty("roles").EnumerateArray(), x => x.GetString() == "Admin");
        var deckResponse = await Post(a, "/api/flashcards/decks", new
        {
            name = "Private QA",
            description = ""
        });
        Assert.Equal(HttpStatusCode.OK, deckResponse.StatusCode);
        var deck = await deckResponse.Content.ReadFromJsonAsync<JsonElement>();
        var second = await Register(f, b);
        Assert.Equal(HttpStatusCode.OK, (await Post(b, "/api/auth/login", new
        {
            email = second,
            password = Password
        })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync("/api/flashcards/decks/" + deck.GetProperty("id").GetString() + "/cards")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a.GetAsync("/api/admin/kanji-reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Post(a, "/api/auth/forgot-password", new
        {
            email
        })).StatusCode);
        var reset = MailToken(f, email, "reset-password");
        var newPassword = "NewJapanese!2026";
        Assert.Equal(HttpStatusCode.OK, (await Post(a, "/api/auth/reset-password", new
        {
            email,
            token = reset,
            password = newPassword
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await a.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(a, "/api/auth/reset-password", new
        {
            email,
            token = reset,
            password = newPassword
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(a, "/api/auth/login", new
        {
            email,
            password = Password
        })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(a, "/api/auth/login", new
        {
            email,
            password = newPassword
        })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Post(a, "/api/auth/logout", new
        {
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await a.GetAsync("/api/flashcards/decks")).StatusCode);
    }

    [AuthDatabaseFact]
    public async Task AnonymousRequestsAndLegacyCookiesDoNotAuthorizeAndCsrfIsRequired()
    {
        var f = Factory();
        using var client = Client(f);
        client.DefaultRequestHeaders.Add("Cookie", "JapaneseAI.FlashcardProfile=" + Guid.NewGuid());
        foreach (var url in new[]
        {
            "/api/me/writing-practice/progress",
            "/api/flashcards/decks",
            "/api/scripts/hiragana",
            "/api/vocabularies/search?keyword=test"
        }

        )
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/scripts/kana/hiragana")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/kanji-study?level=5&limit=1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/me/writing-practice/attempts", new
        {
            operationId = Guid.NewGuid(),
            script = "kanji",
            symbol = "日",
            mode = "trace",
            durationSeconds = 1,
            strokeAttempts = 1,
            hints = 0
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/register", new
        {
            email = "missing@example.test",
            password = Password,
            displayName = "QA"
        })).StatusCode);
    }

    [AuthDatabaseFact]
    public async Task InvalidExpiredAndReusedConfirmationAreRejected()
    {
        var f = Factory(expireConfirmation: true);
        using var client = Client(f);
        var email = await Register(f, client, false);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, "/api/auth/confirm-email", new
        {
            email,
            token = "invalid"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, "/api/auth/confirm-email", new
        {
            email,
            token = MailToken(f, email, "confirm-email")
        })).StatusCode);
    }

    [AuthDatabaseFact]
    public async Task ExpiredResetIsRejected()
    {
        var f = Factory(expireReset: true);
        using var client = Client(f);
        var email = await Register(f, client);
        await Post(client, "/api/auth/forgot-password", new
        {
            email
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, "/api/auth/reset-password", new
        {
            email,
            token = MailToken(f, email, "reset-password"),
            password = "NewJapanese!2026"
        })).StatusCode);
    }

    [AuthDatabaseFact]
    public async Task DuplicateEmailsResendAndRateLimitsWork()
    {
        var f = Factory();
        using var client = Client(f);
        var email = await Register(f, client, false);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, "/api/auth/register", new
        {
            email,
            password = Password,
            displayName = "Duplicate"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Post(client, "/api/auth/resend-confirmation", new
        {
            email
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Post(client, "/api/auth/forgot-password", new
        {
            email = "unknown@example.test"
        })).StatusCode);
        await Post(client, "/api/auth/forgot-password", new
        {
            email = "unknown@example.test"
        });
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Post(client, "/api/auth/resend-confirmation", new
        {
            email
        })).StatusCode);
    }

    [AuthDatabaseFact]
    public async Task FiveBadPasswordsLockTheAccountAndAdminRoleIsRespected()
    {
        var f = Factory();
        using var client = Client(f);
        var email = await Register(f, client);
        for (var i = 0; i < 5; i++)
            await Post(client, "/api/auth/login", new
            {
                email,
                password = "Incorrect!2026"
            });
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(client, "/api/auth/login", new
        {
            email,
            password = Password
        })).StatusCode);
        using (var scope = f.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await manager.FindByEmailAsync(email))!;
            Assert.True(await manager.IsLockedOutAsync(user));
            await manager.SetLockoutEndDateAsync(user, null);
            await manager.ResetAccessFailedCountAsync(user);
            await manager.AddToRoleAsync(user, "Admin");
        }

        Assert.Equal(HttpStatusCode.OK, (await Post(client, "/api/auth/login", new
        {
            email,
            password = Password
        })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/kanji-reviews?needsReviewOnly=true")).StatusCode);
        var usage = await client.GetAsync("/api/admin/ai-usage");
        Assert.Equal(HttpStatusCode.OK, usage.StatusCode);
        var usageJson = await usage.Content.ReadAsStringAsync();
        Assert.DoesNotContain("ownerId", usageJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ApiKey", usageJson, StringComparison.OrdinalIgnoreCase);
        using var dashboard = JsonDocument.Parse(usageJson);
        Assert.Equal("Asia/Ho_Chi_Minh", dashboard.RootElement.GetProperty("timezone").GetString());
    }

    [AuthDatabaseFact]
    public async Task MailFailurePreservesUnconfirmedAccountForResend()
    {
        var factory = Factory(failMail: true);
        using var client = Client(factory);
        var email = "qa-" + Guid.NewGuid().ToString("N") + "@example.test";
        emails.Add(email);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(client, "/api/auth/register", new
        {
            email,
            password = Password,
            displayName = "QA"
        })).StatusCode);
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var account = await manager.FindByEmailAsync(email);
        Assert.NotNull(account);
        Assert.False(account.EmailConfirmed);
        Assert.Equal(HttpStatusCode.Accepted, (await Post(client, "/api/auth/resend-confirmation", new
        {
            email
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(client, "/api/auth/login", new
        {
            email,
            password = Password
        })).StatusCode);
    }

    [AuthDatabaseFact]
    public async Task WritingEndpointSavesWithAuthenticatedPostAndCsrf()
    {
        var factory = Factory();
        using var client = Client(factory);
        var email = await Register(factory, client);
        Assert.Equal(HttpStatusCode.OK, (await Post(client, "/api/auth/login", new
        {
            email,
            password = Password
        })).StatusCode);
        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        var owner = me.GetProperty("id").GetGuid();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JapaneseAIDbContext>();
        var added = !await db.Kanjis.AnyAsync(x => x.Literal == "書");
        var fixture = new Kanji
        {
            Literal = "書"
        };
        if (added)
        {
            db.Kanjis.Add(fixture);
            await db.SaveChangesAsync();
        }

        try
        {
            var input = new
            {
                operationId = Guid.NewGuid(),
                script = "kanji",
                symbol = "書",
                mode = "trace",
                durationSeconds = 8,
                strokeAttempts = 10,
                hints = 1
            };
            var response = await Post(client, "/api/me/writing-practice/attempts", input);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var saved = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("書", saved.GetProperty("symbol").GetString());
            var retry = await Post(client, "/api/me/writing-practice/attempts", input);
            Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
            Assert.Equal(saved.GetProperty("id").GetGuid(), (await retry.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
            var progress = await client.GetFromJsonAsync<JsonElement>("/api/me/writing-practice/progress?script=kanji");
            Assert.Equal(1, progress.GetProperty("attempts").GetInt32());
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.Set<WritingAttempt>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            await db.Set<StudyActivity>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            await db.Set<LearningSettings>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            if (added)
                await db.Kanjis.Where(x => x.Id == fixture.Id).ExecuteDeleteAsync();
        }
    }

    [AuthDatabaseFact]
    public async Task EightPlainCharactersAreAcceptedButSevenAreRejected()
    {
        var f = Factory();
        using var client = Client(f);
        var email = "eight-" + Guid.NewGuid().ToString("N") + "@example.test";
        emails.Add(email);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, "/api/auth/register", new
        {
            email,
            password = "abcdefg",
            displayName = "Eight fixture"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Post(client, "/api/auth/register", new
        {
            email,
            password = "abcdefgh",
            displayName = "Eight fixture"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(client, "/api/auth/confirm-email", new
        {
            email,
            token = MailToken(f, email, "confirm-email")
        })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(client, "/api/auth/login", new
        {
            email,
            password = "abcdefgh"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(client, "/api/auth/login", new
        {
            email,
            password = "ijklmnop"
        })).StatusCode);
    }

    [AuthDatabaseFact]
    public async Task ConfirmationIsBoundToEmailAndConcurrentClicksAreSafe()
    {
        var f = Factory();
        using var first = Client(f);
        using var second = Client(f);
        var email = await Register(f, first, false);
        var token = MailToken(f, email, "confirm-email");
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(first, "/api/auth/confirm-email", new
        {
            email = "other-" + email,
            token
        })).StatusCode);
        var results = await Task.WhenAll(Post(first, "/api/auth/confirm-email", new
        {
            email,
            token
        }), Post(second, "/api/auth/confirm-email", new
        {
            email,
            token
        }));
        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(first, "/api/auth/confirm-email", new
        {
            email,
            token = "tampered"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.GetAsync("/api/admin/ai-usage")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(first, "/api/auth/login", new
        {
            email,
            password = Password
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await first.GetAsync("/api/admin/ai-usage")).StatusCode);
    }

    public async Task DisposeAsync()
    {
        foreach (var factory in factories)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<JapaneseAIDbContext>();
            var owners = await db.Users.Where(x => emails.Contains(x.Email!)).Select(x => x.Id).ToListAsync();
            var cards = scope.ServiceProvider.GetRequiredService<JapaneseAIDbContext>();
            await cards.FlashcardDecks.Where(x => owners.Contains(x.OwnerId)).ExecuteDeleteAsync();
            await db.Users.Where(x => owners.Contains(x.Id)).ExecuteDeleteAsync();
            await factory.DisposeAsync();
            if (Directory.Exists(factory.Outbox))
                Directory.Delete(factory.Outbox, true);
        }
    }
}
