using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Notifications;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<Notification> InApp { get; set; } = new();
    public List<Notification> Delivery { get; set; } = new();

    public async Task OnGetAsync()
    {
        var uid = User.GetUserId();
        InApp = await _db.Notifications.Where(n => n.UserId == uid && n.Channel == NotificationChannel.InApp)
                                       .OrderByDescending(n => n.CreatedAt).Take(100).ToListAsync();
        Delivery = await _db.Notifications.Where(n => n.UserId == uid && n.Channel != NotificationChannel.InApp)
                                          .OrderByDescending(n => n.CreatedAt).Take(100).ToListAsync();
    }

    public async Task<IActionResult> OnPostMarkAllReadAsync()
    {
        var uid = User.GetUserId();
        await _db.Notifications.Where(n => n.UserId == uid && !n.IsRead)
                               .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostOpenAsync(int id)
    {
        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == User.GetUserId());
        if (n == null) return NotFound();
        n.IsRead = true;
        await _db.SaveChangesAsync();
        return n.EventId != null ? RedirectToPage("/Events/Details", new { id = n.EventId }) : RedirectToPage();
    }
}
