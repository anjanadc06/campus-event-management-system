using System.Security.Claims;
using System.Text;
using CampusEvents.Models;

namespace CampusEvents.Helpers;

/// <summary>Shortcuts for reading the logged-in user's details from the auth cookie.</summary>
public static class UserExtensions
{
    public static int GetUserId(this ClaimsPrincipal user)
        => int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(nameof(UserRole.Admin));

    /// <summary>Staff (lecturers/organizers) and Admins can create and manage events.</summary>
    public static bool IsOrganizer(this ClaimsPrincipal user)
        => user.IsInRole(nameof(UserRole.Staff)) || user.IsInRole(nameof(UserRole.Admin));
}

/// <summary>Keys used for values stored in the server-side Session.</summary>
public static class SessionKeys
{
    public const string LoginTime = "LoginTime";
    public const string UserRole = "UserRole";
    public const string RecentEvents = "RecentEvents";       // comma-separated event ids
    public const string CheckoutInvoice = "CheckoutInvoice"; // invoice being paid on the gateway page
}

/// <summary>Bootstrap colour classes for status badges.</summary>
public static class Ui
{
    public static string Badge(RegistrationStatus s) => s switch
    {
        RegistrationStatus.Registered => "bg-primary",
        RegistrationStatus.Waitlisted => "bg-warning text-dark",
        RegistrationStatus.Cancelled => "bg-secondary",
        RegistrationStatus.Attended => "bg-success",
        RegistrationStatus.PendingPayment => "bg-danger",
        _ => "bg-light text-dark"
    };

    public static string Badge(InvoiceStatus s) => s switch
    {
        InvoiceStatus.Paid => "bg-success",
        InvoiceStatus.Unpaid => "bg-danger",
        InvoiceStatus.Refunded => "bg-info text-dark",
        _ => "bg-secondary"
    };

    public static string Label(RegistrationStatus s) => s == RegistrationStatus.PendingPayment ? "Pending Payment" : s.ToString();

    public static string Badge(UserRole r) => r switch
    {
        UserRole.Admin => "bg-danger",
        UserRole.Staff => "bg-info text-dark",
        _ => "bg-secondary"
    };

    public static string FileIcon(string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".pdf" => "bi-file-earmark-pdf text-danger",
            ".doc" or ".docx" => "bi-file-earmark-word text-primary",
            ".ppt" or ".pptx" => "bi-file-earmark-ppt text-warning",
            ".jpg" or ".jpeg" or ".png" => "bi-file-earmark-image text-success",
            _ => "bi-file-earmark"
        };
    }

    public static string FileSize(long bytes)
        => bytes >= 1024 * 1024 ? $"{bytes / 1024d / 1024d:0.0} MB" : $"{Math.Max(1, bytes / 1024)} KB";

    public static string Stars(double rating)
    {
        var sb = new StringBuilder();
        for (int i = 1; i <= 5; i++)
            sb.Append(rating >= i ? "<i class=\"bi bi-star-fill\"></i>"
                    : rating >= i - 0.5 ? "<i class=\"bi bi-star-half\"></i>"
                    : "<i class=\"bi bi-star\"></i>");
        return sb.ToString();
    }
}

/// <summary>Builds an .ics calendar file so users can add an event to Outlook / Google Calendar.</summary>
public static class IcsHelper
{
    public static string Build(Event ev)
    {
        static string Esc(string s) => s.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n");
        static string Utc(DateTime d) => d.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'");

        var sb = new StringBuilder();
        sb.AppendLine("BEGIN:VCALENDAR");
        sb.AppendLine("VERSION:2.0");
        sb.AppendLine("PRODID:-//CampusEvents//EN");
        sb.AppendLine("METHOD:PUBLISH");
        sb.AppendLine("BEGIN:VEVENT");
        sb.AppendLine($"UID:campus-event-{ev.Id}@campusevents");
        sb.AppendLine($"DTSTAMP:{Utc(DateTime.Now)}");
        sb.AppendLine($"DTSTART:{Utc(ev.StartDateTime)}");
        sb.AppendLine($"DTEND:{Utc(ev.EndDateTime)}");
        sb.AppendLine($"SUMMARY:{Esc(ev.Title)}");
        sb.AppendLine($"LOCATION:{Esc(ev.Venue)}");
        sb.AppendLine($"DESCRIPTION:{Esc(ev.Description)}");
        sb.AppendLine(ev.IsCancelled ? "STATUS:CANCELLED" : "STATUS:CONFIRMED");
        sb.AppendLine("END:VEVENT");
        sb.AppendLine("END:VCALENDAR");
        return sb.ToString();
    }
}

/// <summary>
/// Google Calendar integration: builds an "Add to Google Calendar" link.
/// Opening it shows the event pre-filled in the user's own Google Calendar,
/// so no Google API key or OAuth setup is needed.
/// </summary>
public static class GoogleCalendar
{
    public static string Link(Event ev, string? baseUrl = null)
    {
        static string Utc(DateTime d) => d.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'");
        var details = ev.Description;
        if (!string.IsNullOrWhiteSpace(baseUrl))
            details += $"\n\nEvent page: {baseUrl.TrimEnd('/')}/Events/Details/{ev.Id}";
        if (details.Length > 1000) details = details[..1000];
        return "https://calendar.google.com/calendar/render?action=TEMPLATE" +
               "&text=" + Uri.EscapeDataString(ev.Title) +
               "&dates=" + Utc(ev.StartDateTime) + "/" + Utc(ev.EndDateTime) +
               "&details=" + Uri.EscapeDataString(details) +
               "&location=" + Uri.EscapeDataString(ev.Venue) +
               "&ctz=Asia/Kuala_Lumpur";
    }
}

/// <summary>Very small CSV writer used by the report export buttons.</summary>
public static class Csv
{
    public static string Cell(object? v)
    {
        var s = v?.ToString() ?? "";
        return s.Contains(',') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    public static string Row(params object?[] cells) => string.Join(",", cells.Select(Cell));
}
