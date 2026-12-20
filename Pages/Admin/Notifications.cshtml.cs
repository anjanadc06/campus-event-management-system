using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Admin;

/// <summary>System-wide Gmail / SMS delivery log + Gmail test button.</summary>
public class NotificationsModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly EmailService _email;
    public NotificationsModel(AppDbContext db, EmailService email) { _db = db; _email = email; }

    [BindProperty(SupportsGet = true)] public NotificationChannel? Channel { get; set; }
    public List<Notification> Items { get; set; } = new();
    public bool SmtpEnabled => _email.IsEnabled;

    public async Task OnGetAsync()
    {
        var q = _db.Notifications.Include(n => n.User).Where(n => n.Channel != NotificationChannel.InApp);
        if (Channel != null) q = q.Where(n => n.Channel == Channel);
        Items = await q.OrderByDescending(n => n.CreatedAt).Take(300).ToListAsync();
    }

    public async Task<IActionResult> OnPostTestEmailAsync(string to)
    {
        var status = await _email.SendAsync(to, "Administrator", "Gmail test - Campus Events",
            "<p>If you can read this, Gmail notifications are working.</p>", forceTry: true);
        TempData[status.StartsWith("Sent") ? "Success" : "Error"] = $"Test e-mail to {to}: {status}";
        return RedirectToPage();
    }
}
