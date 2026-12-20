using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Admin;

public class CategoriesModel : PageModel
{
    private readonly AppDbContext _db;
    public CategoriesModel(AppDbContext db) => _db = db;

    public List<(Category Cat, int Events)> Items { get; set; } = new();
    [BindProperty] public CategoryInput Input { get; set; } = new();

    public class CategoryInput
    {
        public int? Id { get; set; }
        [Required, StringLength(50)] public string Name { get; set; } = "";
        [StringLength(250)] public string? Description { get; set; }
        [Required, RegularExpression("^#[0-9a-fA-F]{6}$")] public string ColorHex { get; set; } = "#2563eb";
        [Required, StringLength(40)] public string Icon { get; set; } = "bi-calendar-event";
    }

    public async Task OnGetAsync()
    {
        Items = (await _db.Categories.Select(c => new { c, n = c.Events.Count }).OrderBy(x => x.c.Name).ToListAsync())
                .Select(x => (x.c, x.n)).ToList();
    }

    public async Task<IActionResult> OnPostSaveAsync()
    {
        if (!ModelState.IsValid) { TempData["Error"] = "Please check the category details."; return RedirectToPage(); }
        if (await _db.Categories.AnyAsync(c => c.Name == Input.Name.Trim() && c.Id != Input.Id))
        { TempData["Error"] = "A category with that name already exists."; return RedirectToPage(); }

        var cat = Input.Id == null ? new Category() : await _db.Categories.FindAsync(Input.Id);
        if (cat == null) return NotFound();
        cat.Name = Input.Name.Trim(); cat.Description = Input.Description; cat.ColorHex = Input.ColorHex; cat.Icon = Input.Icon.Trim();
        if (Input.Id == null) _db.Categories.Add(cat);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Category '{cat.Name}' saved.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var cat = await _db.Categories.Include(c => c.Events).FirstOrDefaultAsync(c => c.Id == id);
        if (cat == null) return NotFound();
        if (cat.Events.Any()) { TempData["Error"] = "Cannot delete a category that has events."; return RedirectToPage(); }
        _db.Categories.Remove(cat);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Category deleted.";
        return RedirectToPage();
    }
}
