using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using NotificationService.Models;

namespace NotificationService.Services;

public interface IEmailService
{
    Task SendAsync(EmailMessage message);
}

public class EmailService : IEmailService
{
    private readonly IConfiguration _config;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration config, ILogger<EmailService> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task SendAsync(EmailMessage message)
    {
        var emailSettings = _config.GetSection("EmailSettings");

        var email = new MimeMessage();
        email.From.Add(new MailboxAddress(
            emailSettings["SenderName"] ?? "SmartCart",
            emailSettings["SenderEmail"] ?? "noreply@smartcart.com"));
        email.To.Add(MailboxAddress.Parse(message.To));
        email.Subject = message.Subject;

        // HTML body with plain text fallback
        var builder = new BodyBuilder
        {
            HtmlBody  = message.Body,
            TextBody  = StripHtml(message.Body)
        };
        email.Body = builder.ToMessageBody();

        using var smtp = new SmtpClient();

        try
        {
            await smtp.ConnectAsync(
                emailSettings["SmtpHost"],
                int.Parse(emailSettings["SmtpPort"] ?? "587"),
                SecureSocketOptions.StartTls);

            await smtp.AuthenticateAsync(
                emailSettings["SmtpUser"],
                emailSettings["SmtpPassword"]);

            await smtp.SendAsync(email);
            await smtp.DisconnectAsync(true);

            _logger.LogInformation(
                "Email sent to {To} — Subject: {Subject}", message.To, message.Subject);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to send email to {To} — Subject: {Subject}", message.To, message.Subject);
            throw;
        }
    }

    private static string StripHtml(string html) =>
        System.Text.RegularExpressions.Regex.Replace(html, "<.*?>", string.Empty);
}
