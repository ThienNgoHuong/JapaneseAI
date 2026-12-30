using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JapaneseAI.BLL.DTOs.Accounts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace JapaneseAI.Api.Auth;

public sealed record GoogleOAuthStartResult(string AuthorizationUrl, string ProtectedStateCookie);

public sealed record GoogleOAuthCallbackResult(
    bool Success,
    string? ErrorCode,
    ExternalLoginInput? Identity,
    string? ReturnUrl,
    bool RememberMe);

public interface IGoogleOidcKeysProvider
{
    Task<IEnumerable<SecurityKey>> GetSigningKeysAsync(CancellationToken ct);
}

public sealed class GoogleOidcKeysProvider : IGoogleOidcKeysProvider
{
    private readonly ConfigurationManager<OpenIdConnectConfiguration> _manager = new(
        "https://accounts.google.com/.well-known/openid-configuration",
        new OpenIdConnectConfigurationRetriever(),
        new HttpDocumentRetriever { RequireHttps = true });

    public async Task<IEnumerable<SecurityKey>> GetSigningKeysAsync(CancellationToken ct)
    {
        var config = await _manager.GetConfigurationAsync(ct);
        return config.SigningKeys;
    }
}

public interface IGoogleOAuthService
{
    bool IsConfigured { get; }
    string? SanitizeReturnUrl(string? value);
    GoogleOAuthStartResult Start(string? returnUrl, bool rememberMe);
    Task<GoogleOAuthCallbackResult> CompleteCallbackAsync(string? code, string? state, string? error, string? protectedCookie, CancellationToken ct);
}

public sealed class GoogleOAuthService : IGoogleOAuthService
{
    public const string StateCookieName = "JapaneseAI.GoogleOAuth";
    private const string AuthorizeEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    private static readonly string[] ValidIssuers = ["https://accounts.google.com", "accounts.google.com"];
    private static readonly JsonWebTokenHandler JwtHandler = new() { MapInboundClaims = false };

    private sealed record OAuthStatePayload(
        string State,
        string Nonce,
        string CodeVerifier,
        string? ReturnUrl,
        bool RememberMe,
        DateTimeOffset ExpiresAt);

    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClients;
    private readonly IDataProtector _protector;
    private readonly IGoogleOidcKeysProvider _keys;
    private readonly TimeProvider _clock;
    private readonly ILogger<GoogleOAuthService> _logger;

    public GoogleOAuthService(
        IConfiguration configuration,
        IHttpClientFactory httpClients,
        IDataProtectionProvider dataProtection,
        IGoogleOidcKeysProvider keys,
        TimeProvider clock,
        ILogger<GoogleOAuthService> logger)
    {
        _configuration = configuration;
        _httpClients = httpClients;
        _protector = dataProtection.CreateProtector("JapaneseAI.GoogleOAuth.v1");
        _keys = keys;
        _clock = clock;
        _logger = logger;
    }

    private string ClientId => _configuration["Auth:Google:ClientId"]?.Trim() ?? "";
    private string ClientSecret => _configuration["Auth:Google:ClientSecret"]?.Trim() ?? "";
    private string FrontendOrigin => (_configuration["Auth:FrontendUrl"]?.Trim() ?? "http://localhost:5173").TrimEnd('/');
    private string RedirectUri => FrontendOrigin + "/api/auth/google/callback";

    public bool IsConfigured => ClientId.Length > 0 && ClientSecret.Length > 0;

    public string? SanitizeReturnUrl(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 500)
            return null;
        if (!value.StartsWith('/') || value.StartsWith("//", StringComparison.Ordinal) || value.Contains('\\'))
            return null;
        foreach (var ch in value)
        {
            if (ch < 32)
                return null;
        }

