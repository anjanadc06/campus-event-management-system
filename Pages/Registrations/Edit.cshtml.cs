using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Registrations;

/// <summary>Update a registration (remarks / contact number) and see its change log.</summary>
public class EditModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly RegistrationService _reg;
    public EditModel(AppDbContext db, RegistrationService reg) { _db = db; _reg = reg; }

    public Registration Registration { get; set; } = null!;
    public List<RegistrationLog> Logs { get; set; } = new();

    [BindProperty, StringLength(500)] public string? Remarks { get; set; }
    [BindProperty, Phone, StringLength(20), Display(Name = "Contact number")] public string? ContactNumber { get; set; }

    private async Task<bool> LoadAsync(int id)
    {
        var r = await _db.Registrations.Include(x => x.Event).Include(x => x.User)
                                       .FirstOrDefaultAsync(x => x.Id == id && x.UserId == User.GetUserId());
        if (r == null) return false;
        Registration = r;
        Logs = await _db.RegistrationLogs.Include(l => l.PerformedBy).Where(l => l.RegistrationId == id)
                                         .OrderByDescending(l => l.Timestamp).ToListAsync();
        return true;
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadAsync(id)) return NotFound();
        Remarks = Registration.Remarks;
        ContactNumber = Registration.User!.ContactNumber;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (!await LoadAsync(id)) return NotFound();
        if (!ModelState.IsValid) return Page();
        var result = await _reg.UpdateAsync(id, User.GetUserId(), Remarks, ContactNumber);
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToPage(new { id });
    }
}
