using JapaneseAI.BLL.Interfaces;
using System.Net;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
namespace JapaneseAI.Api.Auth;

public sealed class AuthEmailSender(IConfiguration configuration,IWebHostEnvironment environment):IAccountEmailSender
{
    public async Task SendAsync(string email,string subject,string route,string encodedToken,CancellationToken token)
    {
        var rootUrl=configuration["Auth:FrontendUrl"]??throw new InvalidOperationException("Configure Auth:FrontendUrl.");
        if(!Uri.TryCreate(rootUrl,UriKind.Absolute,out var uri)||uri.Scheme is not ("http" or "https"))throw new InvalidOperationException("Invalid frontend URL.");
        var link=rootUrl.TrimEnd('/')+"/"+route+"?email="+Uri.EscapeDataString(email)+"&token="+Uri.EscapeDataString(encodedToken);
        var message=new MimeMessage();
        message.From.Add(new MailboxAddress(configuration["Mail:FromName"]??"OhlaJapa",configuration["Mail:FromAddress"]??"noreply@ohlajapa.example"));
        message.To.Add(MailboxAddress.Parse(email));message.Subject=subject;
        message.Body=new BodyBuilder{TextBody=$"{subject}\n\n{link}\n\nNếu bạn không yêu cầu thao tác này, hãy bỏ qua email.",HtmlBody=$"<h2>{WebUtility.HtmlEncode(subject)}</h2><p><a href=\"{WebUtility.HtmlEncode(link)}\">Tiếp tục trên OhlaJapa</a></p><p>Nếu bạn không yêu cầu thao tác này, hãy bỏ qua email.</p>"}.ToMessageBody();
        if(configuration["Mail:Mode"]=="Local")
        {
            if(!environment.IsDevelopment())throw new InvalidOperationException("Local mail is Development only.");
            var root=Path.GetFullPath(configuration["Mail:PickupDirectory"]??"../data/auth-mail",environment.ContentRootPath);
            Directory.CreateDirectory(root);
            await message.WriteToAsync(Path.Combine(root,$"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.eml"),token);
            return;
        }
        if(configuration["Mail:Mode"]!="Smtp")throw new InvalidOperationException("Configure Mail:Mode (Local or Smtp).");
        var security=configuration["Mail:SmtpSecurity"] switch {"StartTls"=>SecureSocketOptions.StartTls,"SslOnConnect"=>SecureSocketOptions.SslOnConnect,_=>throw new InvalidOperationException("SMTP requires TLS.")};
        using var client=new SmtpClient();
        await client.ConnectAsync(configuration["Mail:SmtpHost"]??throw new InvalidOperationException("Configure SMTP host."),configuration.GetValue("Mail:SmtpPort",587),security,token);
        if(!string.IsNullOrWhiteSpace(configuration["Mail:SmtpUsername"]))await client.AuthenticateAsync(configuration["Mail:SmtpUsername"]!,configuration["Mail:SmtpPassword"]??"",token);
        await client.SendAsync(new SmtpSendRequest(message),token);await client.DisconnectAsync(true,token);
    }
}
