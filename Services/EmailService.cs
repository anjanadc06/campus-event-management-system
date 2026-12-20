using System.Net;
using System.Text;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace CampusEvents.Services;

/// <summary>Values read from the "Gmail" section of appsettings.json.</summary>
public class GmailSettings
{
    public bool Enabled { get; set; }
    /// <summary>The Gmail address that sends the notifications, e.g. campusevents.demo@gmail.com</summary>
    public string Address { get; set; } = "";
    /// <summary>16-character Google App Password (NOT your normal Gmail password).</summary>
    public string AppPassword { get; set; } = "";
    public string SenderName { get; set; } = "Campus Event Management System";
}

/// <summary>
/// GMAIL INTEGRATION. Sends HTML e-mails from a Gmail account through Google's
/// mail server (smtp.gmail.com, port 587 STARTTLS or 465 SSL) using a Google App
/// Password. Uses MailKit, the mail library Microsoft recommends over SmtpClient.
/// If Gmail is disabled in appsettings.json the e-mail is skipped, but the app
/// keeps working and the attempt is still recorded in the Notifications table.
/// </summary>
public class EmailService
{
    private readonly GmailSettings _settings;
    private readonly ILogger<EmailService> _logger;
    private const string GmailHost = "smtp.gmail.com";

    // Gmail accepts two ports. 587 (STARTTLS) is tried first; if the network or
    // antivirus closes it, 465 (SSL from the start) is tried automatically.
    private static readonly (int Port, SecureSocketOptions Security)[] GmailPorts =
    {
        (587, SecureSocketOptions.StartTls),
        (465, SecureSocketOptions.SslOnConnect)
    };

    // If Gmail was unreachable, skip it for 2 minutes so pages don't keep waiting for time-outs
    private static DateTime _gmailDownUntilUtc = DateTime.MinValue;

    public EmailService(IOptions<GmailSettings> settings, ILogger<EmailService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public bool IsEnabled => _settings.Enabled;

    /// <returns>A short delivery status, e.g. "Sent via Gmail" or "Failed: ...".</returns>
    public async Task<string> SendAsync(string toEmail, string toName, string subject, string bodyHtml,
                                        string? attachmentName = null, string? attachmentText = null,
                                        bool forceTry = false)
    {
        if (!_settings.Enabled)
        {
            _logger.LogInformation("[GMAIL disabled] To: {To} | Subject: {Subject}", toEmail, subject);
            return "Not sent (Gmail disabled in appsettings.json)";
        }
        if (!forceTry && DateTime.UtcNow < _gmailDownUntilUtc)
            return "Not sent (Gmail unreachable a moment ago - skipped to keep the page fast)";

        // ---- Build the message (MimeKit) ----
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_settings.SenderName, _settings.Address));
        message.To.Add(new MailboxAddress(toName, toEmail));
        message.Subject = subject;
        var body = new BodyBuilder { HtmlBody = WrapInTemplate(subject, toName, bodyHtml) };
        if (attachmentName != null && attachmentText != null)
            body.Attachments.Add(attachmentName, Encoding.UTF8.GetBytes(attachmentText), ContentType.Parse("text/calendar"));
        message.Body = body.ToMessageBody();

        // Google shows App Passwords as "abcd efgh ijkl mnop" - remove the spaces
        var appPassword = _settings.AppPassword.Replace(" ", "");
        var errors = new List<string>();

        // ---- Send through Gmail (MailKit) ----
        foreach (var (port, security) in GmailPorts)
        {
            try
            {
                using var client = new SmtpClient
                {
                    Timeout = 15000,                     // give up after 15 s so a page never freezes
                    CheckCertificateRevocation = false   // some campus/home networks block Microsoft's revocation servers
                };
                await client.ConnectAsync(GmailHost, port, security);
                await client.AuthenticateAsync(_settings.Address, appPassword);
                await client.SendAsync(message);
                await client.DisconnectAsync(true);

                _gmailDownUntilUtc = DateTime.MinValue;
                _logger.LogInformation("[GMAIL] Sent to {To} via port {Port}: {Subject}", toEmail, port, subject);
                return port == 587 ? "Sent via Gmail" : "Sent via Gmail (port 465)";
            }
            catch (MailKit.Security.AuthenticationException ex)
            {
                // Wrong address / app password - trying the other port won't help
                _logger.LogError(ex, "[GMAIL] Login rejected");
                return "Failed: Gmail rejected the login - check \"Address\" and \"AppPassword\" in appsettings.json.";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[GMAIL] Port {Port} failed", port);
                errors.Add($"port {port}: {ex.Message}");
            }
        }

        _gmailDownUntilUtc = DateTime.UtcNow.AddMinutes(2);
        var msg = "Failed: could not reach Gmail (" + string.Join(" | ", errors) + "). " +
                  "Check your antivirus e-mail protection or try another network.";
        return msg.Length > 300 ? msg[..300] : msg;
    }

    private static string WrapInTemplate(string title, string name, string body) => $@"
<div style=""font-family:Segoe UI,Arial,sans-serif;max-width:600px;margin:auto;border:1px solid #e5e7eb;border-radius:10px;overflow:hidden"">
  <div style=""background:#1e3a8a;color:#fff;padding:18px 24px"">
    <h2 style=""margin:0;font-size:20px"">Campus Event Management System</h2>
  </div>
  <div style=""padding:24px;color:#111827;line-height:1.6"">
    <h3 style=""margin-top:0"">{WebUtility.HtmlEncode(title)}</h3>
    <p>Dear {WebUtility.HtmlEncode(name)},</p>
    {body}
    <p style=""margin-top:24px"">Regards,<br/>Campus Events Team</p>
  </div>
  <div style=""background:#f3f4f6;padding:12px 24px;font-size:12px;color:#6b7280"">
    This is an automated message. Please do not reply to this e-mail.
  </div>
</div>";
}
