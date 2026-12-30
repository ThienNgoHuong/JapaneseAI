using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using JapaneseAI.Api.Auth;
using JapaneseAI.BLL.DTOs.Accounts;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace JapaneseAI.Tests.Unit.Auth;

[Trait("Category", "Unit")]
public sealed class GoogleAuthTests
{
    private sealed class FakeAccountRepository : IAccountRepository
    {
        public List<ApplicationUser> Users { get; } = [];
        public Dictionary<(string Provider, string Key), Guid> Logins { get; } = [];
        public Dictionary<Guid, List<string>> Roles { get; } = [];
        public HashSet<Guid> LockedOut { get; } = [];
        public int ClaimUnconfirmedCalls { get; private set; }

        public Task<ApplicationUser?> ByEmailAsync(string email) =>
            Task.FromResult(Users.SingleOrDefault(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)));
        public Task<ApplicationUser?> ByIdAsync(Guid id) => Task.FromResult(Users.SingleOrDefault(u => u.Id == id));
        public Task<ApplicationUser?> ByExternalLoginAsync(string provider, string providerKey) =>
            Task.FromResult(Logins.TryGetValue((provider, providerKey), out var id) ? Users.SingleOrDefault(u => u.Id == id) : null);
        public Task<bool> IsLockedOutAsync(ApplicationUser user) => Task.FromResult(LockedOut.Contains(user.Id));
        public Task<bool> CreateAsync(ApplicationUser user, string password) => throw new NotSupportedException();
        public Task<bool> CreateExternalAsync(ApplicationUser user, string provider, string providerKey, string providerDisplayName)
        {
            Users.Add(user);
            Roles[user.Id] = ["User"];
            Logins[(provider, providerKey)] = user.Id;
            return Task.FromResult(true);
        }

        public Task<bool> AddExternalLoginAsync(ApplicationUser user, string provider, string providerKey, string providerDisplayName)
        {
            Logins[(provider, providerKey)] = user.Id;
            return Task.FromResult(true);
        }

        public Task<bool> ClaimUnconfirmedForExternalAsync(ApplicationUser user)
        {
            ClaimUnconfirmedCalls++;
            user.EmailConfirmed = true;
            return Task.FromResult(true);
        }

