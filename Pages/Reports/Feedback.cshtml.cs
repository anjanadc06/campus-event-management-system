using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Reports;

/// <summary>Event feedback & evaluation report, including speaker (teaching) evaluation.</summary>
public class FeedbackModel : PageModel
{
    private readonly AppDbContext _db;
    public FeedbackModel(AppDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)] public int? EventId { get; set; }

    public record Summary(int EventId, string Title, string? Speaker, DateTime Date, int Responses, int Attended,
                          double Overall, double Content, double Speaking, double Organization, double Venue, double Recommend);

    public List<Summary> Summaries { get; set; } = new();
    public Summary? Selected { get; set; }
    public List<Feedback> Comments { get; set; } = new();

    public async Task OnGetAsync()
    {
        var uid = User.GetUserId();
        var q = _db.Events.Where(e => e.Feedbacks.Any());
        if (!User.IsAdmin()) q = q.Where(e => e.OrganizerId == uid);

        Summaries = await q.OrderByDescending(e => e.StartDateTime).Select(e => new Summary(
            e.Id, e.Title, e.SpeakerName, e.StartDateTime, e.Feedbacks.Count(),
            e.Registrations.Count(r => r.Status == RegistrationStatus.Attended),
            e.Feedbacks.Average(f => (double)f.OverallRating), e.Feedbacks.Average(f => (double)f.ContentRating),
            e.Feedbacks.Average(f => (double)f.SpeakerRating), e.Feedbacks.Average(f => (double)f.OrganizationRating),
            e.Feedbacks.Average(f => (double)f.VenueRating),
            e.Feedbacks.Count(f => f.WouldRecommend) * 100.0 / e.Feedbacks.Count())).ToListAsync();

        Selected = Summaries.FirstOrDefault(s => s.EventId == EventId) ?? Summaries.FirstOrDefault();
        if (Selected != null)
            Comments = await _db.Feedbacks.Include(f => f.User).Where(f => f.EventId == Selected.EventId)
                                          .OrderByDescending(f => f.SubmittedAt).ToListAsync();
    }
}
