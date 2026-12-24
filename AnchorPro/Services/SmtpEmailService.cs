using AnchorPro.Services.Interfaces;
using MimeKit;
using MailKit.Net.Smtp;
using MailKit.Security;

namespace AnchorPro.Services
{
    public class SmtpEmailService : IEmailService
    {
        private readonly ISettingsService _settings;
        private readonly ILogger<SmtpEmailService> _logger;

        public SmtpEmailService(ISettingsService settings, ILogger<SmtpEmailService> logger)
        {
            _settings = settings;
            _logger = logger;
        }

        public async Task SendEmailAsync(string to, string subject, string body, Dictionary<string, byte[]>? attachments = null)
        {
            try
            {
                // Respect Platform-level global email kill switch if explicitly disabled
                var platformEmailEnabled = await _settings.GetGlobalSettingAsync("Platform.EmailNotifications", "true");
                if (string.Equals(platformEmailEnabled, "false", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogInformation("Platform email delivery is disabled. Skipping email to {To}.", to);
                    return;
                }

                // Resolve tenant-level override first, then platform-level setting (supporting both Smtp_* and Email.Smtp* keys)
                async Task<string> GetConfStr(string primaryKey, string? aliasKey, string def)
                {
                    var val = await _settings.GetSettingAsync(primaryKey);
                    if (!string.IsNullOrWhiteSpace(val)) return val;
                    if (!string.IsNullOrWhiteSpace(aliasKey))
                    {
                        val = await _settings.GetSettingAsync(aliasKey);
                        if (!string.IsNullOrWhiteSpace(val)) return val;
                    }
                    val = await _settings.GetGlobalSettingAsync(primaryKey);
                    if (!string.IsNullOrWhiteSpace(val)) return val;
                    if (!string.IsNullOrWhiteSpace(aliasKey))
                    {
                        val = await _settings.GetGlobalSettingAsync(aliasKey);
                        if (!string.IsNullOrWhiteSpace(val)) return val;
                    }
                    return def;
                }

                var host = await GetConfStr("Smtp_Host", "Email.SmtpHost", "");
                var portStr = await GetConfStr("Smtp_Port", "Email.SmtpPort", "587");
                int port = int.TryParse(portStr, out var parsedPort) && parsedPort > 0 ? parsedPort : 587;
                var user = await GetConfStr("Smtp_User", "Email.SmtpUser", "");
                var passRaw = await GetConfStr("Smtp_Pass", "Email.SmtpPass", "");
                var pass = passRaw.Replace(" ", "").Trim();
                var fromName = await GetConfStr("Email_From_Name", "Email.FromName", "Anchor Pro");
                var fromEmail = await GetConfStr("Email_From_Address", "Email.FromAddress", user);

                if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
                {
                    _logger.LogInformation("SMTP is not configured (missing Host/User/Credentials). Skipping outbound email to {To} (Subject: {Subject}).", to, subject);
                    return;
                }

                // Never log SMTP passwords or credentials
                _logger.LogInformation("Sending email via MailKit. Host: {Host}, Port: {Port}, From: {From}", host, port, fromEmail);

                var message = new MimeMessage();
                message.From.Add(new MailboxAddress(fromName, fromEmail));
                message.To.Add(new MailboxAddress("", to));
                message.Subject = subject;

                var builder = new BodyBuilder { HtmlBody = body };
                if (attachments != null)
                {
                    foreach (var att in attachments)
                    {
                        builder.Attachments.Add(att.Key, att.Value);
                    }
                }
                message.Body = builder.ToMessageBody();

                using var client = new SmtpClient();
                var socketOptions = port switch
                {
                    587 => SecureSocketOptions.StartTls,
                    465 => SecureSocketOptions.SslOnConnect,
                    _ => SecureSocketOptions.Auto
                };

                await client.ConnectAsync(host, port, socketOptions);
                await client.AuthenticateAsync(user, pass);
                await client.SendAsync(message);
                await client.DisconnectAsync(true);

                _logger.LogInformation("Email sent successfully to {To}", to);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {To}. Error: {Message}", to, ex.Message);
            }
        }
    }
}