        return value;
    }

    public GoogleOAuthStartResult Start(string? returnUrl, bool rememberMe)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Google OAuth is not configured.");

        var state = RandomBase64Url(32);
        var nonce = RandomBase64Url(32);
        var codeVerifier = RandomBase64Url(32);
        var codeChallenge = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier)));
        var safeReturn = SanitizeReturnUrl(returnUrl);

        var payload = new OAuthStatePayload(state, nonce, codeVerifier, safeReturn, rememberMe, _clock.GetUtcNow().AddMinutes(10));
        var protectedCookie = _protector.Protect(JsonSerializer.Serialize(payload));

        var authUrl = QueryHelpers.AddQueryString(AuthorizeEndpoint, new Dictionary<string, string?>
        {
            ["client_id"] = ClientId,
            ["redirect_uri"] = RedirectUri,
            ["response_type"] = "code",
            ["scope"] = "openid email profile",
            ["state"] = state,
            ["nonce"] = nonce,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
            ["prompt"] = "select_account"
        });

        return new GoogleOAuthStartResult(authUrl, protectedCookie);
    }

    public async Task<GoogleOAuthCallbackResult> CompleteCallbackAsync(
        string? code,
        string? state,
        string? error,
        string? protectedCookie,
        CancellationToken ct)
    {
        if (!IsConfigured)
            return new(false, "google_unavailable", null, null, false);

        var saved = UnprotectState(protectedCookie);
        var returnUrl = SanitizeReturnUrl(saved?.ReturnUrl);

        if (!string.IsNullOrWhiteSpace(error))
            return new(false, error == "access_denied" ? "google_cancelled" : "google_failed", null, returnUrl, false);

        if (saved is null || saved.ExpiresAt <= _clock.GetUtcNow() || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state) || !FixedEquals(saved.State, state))
            return new(false, "google_failed", null, returnUrl, false);

        string? idToken;
        try
        {
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["code"] = code,
                ["client_id"] = ClientId,
                ["client_secret"] = ClientSecret,
                ["redirect_uri"] = RedirectUri,
                ["grant_type"] = "authorization_code",
                ["code_verifier"] = saved.CodeVerifier
            });
            using var response = await _httpClients.CreateClient("GoogleOAuth").PostAsync(TokenEndpoint, form, ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Google OAuth token exchange returned HTTP {StatusCode}.", (int)response.StatusCode);
                return new(false, "google_failed", null, returnUrl, false);
            }

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            idToken = json.RootElement.TryGetProperty("id_token", out var tokenProp) && tokenProp.ValueKind == JsonValueKind.String
                ? tokenProp.GetString()
                : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning("Google OAuth token exchange failed ({Type}).", ex.GetType().Name);
            return new(false, "google_failed", null, returnUrl, false);
        }

        if (string.IsNullOrWhiteSpace(idToken))
            return new(false, "google_failed", null, returnUrl, false);

        try
        {
            var keys = await _keys.GetSigningKeysAsync(ct);
            var validation = await JwtHandler.ValidateTokenAsync(idToken, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuers = ValidIssuers,
                ValidateAudience = true,
                ValidAudience = ClientId,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKeys = keys,
                ClockSkew = TimeSpan.FromMinutes(2)
            });

            if (!validation.IsValid || validation.Claims is null)
                return new(false, "google_failed", null, returnUrl, false);

            string Claim(string name) => validation.Claims.TryGetValue(name, out var v) ? Convert.ToString(v) ?? "" : "";
            var tokenNonce = Claim("nonce");
            if (!FixedEquals(saved.Nonce, tokenNonce))
                return new(false, "google_failed", null, returnUrl, false);

            var sub = Claim("sub").Trim();
            var email = Claim("email").Trim();
            var verifiedRaw = Claim("email_verified");
            var emailVerified = string.Equals(verifiedRaw, "true", StringComparison.OrdinalIgnoreCase);
            var displayName = Claim("name").Trim();
            if (displayName.Length == 0)
                displayName = Claim("given_name").Trim();

            if (sub.Length == 0 || email.Length == 0 || !emailVerified)
                return new(false, "google_failed", null, returnUrl, false);

            return new(true, null, new ExternalLoginInput("Google", sub, email, emailVerified, displayName), returnUrl, saved.RememberMe);
        }
        catch (Exception ex) when (ex is SecurityTokenException or InvalidOperationException or HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning("Google ID token validation failed ({Type}).", ex.GetType().Name);
            return new(false, "google_failed", null, returnUrl, false);
        }
    }

    private OAuthStatePayload? UnprotectState(string? protectedCookie)
    {
        if (string.IsNullOrWhiteSpace(protectedCookie))
            return null;
        try
        {
            return JsonSerializer.Deserialize<OAuthStatePayload>(_protector.Unprotect(protectedCookie));
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            return null;
        }
    }

    private static string RandomBase64Url(int byteCount) => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(byteCount));

    private static bool FixedEquals(string a, string b)
    {
        var aBytes = Encoding.UTF8.GetBytes(a);
        var bBytes = Encoding.UTF8.GetBytes(b);
        return aBytes.Length == bBytes.Length && CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }
}