        public Task<bool> CheckPasswordAsync(ApplicationUser user, string password) => throw new NotSupportedException();
        public Task<IList<string>> RolesAsync(ApplicationUser user) => Task.FromResult<IList<string>>(Roles.GetValueOrDefault(user.Id) ?? ["User"]);
        public Task<string> ConfirmationTokenAsync(ApplicationUser user) => throw new NotSupportedException();
        public Task<bool> ConfirmAsync(ApplicationUser user, string token) => throw new NotSupportedException();
        public Task<string> ResetTokenAsync(ApplicationUser user) => throw new NotSupportedException();
        public Task<bool> ResetPasswordAsync(ApplicationUser user, string token, string password) => throw new NotSupportedException();
    }

    private sealed class NoopEmailSender : IAccountEmailSender
    {
        public Task SendAsync(string email, string subject, string route, string encodedToken, CancellationToken token, string language = "vi") => Task.CompletedTask;
    }

    [Fact]
    public async Task ExternalLoginCreatesConfirmedUserClampsNameAndLinksExistingAccountsSafely()
    {
        var repo = new FakeAccountRepository();
        var service = new AccountService(repo, new NoopEmailSender(), NullLogger<AccountService>.Instance);

        // Unverified email is rejected
        var unverified = await service.ExternalLoginAsync(new("Google", "sub-0", "bad@example.test", false, "Bad"));
        Assert.Equal(AuthOutcome.Unauthorized, unverified.Outcome);

        // New user creation clamps DisplayName to 80 chars and sets EmailConfirmed = true
        var longName = new string('あ', 95);
        var created = await service.ExternalLoginAsync(new("Google", "sub-1", "learner@example.test", true, longName));
        Assert.Equal(AuthOutcome.Ok, created.Outcome);
        Assert.NotNull(created.Account);
        Assert.Equal(80, created.Account!.DisplayName.Length);
        Assert.True(repo.Users.Single().EmailConfirmed);

        // Repeat login resolves via (Google, sub-1)
        var repeat = await service.ExternalLoginAsync(new("Google", "sub-1", "learner@example.test", true, "Other"));
        Assert.Equal(AuthOutcome.Ok, repeat.Outcome);
        Assert.Equal(created.Account.Id, repeat.Account!.Id);

        // Pre-hijack defense: unconfirmed existing account wipes password & confirms before linking
        var unconfirmed = new ApplicationUser { Id = Guid.NewGuid(), Email = "victim@example.test", UserName = "victim@example.test", DisplayName = "Victim", EmailConfirmed = false };
        repo.Users.Add(unconfirmed);
        var claimed = await service.ExternalLoginAsync(new("Google", "sub-2", "victim@example.test", true, "Victim Real"));
        Assert.Equal(AuthOutcome.Ok, claimed.Outcome);
        Assert.Equal(1, repo.ClaimUnconfirmedCalls);
        Assert.True(unconfirmed.EmailConfirmed);

        // Disabled account cannot bypass via Google
        unconfirmed.IsDisabled = true;
        var disabled = await service.ExternalLoginAsync(new("Google", "sub-2", "victim@example.test", true, "Victim Real"));
        Assert.Equal(AuthOutcome.Unauthorized, disabled.Outcome);

        // Locked-out account cannot bypass via Google
        unconfirmed.IsDisabled = false;
        repo.LockedOut.Add(unconfirmed.Id);
        var locked = await service.ExternalLoginAsync(new("Google", "sub-2", "victim@example.test", true, "Victim Real"));
        Assert.Equal(AuthOutcome.Unauthorized, locked.Outcome);
    }

    private sealed class StubKeys(SecurityKey key) : IGoogleOidcKeysProvider
    {
        public Task<IEnumerable<SecurityKey>> GetSigningKeysAsync(CancellationToken ct) => Task.FromResult<IEnumerable<SecurityKey>>([key]);
    }

    private sealed class TokenHttpHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => responder(request);
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }

    [Fact]
    public async Task GoogleOAuthServiceValidatesPkceStateNonceAndSignedIdToken()
    {
        using var rsa = RSA.Create(2048);
        var rsaKey = new RsaSecurityKey(rsa) { KeyId = "test-kid" };
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:FrontendUrl"] = "https://ohlajapa.vercel.app/",
            ["Auth:Google:ClientId"] = "test-client-id.apps.googleusercontent.com",
            ["Auth:Google:ClientSecret"] = "test-client-secret"
        }).Build();

        string? issuedNonce = null;
        string? exchangedRedirectUri = null;
        string? exchangedVerifier = null;
        var tokenHandler = new JsonWebTokenHandler();

        using var http = new TokenHttpHandler(async req =>
        {
            var body = await req.Content!.ReadAsStringAsync();
            var form = QueryHelpers.ParseQuery(body);
            exchangedRedirectUri = form["redirect_uri"];
            exchangedVerifier = form["code_verifier"];
            var jwt = tokenHandler.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = "https://accounts.google.com",
                Audience = "test-client-id.apps.googleusercontent.com",
                Expires = DateTime.UtcNow.AddMinutes(5),
                SigningCredentials = new SigningCredentials(rsaKey, SecurityAlgorithms.RsaSha256),
                Claims = new Dictionary<string, object>
                {
                    ["sub"] = "google-sub-123",
                    ["email"] = "google-user@example.test",
                    ["email_verified"] = true,
                    ["name"] = "Google Learner",
                    ["nonce"] = issuedNonce!
                }
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { id_token = jwt }))
            };
        });

        var dp = DataProtectionProvider.Create("GoogleAuthTests");
        var oauth = new GoogleOAuthService(cfg, new StubHttpClientFactory(http), dp, new StubKeys(rsaKey), TimeProvider.System, NullLogger<GoogleOAuthService>.Instance);

        Assert.True(oauth.IsConfigured);
        Assert.Null(oauth.SanitizeReturnUrl("https://evil.example"));
        Assert.Equal("/readings/42", oauth.SanitizeReturnUrl("/readings/42"));

        var start = oauth.Start("/readings/42", rememberMe: true);
        var authQuery = QueryHelpers.ParseQuery(new Uri(start.AuthorizationUrl).Query);
        Assert.Equal("https://ohlajapa.vercel.app/api/auth/google/callback", authQuery["redirect_uri"].ToString());
        Assert.Equal("S256", authQuery["code_challenge_method"].ToString());
        Assert.False(string.IsNullOrWhiteSpace(authQuery["code_challenge"].ToString()));
        var state = authQuery["state"].ToString();
        issuedNonce = authQuery["nonce"].ToString();

        // User cancel maps to google_cancelled preserving returnUrl
        var cancelled = await oauth.CompleteCallbackAsync(null, state, "access_denied", start.ProtectedStateCookie, default);
        Assert.False(cancelled.Success);
        Assert.Equal("google_cancelled", cancelled.ErrorCode);
        Assert.Equal("/readings/42", cancelled.ReturnUrl);

        // Tampered state is rejected
        var badState = await oauth.CompleteCallbackAsync("auth-code", "wrong-state", null, start.ProtectedStateCookie, default);
        Assert.False(badState.Success);
        Assert.Equal("google_failed", badState.ErrorCode);

        // Valid callback succeeds and returns verified Google identity
        var ok = await oauth.CompleteCallbackAsync("auth-code", state, null, start.ProtectedStateCookie, default);
        Assert.True(ok.Success);
        Assert.Equal("https://ohlajapa.vercel.app/api/auth/google/callback", exchangedRedirectUri);
        Assert.False(string.IsNullOrWhiteSpace(exchangedVerifier));
        Assert.Equal("google-sub-123", ok.Identity!.ProviderKey);
        Assert.Equal("google-user@example.test", ok.Identity.Email);
        Assert.Equal("Google Learner", ok.Identity.DisplayName);
        Assert.Equal("/readings/42", ok.ReturnUrl);
        Assert.True(ok.RememberMe);
    }
}
