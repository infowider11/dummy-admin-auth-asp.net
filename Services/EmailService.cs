using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace AdminAuthAsp.Services;

public class EmailService
{
    private readonly IConfiguration _config;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration config, ILogger<EmailService> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task SendPasswordResetEmailAsync(string toEmail, string resetLink)
    {
        var host = _config["EmailSettings:Host"];
        var fromEmail = _config["EmailSettings:FromEmail"] ?? "noreply@adminauthasp.local";

        if (string.IsNullOrWhiteSpace(host))
        {
            _logger.LogWarning("SMTP Host is not configured in appsettings.json. Password reset link for {Email}: {ResetLink}", toEmail, resetLink);
            return;
        }

        var port = int.TryParse(_config["EmailSettings:Port"], out var p) ? p : 587;
        var username = _config["EmailSettings:Username"];
        var password = _config["EmailSettings:Password"];
        var enableSsl = !bool.TryParse(_config["EmailSettings:EnableSsl"], out var ssl) || ssl;

        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(fromEmail));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = "Reset Your Password";
        message.Body = new TextPart("plain")
        {
            Text = $"Click the link below to reset your password (valid for 1 hour):\n\n{resetLink}"
        };

        var socketOption = port == 465
            ? SecureSocketOptions.SslOnConnect
            : (enableSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None);

        using var client = new SmtpClient();
        await client.ConnectAsync(host, port, socketOption);

        if (!string.IsNullOrWhiteSpace(username))
        {
            await client.AuthenticateAsync(username, password);
        }

        await client.SendAsync(message);
        await client.DisconnectAsync(true);
    }
}
