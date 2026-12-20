using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Events;

/// <summary>Create a new event (no id) or update an existing one (with id). Staff/Admin only.</summary>
public class EditModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly RegistrationService _reg;
    private readonly NotificationService _notify;
    private readonly IWebHostEnvironment _env;

    public EditModel(AppDbContext db, RegistrationService reg, NotificationService notify, IWebHostEnvironment env)
    {
        _db = db; _reg = reg; _notify = notify; _env = env;
    }

    private static readonly string[] AllowedExtensions = { ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".jpg", ".jpeg", ".png" };
    private const long MaxFileBytes = 10 * 1024 * 1024; // 10 MB

    [BindProperty] public EventInput Input { get; set; } = new();
    [BindProperty] public List<IFormFile> Files { get; set; } = new();

    public int? EventId { get; set; }
    public List<EventResource> Resources { get; set; } = new();
    public int SeatsTaken { get; set; }
    public SelectList Categories { get; set; } = null!;
    public SelectList PrerequisiteOptions { get; set; } = null!;
    public SelectList Organizers { get; set; } = null!;

    public class EventInput : IValidatableObject
    {
        [Required, StringLength(150)] public string Title { get; set; } = "";
        [Required, StringLength(4000)] public string Description { get; set; } = "";
        [Required, Display(Name = "Category")] public int? CategoryId { get; set; }
        [Required, StringLength(150)] public string Venue { get; set; } = "";
        [Required, Display(Name = "Start")] public DateTime? StartDateTime { get; set; }
        [Required, Display(Name = "End")] public DateTime? EndDateTime { get; set; }
        [Display(Name = "Registration deadline")] public DateTime? RegistrationDeadline { get; set; }
        [Required, Range(1, 5000)] public int Capacity { get; set; } = 50;
        [Range(0, 10000), Display(Name = "Fee (RM)")] public decimal Fee { get; set; }
        [StringLength(100), Display(Name = "Speaker / facilitator")] public string? SpeakerName { get; set; }
        [Display(Name = "Prerequisite event")] public int? PrerequisiteEventId { get; set; }
        [StringLength(100), Display(Name = "Restrict to faculty")] public string? EligibleDepartment { get; set; }
        [Display(Name = "Organizer")] public int? OrganizerId { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext ctx)
        {
            if (StartDateTime != null && EndDateTime != null && EndDateTime <= StartDateTime)
                yield return new ValidationResult("End must be after the start.", new[] { nameof(EndDateTime) });
            if (RegistrationDeadline != null && StartDateTime != null && RegistrationDeadline > StartDateTime)
                yield return new ValidationResult("Deadline must be before the event starts.", new[] { nameof(RegistrationDeadline) });
        }
    }

    private async Task LoadListsAsync(int? id)
    {
        Categories = new SelectList(await _db.Categories.OrderBy(c => c.Name).ToListAsync(), "Id", "Name");
        PrerequisiteOptions = new SelectList(await _db.Events.Where(e => e.Id != id)
            .OrderByDescending(e => e.StartDateTime).Select(e => new { e.Id, Text = e.Title + " (" + e.StartDateTime.ToString("dd MMM yyyy") + ")" })
            .ToListAsync(), "Id", "Text");
        Organizers = new SelectList(await _db.Users.Where(u => u.Role != UserRole.Student && u.IsActive)
            .OrderBy(u => u.FullName).ToListAsync(), "Id", "FullName");
        if (id != null)
        {
            Resources = await _db.EventResources.Where(r => r.EventId == id).ToListAsync();
            SeatsTaken = await _reg.SeatsTakenAsync(id.Value);
        }
    }

    private bool CanEdit(Event ev) => User.IsAdmin() || ev.OrganizerId == User.GetUserId();

    public async Task<IActionResult> OnGetAsync(int? id)
    {
        EventId = id;
        if (id != null)
        {
            var ev = await _db.Events.FindAsync(id);
            if (ev == null) return NotFound();
            if (!CanEdit(ev)) return Forbid();
            Input = new EventInput
            {
                Title = ev.Title, Description = ev.Description, CategoryId = ev.CategoryId, Venue = ev.Venue,
                StartDateTime = ev.StartDateTime, EndDateTime = ev.EndDateTime, RegistrationDeadline = ev.RegistrationDeadline,
                Capacity = ev.Capacity, Fee = ev.Fee, SpeakerName = ev.SpeakerName, PrerequisiteEventId = ev.PrerequisiteEventId,
                EligibleDepartment = ev.EligibleDepartment, OrganizerId = ev.OrganizerId
            };
        }
        else
        {
            var start = DateTime.Today.AddDays(7).AddHours(10);
            Input.StartDateTime = start;
            Input.EndDateTime = start.AddHours(2);
            Input.RegistrationDeadline = start.AddDays(-1);
        }
        await LoadListsAsync(id);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int? id)
    {
        EventId = id;
        Event? ev = null;
        if (id != null)
        {
            ev = await _db.Events.FindAsync(id);
            if (ev == null) return NotFound();
            if (!CanEdit(ev)) return Forbid();
            var taken = await _reg.SeatsTakenAsync(ev.Id);
            if (Input.Capacity < taken)
                ModelState.AddModelError("Input.Capacity", $"Capacity cannot be lower than the {taken} seats already taken.");
        }
        else if (Input.StartDateTime != null && Input.StartDateTime < DateTime.Now)
        {
            ModelState.AddModelError("Input.StartDateTime", "A new event must start in the future.");
        }
        ValidateFiles();

        if (!ModelState.IsValid)
        {
            await LoadListsAsync(id);
            return Page();
        }

        var isNew = ev == null;
        var changes = new List<string>();
        int oldCapacity = ev?.Capacity ?? 0;
        if (ev == null)
        {
            ev = new Event { OrganizerId = User.GetUserId() };
            _db.Events.Add(ev);
        }
        else
        {
            if (ev.StartDateTime != Input.StartDateTime || ev.EndDateTime != Input.EndDateTime)
                changes.Add($"Date/time changed to {Input.StartDateTime:dd MMM yyyy h:mm tt} - {Input.EndDateTime:h:mm tt}");
            if (ev.Venue != Input.Venue.Trim()) changes.Add($"Venue changed to {Input.Venue.Trim()}");
            ev.UpdatedAt = DateTime.Now;
        }

        ev.Title = Input.Title.Trim();
        ev.Description = Input.Description.Trim();
        ev.CategoryId = Input.CategoryId!.Value;
        ev.Venue = Input.Venue.Trim();
        ev.StartDateTime = Input.StartDateTime!.Value;
        ev.EndDateTime = Input.EndDateTime!.Value;
        ev.RegistrationDeadline = Input.RegistrationDeadline;
        ev.Capacity = Input.Capacity;
        ev.Fee = Input.Fee;
        ev.SpeakerName = string.IsNullOrWhiteSpace(Input.SpeakerName) ? null : Input.SpeakerName.Trim();
        ev.PrerequisiteEventId = Input.PrerequisiteEventId;
        ev.EligibleDepartment = string.IsNullOrWhiteSpace(Input.EligibleDepartment) ? null : Input.EligibleDepartment;
        if (User.IsAdmin() && Input.OrganizerId != null) ev.OrganizerId = Input.OrganizerId.Value;

        await _db.SaveChangesAsync();
        await SaveFilesAsync(ev.Id);

        if (!isNew)
        {
            // Bigger capacity -> move people up from the waitlist
            if (ev.Capacity > oldCapacity) await _reg.PromoteFromWaitlistAsync(ev);

            // Tell everyone registered about important changes
            if (changes.Any())
            {
                var users = await _db.Registrations.Include(r => r.User)
                    .Where(r => r.EventId == ev.Id && r.Status != RegistrationStatus.Cancelled)
                    .Select(r => r.User!).ToListAsync();
                foreach (var u in users)
                    await _notify.NotifyAsync(u, $"Event updated: {ev.Title}",
                        "The organizer made the following changes:\n" + string.Join("\n", changes), ev.Id,
                        "event.ics", IcsHelper.Build(ev));
                TempData["Success"] = $"Event updated. {users.Count} registered participant(s) were notified.";
            }
            else TempData["Success"] = "Event updated.";
        }
        else TempData["Success"] = "Event created successfully.";

        return RedirectToPage("/Events/Details", new { id = ev.Id });
    }

    public async Task<IActionResult> OnPostDeleteResourceAsync(int id, int resourceId)
    {
        var res = await _db.EventResources.Include(r => r.Event).FirstOrDefaultAsync(r => r.Id == resourceId && r.EventId == id);
        if (res == null) return NotFound();
        if (!CanEdit(res.Event!)) return Forbid();

        var path = Path.Combine(_env.ContentRootPath, "App_Data", "uploads", res.StoredFileName);
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
        _db.EventResources.Remove(res);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Removed {res.OriginalFileName}.";
        return RedirectToPage(new { id });
    }

    private void ValidateFiles()
    {
        foreach (var f in Files)
        {
            var ext = Path.GetExtension(f.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext))
                ModelState.AddModelError(nameof(Files), $"{f.FileName}: only PDF, Word, PowerPoint and image files are allowed.");
            else if (f.Length > MaxFileBytes)
                ModelState.AddModelError(nameof(Files), $"{f.FileName}: file is larger than 10 MB.");
        }
    }

    private async Task SaveFilesAsync(int eventId)
    {
        if (Files.Count == 0) return;
        var folder = Path.Combine(_env.ContentRootPath, "App_Data", "uploads");
        Directory.CreateDirectory(folder);
        foreach (var f in Files.Where(f => f.Length > 0))
        {
            // Random stored name prevents overwriting and path tricks; original name is kept for download
            var stored = $"{eventId}_{Guid.NewGuid():N}{Path.GetExtension(f.FileName).ToLowerInvariant()}";
            await using (var stream = System.IO.File.Create(Path.Combine(folder, stored)))
                await f.CopyToAsync(stream);
            _db.EventResources.Add(new EventResource
            {
                EventId = eventId, OriginalFileName = Path.GetFileName(f.FileName), StoredFileName = stored,
                ContentType = string.IsNullOrEmpty(f.ContentType) ? "application/octet-stream" : f.ContentType,
                FileSizeBytes = f.Length
            });
        }
        await _db.SaveChangesAsync();
    }
}
