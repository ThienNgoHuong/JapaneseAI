using System.Net;

namespace JapaneseAI.Api.Auth;
public static class AuthEmailTemplate
{
    public sealed record Content(string Subject, string Html, string Text);
    public static Content Build(string route, string link, string language, double lifetimeHours, bool hasImage)
    {
        var en = language == "en";
        var reset = route == "reset-password";
        var title = reset ? (en ? "Reset your password" : "Đặt lại mật khẩu") : (en ? "Welcome to OhlaJapa" : "Chào mừng đến OhlaJapa");
        var intro = reset ? (en ? "A fresh start for your learning journey. Use the button below to choose a new password." : "Tiếp tục hành trình học của bạn. Nhấn nút bên dưới để đặt mật khẩu mới.") : (en ? "OhlaNeko is ready to learn with you. Confirm your email to start your Japanese learning journey." : "OhlaNeko đã sẵn sàng học cùng bạn. Xác nhận email để bắt đầu hành trình tiếng Nhật nhé!");
        var action = reset ? (en ? "Reset password" : "Đặt lại mật khẩu") : (en ? "Activate my account" : "Kích hoạt tài khoản");
        var duration = lifetimeHours.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        var expires = en ? $"This link expires in {duration} hours." : $"Link có hiệu lực trong {duration} giờ.";
        var ignore = en ? "If you did not request this email, you can safely ignore it. Never share this link." : "Nếu bạn không yêu cầu thao tác này, hãy bỏ qua email. Đừng chia sẻ đường dẫn này với người khác.";
        var fallback = en ? "Button not working? Copy this link into your browser:" : "Nếu nút không hoạt động, sao chép đường dẫn này vào trình duyệt:";
        var motto = en ? "Small steps, daily progress." : "Một bước nhỏ, mỗi ngày tiến bộ.";
        var safe = WebUtility.HtmlEncode(link);
        var image = hasImage ? "<img src=\"cid:ohlajapa-neko\" alt=\"OhlaNeko\" width=\"144\" height=\"108\" style=\"display:block;margin:0 auto 20px;border:0\" />" : "";
        var html = $$"""
<!doctype html><html lang="{{(en ? "en" : "vi")}}"><head><meta name="viewport" content="width=device-width,initial-scale=1"><meta charset="utf-8"></head>
<body style="margin:0;padding:0;background:#f7f4ed;color:#273d47;font-family:Arial,'Yu Gothic',sans-serif">
<div style="display:none;max-height:0;overflow:hidden">{{WebUtility.HtmlEncode(intro)}}</div>
<table role="presentation" width="100%" cellspacing="0" cellpadding="0"><tr><td align="center" style="padding:32px 12px">
<table role="presentation" width="600" cellspacing="0" cellpadding="0" style="width:100%;max-width:600px;background:#fffdf8;border:1px solid #ded8cb;border-radius:20px">
<tr><td align="center" style="padding:28px 24px 16px;font-size:23px;font-weight:bold;color:#9f4038">あ · OhlaJapa</td></tr>
<tr><td align="center" style="padding:16px 28px 32px">{{image}}<p style="font-size:12px;letter-spacing:2px;color:#657b68">一歩ずつ · OHLA NEKO</p>
<h1 style="font-size:27px;line-height:1.3;margin:16px 0">{{title}}</h1><p style="font-size:16px;line-height:1.8;margin:0 0 24px">{{intro}}</p>
<table role="presentation" cellspacing="0" cellpadding="0"><tr><td bgcolor="#9f4038" style="border-radius:10px"><a href="{{safe}}" style="display:inline-block;padding:16px 24px;color:#ffffff;text-decoration:none;font-weight:bold;font-size:16px">{{action}} →</a></td></tr></table>
<p style="color:#58665f;font-size:13px;line-height:1.7;margin:20px 0 0">{{expires}}</p></td></tr>
<tr><td style="padding:24px 28px;border-top:1px solid #ded8cb;font-size:13px;line-height:1.8"><p style="margin:0 0 8px">{{fallback}}</p><a href="{{safe}}" style="color:#9f4038;word-break:break-all;overflow-wrap:anywhere">{{safe}}</a><p style="color:#58665f;margin:20px 0 0">{{ignore}}</p></td></tr>
</table><p style="color:#657b68;font-size:13px;line-height:1.7">OhlaJapa · {{motto}}</p></td></tr></table></body></html>
""";
        return new(title + " · OhlaJapa", html, $"{title}\n\n{intro}\n\n{action}:\n{link}\n\n{expires}\n\n{ignore}\n\nOhlaJapa · {motto}");
    }
}
