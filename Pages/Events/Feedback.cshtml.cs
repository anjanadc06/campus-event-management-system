using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Events;

/// <summary>Post-event evaluation form (only for users who attended).</summary>
public class FeedbackModel : PageModel
{
    private readonly AppDbContext _db;
    public FeedbackModel(AppDbContext db) => _db = db;

    public Event Event { get; set; } = null!;
    [BindProperty] public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Range(1, 5, ErrorMessage = "Please rate the event overall.")] public int OverallRating { get; set; }
        [Range(1, 5, ErrorMessage = "Please rate the content.")] public int ContentRating { get; set; }
        [Range(1, 5, ErrorMessage = "Please rate the speaker / teaching.")] public int SpeakerRating { get; set; }
        [Range(1, 5, ErrorMessage = "Please rate the organisation.")] public int OrganizationRating { get; set; }
        [Range(1, 5, ErrorMessage = "Please rate the venue.")] public int VenueRating { get; set; }
        public bool WouldRecommend { get; set; } = true;
        [StringLength(1000)] public string? Comments { get; set; }
    }

    private async Task<IActionResult?> CheckAsync(int id)
    {
        var ev = await _db.Events.FindAsync(id);
        if (ev == null) return NotFound();
        Event = ev;
        var uid = User.GetUserId();
        var attended = await _db.Registrations.AnyAsync(r => r.EventId == id && r.UserId == uid && r.Status == RegistrationStatus.Attended);
        if (!ev.IsPast || !attended)
        {
            TempData["Error"] = "Feedback is only open to participants who attended, after the event has ended.";
            return RedirectToPage("/Events/Details", new { id });
        }
        if (await _db.Feedbacks.AnyAsync(f => f.EventId == id && f.UserId == uid))
        {
            TempData["Error"] = "You have already submitted feedback for this event.";
            return RedirectToPage("/Events/Details", new { id });
        }
        return null;
    }

    public async Task<IActionResult> OnGetAsync(int id) => await CheckAsync(id) ?? Page();

    public async Task<IActionResult> OnPostAsync(int id)
    {
        var early = await CheckAsync(id);
        if (early != null) return early;
        if (!ModelState.IsValid) return Page();

        _db.Feedbacks.Add(new Feedback
        {
            EventId = id, UserId = User.GetUserId(), OverallRating = Input.OverallRating, ContentRating = Input.ContentRating,
            SpeakerRating = Input.SpeakerRating, OrganizationRating = Input.OrganizationRating, VenueRating = Input.VenueRating,
            WouldRecommend = Input.WouldRecommend, Comments = Input.Comments?.Trim()
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Thank you! Your feedback has been recorded.";
        return RedirectToPage("/Events/Details", new { id });
    }
}
