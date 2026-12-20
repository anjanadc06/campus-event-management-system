using System.Net;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;

namespace CampusEvents.Services;

/// <summary>
/// One place to notify a user. Every notification is:
///   1. stored as an in-app notification (bell icon in the navbar),
///   2. e-mailed through GMAIL (with an "Add to Google Calendar" button) if switched on,
///   3. sent by SMS if the user has SMS switched on and a phone number.
/// Each channel's delivery result is saved in the Notifications table.
/// </summary>
public class NotificationService
{
    private readonly AppDbContext _db;
    private readonly EmailService _email;
    private readonly SmsService _sms;
    private readonly IConfiguration _config;

    public NotificationService(AppDbContext db, EmailService email, SmsService sms, IConfiguration config)
    {
        _db = db; _email = email; _sms = sms; _config = config;
    }

    public async Task NotifyAsync(User user, string title, string message, int? eventId = null,
                                  string? icsFileName = null, string? icsContent = null)
    {
        // 1. In-app
        _db.Notifications.Add(new Notification
        {
            UserId = user.Id, EventId = eventId, Channel = NotificationChannel.InApp,
            Title = title, Message = message, DeliveryStatus = "Delivered"
        });

        // 2. E-mail
        if (user.EmailNotifications)
        {
            var html = "<p>" + WebUtility.HtmlEncode(message).Replace("\n", "<br/>") + "</p>";
            var baseUrl = _config["App:BaseUrl"];
            var buttons = new List<string>();
            if (!string.IsNullOrWhiteSpace(baseUrl) && eventId != null)
                buttons.Add($@"<a href=""{baseUrl.TrimEnd('/')}/Events/Details/{eventId}""
                    style=""background:#1e3a8a;color:#fff;padding:10px 18px;border-radius:6px;text-decoration:none;display:inline-block;margin:4px 6px 4px 0"">View event</a>");

            // Google Calendar integration: confirmation-type messages carry an "Add to Google Calendar" button
            if (icsContent != null && eventId != null)
            {
                var ev = await _db.Events.FindAsync(eventId.Value);
                if (ev != null && ev.Status == EventStatus.Scheduled)
                    buttons.Add($@"<a href=""{WebUtility.HtmlEncode(GoogleCalendar.Link(ev, baseUrl))}""
                        style=""background:#16a34a;color:#fff;padding:10px 18px;border-radius:6px;text-decoration:none;display:inline-block;margin:4px 6px 4px 0"">&#128197; Add to Google Calendar</a>");
            }
            if (buttons.Any()) html += "<p>" + string.Join("", buttons) + "</p>";

            var status = await _email.SendAsync(user.Email, user.FullName, title, html, icsFileName, icsContent);
            _db.Notifications.Add(new Notification
            {
                UserId = user.Id, EventId = eventId, Channel = NotificationChannel.Email,
                Title = title, Message = $"E-mail to {user.Email}", DeliveryStatus = status, IsRead = true
            });
        }

        // 3. SMS
        if (user.SmsNotifications && !string.IsNullOrWhiteSpace(user.ContactNumber))
        {
            var text = $"[CampusEvents] {title}: {message}";
            if (text.Length > 160) text = text[..157] + "...";
            var status = await _sms.SendAsync(user.ContactNumber, text);
            _db.Notifications.Add(new Notification
            {
                UserId = user.Id, EventId = eventId, Channel = NotificationChannel.Sms,
                Title = title, Message = text, DeliveryStatus = status, IsRead = true
            });
        }

        await _db.SaveChangesAsync();
    }
}
