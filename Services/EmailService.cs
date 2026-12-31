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
        await SendEmailAsync(
            toEmail,
            "Reset Your Password",
            $"Click the link below to reset your password (valid for 30 minutes):\n\n{resetLink}");
    }

    public async Task SendEmailVerificationAsync(string toEmail, string verificationLink)
    {
        await SendEmailAsync(
            toEmail,
            "Verify Your Email Address",
            $"Welcome! Click the link below to verify your email address (valid for 24 hours):\n\n{verificationLink}");
    }

    public async Task SendAdminQuotationNotificationAsync(string adminEmail, string quotationCode, string userName, int itemCount)
    {
        await SendEmailAsync(
            adminEmail,
            $"New Quotation Request: {quotationCode}",
            $"A new quotation ({quotationCode}) has been submitted by {userName} with {itemCount} item(s). Please review it in the Admin panel.");
    }

    private async Task SendEmailAsync(string toEmail, string subject, string body)
    {
        var host = _config["EmailSettings:Host"];
        var fromEmail = _config["EmailSettings:FromEmail"] ?? "noreply@adminauthasp.local";

        if (string.IsNullOrWhiteSpace(host))
        {
            _logger.LogWarning("SMTP Host is not configured in appsettings.json. Email ({Subject}) for {Email}: {Body}", subject, toEmail, body);
            return;
        }

        var port = int.TryParse(_config["EmailSettings:Port"], out var p) ? p : 587;
        var username = _config["EmailSettings:Username"];
        var password = _config["EmailSettings:Password"];
        var enableSsl = !bool.TryParse(_config["EmailSettings:EnableSsl"], out var ssl) || ssl;

        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(fromEmail));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = body };

        var socketOption = port == 465
            ? SecureSocketOptions.SslOnConnect
            : (enableSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None);

        using var client = new SmtpClient();
        await client.ConnectAsync(host, port, socketOption);

        if (!string.IsNullOrWhiteSpace(username))
        {
            await client.AuthenticateAsync(username, password ?? string.Empty);
        }

        await client.SendAsync(message);
        await client.DisconnectAsync(true);
    }
}
