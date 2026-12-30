using JapaneseAI.BLL.Interfaces;
using System.Net;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace JapaneseAI.Api.Auth;
public sealed class AuthEmailSender(IConfiguration configuration, IWebHostEnvironment environment) : IAccountEmailSender
{
    public async Task SendAsync(
        string email,
        string subject,
        string route,
        string encodedToken,
        CancellationToken token,
        string language = "vi")
    {
        var rootUrl = configuration["Auth:FrontendUrl"] ?? throw new InvalidOperationException("Configure Auth:FrontendUrl.");
        if (!Uri.TryCreate(rootUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new InvalidOperationException("Invalid frontend URL.");
        var link = rootUrl.TrimEnd('/') + "/" + route + "?email=" + Uri.EscapeDataString(email) + "&token=" + Uri.EscapeDataString(encodedToken);
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(configuration["Mail:FromName"] ?? "OhlaJapa", configuration["Mail:FromAddress"] ?? "noreply@ohlajapa.example"));
        message.To.Add(MailboxAddress.Parse(email));
        var imagePath = Path.Combine(environment.ContentRootPath, "Auth", "Assets", "study-neko.png");
        var hasImage = File.Exists(imagePath);
        var hours = route == "reset-password" ? 1 : Math.Clamp(configuration.GetValue<double>("Auth:ConfirmationLifetimeHours", 24), 1, 168);
        var content = AuthEmailTemplate.Build(route, link, language, hours, hasImage);
        message.Subject = content.Subject;
        var body = new BodyBuilder
        {
            TextBody = content.Text,
            HtmlBody = content.Html
        };
        if (hasImage)
        {
            var image = body.LinkedResources.Add(imagePath);
            image.ContentId = "ohlajapa-neko";
            image.ContentDisposition = new ContentDisposition(ContentDisposition.Inline);
        }

        message.Body = body.ToMessageBody();
        if (configuration["Mail:Mode"] == "Local")
        {
            if (!environment.IsDevelopment())
                throw new InvalidOperationException("Local mail is Development only.");
            var root = Path.GetFullPath(configuration["Mail:PickupDirectory"] ?? "../data/auth-mail", environment.ContentRootPath);
            Directory.CreateDirectory(root);
            await message.WriteToAsync(Path.Combine(root, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.eml"), token);
            return;
        }

        if (configuration["Mail:Mode"] != "Smtp")
            throw new InvalidOperationException("Configure Mail:Mode (Local or Smtp).");
        var security = configuration["Mail:SmtpSecurity"] switch
        {
            "StartTls" => SecureSocketOptions.StartTls,
            "SslOnConnect" => SecureSocketOptions.SslOnConnect,
            _ => throw new InvalidOperationException("SMTP requires TLS.")
        };
        using var client = new SmtpClient();
        await client.ConnectAsync(configuration["Mail:SmtpHost"] ?? throw new InvalidOperationException("Configure SMTP host."), configuration.GetValue("Mail:SmtpPort", 587), security, token);
        if (!string.IsNullOrWhiteSpace(configuration["Mail:SmtpUsername"]))
            await client.AuthenticateAsync(configuration["Mail:SmtpUsername"]!, configuration["Mail:SmtpPassword"] ?? "", token);
        await client.SendAsync(new SmtpSendRequest(message), token);
        await client.DisconnectAsync(true, token);
    }
}
